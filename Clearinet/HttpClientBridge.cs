using Clearinet;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Reflection;
using System.Threading.Tasks;

/// <summary>
/// The HTTPClientBridge is a fetch stack that allows Clearinet to fetch HTTP(S) resources
/// using the .NET HTTPClient rather than its own HTTP/HTTPS engine. This was initially
/// used before the engine was ready, but is here now only for testing/comparison purposes.
///
/// This class will likely be removed in the future.
/// </summary>
public class HTTPClientBridge
{
    // Reuse HttpClient instances to avoid socket exhaustion in .NET Framework
    private static readonly HttpClient client = new HttpClient(new HttpClientHandler
    {
        AutomaticDecompression = System.Net.DecompressionMethods.None,
        AllowAutoRedirect = false,
        UseDefaultCredentials = false,
        UseCookies = false,
        PreAuthenticate = false,
    });

    public async Task SendAndReceiveRawAsync(Exchange XC /*hstring requestUri, byte[] payload, string rawHeaders*/)
    {
        XC.Timers.ClientBeginRequest = XC.Timers.ProxyGotRequestHeaders = XC.Timers.ClientDoneRequest = XC.Timers.ClientConnected = DateTime.Now;
        client.DefaultRequestHeaders.ExpectContinue = false;
        using (var request = new HttpRequestMessage(new HttpMethod(XC.RequestMethod), XC.fullUrl))
        {
            if (XC.RequestBody.HasData()) request.Content = new ByteArrayContent(XC.RequestBody);
            AssignHeaders(request, XC.RequestHeaders);
            ServicePoint servicePoint = ServicePointManager.FindServicePoint(new Uri(XC.fullUrl));
            try
            {
                // Send request; return immediately upon reading headers (no body buffering)
                using (HttpResponseMessage response = await client.SendAsync(
                    request,
                    HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false))
                {
                    XC.Timers.ServerConnected = XC.Timers.ProxyDoneRequest = XC.Timers.ServerBeginResponse = XC.Timers.ProxyGotResponseHeaders = DateTime.Now;
                    XC["X-FetchedBy"] = $"HttpClientBridge (used HTTP/{response.Version})";

                    AddAddressFlagsViaReflectionHackery(servicePoint, XC);

                    // ISSUE: Observer Effect. The HttpClient does not return headers
                    // in a single collection ordered by their original order. Instead,
                    // it splits them into two collections based on whether each is considered
                    // a "transport" header or a "content" header.
                    HttpResponseHeaders responseHeaders = response.Headers;
                    HttpContentHeaders contentHeaders = response.Content.Headers;

                    List<string> allHeaders = new List<string>();
                    foreach (var header in responseHeaders)
                        allHeaders.Add($"{header.Key}: {string.Join(", ", header.Value)}");

                    foreach (var header in contentHeaders)
                        allHeaders.Add($"{header.Key}: {string.Join(", ", header.Value)}");

                    XC.ResponseHeaders = new HTTPResponseHeaders((int)response.StatusCode, response.ReasonPhrase, allHeaders.ToArray())
                    {
                        HTTPVersion = $"HTTP/{response.Version}"
                    };

                    XC.state = ExchangeState.ReadingResponseBody;
                    await XC.WaitForResumeAsync(System.Threading.CancellationToken.None).ConfigureAwait(false);

                    using (Stream rawResponseBodyStream = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    {
                        using (MemoryStream ms = new MemoryStream())
                        {
                            await rawResponseBodyStream.CopyToAsync(ms).ConfigureAwait(false);
                            XC.ResponseBody = ms.ToArray();
                        }
                    }

                    if (XC.ResponseHeaders.ExistsAndContains("Transfer-Encoding", "chunked"))
                    {
                        XC.ResponseHeaders["Transfer-Encoding-REAPPLIEDBYCLEARINETForHttpClient"] = "true";
                        XC.ResponseBody = Utilities.ApplyChunking(XC.ResponseBody);
                    }

                    XC.Timers.ServerDoneResponse = DateTime.Now;
                }
            }
            catch (OperationCanceledException) when (XC.state == ExchangeState.Aborted)
            {
                throw;
            }
            catch (Exception ex)
            {
                XC.ResponseHeaders = new HTTPResponseHeaders(500, "Send Failed", new[] { $"X-Error: {ex.Message}", "Content-Type: text/plain; charset=utf-8" });
                XC.utilSetResponseBody($"Error: {ex.Message}\n{ex.InnerException?.Message}");
                XC.BitFlags |= ExchangeFlags.ResponseGeneratedByClearinet;
            }
            finally
            {
                if (XC.state != ExchangeState.Aborted) XC.state = ExchangeState.AutoTamperResponseBefore;
            }
        }
    }

    /// <summary>
    /// The .NET Framework's HttpClient makes it very difficult to determine the IP address that
    /// it used for a given connection. We have to poke inside the object using Reflection to
    /// determine the address.
    /// </summary>
    private static void AddAddressFlagsViaReflectionHackery(ServicePoint sp, Exchange XC)
    {
        try
        {
            FieldInfo fieldInfo = typeof(ServicePoint).GetField("m_ConnectionGroupList", BindingFlags.NonPublic | BindingFlags.Instance);

            if (fieldInfo == null) return;

            Hashtable groupTable = (Hashtable)fieldInfo.GetValue(sp);

            if (groupTable is Hashtable hashtable)
            {
                foreach (DictionaryEntry entry in hashtable)
                {
                    object connGroup = entry.Value;
                    object connList = connGroup.GetType()
                        .GetField("m_ConnectionList", BindingFlags.NonPublic | BindingFlags.Instance)
                        ?.GetValue(connGroup);

                    if (connList is ArrayList list && list.Count > 0)
                    {
                        object connection = list[0]; // Active connection object

                        if (connection != null)
                        {
                            Socket socket = null;

                            // 1. Get the declaring base type context where the stream field actually lives
                            Type pooledStreamType = typeof(ServicePoint).Assembly.GetType("System.Net.PooledStream");

                            if (pooledStreamType != null && pooledStreamType.IsAssignableFrom(connection.GetType()))
                            {
                                // 2. Extract m_NetworkStream from the PooledStream base layer
                                FieldInfo networkStreamField = pooledStreamType.GetField("m_NetworkStream", BindingFlags.NonPublic | BindingFlags.Instance);
                                object networkStream = networkStreamField?.GetValue(connection);

                                if (networkStream != null)
                                {
                                    // 3. NetworkStream exposes a protected "Socket" property we can grab
                                    PropertyInfo socketProperty = networkStream.GetType().GetProperty("Socket", BindingFlags.NonPublic | BindingFlags.Instance);
                                    socket = socketProperty?.GetValue(networkStream) as Socket;
                                }
                            }

                            if (socket != null)
                            {
                                XC["X-CLIENTIP"] = ((IPEndPoint)socket.LocalEndPoint).Address.ToString();
                                XC["X-EGRESSPORT"] = ((IPEndPoint)socket.LocalEndPoint).Port.ToString();
                                XC["X-HOSTIP"] = ((IPEndPoint)socket.RemoteEndPoint).Address.ToString();
                            }
                        }
                    }
                }
            }
        }
        catch { Debug.Assert(false); }
    }

    private static void AssignHeaders(HttpRequestMessage request, HTTPRequestHeaders XH)
    {
        foreach (var header in XH)
        {
            // ISSUE: Observer Effect. The HttpClient does not set headers
            // in a single collection ordered by their original order. Instead,
            // it splits them into two collections based on whether each is considered
            // a "transport" header or a "content" header.
            if (!request.Headers.TryAddWithoutValidation(header.Name, header.Value))
            {
                request.Content?.Headers.TryAddWithoutValidation(header.Name, header.Value);
            }
        }
    }
}