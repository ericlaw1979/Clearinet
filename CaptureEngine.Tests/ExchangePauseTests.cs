using Clearinet;
using Clearinet.CaptureEngine;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace CaptureEngine.Tests
{
    [TestClass]
    [DoNotParallelize]
    public sealed class ExchangePauseTests
    {
        [DataTestMethod]
        [DataRow(ExchangeState.HandTamperRequest)]
        [DataRow(ExchangeState.HandTamperResponse)]
        public async Task HandTamperState_WaitsWithoutBreakpointFlag_AndResumesOnWorker(ExchangeState pausedState)
        {
            var exchange = CreateExchange();
            int resumeThread = 0;
            bool resumedOnPool = false;
            ExchangeState after = pausedState + 1;
            exchange.OnStateChanged += (sender, args) =>
            {
                if (args.newState == after)
                {
                    resumeThread = Thread.CurrentThread.ManagedThreadId;
                    resumedOnPool = Thread.CurrentThread.IsThreadPoolThread;
                    exchange.state = ExchangeState.ReadingRequestBody;
                }
            };

            exchange.state = pausedState;
            Task wait = exchange.WaitForResumeAsync(CancellationToken.None);
            Assert.IsFalse(wait.IsCompleted, "A paused exchange must return an incomplete task, not block the caller.");
            Assert.AreEqual(pausedState, exchange.state);

            var caller = new Thread(exchange.Resume);
            caller.Start();
            Assert.IsTrue(caller.Join(5000), "Resume must return without waiting for processing.");
            await CompletesAsync(wait);
            Assert.IsTrue(resumedOnPool);
            Assert.AreNotEqual(caller.ManagedThreadId, resumeThread);
            Assert.AreEqual(ExchangeState.ReadingRequestBody, exchange.state);
        }

        [TestMethod]
        public async Task Resume_BeforeWait_DoesNotLoseSignal_AndRepeatedCallsDoNotAdvanceAgain()
        {
            var exchange = CreateExchange();
            int resumed = 0;
            exchange.OnStateChanged += (sender, args) =>
            {
                if (args.newState == ExchangeState.AutoTamperRequestAfter) Interlocked.Increment(ref resumed);
            };
            exchange.state = ExchangeState.HandTamperRequest;
            Parallel.For(0, 100, i => exchange.Resume());
            await CompletesAsync(exchange.WaitForResumeAsync(CancellationToken.None));
            Assert.AreEqual(ExchangeState.SendingRequest, exchange.state);
            Assert.AreEqual(1, resumed);
            exchange.Resume();
            Assert.AreEqual(ExchangeState.SendingRequest, exchange.state);
        }

        [TestMethod]
        public async Task WaitForResume_FollowsASecondBreakpoint()
        {
            var exchange = CreateExchange();
            var atResponse = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            exchange.OnStateChanged += (sender, args) =>
            {
                if (args.newState == ExchangeState.AutoTamperRequestAfter)
                {
                    exchange.state = ExchangeState.HandTamperResponse;
                    atResponse.TrySetResult(true);
                }
                else if (args.newState == ExchangeState.AutoTamperResponseAfter)
                {
                    exchange.state = ExchangeState.SendingResponse;
                }
            };
            exchange.state = ExchangeState.HandTamperRequest;
            Task wait = exchange.WaitForResumeAsync(CancellationToken.None);
            exchange.Resume();
            await CompletesAsync(atResponse.Task);
            Assert.IsFalse(wait.IsCompleted, "Reaching another breakpoint must not release the transport.");
            Assert.AreEqual(ExchangeState.HandTamperResponse, exchange.state);
            exchange.Resume();
            await CompletesAsync(wait);
            Assert.AreEqual(ExchangeState.SendingResponse, exchange.state);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task WaitForResume_AbortOrCancellationReleasesWaiters(bool cancel)
        {
            var exchange = CreateExchange();
            exchange.state = ExchangeState.HandTamperRequest;
            using (var cancellation = new CancellationTokenSource())
            {
                Task first = exchange.WaitForResumeAsync(cancellation.Token);
                Task second = exchange.WaitForResumeAsync(CancellationToken.None);
                if (cancel) cancellation.Cancel();
                else exchange.Abort();
                Assert.AreSame(first, await Task.WhenAny(first, Task.Delay(5000)), "The first waiter must finish.");
                if (cancel) await Assert.ThrowsExceptionAsync<TaskCanceledException>(() => first);
                else await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => first);
                Assert.AreSame(second, await Task.WhenAny(second, Task.Delay(5000)), "The second waiter must finish.");
                await Assert.ThrowsExceptionAsync<OperationCanceledException>(() => second);
                Assert.AreEqual(ExchangeState.Aborted, exchange.state);
                exchange.Resume();
                Assert.AreEqual(ExchangeState.Aborted, exchange.state);
            }
        }

        [TestMethod]
        public async Task Resume_FromStateChangeNotification_DoesNotLoseSignal()
        {
            var exchange = CreateExchange();
            exchange.OnStateChanged += (sender, args) =>
            {
                if (args.newState == ExchangeState.HandTamperRequest) exchange.Resume();
            };
            exchange.state = ExchangeState.HandTamperRequest;
            await CompletesAsync(exchange.WaitForResumeAsync(CancellationToken.None));
            Assert.AreEqual(ExchangeState.SendingRequest, exchange.state);
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public async Task CaptureTransport_WaitsForRequestAndResponseBreakpoints_AndIncludesEdits(bool breakAtResponse)
        {
            Clearinet.Extensions previousExtensions = CApp.oExtensions;
            CApp.oExtensions = previousExtensions ?? new Clearinet.Extensions();
            var server = new TcpListener(IPAddress.Loopback, 0);
            var clientListener = new TcpListener(IPAddress.Loopback, 0);
            server.Start();
            clientListener.Start();
            var exchange = CreateExchange();
            exchange.BitFlags |= ExchangeFlags.Ignored;
            exchange.RequestHeaders["Host"] = "127.0.0.1:" + ((IPEndPoint)server.LocalEndpoint).Port;
            if (breakAtResponse) exchange["x-breakresponse"] = "test";
            exchange.state = ExchangeState.HandTamperRequest;
            var paused = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            exchange.OnStateChanged += (sender, args) =>
            {
                if (args.newState == ExchangeState.HandTamperResponse) paused.TrySetResult(true);
            };
            try
            {
                using (var client = new TcpClient())
                using (var engine = new TcpCaptureEngineListener(new CaptureEngineOptions(IPAddress.Loopback, 8888), new MapSocketToProcess()))
                using (var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10)))
                {
                    await client.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)clientListener.LocalEndpoint).Port);
                    using (TcpClient acceptedClient = await clientListener.AcceptTcpClientAsync())
                    using (var pipe = new ClientPipe(acceptedClient.Client, acceptedClient.GetStream(), "test"))
                    {
                        MethodInfo forward = typeof(TcpCaptureEngineListener).GetMethod("ForwardUsingServerPipeAsync", BindingFlags.Instance | BindingFlags.NonPublic);
                        Task forwarding = (Task)forward.Invoke(engine, new object[] { exchange, pipe, cancellation.Token });
                        Assert.IsFalse(forwarding.IsCompleted);
                        Assert.IsFalse(server.Pending(), "A paused request must not connect to its destination.");
                        Assert.AreEqual(DateTime.MinValue, exchange.Timers.ServerConnected);
                        exchange.utilSetRequestBody("edited request");
                        exchange.Resume();
                        using (TcpClient upstream = await server.AcceptTcpClientAsync())
                        {
                            var reader = new HttpStreamReader(upstream.GetStream());
                            var request = await reader.ReadRequestAsync(cancellation.Token);
                            Assert.IsNotNull(request.requestHeaders);
                            Assert.AreEqual("edited request", Encoding.UTF8.GetString(request.requestBody));
                            byte[] response = Encoding.ASCII.GetBytes("HTTP/1.1 200 OK\r\nContent-Length: 8\r\nConnection: close\r\n\r\noriginal");
                            await upstream.GetStream().WriteAsync(response, 0, response.Length, cancellation.Token);
                            if (breakAtResponse)
                            {
                                await CompletesAsync(paused.Task);
                                Assert.IsFalse(forwarding.IsCompleted);
                                Assert.AreEqual(ExchangeState.HandTamperResponse, exchange.state);
                                Assert.AreEqual(DateTime.MinValue, exchange.Timers.ClientBeginResponse);
                                Assert.IsFalse(client.GetStream().DataAvailable, "No response bytes may reach the client while paused.");

                                exchange.utilSetResponseBody("edited");
                                exchange.Resume();
                            }
                            await CompletesAsync(forwarding);
                            Assert.AreEqual(ExchangeState.Done, exchange.state);
                            var delivered = await new HttpStreamReader(client.GetStream()).ReadResponseAsync(
                                CreateExchange(), "GET", cancellation.Token);
                            Assert.AreEqual(breakAtResponse ? "edited" : "original", Encoding.UTF8.GetString(delivered.responseBody));
                        }
                    }
                }
            }
            finally
            {
                server.Stop();
                clientListener.Stop();
                CApp.oExtensions = previousExtensions;
            }
        }

        private static Exchange CreateExchange()
        {
            return new Exchange(new HTTPRequestHeaders("/", new[] { "Host: example.test" }), Array.Empty<byte>())
            {
                IsCaptureEngineOwned = true
            };
        }

        private static async Task CompletesAsync(Task task)
        {
            Assert.AreSame(task, await Task.WhenAny(task, Task.Delay(5000)), "Exchange operation timed out.");
            await task;
        }
    }
}
