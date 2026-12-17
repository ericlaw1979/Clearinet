using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Clearinet.CaptureEngine
{
    // CaptureEngineRuntime owns the capture engine lifecycle used by the app.
    // It creates/starts/stops a listener implementation and exposes a simple
    // runtime surface to the rest of Clearinet.
    //
    // By default, this runtime composes TcpCaptureEngineListener, which contains
    // the concrete TCP proxy/listening and per-connection processing logic.
    internal sealed class CaptureEngineRuntime : IDisposable
    {
        private readonly object _syncRoot = new object();
        private readonly CaptureEngineOptions _options;
        private readonly Func<ICaptureEngineListener> _listenerFactory;
        private ICaptureEngineListener _listener;

        internal CaptureEngineRuntime(CaptureEngineOptions options)
            : this(options, null)
        {
        }

        internal CaptureEngineRuntime(CaptureEngineOptions options, Func<ICaptureEngineListener> listenerFactory)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _listenerFactory = listenerFactory;
        }

        public bool IsRunning { get; private set; }

        public void ClearLeafCerts()
        {
            lock (_syncRoot)
            {
                _listener?.ClearLeafCerts();
            }
        }

        public void ClearAllCerts()
        {
            lock (_syncRoot)
            {
                _listener?.ClearAllCerts();
            }
        }

        public void ClearServerSocketPool()
        {
            lock (_syncRoot)
            {
                _listener?.ClearServerSocketPool();
            }
        }

        public void Start()
        {
            lock (_syncRoot)
            {
                if (IsRunning) return;

                if (_listener == null)
                {
                    _listener = _listenerFactory != null
                        ? _listenerFactory()
                        : new TcpCaptureEngineListener(_options, new MapSocketToProcess());
                }

                _listener.Start();
                IsRunning = true;
                CApp.Log.Log($"CaptureEngine started at {_options.ListenAddress}:{_options.ListenPort}.");
            }
        }

        public void Stop()
        {
            lock (_syncRoot)
            {
                if (!IsRunning) return;
                _listener?.Stop();
                IsRunning = false;
                CApp.Log.Log("CaptureEngine stopped.");
            }
        }

        public void Dispose()
        {
            lock (_syncRoot)
            {
                try
                {
                    Stop();
                }
                finally
                {
                    _listener?.Dispose();
                    _listener = null;
                }
            }
        }
    }

    // TcpCaptureEngineListener is the default low-level listener used by
    // CaptureEngineRuntime. It binds a TcpListener, accepts client sockets,
    // maps connections to processes, and drives HTTP/HTTPS tunneling/decryption
    // behavior for each connection.
    //
    // CaptureEngineRuntime manages this class as a dependency (create/start/stop/dispose),
    // while this class performs the actual network capture work.
    internal sealed class TcpCaptureEngineListener : ICaptureEngineListener
    {
        private const int MaxHeaderBytes = 64 * 1024;                   // TODO: Configurable max.
        private const int TunnelSniffBytes = 64 * 1024;
        private const int TunnelSniffInitialParseThresholdBytes = 256;

        private readonly CaptureEngineOptions _options;
        private readonly MapSocketToProcess _mapper;
        internal readonly ICertificateProvider _certificateProvider;
        private readonly ISocketPool _socketPool;
        private readonly ConcurrentDictionary<Guid, ClientPipe> _clientPipeReuseQueue =
            new ConcurrentDictionary<Guid, ClientPipe>();
        private readonly object _syncRoot = new object();
        private GigWorker.gig _socketPoolJanitorGig;
        private CancellationTokenSource _cts;
        private TcpListener _listener;
        private Task _acceptLoop;

        internal TcpCaptureEngineListener(CaptureEngineOptions options, MapSocketToProcess mapper)
        {
            _options = options ?? throw new ArgumentNullException(nameof(options));
            _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));
            _certificateProvider = new CertEnrollCertificateProvider();
            _socketPool = new SocketPool(
                TimeSpan.FromMilliseconds(CaptureEnginePrefs.GetSocketPoolIdleMs()),
                TimeSpan.FromMilliseconds(CaptureEnginePrefs.GetSocketPoolMaxAgeMs()));
        }

        public bool IsRunning { get; private set; }

        public void Start()
        {
            lock (_syncRoot)
            {
                if (IsRunning) return;

                _cts = new CancellationTokenSource();

                // ISSUE: we need to respect options for IPv6 and AllowRemote here.

                _listener = new TcpListener(_options.ListenAddress, _options.ListenPort);
                if (_listener.Server.AddressFamily == AddressFamily.InterNetworkV6)
                {
                    _listener.Server.DualMode = _options.ListenAddress.Equals(IPAddress.IPv6Any);
                }
                _listener.Start();
                EnsureSocketPoolJanitor();

                IsRunning = true;
                _acceptLoop = Task.Run(() => AcceptLoopAsync(_cts.Token));
            }
        }

        public void ClearLeafCerts()
        {
            _certificateProvider.ClearLeafCerts();
        }

        public void ClearAllCerts()
        {
            _certificateProvider.ClearAllCerts();
        }

        public void ClearServerSocketPool()
        {
            _socketPool.Clear();
        }

        public void Stop()
        {
            lock (_syncRoot)
            {
                if (!IsRunning) return;
                IsRunning = false;

                try
                {
                    _cts.Cancel();
                    _listener.Stop();
                    _acceptLoop?.Wait(TimeSpan.FromSeconds(2));             // TODO: Configurable timeout. 
                    if (_socketPoolJanitorGig != null)
                    {
                        CApp.gwHoneyDew.cancelGig(_socketPoolJanitorGig);
                        _socketPoolJanitorGig = null;
                    }
                    foreach (ClientPipe clientPipe in _clientPipeReuseQueue.Values)
                    {
                        clientPipe.Dispose();
                    }
                    _clientPipeReuseQueue.Clear();
                    _socketPool?.Dispose();
                }
                catch (Exception eX)
                {
                    CApp.Log.Log($"! CaptureEngine listener stop exception: {eX.Message}");
                }
                finally
                {
                    _cts?.Dispose();
                    _cts = null;
                    _listener = null;
                    _acceptLoop = null;
                }
            }
        }

        private void EnsureSocketPoolJanitor()
        {
            if (_socketPoolJanitorGig != null) return;
            uint interval = (uint)Math.Max(5000,
                Math.Min(CaptureEnginePrefs.GetSocketPoolIdleMs(), CaptureEnginePrefs.GetSocketPoolMaxAgeMs()) / 2);
            _socketPoolJanitorGig = CApp.gwHoneyDew.createGig("CaptureEngine.SocketPoolJanitor",
                () => _socketPool.PurgeExpired(DateTime.UtcNow), interval);
        }
        public void Dispose()
        {
            Stop();
        }

        private async Task AcceptLoopAsync(CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                TcpClient client = null;
                try
                {
                    client = await _listener.AcceptTcpClientAsync().ConfigureAwait(false);
                    _ = Task.Run(() => HandleClientAsync(client, token), token);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch (SocketException) when (token.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception eX)
                {
                    CApp.Log.Log($"! CaptureEngine accept failed: {eX.Message}");
                    client?.Dispose();
                }
            }
        }

        private async Task HandleClientAsync(TcpClient client, CancellationToken token)
        {
            using (client)
            {
                client.NoDelay = true;
                IPEndPoint remote = client.Client.RemoteEndPoint as IPEndPoint;
                string processIdentity = remote == null ? string.Empty : _mapper.MapSocketToOriginatingProcess(remote);
                var clientPipe = new ClientPipe(client.Client, client.GetStream(), processIdentity);
                using (clientPipe)
                {
                    // Should we keep this client connection alive and read another request when done?
                    bool acceptAnotherRequest = false;

                    while (!token.IsCancellationRequested)
                    {
                        Exchange xc = null;
                        try
                        {
                            if (acceptAnotherRequest && !_clientPipeReuseQueue.TryAdd(clientPipe.Id, clientPipe))
                                throw new InvalidOperationException("Client pipe was already registered for reuse.");

                            (HTTPRequestHeaders requestHeaders, byte[] requestBody) requestData;
                            try
                            {
                                requestData = acceptAnotherRequest
                                    ? await ReadNextClientRequestAsync(clientPipe, token).ConfigureAwait(false)
                                    : await clientPipe.Reader.ReadRequestAsync(token).ConfigureAwait(false);
                            }
                            finally
                            {
                                if (acceptAnotherRequest) _clientPipeReuseQueue.TryRemove(clientPipe.Id, out _);
                            }

                            acceptAnotherRequest = false;
                            if (requestData.requestHeaders == null) return;

                            var context = new CaptureConnectionContext(clientPipe.Socket)
                            {
                                LocalProcessDescriptor = processIdentity
                            };
                            xc = BuildExchange(requestData.requestHeaders, requestData.requestBody, context);
                            xc.RecordClientEndpoint(client.Client.RemoteEndPoint as IPEndPoint);
                            context.Exchange = xc;
                            await RunBuiltInRulesBeforeRequest(xc, clientPipe.Stream, token).ConfigureAwait(false);
                            if (xc.state >= ExchangeState.Done) return;

                            xc.state = ExchangeState.AutoTamperRequestBefore;
                            await xc.WaitForResumeAsync(token).ConfigureAwait(false);
                            UpdateUIForExchange(xc);

                            if (xc.bHasResponse)
                            {
                                await WriteResponseAsync(clientPipe.Stream, xc, token).ConfigureAwait(false);
                                xc.state = ExchangeState.Done;
                                UpdateUIForExchange(xc);
                                return;
                            }

                            if (ExchangeTargetsReflector(xc))
                            {
                                await CreateReflectorPage(xc, clientPipe.Stream, token).ConfigureAwait(false);
                                return;
                            }

                            if (xc.HTTPMethodIs("CONNECT"))
                            {
                                Stream tunnelStream = clientPipe.Reader.DetachUnreadStream();
                                if (ShouldDecryptTunnel(xc))
                                {
                                    xc.AdjustBitFlag(ExchangeFlags.IsDecryptingTunnel, true);
                                    xc.AdjustBitFlag(ExchangeFlags.IsBlindTunnel, false);
                                    await HandleMitmConnectTunnelAsync(xc, client, tunnelStream, clientPipe, token).ConfigureAwait(false);
                                }
                                else
                                {
                                    xc.AdjustBitFlag(ExchangeFlags.IsDecryptingTunnel, false);
                                    xc.AdjustBitFlag(ExchangeFlags.IsBlindTunnel, true);
                                    await HandleBlindConnectTunnelAsync(xc, client, tunnelStream, token).ConfigureAwait(false);
                                }
                                return;
                            }

                            acceptAnotherRequest = await ForwardUsingServerPipeAsync(xc, clientPipe, token).ConfigureAwait(false);
                            if (!acceptAnotherRequest || !clientPipe.IsConnected) return;
                        }
                        catch (Exception eX)
                        {
                            _clientPipeReuseQueue.TryRemove(clientPipe.Id, out _);
                            await HandleCaptureFailureAsync(xc, clientPipe.Stream, eX, token).ConfigureAwait(false);
                            return;
                        }
                    }
                }
            }
        }

        private async Task<(HTTPRequestHeaders requestHeaders, byte[] requestBody)> ReadNextClientRequestAsync(
            ClientPipe clientPipe, CancellationToken token)
        {
            Task<(HTTPRequestHeaders requestHeaders, byte[] requestBody)> requestTask = clientPipe.Reader.ReadRequestAsync(token);
            Task timeoutTask = Task.Delay(TimeSpan.FromMinutes(1), token);
            Task completed = await Task.WhenAny(requestTask, timeoutTask).ConfigureAwait(false);
            if (completed == requestTask) return await requestTask.ConfigureAwait(false);

            clientPipe.Dispose();
            try
            {
                await requestTask.ConfigureAwait(false);
            }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            catch (OperationCanceledException) { }
            return (null, Array.Empty<byte>());
        }

        private async Task<bool> ForwardUsingServerPipeAsync(Exchange xc, ClientPipe clientPipe, CancellationToken token)
        {
            await xc.WaitForResumeAsync(token).ConfigureAwait(false);
            if (!TryComputeDestination(xc, out string host, out int port, out bool isTls))
                throw new InvalidDataException("The request does not refer to a valid HTTP(S) destination.");

            if (CApp.isTracing)
            {
                Trace.WriteLine($"Request for {xc.id} will go to {host}:{port} isTls:{isTls}");
            }

            string processIdentity = clientPipe.ProcessIdentity;
            var key = new ServerConnectionKey(host, port, isTls);
            ServerPipe serverPipe = null;

            // Should the server pipe be returned to the pool when we're done with it?
            bool returnServerPipe = false;

            try
            {
                if (_socketPool.TryRent(key, processIdentity, clientPipe.Id, out serverPipe))
                {
                    xc.BitFlags |= ExchangeFlags.ServerPipeReused;
                }
                else
                {
                    serverPipe = await ConnectServerPipeAsync(xc, host, port, isTls, processIdentity, clientPipe.Id,
                        CaptureEnginePrefs.GetServerPipeBindingPolicy()).ConfigureAwait(false);
                }

                xc.Timers.ServerConnected = DateTime.Now;       // ISSUE: Do we want the ServerConnected from the Pipe?
                HTTPRequestHeaders upstreamRequest = xc.RequestHeaders.Clone();

                PrepareRequestForServer(upstreamRequest, xc.RequestBody ?? Array.Empty<byte>());
                await WriteHttpRequestAsync(serverPipe.Stream, upstreamRequest,
                    xc.RequestBody ?? Array.Empty<byte>(), token).ConfigureAwait(false);
                xc.state = ExchangeState.ReadingResponseHeaders;

                var response = await serverPipe.Reader.ReadResponseAsync(xc, upstreamRequest.HTTPMethod, token).ConfigureAwait(false);
                if (response.responseHeaders == null) throw new IOException("The server closed without returning an HTTP response.");

                xc.ResponseHeaders = response.responseHeaders;
                xc.ResponseBody = response.responseBody;
                xc.Timers.ServerDoneResponse = DateTime.Now;

                returnServerPipe = response.pipeIsReusable && ShouldKeepAlive(upstreamRequest, response.responseHeaders) && serverPipe.IsConnected;

                await RunBuiltInRulesBeforeResponse(xc, token).ConfigureAwait(false);

                xc.state = ExchangeState.AutoTamperResponseBefore;
                await xc.WaitForResumeAsync(token).ConfigureAwait(false);
                if (null == xc.ResponseBody) xc.ResponseBody = Array.Empty<byte>();

                await WriteResponseAsync(clientPipe.Stream, xc, token).ConfigureAwait(false);
                xc.state = ExchangeState.Done;
                UpdateUIForExchange(xc);

                // Check for a WebSocket upgrade. If we see one, we need to relay the connection until the client or server closes it.
                if (xc.ResponseHeaders.StatusCode == 101)
                {
                    returnServerPipe = false;
                    if (HasHeaderWithToken(xc.ResponseHeaders, "Upgrade", "websocket"))
                        xc.SetBitFlag(ExchangeFlags.IsWebSocketTunnel);
                    await RelayUpgradedConnectionAsync(clientPipe, serverPipe, token).ConfigureAwait(false);
                    return false;
                }
                return response.pipeIsReusable && ShouldKeepAlive(xc.RequestHeaders, xc.ResponseHeaders) && clientPipe.IsConnected;
            }
            finally
            {
                if (serverPipe != null)
                {
                    if (returnServerPipe)
                    {
                        if (CApp.isTracing) Trace.WriteLine($"Returning server pipe for {xc.id} to pool: {host}:{port} isTls:{isTls}");
                        _socketPool.Return(key, serverPipe, DateTime.UtcNow);
                    }
                    else
                    {
                        if (CApp.isTracing) Trace.WriteLine($"Disposing server pipe for {xc.id}: {host}:{port} isTls:{isTls}");
                        serverPipe.Dispose();
                    }
                }
            }
        }

        /// <summary>
        /// Compute the target of the request based on the Headers, unless X-OverrideHost or X-OverrideHostname
        /// is set.
        /// </summary>
        private static bool TryComputeDestination(Exchange xc, out string host, out int port, out bool isTls)
        {
            host = null;
            port = 0;
            isTls = false;

            if (xc.oFlags.ContainsKey("x-overrideHost"))
            {
                isTls = xc.isFlagSet(ExchangeFlags.IsHTTPS);
                port = (isTls ? 443 : 80);
                Parser.CrackHost(xc.oFlags["x-overrideHost"], out host, ref port);
                return true;
            }
            if (xc.oFlags.ContainsKey("x-overrideHostname"))
            {
                isTls = xc.isFlagSet(ExchangeFlags.IsHTTPS);
                int iThrowaway = 0;
                Parser.CrackHost(xc.oFlags["x-overrideHostname"], out host, ref iThrowaway);
                return true;
            }

            if (xc.RequestHeaders == null) return false;

            string scheme = xc.RequestHeaders.UriScheme;
            string path = xc.RequestHeaders.RequestPath ?? string.Empty;
            Uri target;
            bool absoluteForm = path.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("https://", StringComparison.OrdinalIgnoreCase);
            if (absoluteForm)
            {
                if (!Uri.TryCreate(path, UriKind.Absolute, out target)) return false;
                scheme = target.Scheme;
                xc.RequestHeaders.RequestPath = string.IsNullOrEmpty(target.PathAndQuery) ? "/" : target.PathAndQuery;
            }
            else
            {
                if (path.Contains("://")) return false;
                string authority = xc.RequestHeaders["Host"];
                if (!Uri.TryCreate(scheme + "://" + authority + "/", UriKind.Absolute, out target)) return false;
            }

            if (!target.Scheme.OICEquals("http") &&
                !target.Scheme.OICEquals("https")) return false;
            if (string.IsNullOrWhiteSpace(target.Host) /*|| target.UserInfo.Length != 0*/) return false;

            host = target.DnsSafeHost;
            port = target.Port;
            isTls = target.Scheme.OICEquals("https");

            return port.InRange(1, IPEndPoint.MaxPort);
        }

        // A CONNNECT request specifies its target as the RequestPath (e.g. "CONNECT www.example.com:443 HTTP/1.1").
        // This method extracts the host and port from that path unless X-OverrideHost or X-OverrideHostname is set,
        // in which case the specified override is used instead.
        private static bool TryComputeCONNECTDestination(Exchange xc, out string host, out int port)
        {
            host = null;
            port = 443;

            if (xc.oFlags.ContainsKey("x-overrideHost"))
            {
                port = xc.port;
                Parser.CrackHost(xc.oFlags["x-overrideHost"], out host, ref port);
                return true;
            }
            if (xc.oFlags.ContainsKey("x-overrideHostname"))
            {
                int iThrowaway = 0;
                Parser.CrackHost(xc.oFlags["x-overrideHostname"], out host, ref iThrowaway);
                return true;
            }

            string target = xc.RequestHeaders?.RequestPath ?? string.Empty;
            if (!target.HasText())
            {
                target = xc.RequestHeaders?["Host"] ?? string.Empty;
            }

            target = target.Trim();
            if (!target.HasText()) return false;

            if (target.StartsWith("[", StringComparison.Ordinal))
            {
                int end = target.IndexOf(']');
                if (end <= 1) return false;

                host = target.Substring(1, end - 1);
                if (end + 1 < target.Length)
                {
                    if (target[end + 1] != ':') return false;
                    if (!int.TryParse(target.Substring(end + 2), NumberStyles.Integer, CultureInfo.InvariantCulture, out port)) return false;
                }
                return true;
            }

            int ixColon = target.LastIndexOf(':');
            if (ixColon < 0)
            {
                host = target;
                return true;
            }

            host = target.Substring(0, ixColon);
            if (!int.TryParse(target.Substring(ixColon + 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out port))
            {
                return false;
            }

            return host.HasText();
        }

        /// <summary>
        /// Remove any headers the client (likely) added targeting me, the proxy.
        /// 
        /// Technically, a "Connection" header is a hop-by-hop header, and should not be
        /// forwarded to the next hop. But I don't think we used to remove those.
        /// 
        /// </summary>
        private static void PrepareRequestForServer(HTTPRequestHeaders headers, byte[] body)
        {
            // ISSUE: We should only remove proxy-authorization if there's not an upstream
            // gateway that asked for it. And we probably want to convert a Proxy-Connection
            // header to a Connection header.
            headers.Remove("Proxy-Authorization", "Proxy-Connection");


            /*
            bool closeRequested = HasHeaderToken(headers, "Connection", "close") ||
                HasHeaderToken(headers, "Proxy-Connection", "close");
            var connectionOptions = new List<string>();
            foreach (HTTPHeaderItem header in headers)
            {
                if (!header.Name.Equals("Connection", StringComparison.OrdinalIgnoreCase) &&
                    !header.Name.Equals("Proxy-Connection", StringComparison.OrdinalIgnoreCase)) continue;
                string[] options = header.Value.Split(',');
                for (int i = 0; i < options.Length; i++) connectionOptions.Add(options[i].Trim());
            }*/

            /*
            for (int i = 0; i < connectionOptions.Count; i++)
            {
                string option = connectionOptions[i];
                if (option.Length > 0 && !option.Equals("Connection", StringComparison.OrdinalIgnoreCase))
                    headers.Remove(option);
            }
            headers.Remove("Connection");
            if (closeRequested) headers["Connection"] = "close";
            else headers["Connection"] = "keep-alive";
            if (body.Length > 0 && !headers.Exists("Content-Length") && !headers.Exists("Transfer-Encoding"))
                headers["Content-Length"] = body.Length.ToString(CultureInfo.InvariantCulture);
            */
        }

        // Clearinet includes some built-in rules. We will run those at the appropriate time. TODO: WHEN?
        internal async Task RunBuiltInRulesBeforeRequest(Exchange xc, Stream stream, CancellationToken token)
        {
            if (CApp.isTracing) Trace.WriteLine($"RunBuiltInRulesBeforeRequest for #{xc.id} ({xc.RequestMethod} {xc.url.Ellipsize(64)})");
            if (CApp.isClosing) return;

            if (CApp.Prefs.GetBoolPref("app.host_remapping.enabled", false))
            {
                ApplyHostRemapping(xc, CApp.Prefs.GetStringPref("app.host_remapping.rules", string.Empty));
            }

            ReplaceAnyVirtualHostname(xc);

            // If it's a CONNECT, see if we should decrypt it based on the Process Name or Hostname.
            if (xc.HTTPMethodIs("CONNECT"))
            {

                // Should we hide the tunnel?
                if (CApp.Prefs.GetBoolPref("app.ui.rules.hide_connects"))
                {
                    xc["ui-hide"] = "Rules > HideCONNECTs";
                }

                // Should we decrypt the tunnel?
                SetNoDecryptIfAppropriate(xc);
            }

            // todo: Toolbar's ProcessFilter ?       

            if (CApp.Prefs.GetBoolPref("app.ui.rules.hide_images") &&
                xc.url.OICEndsWithAny(".svg", ".jpg", ".jpeg", ".png", ".gif", ".webp", ".avif", ".ico"))
            {
                xc["ui-hide"] = "Rules > HideImages";
            }

            var bRequireProxyAuth = CApp.Prefs.GetBoolPref("app.ui.rules.ephemeral.require_proxy_auth");
            if (bRequireProxyAuth && xc.RequestHeaders.UriScheme.OICEquals("http"))                  // Don't do this if we're in a CONNECT Tunnel!
            {
                if (!xc.RequestHeaders.ExistsAndContains("Proxy-Authorization",
                                                         "Basic " + CApp.Prefs.GetStringPref("app.proxy.creds", "MTox")))
                {
                    var sMessage = "You gotta auth, yo. ".PadRight(513);
                    Debug.Assert(sMessage.Length > 512, "Legacy IE's 'Friendly Errors' feature will hide short response bodies.");
                    xc.ResponseBody = Encoding.UTF8.GetBytes(sMessage);
                    xc.ResponseHeaders = new HTTPResponseHeaders(407, "Proxy Auth (Clearinet) Required", new[]
                    {
                        "Connection: close",
                        "Content-Type: text/html; charset=utf-8",
                        $"Proxy-Authenticate: Basic realm=\"ClearinetProxy (user=1, pass=1)\"", // TODO: If the proxy creds are still 1:1, then tell the user that in our prompt.
                        $"Content-Length: {xc.ResponseBody.Length}"
                    });
                    await WriteResponseAsync(stream, xc, token).ConfigureAwait(false);
                    xc.state = ExchangeState.Done;
                    return;
                }
                // else 
                // { xc.RequestHeaders.Remove("Proxy-Authorization"); } // remove it so we don't forward it to the upstream proxy? But is this confusing
                // to the user since it doesn't show in our UI anymore??
                // }
                // ) // 1:1
            }

            // Should we skip this if the Exchange is hidden/ignored?
            if (CApp.Prefs.GetBoolPref("app.ui.rules.autodecompress") &&
                !xc.BitFlags.HasFlag(ExchangeFlags.RequestStreamed) && !xc.BitFlags.HasFlag(ExchangeFlags.IsRPCTunnel))
            {
                xc.utilDecodeRequest();
            }
        }

        // TODO: PERF: Re-parsing this whole thing every time is ridiculous and wasteful.
        // But we can cache the parsed rules in memory and only re-parse when the preference changes later.
        internal static void ApplyHostRemapping(Exchange xc, string rules)
        {
            string hostname = xc.hostname;
            using (var reader = new StringReader(rules))
            {
                string line;
                int lineNumber = 0;
                while ((line = reader.ReadLine()) != null)
                {
                    lineNumber++;
                    line = line.Trim();
                    if (line.Length == 0 || line[0] == '#') continue; // Skip empty lines and comments.
                    string[] tokens = line.Split((char[])null /*split on any whitespace*/, 3, StringSplitOptions.RemoveEmptyEntries);
                    if (tokens.Length < 2)
                    {
                        CApp.Log.Log($"! Invalid host remapping rule on line {lineNumber}: expected a target and hostname.");
                        continue;
                    }


                    bool bIsMatch = false;
                    var sRuleHost = tokens[1];

                    if (sRuleHost.StartsWith("*"))
                    {
                        sRuleHost = sRuleHost.Substring(1);
                        bIsMatch = hostname.OICEndsWith(sRuleHost);
                    }
                    else
                    {
                        bIsMatch = hostname.OICEquals(sRuleHost);
                    }

                    if (bIsMatch)
                    {
                        if (CApp.isTracing) Trace.WriteLine($"!!! Host remapping rule matched for {hostname}: #{xc.id} will target {tokens[0]} instead.");

                        if (tokens.Length == 3 && tokens[2].OICEquals("rewrite"))
                        {
                            // TODO: if this is a CONNECT, do we also need to change the request path?
                            if (xc.HTTPMethodIs("CONNECT"))
                            {
                                xc.RequestHeaders.RequestPath = tokens[0] + ":" + xc.port.ToString(CultureInfo.InvariantCulture);
                                xc["X-OverrideCertCN"] = hostname;
                            }
                            xc["ui-backcolor"] = "AliceBlue"; // TODO: Make this a preference.

                            // Ensure we do this *after* to avoid corrupting the port.
                            xc.host = tokens[0];
                            return;
                        }

                        // The first token is the new target IP/Host.
                        xc["x-overridehost"] = tokens[0];

                        // If it's a CONNECT, we need to make sure that we don't complain that the server's
                        // cert doesn't match the client's original hostname.
                        if (xc.HTTPMethodIs("CONNECT"))
                        {
                            // TODO: We could tighten this up with a new flag that specifies the /expected/ CN?
                            xc["X-IgnoreCertCNMismatch"] = "true";
                        }
                        xc["ui-backcolor"] = "AliceBlue"; // TODO: Make this a preference.

                    }
                }
            }
        }

        private async Task RunBuiltInRulesBeforeResponse(Exchange xc, CancellationToken token)
        {
            if (CApp.isTracing) Trace.WriteLine($"RunBuiltInRulesBeforeResponse for #{xc.id} ({xc.RequestMethod} {xc.url.Ellipsize(64)})");
            if (CApp.isClosing) return;

            if (!xc.oFlags.ContainsKey("ui-hide") &&
                CApp.Prefs.GetBoolPref("app.ui.rules.hide_images") &&
                xc.MediaType.StartsWith("image/"))
            {
                xc["ui-hide"] = "Rules > HideImages (Content-Type)";
            }

            // Should we skip this if the Exchange is hidden/ignored?
            if (CApp.Prefs.GetBoolPref("app.ui.rules.autodecompress") &&
                !xc.BitFlags.HasFlag(ExchangeFlags.IsRPCTunnel))
            {
                xc.utilDecodeResponse();
            }
        }

        private void ReplaceAnyVirtualHostname(Exchange xc)
        {
            // TODO: Offer a preference to disable this replacement.

            if (!xc.hostname.OICEndsWithAny(".clearinet", ".fiddler")) return;

            var sOriginalHostname = xc.hostname;

            if (xc.hostname.OICEqualsAny("localhost.clearinet", "localhost.fiddler"))
            {
                xc.hostname = "localhost";
            }
            else if (xc.hostname.OICEqualsAny("ipv4.clearinet", "ipv4.fiddler"))
            {
                xc.hostname = "127.0.0.1";
            }
            else if (xc.hostname.OICEqualsAny("ipv6.clearinet", "ipv6.fiddler"))
            {
                xc.hostname = "::1";
            }
            else
            {
                return; // unsupported label before our suffixes
            }

            xc["x-UsedVirtualHost"] = sOriginalHostname;

            // We need to return the original hostname to the client in our ServerHello,
            // otherwise the client will complain about a cert mismatch.
            if (xc.HTTPMethodIs("CONNECT"))
            {
                xc["x-OverrideCertCN"] = sOriginalHostname;
            }
        }

        private static void SetNoDecryptIfAppropriate(Exchange xc)
        {
            // If the user has already set x-no-decrypt, then respect that.
            if (xc.oFlags.ContainsKey("x-no-decrypt")) return;

            // If decryption is disabled, then don't decrypt.
            if (!CApp.Prefs.GetBoolPref("proxy.decrypt_https", false))
            {
                xc["x-no-decrypt"] = "Tools > Options > HTTPS > 'Decrypt HTTPS' is unticked";
                return;
            }

            CONFIG.ProcessFilter pfMode = (CONFIG.ProcessFilter)CApp.Prefs.GetInt32Pref("proxy.https.decrypt_process_filter", (int)CONFIG.ProcessFilter.All);
            if (pfMode != CONFIG.ProcessFilter.All)
            {
                if (pfMode == CONFIG.ProcessFilter.Remote)
                {
                    xc["x-no-decrypt"] = "Tools > Options > HTTPS > only from remote";
                    return;
                }
                if (pfMode == CONFIG.ProcessFilter.Browsers && !IsBrowserProcessName(xc.LocalProcess))
                {
                    xc["x-no-decrypt"] = "Tools > Options > HTTPS > only browsers";
                    return;
                }
                else if (pfMode == CONFIG.ProcessFilter.NonBrowser && IsBrowserProcessName(xc.LocalProcess))
                {
                    xc["x-no-decrypt"] = "Tools > Options > HTTPS > only non-browsers";
                    return;
                }
            }

            // If the user has configured a list of hostnames, respect that
            if (!CApp.ShouldDecryptHost(xc.hostname))
            {
                xc["x-no-decrypt"] = "Tools > Options > HTTPS > DecryptionList";
                return;
            }
        }

        private static bool IsBrowserProcessName(string processIdentity)
        {
            string normalizedProcessName = processIdentity.TrimAfter(":");
            if (!normalizedProcessName.HasText()) return false;

            // TODO: Cache this somewhere
            string[] processList = CApp.Prefs.GetStringPref("lists.common_browser_processes",
                DEFAULTS.sPopularBrowserProcessNames).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < processList.Length; i++)
            {
                string candidate = processList[i];
                if (normalizedProcessName.OICEquals(candidate)) return true;
            }

            return false;
        }

        private static void PrepareResponseForClient(HTTPResponseHeaders headers)
        {
            // If we got a 401 from the server, ensure the client knows that we
            // are smart enough to bind their requesting socket to the server to
            // avoid reusing it for a different client request that might not have the same credentials.
            if (401 == headers.StatusCode)
            {
                if (headers.ExistsAndContains("WWW-Authenticate", "Negotiate") ||
                   headers.ExistsAndContains("WWW-Authenticate", "NTLM"))
                {
                    headers.Add("Proxy-Support", "Session-Based-Authentication");
                }
                return;
            }

            if (407 == headers.StatusCode)
            {
                // TODO: SECURITY: If we got a 407 from upstream on an unencrypted
                // connection that *we* didn't try to send to a gateway, then we should not return
                // that to the client because it's likely to think that WE are the proxy asking for
                // credentials.
                //
                // I can't recall whether we should allow these to flow through if
                // the upstream connection is over HTTPS.
            }


            /*
            bool closeRequested = HasHeaderToken(headers, "Connection", "close") ||
                HasHeaderToken(headers, "Proxy-Connection", "close");
            var connectionOptions = new List<string>();
            foreach (HTTPHeaderItem header in headers)
            {
                if (!header.Name.Equals("Connection", StringComparison.OrdinalIgnoreCase) &&
                    !header.Name.Equals("Proxy-Connection", StringComparison.OrdinalIgnoreCase)) continue;
                string[] options = header.Value.Split(',');
                for (int i = 0; i < options.Length; i++) connectionOptions.Add(options[i].Trim());
            }*/

            /*
            for (int i = 0; i < connectionOptions.Count; i++)
            {
                string option = connectionOptions[i];
                if (option.Length > 0 && !option.Equals("Connection", StringComparison.OrdinalIgnoreCase))
                    headers.Remove(option);
            }
            headers.Remove("Connection");
            if (closeRequested) headers["Connection"] = "close";
            else headers["Connection"] = "keep-alive";
            if (body.Length > 0 && !headers.Exists("Content-Length") && !headers.Exists("Transfer-Encoding"))
                headers["Content-Length"] = body.Length.ToString(CultureInfo.InvariantCulture);
            */
        }

        private async Task<ServerPipe> ConnectServerPipeAsync(Exchange xc, string host, int port, bool isTls,
            string processIdentity, Guid clientPipeId, ServerPipeBindingPolicy bindingPolicy)
        {
            Socket socket = await ConnectSocketAsync(xc, host, port).ConfigureAwait(false);
            NetworkStream networkStream = new NetworkStream(socket, false);
            Stream serverStream = networkStream;
            try
            {
                if (isTls)
                {
                    Stopwatch oSW = Stopwatch.StartNew();
                    var tls = new SslStream(networkStream, false,
                        (sender, certificate, chain, errors) => callbackValidateServerCertificate(xc, host, sender, certificate, chain, errors));
                    serverStream = tls;
                    await tls.AuthenticateAsClientAsync(host, null, CONFIG.oAcceptedServerProtocols, false).ConfigureAwait(false);
                    oSW.Stop();
                    xc.Timers.HTTPSHandshakeTime = (int)oSW.ElapsedMilliseconds;
                }
                return new ServerPipe(socket, serverStream, bindingPolicy, processIdentity, clientPipeId, xc.id);
            }
            catch
            {
                serverStream.Dispose();
                socket.Dispose();
                throw;
            }
        }

        private static async Task HandleCaptureFailureAsync(Exchange xc, Stream clientStream, Exception eX, CancellationToken token)
        {
            CApp.Log.Log($"! CaptureEngine client handling error: {eX.GetType().Name}: {eX.Message}");

            if (xc == null)
            {
                return;
            }

            int statusCode = 502;
            string statusText = "Capture Engine Failure";
            if (eX is AuthenticationException)
            {
                statusCode = 525;
                statusText = "TLS Handshake Failed";                // TODO: Where on earth did this come from??
            }
            else if (eX is InvalidDataException || eX is FormatException)
            {
                statusCode = 400;
                statusText = "Protocol Parse Failure";
            }
            else if (eX is SocketException)
            {
                statusCode = 504;
                statusText = "Upstream Connection Failed";
            }

            xc.ResponseHeaders = new HTTPResponseHeaders(statusCode, statusText, new[]
            {
                "Content-Type: text/plain; charset=utf-8",
                "Connection: close",
                "X-CaptureEngine-Error: " + eX.GetType().Name
            });
            xc.utilSetResponseBody($"At state {xc.state}, capture engine threw:\n{Utilities.DescribeException(eX)}");
            xc.BitFlags |= ExchangeFlags.ResponseGeneratedByClearinet;

            try
            {
                if (clientStream != null && clientStream.CanWrite)
                {
                    await WriteResponseAsync(clientStream, xc, token).ConfigureAwait(false);
                }
            }
            catch
            {
                // If we can't write to the client, that's okay.
            }

            xc.state = ExchangeState.Aborted;
            UpdateUIForExchange(xc);
        }

        private static async Task<(HTTPRequestHeaders requestHeaders, byte[] requestBody)> ReadHttpRequestAsync(Stream stream, CancellationToken token)
        {
            byte[] readBuffer = new byte[4096];
            using (MemoryStream ms = new MemoryStream())
            {
                while (ms.Length < MaxHeaderBytes)
                {
                    int bytesRead = await stream.ReadAsync(readBuffer, 0, readBuffer.Length, token).ConfigureAwait(false);
                    if (bytesRead <= 0) break;

                    ms.Write(readBuffer, 0, bytesRead);
                    byte[] current = ms.ToArray();
                    var (ixBody, endedWith) = Parser.FindHTTPBodyStart(current, MaxHeaderBytes);
                    if (endedWith == Parser.HeadersEndedWith.CRLFCRLF ||
                        endedWith == Parser.HeadersEndedWith.LFCRLF ||
                        endedWith == Parser.HeadersEndedWith.LFLF)
                    {
                        byte[] headersOnly = new byte[ixBody];
                        Buffer.BlockCopy(current, 0, headersOnly, 0, ixBody);

                        int initialBodyLength = current.Length - ixBody;
                        byte[] bodySoFar = initialBodyLength > 0 ? new byte[initialBodyLength] : Array.Empty<byte>();
                        if (initialBodyLength > 0)
                        {
                            Buffer.BlockCopy(current, ixBody, bodySoFar, 0, initialBodyLength);
                        }

                        string requestHeaderText = CONFIG.encodingOfHeaders.GetString(headersOnly);
                        var (method, path, version, headerLines, origin) = Parser.ParseRequestHeaders(requestHeaderText);
                        HTTPRequestHeaders parsedHeaders = new HTTPRequestHeaders(path, headerLines)
                        {
                            HTTPMethod = method,
                            HTTPVersion = version
                        };

                        if (origin.HasText() && origin.Contains(":"))
                        {
                            parsedHeaders.UriScheme = origin.TrimAfter(":");
                        }

                        if (parsedHeaders.ExistsAndContains("Transfer-Encoding", "chunked"))
                        {
                            bodySoFar = await ReadChunkedBodyToEndAsync(stream, bodySoFar, parsedHeaders, token).ConfigureAwait(false);
                        }
                        else if (int.TryParse(parsedHeaders["Content-Length"], NumberStyles.Integer, CultureInfo.InvariantCulture, out int contentLength) &&
                                 contentLength > bodySoFar.Length)
                        {
                            bodySoFar = await ReadRemainingBodyAsync(stream, bodySoFar, contentLength, token).ConfigureAwait(false);
                        }
                        else if (int.TryParse(parsedHeaders["Content-Length"], NumberStyles.Integer, CultureInfo.InvariantCulture, out contentLength) &&
                                 contentLength >= 0 && bodySoFar.Length > contentLength)
                        {
                            byte[] trimmed = new byte[contentLength];
                            Buffer.BlockCopy(bodySoFar, 0, trimmed, 0, contentLength);
                            bodySoFar = trimmed;
                        }

                        return (parsedHeaders, bodySoFar);
                    }

                    if (endedWith == Parser.HeadersEndedWith.Oversized)
                    {
                        throw new InvalidDataException("Request headers exceeded maximum allowed size.");
                    }
                }

                return (null, Array.Empty<byte>());
            }
        }

        private static async Task<byte[]> ReadRemainingBodyAsync(Stream stream, byte[] bodySoFar, int expectedLength, CancellationToken token)
        {
            using (MemoryStream body = new MemoryStream(expectedLength))
            {
                if (bodySoFar.Length > 0)
                {
                    body.Write(bodySoFar, 0, bodySoFar.Length);
                }

                byte[] buffer = new byte[4096];
                while (body.Length < expectedLength)
                {
                    int toRead = (int)Math.Min(buffer.Length, expectedLength - body.Length);
                    int read = await stream.ReadAsync(buffer, 0, toRead, token).ConfigureAwait(false);
                    if (read <= 0) break;
                    body.Write(buffer, 0, read);
                }

                return body.ToArray();
            }
        }

        private static async Task<byte[]> ReadChunkedBodyToEndAsync(Stream stream, byte[] bodySoFar, HTTPRequestHeaders headers, CancellationToken token)
        {
            using (MemoryStream buffered = new MemoryStream())
            {
                if (bodySoFar.Length > 0)
                {
                    buffered.Write(bodySoFar, 0, bodySoFar.Length);
                }

                OffsetCursor cursor = new OffsetCursor();
                while (true)
                {
                    string sizeLine = await ReadAsciiLineAsync(stream, buffered, cursor, token).ConfigureAwait(false);
                    if (sizeLine == null)
                    {
                        throw new InvalidDataException("Unexpected EOF reading chunk size.");
                    }

                    string sizeToken = sizeLine.Trim();
                    int ixExt = sizeToken.IndexOf(';');
                    if (ixExt >= 0)
                    {
                        sizeToken = sizeToken.Substring(0, ixExt);
                    }

                    if (!int.TryParse(sizeToken, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int chunkSize) || chunkSize < 0)
                    {
                        throw new InvalidDataException("Invalid chunk size line: " + sizeLine);
                    }

                    if (chunkSize == 0)
                    {
                        await ReadAndApplyTrailerHeadersAsync(stream, buffered, cursor, headers, token).ConfigureAwait(false);
                        break;
                    }

                    await ReadExactlyAsync(stream, buffered, cursor, chunkSize, token).ConfigureAwait(false);
                    await ConsumeChunkTerminatorAsync(stream, buffered, cursor, token).ConfigureAwait(false);
                }

                byte[] rawChunkedBody = new byte[cursor.Value];
                Buffer.BlockCopy(buffered.GetBuffer(), 0, rawChunkedBody, 0, cursor.Value);
                return rawChunkedBody;
            }
        }

        private static async Task ReadAndApplyTrailerHeadersAsync(Stream stream, MemoryStream buffered, OffsetCursor cursor,
            HTTPRequestHeaders headers, CancellationToken token)
        {
            while (true)
            {
                string trailerLine = await ReadAsciiLineAsync(stream, buffered, cursor, token).ConfigureAwait(false);
                if (trailerLine == null) throw new InvalidDataException("Unexpected EOF reading chunked trailer headers.");
                if (trailerLine.Length == 0) return;

                int ixColon = trailerLine.IndexOf(':');
                if (ixColon <= 0) continue;
                headers.Add(trailerLine.Substring(0, ixColon), trailerLine.Substring(ixColon + 1).TrimStart(' ', '\t'));
            }
        }

        private static async Task ConsumeChunkTerminatorAsync(Stream stream, MemoryStream buffered, OffsetCursor cursor, CancellationToken token)
        {
            int b1 = await ReadByteAsync(stream, buffered, cursor, token).ConfigureAwait(false);
            if (b1 < 0) throw new InvalidDataException("Unexpected EOF after chunk payload.");

            if (b1 == '\r')
            {
                int b2 = await ReadByteAsync(stream, buffered, cursor, token).ConfigureAwait(false);
                if (b2 != '\n') throw new InvalidDataException("Invalid chunk payload terminator.");
                return;
            }

            if (b1 == '\n')
            {
                return;
            }

            throw new InvalidDataException("Invalid chunk payload terminator.");
        }

        private static async Task ReadExactlyAsync(Stream stream, MemoryStream buffered, OffsetCursor cursor,
            int byteCount, CancellationToken token)
        {
            for (int i = 0; i < byteCount; i++)
            {
                int b = await ReadByteAsync(stream, buffered, cursor, token).ConfigureAwait(false);
                if (b < 0) throw new InvalidDataException("Unexpected EOF inside chunk payload.");
            }
        }

        private static async Task<string> ReadAsciiLineAsync(Stream stream, MemoryStream buffered, OffsetCursor cursor, CancellationToken token)
        {
            using (MemoryStream line = new MemoryStream())
            {
                while (true)
                {
                    int b = await ReadByteAsync(stream, buffered, cursor, token).ConfigureAwait(false);
                    if (b < 0)
                    {
                        if (line.Length == 0) return null;
                        break;
                    }

                    if (b == '\n') break;
                    if (b != '\r') line.WriteByte((byte)b);
                }

                return Encoding.ASCII.GetString(line.ToArray());
            }
        }

        private static async Task<int> ReadByteAsync(Stream stream, MemoryStream buffered, OffsetCursor cursor, CancellationToken token)
        {
            if (cursor.Value >= buffered.Length)
            {
                byte[] temp = new byte[4096];
                int read = await stream.ReadAsync(temp, 0, temp.Length, token).ConfigureAwait(false);
                if (read <= 0) return -1;
                buffered.Position = buffered.Length;
                buffered.Write(temp, 0, read);
            }

            byte[] data = buffered.GetBuffer();
            return data[cursor.Value++];
        }

        /// <summary>
        /// This is basically an Integer that we're calling a cursor.
        /// NB: It's not clear what value this provides. 
        /// 
        /// </summary>
        private sealed class OffsetCursor
        {
            internal int Value;
        }

        private static Exchange BuildExchange(HTTPRequestHeaders headers, byte[] requestBodyBytes, CaptureConnectionContext context)
        {
            if (headers == null) throw new ArgumentNullException(nameof(headers));

            string method = headers.HTTPMethod ?? string.Empty;

            Exchange xc = new Exchange(headers, requestBodyBytes ?? Array.Empty<byte>())
            {
                IsCaptureEngineOwned = true
            };
            xc.EnsureID();
            xc.Timers.ClientConnected = DateTime.Now;
            xc.Timers.ClientBeginRequest = DateTime.Now;
            xc.Timers.ProxyGotRequestHeaders = DateTime.Now;
            xc.Timers.ClientDoneRequest = DateTime.Now;

            if (context?.ClientSocket?.RemoteEndPoint is IPEndPoint clientRemote)
            {
                xc["x-clientip"] = clientRemote.Address.ToString();
                xc["x-clientport"] = clientRemote.Port.ToString();
            }

            if (context?.LocalProcessDescriptor.HasText() == true)
            {
                xc["x-processinfo"] = context.LocalProcessDescriptor;
            }

            xc.state = ExchangeState.ReadingRequestBody;
            return xc;
        }

        // Update the UI asynchronously, but don't block the capture engine thread on it.
        // NB: It's not clear that this is the right way to do this.
        private static void UpdateUIForExchange(Exchange exchange)
        {
            CApp.UIInvokeAsync(() =>
            {
                CApp.UI.UpdateViewItem(exchange);
            });
        }

        /// <summary>
        /// Does the client's request target Clearinet's reflector?
        /// </summary>
        private static bool ExchangeTargetsReflector(Exchange xc)
        {
            if (xc == null) return false;
            if (xc.port != CONFIG.ListenPort) return false;

            if (xc.hostname.OICEqualsAny("localhost", "127.0.0.1", "::1")) return true;

            // TODO: can we get here?
            return xc.hostname.OICEqualsAny(
                "localhost.clearinet", "ipv4.clearinet", "iv6.clearinet",
                "localhost.fiddler", "ipv4.fiddler", "ipv6.fiddler");
        }

        // TODO: This probably ought not work like this; we should insteaad look at the CONNECT BitFlags alone?
        private static bool ShouldDecryptTunnel(Exchange xc)
        {
            if (xc.BitFlags.HasFlag(ExchangeFlags.Ignored)) return false;
            if (xc["x-no-decrypt"] != null) return false;
            return true;
        }

        /// <summary>
        /// This function establishes a requested TCP/IP connection to the target server (if needed), then
        /// secures the client connection with the specified certificate.
        /// </summary>
        private async Task HandleMitmConnectTunnelAsync(Exchange xc, TcpClient client, Stream clientStream,
            ClientPipe clientPipe, CancellationToken token)
        {
            if (xc == null) throw new ArgumentNullException(nameof(xc));
            if (client == null) throw new ArgumentNullException(nameof(client));
            if (clientStream == null) throw new ArgumentNullException(nameof(clientStream));

            #region ValidateConnectTarget
            if (!TryComputeCONNECTDestination(xc, out string host, out int port))
            {
                xc.ResponseHeaders = new HTTPResponseHeaders(400, "Invalid CONNECT Target", new[]
                {
                    "Content-Type: text/plain; charset=utf-8",
                    "Connection: close"
                });
                xc.utilSetResponseBody("CONNECT target must be in host:port form.");
                xc.BitFlags |= ExchangeFlags.ResponseGeneratedByClearinet;
                await WriteResponseAsync(clientStream, xc, token).ConfigureAwait(false);
                xc.state = ExchangeState.Done;
                UpdateUIForExchange(xc);
                return;
            }
            #endregion ValidateConnectTarget

            Guid clientPipeId = clientPipe.Id;
            string processIdentity = clientPipe.ProcessIdentity;

            // TODO: Issue: We need to also account for an upstream gateway proxy. Do we want to
            // use the Exchange's potentially-overridden certificate hostname as a part of the lookup key too?
            // 
            var upstreamKey = new ServerConnectionKey(host, port, true);
            ServerPipe upstreamPipe = null;
            bool returnUpstreamPipe = false;
            bool keepAliveAllowed = true;
            try
            {
                if (_socketPool.TryRent(upstreamKey, processIdentity, clientPipeId, out upstreamPipe))
                {
                    xc.BitFlags |= ExchangeFlags.ServerPipeReused;
                    upstreamPipe.HandledExchangeIds.Add(xc.id);
                    Trace.WriteLine($"!!!!! CONNECT #{xc.id} is reusing the CONNECT'ed Pipe requested in #{string.Join(";#", upstreamPipe.HandledExchangeIds)} using thread #{Environment.CurrentManagedThreadId}.");
                }
                else
                {
                    upstreamPipe = await ConnectServerPipeAsync(xc, host, port, true, processIdentity, clientPipeId,
                        CaptureEnginePrefs.GetServerPipeBindingPolicy()).ConfigureAwait(false);
                    Trace.WriteLine($"!!!!! CONNECT #{xc.id} is establishing a new CONNECT'ed Pipe using thread #{Environment.CurrentManagedThreadId}.");
                }

                RecordTlsConnectionInfo(xc, (SslStream)upstreamPipe.Stream, "SERVER");
                xc.Timers.ServerConnected = DateTime.Now;
                xc.ResponseHeaders = new HTTPResponseHeaders(200, "Decrypting Connection Established", new[]
                {
                    "Connection: keep-alive"
                });

                if (xc.Timers.ClientBeginResponse != DateTime.MinValue)
                {
                    Trace.WriteLine("********************* Setting ClientBeginResponse after it was already set???");
                }
                xc.Timers.ClientBeginResponse = DateTime.Now;

                // TODO: Remove this debug logging. It looked like it was taking a long time to  
                var dblDelay = (xc.Timers.ClientBeginResponse - xc.Timers.ServerConnected).TotalMilliseconds;
                if (dblDelay > 20)
                {
                    Trace.WriteLine($"********* #{xc.id} delay before sending CONNECT response to client: {dblDelay} ms ********");
                }

                byte[] established = xc.ResponseHeaders.ToByteArray();
                await clientStream.WriteAsync(established, 0, established.Length, token).ConfigureAwait(false);
                await clientStream.FlushAsync(token).ConfigureAwait(false);
                xc.Timers.ClientDoneResponse = DateTime.Now;

                xc.state = ExchangeState.ReadingResponseBody;
                xc.state = ExchangeState.AutoTamperResponseBefore;
                xc.state = ExchangeState.Done;
                UpdateUIForExchange(xc);

                // At this point, we have sent the HTTP/200 Connected to the client, and we are ready
                // to start TLS handshaking with the client using our generated interception certificate.

                #region GetCertificateForServerHello
                var sHostForCertificate = host;
                if (xc["x-OverrideCertCN"] is string overrideCN && overrideCN.HasText())
                {
                    sHostForCertificate = overrideCN;
                }
                else
                {
                    // TODO: support CApp.Prefs.GetBoolPref("network.https.SetCNFromSNI") to pull from xc["https-Client-SNIHostname"]
                }

                X509Certificate2 certServer = _certificateProvider.GetCertificateForHost(sHostForCertificate);
                #endregion GetCertificateForServerHello

                var clientTls = new SslStream(clientStream, false);
                clientTls.AuthenticateAsServer(certServer, false, CONFIG.oAcceptedClientProtocols, false);
                clientPipe.SetStream(clientTls);
                RecordTlsConnectionInfo(xc, clientTls, "CLIENT");
                UpdateUIForExchange(xc);
                {
                    var clientReader = clientPipe.Reader;
                    while (!token.IsCancellationRequested)
                    {
                        var tunneledRequest = await clientReader.ReadRequestAsync(token).ConfigureAwait(false);
                        if (tunneledRequest.requestHeaders == null) break;

                        tunneledRequest.requestHeaders.UriScheme = "https";

                        var innerContext = new CaptureConnectionContext(client.Client) { LocalProcessDescriptor = processIdentity };
                        Exchange xcTunneled = BuildExchange(tunneledRequest.requestHeaders, tunneledRequest.requestBody, innerContext);
                        xcTunneled.SetBitFlag(ExchangeFlags.IsHTTPS);

                        // Propagate the client info.
                        xcTunneled.RecordClientEndpoint(xc._ipepClient);

                        await RunBuiltInRulesBeforeRequest(xcTunneled, clientPipe.Stream, token).ConfigureAwait(false);
                        if (xcTunneled.state >= ExchangeState.Done) break;

                        xcTunneled.state = ExchangeState.AutoTamperRequestBefore;
                        await xcTunneled.WaitForResumeAsync(token).ConfigureAwait(false);
                        if (xcTunneled.bHasResponse)
                        {
                            await WriteResponseAsync(clientTls, xcTunneled, token).ConfigureAwait(false);
                            xcTunneled.state = ExchangeState.Done;
                            UpdateUIForExchange(xcTunneled);
                            if (!ShouldKeepAlive(xcTunneled.RequestHeaders, xcTunneled.ResponseHeaders)) break;
                            continue;
                        }

                        // TODO: If there's any conflicting information in the request headers, e.g. because the
                        // user rewrote the client's request, we will need to use a different ServerPipe than the
                        // pipe established by the CONNECT.

                        HTTPRequestHeaders headersToSend = xcTunneled.RequestHeaders.Clone();

                        PrepareRequestForServer(headersToSend, xcTunneled.RequestBody ?? Array.Empty<byte>());
                        await WriteHttpRequestAsync(upstreamPipe.Stream, headersToSend,
                            xcTunneled.RequestBody ?? Array.Empty<byte>(), token).ConfigureAwait(false);
                        xcTunneled.state = ExchangeState.ReadingResponseHeaders;

                        var upstreamResponse = await upstreamPipe.Reader.ReadResponseAsync(xcTunneled, headersToSend.HTTPMethod, token).ConfigureAwait(false);
                        if (upstreamResponse.responseHeaders == null) break;

                        xcTunneled.ResponseBody = upstreamResponse.responseBody;

                        PrepareResponseForClient(xcTunneled.ResponseHeaders);
                        await RunBuiltInRulesBeforeResponse(xcTunneled, token).ConfigureAwait(false);

                        xcTunneled.state = ExchangeState.AutoTamperResponseBefore;
                        await xcTunneled.WaitForResumeAsync(token).ConfigureAwait(false);
                        await WriteResponseAsync(clientTls, xcTunneled, token).ConfigureAwait(false);

                        xcTunneled.state = ExchangeState.Done;
                        UpdateUIForExchange(xcTunneled);

                        // Check for a WebSocket upgrade. If we see one, we need to relay the connection until
                        // the client or server closes it.
                        if (xcTunneled.ResponseHeaders.StatusCode == 101)
                        {
                            keepAliveAllowed = false;
                            if (HasHeaderWithToken(xcTunneled.ResponseHeaders, "Upgrade", "websocket"))
                                xcTunneled.SetBitFlag(ExchangeFlags.IsWebSocketTunnel);
                            await RelayUpgradedConnectionAsync(clientPipe, upstreamPipe, token).ConfigureAwait(false);
                            break;
                        }
                        keepAliveAllowed = upstreamResponse.pipeIsReusable &&
                            ShouldKeepAlive(headersToSend, xcTunneled.ResponseHeaders) && upstreamPipe.IsConnected;
                        if (!keepAliveAllowed || !ShouldKeepAlive(xcTunneled.RequestHeaders, xcTunneled.ResponseHeaders)) break;
                    }
                }

                returnUpstreamPipe = keepAliveAllowed && upstreamPipe.IsConnected;
            }
            finally
            {
                if (upstreamPipe != null)
                {
                    if (returnUpstreamPipe)
                    {
                        if (CApp.isTracing) Trace.WriteLine($"Returning server pipe for {xc.id} to pool: {host}:{port}");
                        _socketPool.Return(upstreamKey, upstreamPipe, DateTime.UtcNow);
                    }
                    else
                    {
                        if (CApp.isTracing) Trace.WriteLine($"Disposing server pipe for {xc.id}: {host}:{port}");
                        upstreamPipe.Dispose();
                    }
                }
            }

            xc.Timers.ClientDoneResponse = DateTime.Now;
            xc.state = ExchangeState.Done;
            UpdateUIForExchange(xc);
        }

        internal static void RecordTlsConnectionInfo(Exchange xc, SslStream tls, string side)
        {
            string prefix = "HTTPS-" + side + "-";
            xc[prefix + "VERSION"] = tls.SslProtocol.ToString();
            xc[prefix + "CIPHER"] = tls.CipherAlgorithm + " " + tls.CipherStrength.ToString(CultureInfo.InvariantCulture) + "bits";
            xc[prefix + "HASH"] = tls.HashAlgorithm + " " + tls.HashStrength.ToString(CultureInfo.InvariantCulture) + "bits";
            xc[prefix + "KEYEXCHANGE"] = tls.KeyExchangeAlgorithm + " " + tls.KeyExchangeStrength.ToString(CultureInfo.InvariantCulture) + "bits";
            xc[prefix + "MUTUALAUTH"] = tls.IsMutuallyAuthenticated ? bool.TrueString : null;
        }

        private bool callbackValidateServerCertificate(Exchange xc, string targetHost, object sender, X509Certificate certificate, X509Chain chain, SslPolicyErrors sslPolicyErrors)
        {
            // https://github.com/microsoft/referencesource/blob/main/System/net/System/Net/SecureProtocols/_SslState.cs
            if (sslPolicyErrors == SslPolicyErrors.None) return true;

            if (xc.oFlags.ContainsKey("X-IgnoreCertCNMismatch") && SslPolicyErrors.RemoteCertificateNameMismatch == sslPolicyErrors)
            {
                CApp.Log.Log($"! Ignoring TLS Certificate CN error for {xc.id}'s connection to {targetHost}: {sslPolicyErrors}");
                return true;
            }

            if (xc.oFlags.ContainsKey("X-IgnoreCertErrors") || CApp.Prefs.GetBoolPref("proxy.unsafe.ignore_cert_errors"))
            {
                CApp.Log.Log($"! Ignoring TLS validation error for {xc.id}'s connection to {targetHost}: {sslPolicyErrors}");
                return true;
            }
            CApp.Log.Log($"Blocking Exchange {xc.id}'s connection to {targetHost} due to TLS validation error: {sslPolicyErrors}");
            return false;
        }

        private static async Task HandleBlindConnectTunnelAsync(Exchange xc, TcpClient client, Stream clientStream, CancellationToken token)
        {
            if (xc == null) throw new ArgumentNullException(nameof(xc));
            if (client == null) throw new ArgumentNullException(nameof(client));
            if (clientStream == null) throw new ArgumentNullException(nameof(clientStream));

            if (!TryComputeCONNECTDestination(xc, out string host, out int port))
            {
                xc.ResponseHeaders = new HTTPResponseHeaders(400, "Invalid CONNECT Target", new[]
                {
                    "Content-Type: text/plain; charset=utf-8",
                    "Connection: close"
                });
                xc.utilSetResponseBody("CONNECT target must be in host:port form.");
                xc.BitFlags |= ExchangeFlags.ResponseGeneratedByClearinet;
                await WriteResponseAsync(clientStream, xc, token).ConfigureAwait(false);
                xc.state = ExchangeState.Done;
                UpdateUIForExchange(xc);
                return;
            }

            using (TcpClient upstream = new TcpClient())
            {
                upstream.NoDelay = true;

                await upstream.ConnectAsync(host, port).ConfigureAwait(false);
                xc.Timers.ServerConnected = DateTime.Now;

                xc.ResponseHeaders = new HTTPResponseHeaders(200, "Blind Connection Established", new[]
                {
                    "Connection: keep-alive"
                });

                // If we're not decrypting due to a flag, note that here.
                if (xc.oFlags.ContainsKey("x-no-decrypt"))
                {
                    xc.ResponseHeaders.Add("X-Clearinet-Info",
                        $"Tunnel not decrypted because Exchange.oFlags[\"x-no-decrypt\"]= \"{xc.oFlags["x-no-decrypt"]}\".");
                }

                xc.Timers.ClientBeginResponse = DateTime.Now;
                await clientStream.WriteAsync(xc.ResponseHeaders.ToByteArray(), 0, xc.ResponseHeaders.ToByteArray().Length, token).ConfigureAwait(false);
                await clientStream.FlushAsync(token).ConfigureAwait(false);

                // TODO: Set the State properly.
                UpdateUIForExchange(xc);

                using (NetworkStream upstreamStream = upstream.GetStream())
                {
                    byte[] clientToServerSniff = new byte[TunnelSniffBytes];
                    int clientToServerSniffLength = 0;
                    bool clientHelloParsed = false;
                    byte[] serverToClientSniff = new byte[TunnelSniffBytes];
                    int serverToClientSniffLength = 0;
                    bool serverHelloParsed = false;

                    using (CancellationTokenSource relayCts = CancellationTokenSource.CreateLinkedTokenSource(token))
                    {
                        Task<long> relayClientToServer = PumpStreamAsync(
                            clientStream,
                            upstreamStream,
                            relayCts.Token,
                            (buffer, count, bytes) =>
                            {
                                xc["Tunnel-ByteCount-FromClient"] = bytes.ToString("N0", CultureInfo.InvariantCulture);
                                int remaining = TunnelSniffBytes - clientToServerSniffLength;
                                if (remaining <= 0) return;
                                int toCopy = Math.Min(remaining, count);
                                Buffer.BlockCopy(buffer, 0, clientToServerSniff, clientToServerSniffLength, toCopy);
                                clientToServerSniffLength += toCopy;

                                if (!clientHelloParsed && clientToServerSniffLength >= TunnelSniffInitialParseThresholdBytes &&
                                    TryBuildTlsClientHelloSummary(clientToServerSniff, clientToServerSniffLength, out string summaryOfHandshake, out string sniffedSNI))
                                {
                                    xc.RequestBody = Encoding.UTF8.GetBytes("This is a CONNECT tunnel, through which unprocessed network traffic flows.\r\n"
                                        + (xc.oFlags.ContainsKey("x-no-decrypt") ? $"\r\nThis tunnel was not decrypted because Exchange.oFlags[\"x-no-decrypt\"]= \"{xc.oFlags["x-no-decrypt"]}\".\r\n\r\n" : string.Empty)
                                        + summaryOfHandshake);
                                    if (sniffedSNI.HasText()) xc["HTTPS-Client-SNIHostname"] = sniffedSNI;
                                    clientHelloParsed = true;
                                }
                            });
                        Task<long> relayServerToClient = PumpStreamAsync(
                            upstreamStream,
                            clientStream,
                            relayCts.Token,
                            (buffer, count, bytes) =>
                            {
                                xc["Tunnel-ByteCount-FromServer"] = bytes.ToString("N0", CultureInfo.InvariantCulture);
                                int remaining = TunnelSniffBytes - serverToClientSniffLength;
                                if (remaining <= 0) return;
                                int toCopy = Math.Min(remaining, count);
                                Buffer.BlockCopy(buffer, 0, serverToClientSniff, serverToClientSniffLength, toCopy);
                                serverToClientSniffLength += toCopy;

                                if (!serverHelloParsed && serverToClientSniffLength >= TunnelSniffInitialParseThresholdBytes &&
                                    TryBuildTlsServerHelloSummary(serverToClientSniff, serverToClientSniffLength, out string summaryOfHandshake))
                                {
                                    xc.ResponseBody = Encoding.UTF8.GetBytes(summaryOfHandshake);
                                    serverHelloParsed = true;
                                }
                            });

                        await Task.WhenAny(relayClientToServer, relayServerToClient).ConfigureAwait(false);
                        relayCts.Cancel();

                        long clientToClearinetBytes = 0;
                        long serverToClearinetBytes = 0;

                        try { clientToClearinetBytes = await relayClientToServer.ConfigureAwait(false); } catch { }
                        try { serverToClearinetBytes = await relayServerToClient.ConfigureAwait(false); } catch { }

                        /* All of this should've been computed in the relay callbacks above.
                        if (!clientHelloParsed && TryBuildTlsClientHelloSummary(clientToServerSniff, clientToServerSniffLength, out string requestSummary, out string sniffedSNI))
                        {
                            xc.RequestBody = Encoding.UTF8.GetBytes(requestSummary);
                            if (sniffedSNI.HasText()) xc["HTTPS-Client-SNIHostname"] = sniffedSNI;
                        }

                        if (!serverHelloParsed && TryBuildTlsServerHelloSummary(serverToClientSniff, serverToClientSniffLength, out string responseSummary))
                        {
                            xc.ResponseBody = Encoding.UTF8.GetBytes(responseSummary);
                        }*/

                        //xc["Tunnel-ByteCount-FromClient"] = clientToClearinetBytes.ToString("N0", CultureInfo.InvariantCulture);
                        //xc["Tunnel-ByteCount-FromServer"] = serverToClearinetBytes.ToString("N0", CultureInfo.InvariantCulture);
                    }
                }
            }

            xc.Timers.ServerDoneResponse = DateTime.Now;
            xc.Timers.ClientDoneResponse = DateTime.Now;
            xc.state = ExchangeState.Done;
            UpdateUIForExchange(xc);
        }

        // WTF?


        /*private static async Task WriteExchangeResponseToClientAsync(Exchange exchange, Stream clientStream, CancellationToken token)
        {
            exchange.Timers.ClientBeginResponse = DateTime.Now;

            byte[] headers = exchange.ResponseHeaders?.ToByteArray() ?? Array.Empty<byte>();
            if (headers.Length > 0)
            {
                await clientStream.WriteAsync(headers, 0, headers.Length, token).ConfigureAwait(false);
            }

            byte[] body = exchange.ResponseBody ?? Array.Empty<byte>();
            if (body.Length > 0)
            {
                await clientStream.WriteAsync(body, 0, body.Length, token).ConfigureAwait(false);
            }

            await clientStream.FlushAsync(token).ConfigureAwait(false);
            exchange.Timers.ClientDoneResponse = DateTime.Now;
        }*/

        private static async Task WriteHttpRequestAsync(Stream stream, HTTPRequestHeaders headers, byte[] body, CancellationToken token)
        {
            if (CApp.isTracing) Trace.WriteLine("Sending request to server:\r\n" + headers.ToString() + "\r\n\r\n" + (body != null ? Utilities.ByteArrayToHexView(body, 0, 16, 1024, true) : string.Empty));
            byte[] headerBytes = headers.ToByteArray(false);
            // TODO: Set the correct timer.
            await stream.WriteAsync(headerBytes, 0, headerBytes.Length, token).ConfigureAwait(false);

            if (body != null && body.Length > 0)
            {
                // TODO: Set the correct timer.
                await stream.WriteAsync(body, 0, body.Length, token).ConfigureAwait(false);
            }
            await stream.FlushAsync(token).ConfigureAwait(false);
        }

        private static async Task WriteResponseAsync(Stream stream, Exchange xc, CancellationToken token)
        {
            Debug.Assert(null != xc.ResponseHeaders, "WriteResponseAsync with null headers");

            if (null == xc.ResponseBody) xc.ResponseBody = Array.Empty<byte>();

            byte[] headerBytes = xc.ResponseHeaders.ToByteArray();

            xc.Timers.ClientBeginResponse = DateTime.Now;

            await stream.WriteAsync(headerBytes, 0, headerBytes.Length, token).ConfigureAwait(false);
            // TODO: Should there be a timer for when the response headers are done?
            if (xc.ResponseBody.HasData())
            {
                // TODO: Set the correct timer.
                await stream.WriteAsync(xc.ResponseBody, 0, xc.ResponseBody.Length, token).ConfigureAwait(false);
            }
            await stream.FlushAsync(token).ConfigureAwait(false);
            xc.Timers.ClientDoneResponse = DateTime.Now;

        }

        private static async Task<(HTTPResponseHeaders responseHeaders, byte[] responseBody)> ReadHttpResponseAsync(Stream stream, CancellationToken token)
        {
            byte[] readBuffer = new byte[4096];
            using (MemoryStream ms = new MemoryStream())
            {
                while (ms.Length < MaxHeaderBytes)
                {
                    int bytesRead = await stream.ReadAsync(readBuffer, 0, readBuffer.Length, token).ConfigureAwait(false);
                    if (bytesRead <= 0) break;

                    ms.Write(readBuffer, 0, bytesRead);
                    byte[] current = ms.ToArray();
                    var (ixBody, endedWith) = Parser.FindHTTPBodyStart(current, MaxHeaderBytes);
                    if (endedWith == Parser.HeadersEndedWith.CRLFCRLF ||
                        endedWith == Parser.HeadersEndedWith.LFCRLF ||
                        endedWith == Parser.HeadersEndedWith.LFLF)
                    {
                        byte[] headersOnly = new byte[ixBody];
                        Buffer.BlockCopy(current, 0, headersOnly, 0, ixBody);

                        int initialBodyLength = current.Length - ixBody;
                        byte[] bodySoFar = initialBodyLength > 0 ? new byte[initialBodyLength] : Array.Empty<byte>();
                        if (initialBodyLength > 0)
                        {
                            Buffer.BlockCopy(current, ixBody, bodySoFar, 0, initialBodyLength);
                        }

                        string responseHeaderText = CONFIG.encodingOfHeaders.GetString(headersOnly);
                        var (version, statusCode, statusText, headerLines) = Parser.ParseResponseHeaders(responseHeaderText);
                        HTTPResponseHeaders responseHeaders = new HTTPResponseHeaders(statusCode, statusText, headerLines)
                        {
                            HTTPVersion = version
                        };

                        if (responseHeaders.ExistsAndContains("Transfer-Encoding", "chunked"))
                        {
                            bodySoFar = await ReadChunkedBodyToEndAsync(stream, bodySoFar,
                                BuildDummyRequestHeadersForTrailers(), token).ConfigureAwait(false);
                        }
                        else if (int.TryParse(responseHeaders["Content-Length"], NumberStyles.Integer,
                                     CultureInfo.InvariantCulture, out int contentLength) && contentLength > bodySoFar.Length)
                        {
                            bodySoFar = await ReadRemainingBodyAsync(stream, bodySoFar, contentLength, token).ConfigureAwait(false);
                        }
                        else if (int.TryParse(responseHeaders["Content-Length"], NumberStyles.Integer,
                                     CultureInfo.InvariantCulture, out contentLength) && contentLength >= 0 && bodySoFar.Length > contentLength)
                        {
                            byte[] trimmed = new byte[contentLength];
                            Buffer.BlockCopy(bodySoFar, 0, trimmed, 0, contentLength);
                            bodySoFar = trimmed;
                        }

                        return (responseHeaders, bodySoFar);
                    }

                    if (endedWith == Parser.HeadersEndedWith.Oversized)
                    {
                        throw new InvalidDataException("Response headers exceeded maximum allowed size.");
                    }
                }
            }

            return (null, Array.Empty<byte>());
        }

        private static HTTPRequestHeaders BuildDummyRequestHeadersForTrailers()
        {
            return new HTTPRequestHeaders("/", null) { HTTPMethod = "GET", HTTPVersion = "HTTP/1.1" };
        }

        /*private static void NormalizeResponseLength(HTTPRequestHeaders requestHeaders, HTTPResponseHeaders responseHeaders, byte[] body)
        {
            if (requestHeaders.HTTPMethod.OICEquals("HEAD") ||
                (responseHeaders.StatusCode >= 100 && responseHeaders.StatusCode < 200) ||
                responseHeaders.StatusCode == 204 || responseHeaders.StatusCode == 304 ||
                responseHeaders.Exists("Transfer-Encoding")) return;

            responseHeaders["Content-Length"] = (body ?? Array.Empty<byte>()).Length.ToString(CultureInfo.InvariantCulture);
        }*/

        private static bool ShouldKeepAlive(HTTPRequestHeaders requestHeaders, HTTPResponseHeaders responseHeaders)
        {
            if (requestHeaders == null || responseHeaders == null) return false;
            if (HasHeaderWithToken(requestHeaders, "Connection", "close") ||
                HasHeaderWithToken(requestHeaders, "Proxy-Connection", "close") ||
                HasHeaderWithToken(responseHeaders, "Connection", "close")) return false;

            bool requestHttp10 = (requestHeaders.HTTPVersion ?? string.Empty).OICContains("HTTP/1.0");
            bool responseHttp10 = (responseHeaders.HTTPVersion ?? string.Empty).OICContains("HTTP/1.0");
            bool requestPersistent = !requestHttp10 ||
                HasHeaderWithToken(requestHeaders, "Connection", "keep-alive") ||
                HasHeaderWithToken(requestHeaders, "Proxy-Connection", "keep-alive");
            bool responsePersistent = !responseHttp10 || HasHeaderWithToken(responseHeaders, "Connection", "keep-alive");
            return requestPersistent && responsePersistent;
        }

        // Perf: This allocates more often than it needs to.
        private static bool HasHeaderWithToken(IEnumerable<HTTPHeaderItem> headers, string headerName, string sought)
        {
            foreach (HTTPHeaderItem header in headers)
            {
                if (!header.Name.OICEquals(headerName)) continue;
                string[] tokens = header.Value.Split(',');
                for (int i = 0; i < tokens.Length; i++)
                    if (tokens[i].Trim().OICEquals(sought)) return true;
            }
            return false;
        }

        // Probe a socket for reusability.
        //            if (!socket?.Connected == true) return false;
        //       bool readReady = socket.Poll(0, SelectMode.SelectRead);
        //       bool noData = socket.Available == 0;

        private static async Task<Socket> ConnectSocketAsync(Exchange xc, string host, int port)
        {
            Stopwatch oSW = Stopwatch.StartNew();
            IPAddress[] addresses = await DnsCache.LookupAsync(host).ConfigureAwait(false);
            oSW.Stop();
            xc.Timers.DNSTime = (int)oSW.ElapsedMilliseconds;
            Exception last = null;
            for (int i = 0; i < addresses.Length; i++)
            {
                Socket socket = null;
                try
                {
                    socket = new Socket(addresses[i].AddressFamily, SocketType.Stream, ProtocolType.Tcp);
                    oSW = Stopwatch.StartNew();
                    await Task.Factory.FromAsync(
                        (callback, state) => socket.BeginConnect(addresses[i], port, callback, state),
                        socket.EndConnect,
                        null).ConfigureAwait(false);
                    oSW.Stop();
                    xc.Timers.TCPConnectTime = (int)oSW.ElapsedMilliseconds;
                    xc["x-hostIP"] = addresses[i].ToString();
                    return socket;
                }
                catch (Exception eX)
                {
                    last = eX;
                    try { socket?.Close(); } catch { }
                }
            }

            throw new SocketException((int)SocketError.HostUnreachable);
        }

        internal static async Task RelayUpgradedConnectionAsync(ClientPipe clientPipe, ServerPipe serverPipe, CancellationToken token)
        {
            Stream clientStream = clientPipe.Reader.DetachUnreadStream();
            Stream serverStream = serverPipe.Reader.DetachUnreadStream();
            using (var relayCts = CancellationTokenSource.CreateLinkedTokenSource(token))
            using (relayCts.Token.Register(() =>
            {
                try { clientPipe.Dispose(); } finally { serverPipe.Dispose(); }
            }))
            {
                Task fromClient = CopyUpgradedStreamAsync(clientStream, serverStream, relayCts.Token);
                Task fromServer = CopyUpgradedStreamAsync(serverStream, clientStream, relayCts.Token);
                try
                {
                    await Task.WhenAny(fromClient, fromServer).ConfigureAwait(false);
                }
                finally
                {
                    // Framework stream reads may ignore cancellation until their sockets are closed.
                    relayCts.Cancel();
                    await Task.WhenAll(fromClient, fromServer).ConfigureAwait(false);
                }
            }
        }

        private static async Task CopyUpgradedStreamAsync(Stream source, Stream destination, CancellationToken token)
        {
            try
            {
                await source.CopyToAsync(destination, 8192, token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { }
            catch (ObjectDisposedException) when (token.IsCancellationRequested) { }
            catch (IOException eX)
            {
                if (!token.IsCancellationRequested)
                    CApp.Log.Log($"! Upgraded tunnel relay failed: {eX.Message}");
            }
        }

        private static async Task<long> PumpStreamAsync(Stream source, Stream destination, CancellationToken token, Action<byte[], int, long> onBytesPumped = null)
        {
            byte[] buffer = new byte[8192];
            long bytesRead = 0;
            while (!token.IsCancellationRequested)
            {
                int read;
                try
                {
                    read = await source.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return bytesRead;
                }
                catch (IOException)
                {
                    return bytesRead;
                }
                catch (ObjectDisposedException)
                {
                    return bytesRead;
                }

                if (read <= 0) return bytesRead;

                bytesRead += read;
                onBytesPumped?.Invoke(buffer, read, bytesRead);

                try
                {
                    await destination.WriteAsync(buffer, 0, read, token).ConfigureAwait(false);
                    await destination.FlushAsync(token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    return bytesRead;
                }
                catch (IOException)
                {
                    return bytesRead;
                }
                catch (ObjectDisposedException)
                {
                    return bytesRead;
                }
            }

            return bytesRead;
        }

        private static bool TryBuildTlsClientHelloSummary(byte[] sniffBuffer, int sniffLength, out string summary, out string sniffedSNI)
        {
            if (!CApp.Prefs.GetBoolPref("proxy.parse_clienthello", true))
            {
                summary = "(TLS ClientHello parsing is disabled: proxy.parse_clienthello=false)";
                sniffedSNI = null;
                return true;
            }
            return HTTPSMessages.TryBuildTlsClientHelloSummary(sniffBuffer, sniffLength, out summary, out sniffedSNI);
        }

        private static bool TryBuildTlsServerHelloSummary(byte[] sniffBuffer, int sniffLength, out string summary)
        {
            if (!CApp.Prefs.GetBoolPref("proxy.parse_serverhello", true))
            {
                summary = "(TLS ServerHello parsing is disabled: proxy.parse_serverhello=false)";
                return true;
            }
            return HTTPSMessages.TryBuildTlsServerHelloSummary(sniffBuffer, sniffLength, out summary);
        }


        /// <summary>
        /// Send a simple response to the client.
        /// 
        /// TODO: The right way for this to work is to overwrite the response of the Exchange and then
        /// let it flow through the rest of the state machine as normal.
        /// 
        /// TODO: Should move this out to a helper.
        /// 
        /// </summary>
        private async Task CreateReflectorPage(Exchange xc, Stream stream, CancellationToken token)
        {
            xc.SetBitFlag(ExchangeFlags.ResponseGeneratedByClearinet);

            #region ReturnInterceptionCertificateIfRequested
            if (xc.urlContains("ClearinetRoot.cer"))
            {
                var cert = _certificateProvider.GetRootCertificate();
                byte[] certBytes = cert.Export(X509ContentType.Cert);

                xc.ResponseHeaders = new HTTPResponseHeaders(200, "OK", new[]
                {
                    "Connection: close",
                    "Content-Type: application/x-x509-ca-cert",
                    $"Content-Length: {certBytes.Length}"
                });
                xc.ResponseBody = certBytes;
                await WriteResponseAsync(stream, xc, token).ConfigureAwait(false);
                xc.state = ExchangeState.Done;
                return;
            }
            #endregion ReturnInterceptionCertificateIfRequested

            #region ReturnImageIfRequested
            if (xc.urlContains("/favicon.ico"))
            {
                using (MemoryStream oStream = new MemoryStream())
                {
                    CApp.UI.Icon.Save(oStream);
                    xc.ResponseBody = oStream.ToArray();
                }

                xc.ResponseHeaders = new HTTPResponseHeaders(200, "OK", new[]
                {
                    $"Date: {DateTime.UtcNow.ToString("R")}",
                    "Connection: close",
                    "Content-Type: image/vnd.microsoft.icon",
                    "Access-Control-Allow-Origin: *",
                    $"Content-Length: {xc.ResponseBody.Length}"
                });

                await WriteResponseAsync(stream, xc, token).ConfigureAwait(false);
                xc.state = ExchangeState.Done;
                return;
            }

            if (xc.urlContains("/png/"))
            {
                using (MemoryStream oStream = new MemoryStream())
                {
                    Bitmap oImage = Utilities.NewImage(CONFIG.IPv4AsString() + "\n" + CONFIG.IPv6AsString(), 500, Utilities.NewInteger(200, 300));
                    oImage.Save(oStream, ImageFormat.Png);
                    xc.ResponseBody = oStream.ToArray();
                    oImage.Dispose();
                }

                xc.ResponseHeaders = new HTTPResponseHeaders(200, "OK", new[]
                {
                    $"Date: {DateTime.UtcNow.ToString("R")}",
                    "Connection: close",
                    "Content-Type: image/png",
                    "Access-Control-Allow-Origin: *",
                    $"Content-Length: {xc.ResponseBody.Length}"
                });
                await WriteResponseAsync(stream, xc, token).ConfigureAwait(false);
                xc.state = ExchangeState.Done;
                return;
            }
            #endregion ReturnImageIfRequested

            xc.state = ExchangeState.ReadingResponseHeaders;
            StringBuilder sbResponse = new StringBuilder(2048);
            sbResponse.AppendLine("<!doctype html>\r\n<html><head><title>Clearinet Echo Service</title>");
            sbResponse.AppendLine("<style>body {font-family: sans-serif, arial} a { text-decoration: none } a:hover { text-decoration: underline; }</style></head>");
            sbResponse.AppendLine("<body><h1>Clearinet Reflector</h1>");

            sbResponse.Append("<pre>");
            sbResponse.Append(Utilities.HtmlEncode(xc.RequestHeaders.ToString()));
            if (xc.RequestBody != null && xc.RequestBody.Length > 0)
            {
                sbResponse.Append(Utilities.HtmlEncode(Encoding.UTF8.GetString(xc.RequestBody)));
            }
            else
            {
                sbResponse.Append("<i>(No request body)</i>");
            }
            sbResponse.AppendLine("</pre>");

            #region UserSelectedStatusCode
            // Check if the URL had a status code in it, and if so, use that as the response code. Otherwise default to 200.
            int iStatusCode = 200;
            if (xc.RequestHeaders.RequestPath != "/")
            {
                string[] parts = xc.RequestHeaders.RequestPath.Split('/');
                if (parts.Length > 1 && int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
                {
                    if (parsed < 0 || parsed > 999) parsed = 200;
                    iStatusCode = parsed;
                }
            }
            sbResponse.Append($"<hr />This response's <b>Status Code: {iStatusCode}</b> (<a href='/200/'>200</a> <a href='/400/'>400</a> <a href='/500/'>500</a>)<br />");
            #endregion UserSelectedStatusCode

            // TODO: Should we support more parameters including TCP/IP termination, e.g.
            // /RST to send a TCP RST instead of a normal response?
            // /DELAY=5000 to delay the response by 5 seconds?
            // /ECHO to echo back the request body as the response body with no modifications?
            // Each of these has interesting security implications.

            sbResponse.AppendLine($"Clearinet Version: {CApp.VersionString}<br />");
            sbResponse.AppendLine($"Source Address: <code>{xc.clientIP}:{xc.clientPort}</code><br />");
            sbResponse.AppendLine($"Originating Process: <code>{xc.LocalProcess}</code><br />");
            sbResponse.AppendLine("<hr /><ul><li>To configure Clearinet as a reverse proxy (instead of this service), see " +
                $"<a href='{CONFIG.GetURL("HelpReverseProxy")}'>Reverse Proxy</a>");
            sbResponse.AppendLine("<li>You can also download the <a href='ClearinetRoot.cer'>Clearinet Root Certificate</a>");
            sbResponse.AppendLine("</ul>");
            sbResponse.AppendLine("<img src='/png/generated.png' />");
            sbResponse.AppendLine("</body></html>");

            xc.ResponseBody = Encoding.UTF8.GetBytes(sbResponse.ToString());

            xc.ResponseHeaders = new HTTPResponseHeaders(iStatusCode, "Generated", new[]
            {
                $"Date: {DateTime.UtcNow.ToString("R")}",
                "Connection: close",
                "Content-Type: text/html; charset=utf-8",
                "Cache-Control: no-cache, no-store, must-revalidate",
                $"Content-Length: {xc.ResponseBody.Length}"
            });

            await WriteResponseAsync(stream, xc, token).ConfigureAwait(false);

            xc.state = ExchangeState.Done;
        }

        // TODO: Expose this!
        private static void AbortWithRst(TcpClient client)
        {
            if (client == null) return;
            try
            {
                client.Client.LingerState = new LingerOption(true, 0);
                try
                {
                    client.Client.Shutdown(SocketShutdown.Both);
                }
                catch
                {
                    // Ignore shutdown failures; close still tears down the socket.
                }
                client.Close();
            }
            catch
            {
                // Ignore and fall back to normal close by caller disposal.
            }
        }
    }
}
