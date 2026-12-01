using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Xml;

namespace Clearinet
{
    /// <summary>
    /// The Exchange class represents a single HTTP(S) exchange: the request, response, and metadata.
    /// </summary>
    [DebuggerDisplay("Exchange #{_id}: {_state} {fullUrl} [{BitFlags}]")]
    public class Exchange
    {
        #region 'id' property
        // Monotonically increasing counter. Note that this can be reset e.g. when the user
        // clears the list of exchanges. Fiddler used a 32bit signed integer, so if you want
        // more than 2 billion exchanges, Clearinet wins! ;-)
        // (It's not a UInt because .NET doesn't have an Interlocked.Increment UInt.)
        private static Int64 __cTotalExchanges;

        private ExchangeState _state;

        // Having an "ID" is important to the user and simply communicate request order, but they cause
        // lots of problems because they are basically unstable-- loading a SAZ file or importing
        // exchanges from another tool will change the displayed ID.
        private Int64 _id;
        public Int64 id { get => _id; }
        // TODO: Can't we just assign the ID in the constructor? Are there any codepaths
        // where we don't want to, e.g. if we have temporaries that are never put into
        // the Web Exchange list?
        internal void EnsureID()
        {
            if (_id == 0) _id = Interlocked.Increment(ref __cTotalExchanges);
        }
        #endregion 'id' property

        /// <summary>
        /// Should the bytes of the response body be streamed to the client as 
        /// the response is read from the server?
        /// 
        /// For this setting to have any effect, set it in or before 
        /// PeekAtResponseHeaders.
        /// </summary>
        public bool bBufferResponse { get; set; }

        public override string ToString()
        {
            return $"Exchange #{_id}: {_state} {fullUrl} [{BitFlags}]";
        }

        public string ToLongString()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(RequestHeaders?.ToString(true, true));
            if (RequestBody.HasData()) sb.AppendLine($"(Elided {RequestBody.Length:N0} bytes of body data)");
            sb.Append(ResponseHeaders?.ToString(true, true));
            if (ResponseBody.HasData()) sb.AppendLine($"(Elided {ResponseBody.Length:N0} bytes of body data)");
            return sb.ToString();
        }

        // Reset the Exchange counter to 0. In a perfect world, we'd never do this,
        // but users expect the counter to start at 0 after they clear the Exchange list.
        internal static void ResetExchangeCounter(bool bIgnoreUserPref = false)
        {
            if (bIgnoreUserPref || CApp.Prefs.GetBoolPref("app.ui.exchangelist.reset_id_on_empty", true))
            {
                Interlocked.Exchange(ref __cTotalExchanges, 0);
            }
        }

        // Technically, UInt32 would be the right type, but
        // .NET doesn't do that.
        private int _LocalProcessID;  //TODO: set this
        /// <summary>
        /// LEGACY API: Returns the process ID of the client that initiated this
        /// exchange. If the client is remote, this will be 0.
        /// </summary>
        public int LocalProcessID
        {
            get
            {
                return this._LocalProcessID;
            }
        }
        public string LocalProcess
        {
            get
            {
                return oFlags.TryGetValue("X-ProcessInfo", out var s) ? s : string.Empty;
            }
        }

        public string SummarizeResponse()
        {
            if (null == ResponseHeaders) return "(No response)";
            if (responseCode.InRange(300, 399) && responseCode != 304)
            {
                return $"{responseCode} to {ResponseHeaders["Location"]}";
            }
            if (ResponseBody.HasData() &&
                responseCode.InRange(200, 299) &&
                ResponseHeaders.Exists("Content-Type"))
            {
                return $"{responseCode} with {ResponseBody.Length:N0} bytes of '{this.MediaType}'";
            }

            return $"{responseCode} {ResponseHeaders.StatusText}";
        }


        // TODO: Not sure I want it like this.
        public bool bypassGateway
        {
            get => oFlags.ContainsKey("net-bypassgateway");
            set => oFlags["net-bypassgateway"] = "1";
        }

        // LEGACY API: SyntacticSugar, was "uriContains" in Fiddler.
        public bool uriContains(string s) => urlContains(s);
        public bool urlContains(string s) => fullUrl.OICContains(s);

        // TODO: NYI. 
        public int utilFindInRequest(string sFind, bool bIgnoreCase) { return -1; }
        public int utilFindInResponse(string sFind, bool bIgnoreCase) { return -1; }

        public bool utilReplaceInRequest(string sFrom, string sTo) { return false; }
        public bool utilReplaceInResponse(string sFrom, string sTo) { return false; }
        public bool utilReplaceOnceInResponse(string sFrom, string sTo, bool bIgnoreCase) { return false; }

        public bool utilReplaceRegexInResponse(string sFromRegEx, string sToExpression) { return false; }

        public void utilCreateResponseAndBypassServer()
        {
            utilSetResponseBody(string.Empty);
            state = ExchangeState.AutoTamperResponseBefore;
        }

        public void utilSetRequestBody(string sBody)
        {
            RequestBody = Encoding.UTF8.GetBytes(sBody);
            if (null == RequestHeaders) RequestHeaders = new HTTPRequestHeaders();
            RequestHeaders["Content-Length"] = $"{RequestBody.Length}";
            RequestHeaders.Remove("Transfer-Encoding");
        }

        public void utilSetResponseBody(string sBody)
        {
            ResponseBody = Encoding.UTF8.GetBytes(sBody);
            if (null == ResponseHeaders) ResponseHeaders = new HTTPResponseHeaders();
            ResponseHeaders["Content-Length"] = $"{ResponseBody.Length}";
            ResponseHeaders.Remove("Transfer-Encoding");
        }
        public void utilPrependToResponseBody(string sPrefix)
        {
            ResponseBody = Encoding.UTF8.GetBytes(sPrefix).Append(ResponseBody);
            if (null == ResponseHeaders) ResponseHeaders = new HTTPResponseHeaders();
            ResponseHeaders["Content-Length"] = $"{ResponseBody.Length}";
            ResponseHeaders.Remove("Transfer-Encoding");
        }

        public bool utilDecodeRequest(bool bQuiet = true)
        {
            if (null == RequestHeaders) return false;
            if (!RequestBody.HasData()) return true;
            if (!RequestHeaders.ExistsAny("Content-Encoding", "Transfer-Encoding")) return true;

            try
            {
                // TODO: *Technically* we might not've removed everything, and in such a case we should return false;
                RequestBody = HTTPParser.DecodeBodyFromHeaders(RequestHeaders, RequestBody);
                RequestHeaders.Remove("Content-Encoding", "Transfer-Encoding");
            }
            catch (Exception ex)
            {
                if (!bQuiet) CApp.ReportException(ex, "utilDecodeRequest Failed");
                return false;
            }

            RequestHeaders["Content-Length"] = $"{RequestBody?.Length ?? 0}";
            return true;
        }

        public bool utilDecodeResponse(bool bQuiet = true)
        {
            if (null == ResponseHeaders) return false;
            if (!ResponseBody.HasData()) return true;  // TODO: Should we strip the headers if there's no body? E.g. on a 304?
            if (!ResponseHeaders.ExistsAny("Content-Encoding", "Transfer-Encoding")) return true;
            try
            {
                ResponseBody = HTTPParser.DecodeBodyFromHeaders(ResponseHeaders, ResponseBody);
                ResponseHeaders.Remove("Content-Encoding", "Transfer-Encoding");
            }
            catch (Exception ex)
            {
                if (!bQuiet) CApp.ReportException(ex, "utilDecodeResponse Failed");
                return false;
            }
            ResponseHeaders["Content-Length"] = $"{ResponseBody?.Length ?? 0}";
            return true;
        }

        /// <summary>
        /// An IPv6 literal host needs to be [bracketed] when it appears in either a URL
        /// or a HTTP HOST Request header.
        /// </summary>
        private static string FormatHostForAuthority(string hostname)
        {
            if (!hostname.Contains(':')) return hostname;

            return !(hostname.StartsWith("[") && hostname.EndsWith("]"))
                ? "[" + hostname + "]" : hostname;
        }

        // TODO: Add a convenience handler that tries to get a .NET URL from the string?
        // For silly historical reasons, this is the schemeless-url.
        public string url
        {
            get
            {
                if (null == RequestHeaders) return string.Empty;
                if (RequestHeaders.UriScheme.OICEquals("data")) return "data:" + RequestHeaders.RequestPath;
                if (RequestMethod == "CONNECT") return $"{RequestHeaders.RequestPath}";  // TODO: Should it be the host header?
                return $"{RequestHeaders["Host"]}{RequestHeaders.RequestPath}";
            }
            set
            {
                // TODO: We probably don't want to use the actual .NET URL parser here.
                if (Uri.TryCreate(value, UriKind.Absolute, out Uri oUri))
                {
                    RequestHeaders["Host"] = FormatHostForAuthority(oUri.Host);
                    if (!oUri.IsDefaultPort)
                    {
                        RequestHeaders["Host"] += $":{oUri.Port}";
                        RequestHeaders.RequestPath = oUri.PathAndQuery;
                    }
                }
                else
                {
                    RequestHeaders.RequestPath = value;
                }
            }
        }
        public string fullUrl
        {
            get
            {
                if (null == RequestHeaders) return string.Empty;
                if (RequestHeaders.UriScheme.OICEquals("data")) return "data:" + RequestHeaders.RequestPath;
                if (RequestHeaders.HTTPMethod.OICEquals("CONNECT")) return $"{RequestHeaders.UriScheme}://{RequestHeaders.RequestPath}";  // TODO: Should it be the host header?
                return $"{RequestHeaders.UriScheme}://{RequestHeaders["Host"]}{RequestHeaders.RequestPath}";
            }
            set
            {
                if (null == RequestHeaders) RequestHeaders = new HTTPRequestHeaders();

                // TODO: We probably don't want to use the actual .NET URL parser here.
                if (!Uri.TryCreate(value, UriKind.Absolute, out Uri oUri))
                {
                    throw new ArgumentException($"Invalid URL: {value}");
                }
                RequestHeaders.UriScheme = oUri.Scheme;
                RequestHeaders["Host"] = FormatHostForAuthority(oUri.Host);
                if (!oUri.IsDefaultPort)
                {
                    RequestHeaders["Host"] += $":{oUri.Port}";
                }
                RequestHeaders.RequestPath = oUri.PathAndQuery;
            }
        }
        public string host
        {
            get => RequestHeaders?["Host"] ?? string.Empty;
            set
            {
                if (null == RequestHeaders) RequestHeaders = new HTTPRequestHeaders();
                RequestHeaders["Host"] = value;
            }
        }

        public string hostname
        {
            get
            {
                string sHostname;
                int iThrowaway = 0;
                Parser.CrackHost(host, out sHostname, ref iThrowaway);
                return sHostname;
            }
            set
            {
                int iOldPort = port;
                Parser.CrackHost(host, out _, ref iOldPort);
                string formattedHost = FormatHostForAuthority(value);
                if (iOldPort > 0)
                {
                    host = $"{formattedHost}:{iOldPort}";
                }
                else
                {
                    host = formattedHost;
                }
            }
        }
        public int port
        {
            get
            {
                int iPort = BitFlags.HasFlag(ExchangeFlags.IsHTTPS) ? 443 : 80;
                Parser.CrackHost(host, out _, ref iPort);
                return iPort;
            }
            set
            {
                host = $"{FormatHostForAuthority(hostname)}:{value}";
            }
        }

        public void RecordClientEndpoint(IPEndPoint ipepClient)
        {
            _ipepClient = ipepClient;
            oFlags["x-clientip"] = ipepClient.Address.ToString();
            oFlags["x-clientport"] = ipepClient.Port.ToString(CultureInfo.InvariantCulture);
        }

        internal IPEndPoint _ipepClient;
        public string clientIP { get { return _ipepClient?.Address.ToString() ?? oFlags["x-clientip"]; } }
        public int clientPort { get { return _ipepClient?.Port ?? int.Parse(oFlags["x-clientport"]); } }

        public int responseCode
        {
            get => ResponseHeaders?.StatusCode ?? 0;
            set
            {
                if (null == ResponseHeaders) ResponseHeaders = new HTTPResponseHeaders();
                ResponseHeaders.StatusCode = value;
            }
        }

        public void PoisonServerPipe() { } // TODO: Prevent server connection reuse
        public void PoisonClientPipe() { } // TODO: Prevent client connection reuse

        public string MediaType
        {
            get
            {
                if (null == ResponseHeaders) return string.Empty;
                return ResponseHeaders["Content-Type"].TrimAfter(';').Trim().ToLowerInvariant();
            }
            set
            {
                if (null == ResponseHeaders) ResponseHeaders = new HTTPResponseHeaders();
                ResponseHeaders["Content-Type"] = value.TrimAfter(';').Trim().ToLowerInvariant();
            }
        }

        public bool MediaTypeIs(params string[] sTestFor)
        {
            foreach (string s in sTestFor)
            {
                if (MediaType.OICEquals(s)) return true;
            }
            return false;
        }

        /// <summary>
        /// Suggests a Windows-safe response filename of at most 96 characters, using
        /// Content-Disposition, the URL's final path segment, or the ID and media type.
        /// </summary>
        public string SuggestedFilename
        {
            get
            {
                string sFilename = null;
                if (bHasResponse)
                {
                    if (ContentDispositionHeaderValue.TryParse(ResponseHeaders["Content-Disposition"], out var disposition))
                    {
                        sFilename = disposition.FileNameStar;
                        if (string.IsNullOrEmpty(sFilename))
                        {
                            sFilename = disposition.FileName;
                            if (sFilename != null && sFilename.StartsWith("\"", StringComparison.Ordinal))
                            {
                                sFilename = Regex.Replace(sFilename.Substring(1, sFilename.Length - 2), @"\\(.)", "$1");
                            }
                            if (sFilename != null && sFilename.Length >= 2 &&
                                sFilename[0] == '\'' && sFilename[sFilename.Length - 1] == '\'')
                            {
                                sFilename = sFilename.Substring(1, sFilename.Length - 2);
                            }
                        }
                    }
                    if (string.IsNullOrEmpty(sFilename) &&
                        Uri.TryCreate(fullUrl, UriKind.Absolute, out var uri) &&
                        (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
                    {
                        string sPath = uri.AbsolutePath;
                        sFilename = Uri.UnescapeDataString(sPath.Substring(sPath.LastIndexOf('/') + 1));
                    }
                }
                if (string.IsNullOrEmpty(sFilename))
                {
                    sFilename = $"{id}{(bHasResponse ? Utilities.FileExtensionForMediaType(MediaType) : ".txt")}";
                }
                return SanitizeSuggestedFilename(sFilename);
            }
        }

        // Ensure a candidate filename is of reasonable length (<96 characters) and does not 
        // contain anything forbidden for a Windows filesystem path.
        private static string SanitizeSuggestedFilename(string sCandidate)
        {
            char[] invalid = Path.GetInvalidFileNameChars();
            StringBuilder sb = new StringBuilder(sCandidate.Length);
            foreach (char c in sCandidate)
            {
                sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            }
            sCandidate = sb.ToString();

            string sBaseName = sCandidate.TrimAfter('.').TrimEnd(' ');
            bool bNumberedDevice = sBaseName.Length == 4 &&
                (sBaseName.OICStartsWith("COM") || sBaseName.OICStartsWith("LPT")) &&
                "123456789\u00b9\u00b2\u00b3".IndexOf(sBaseName[3]) >= 0;
            if (bNumberedDevice || sBaseName.OICEqualsAny("CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$"))
            {
                sCandidate = "_" + sCandidate;
            }

            if (sCandidate.Length > 96)
            {
                int iDot = sCandidate.LastIndexOf('.');
                string sExtension = iDot > 0 && sCandidate.Length - iDot < 96 ? sCandidate.Substring(iDot) : string.Empty;
                int cchStem = 96 - sExtension.Length;
                if (char.IsHighSurrogate(sCandidate[cchStem - 1])) --cchStem;
                sCandidate = sCandidate.Substring(0, cchStem) + sExtension;
            }

            sb = new StringBuilder(sCandidate);
            for (int i = sb.Length - 1; i >= 0 && (sb[i] == '.' || sb[i] == ' '); --i)
            {
                sb[i] = '_';
            }
            return sb.ToString();
        }

        internal void Abort()
        {
            // TODO: Kill everything, including RST'ing the pipes.
            state = ExchangeState.Aborted;
        }

        // LEGACY API: SyntacticSugar
        public bool bHasResponse { get => null != ResponseHeaders; }

        // This looks like a simple property but it's actually a state machine. Setting the state will trigger
        // the appropriate callbacks and advance the state machine.
        //
        // Advancing to the next state occurs based on a variety of conditions:
        //  - A network event (e.g. a client read completes)
        //  - Clearinet has completed a set of processing (e.g. call event handlers and the script engine)
        //  - A user action (e.g. user clicks the "Continue" button in the breakpoint UI)
        //
        // Most of the work here should happen on a background thread from the threadpool. Any IO operations
        // MUST happen on background threads and not block the UI thread. In most cases, there should be
        // no direct IO, just setting of Flags or Properties or whatever, and the async handler functions will
        // the check for those flags and do whatever they call for. 
        public ExchangeState state
        {
            get => _state;
            set
            {
                ExchangeState statePrior = _state;
                _state = value;

                // INVESTIAGTION HACK: How did we jump to "Done" from a tamper state? This should only happen on e.g. App Exit.
                if (_state == ExchangeState.Done &&
                    ((statePrior == ExchangeState.HandTamperRequest) || (statePrior == ExchangeState.HandTamperResponse)))
                {
                    Debug.Assert(false);
                }

                if (CApp.isTracing)
                {
                    Trace.WriteLine($">>> Exchange #{_id} moved from {statePrior} to {_state}");
                }
                OnStateChanged?.Invoke(this, new StateChangeEventArgs(statePrior, _state));

                // If the OnStateChanged event handler changed the state, then we don't want to do
                // anything else here.
                if (_state != value)
                {
                    CApp.UI?.UpdateViewItem(this);
                    return;
                }

                /* TODO: Full state machine goes in here!!! We need to rewrite this to ASYNC */
                switch (_state)
                {
                    case ExchangeState.AutoTamperRequestBefore:
                        Timers.ClientDoneRequest = DateTime.Now;

                        CApp.oExtensions.CallAutoTamperRequestBefore(this);
                        CApp.UIInvokeAsync(() =>
                        {
                            CApp.UI.UpdateViewItem(this);
                        });

                        if (_state == ExchangeState.AutoTamperRequestBefore) ++state;
                        break;

                    case ExchangeState.HandTamperRequest:
                        if (!oFlags.ContainsKey("x-breakrequest"))
                        {
                            ++state;
                        }
                        else
                        {
                            CApp.UIInvokeAsync(() =>
                            {
                                CApp.UI.actFlashWindow(); // TODO: We should also pop a tooltip if the app is minimized to the tray.
                                CApp.UI.UpdateViewItem(this);
                            });

                            // We do not advance the state ourselves, the user will do it
                            // when they choose to "Continue" the request. This is a blocking state.
                        }
                        break;

                    case ExchangeState.AutoTamperRequestAfter:
                        if (null != this["X-ReplyWithFile"])
                        {
                            doReplaceResponseWithFile();
                        }

                        if (_state == value) ++state;
                        break;

                    case ExchangeState.SendingRequest:
                        Task.Run(async () =>
                        {
                            // HttpClientBridge is only available as an alternate transport for debugging/experimentation.
                            if (this.isFlagSet(ExchangeFlags.RequestGeneratedByClearinet)
                                || CApp.Prefs.GetBoolPref("proxy.ephemeral.use_httpclientbridge_transport"))
                            {
                                await new HTTPClientBridge().SendAndReceiveRawAsync(this);
                            }
                            /*else
                            {
                                ResponseHeaders = new HTTPResponseHeaders(501, "Capture Engine Transport Required",
                                    new[] { "Content-Type: text/plain; charset=utf-8" });
                                utilSetResponseBody("The legacy HttpClientBridge transport is disabled. Use the capture engine transport path.");
                                BitFlags |= ExchangeFlags.ResponseGeneratedByClearinet;
                            }*/
                            ++state;
                        });
                        break;

                    case ExchangeState.ReadingResponseHeaders:

                        // If we already have the response, keep going.
                        if (this.bHasResponse) ++state;

                        break;

                    case ExchangeState.ReadingResponseBody:
                        Debug.Assert(this.bHasResponse, "ReadingResponseBody state should only be entered if we have response headers.");

                        // Enable streaming for Media if Option is enabled.
                        if (CApp.Prefs.GetBoolPref("proxy.auto_stream_media", true) &&
                            Utilities.MediaTypeShouldStream(this.MediaType))
                        {
                            bBufferResponse = false;
                        }
                        CApp.oExtensions.CallPeekAtResponseHeaders(this);

                        // If we already have the response, keep going.
                        // if (this.bHasResponse) ++state;
                        break;

                    case ExchangeState.AutoTamperResponseBefore:
                        Timers.ServerDoneResponse = DateTime.Now;

                        if (null != this["X-ReplyWithFile"])
                        {
                            doReplaceResponseWithFile();
                        }
                        CApp.oExtensions.CallAutoTamperResponseBefore(this);

                        CApp.UIInvokeAsync(() =>
                        {
                            CApp.UI.UpdateViewItem(this);
                        });
                        ++state;
                        break;

                    case ExchangeState.HandTamperResponse:
                        if (!oFlags.ContainsKey("x-breakresponse"))
                        {
                            ++state;
                        }
                        else
                        {
                            CApp.UIInvokeAsync(() =>
                            {

                                Trace.WriteLine($"Exchange #{_id} is in HandTamperResponse state, waiting for user to continue.");
                                CApp.UI.actFlashWindow(); // TODO: We should also pop a tooltip if the app is minimized to the tray.
                                CApp.UI.UpdateViewItem(this);
                            });
                            // We do not advance the state ourselves, the user will do it
                            // when they choose to "Continue" the response. This is a blocking state.
                        }
                        break;

                    case ExchangeState.AutoTamperResponseAfter:

                        CApp.oExtensions.CallAutoTamperResponseAfter(this);

                        CApp.UIInvokeAsync(() =>
                        {
                            CApp.UI.UpdateViewItem(this);
                        });
                        ++state;
                        break;

                    case ExchangeState.SendingResponse:
                        ++state;
                        Timers.ClientBeginResponse = DateTime.Now;

                        break;

                    case ExchangeState.Done:
                    case ExchangeState.Aborted:
                        Timers.ClientDoneResponse = DateTime.Now;

                        OnStateChanged = null;
                        CApp.UIInvokeAsync(() =>
                        {
                            CApp.UI?.UpdateViewItem(this);
                        });

                        CApp.NotifyAfterExchangeComplete(this);

                        if (!this.isAnyFlagSet(ExchangeFlags.LoadedFromSAZ | ExchangeFlags.ImportedFromOtherTool))
                        {
                            if (oFlags.ContainsKey("log-drop-request-body"))
                            {
                                this.BitFlags |= ExchangeFlags.RequestBodyDropped;
                                this.RequestBody = Array.Empty<byte>();
                            }
                            if (oFlags.ContainsKey("log-drop-response-body"))
                            {
                                this.BitFlags |= ExchangeFlags.ResponseBodyDropped;
                                this.ResponseBody = Array.Empty<byte>();
                            }
                        }
                        break;
                }
            }
        }

        private void doReplaceResponseWithFile()
        {
            var sFilename = this["x-replywithfile"];
            if (!File.Exists(sFilename))
            {
                this["x-replywithfile"] = $"FileNotFound: {sFilename}";
                return;
            }

            try
            {
                byte[] arrBody = File.ReadAllBytes(sFilename);
                string sContentType = Utilities.MediaTypeFromFilename(sFilename);
                ResponseBody = arrBody;
                ResponseHeaders = new HTTPResponseHeaders(200, "Clearinet X-RepliedWithFile", new[] { $"Content-Length: {arrBody.Length}", $"Content-Type: {sContentType}" });

                this["x-repliedwithfile"] = sFilename;

                state = ExchangeState.AutoTamperResponseBefore;
                BitFlags |= ExchangeFlags.ResponseGeneratedByClearinet;
                oFlags.TryRemove("x-replywithfile", out _);
            }
            catch (Exception ex)
            {
                CApp.Log.Log($"Error replacing #{id}'s response with file '{sFilename}': {ex}");
            }
        }

        // 
        public event EventHandler<StateChangeEventArgs> OnStateChanged;

        byte[] _arrRequestBody = Array.Empty<byte>();
        byte[] _arrResponseBody = Array.Empty<byte>();

        // TODO: Figure out cloning
        public byte[] RequestBody { get => _arrRequestBody; set => _arrRequestBody = value; }
        public byte[] ResponseBody { get => _arrResponseBody; set => _arrResponseBody = value; }

        public HTTPRequestHeaders RequestHeaders { get; set; }
        public HTTPResponseHeaders ResponseHeaders { get; set; }

        #region FlagHandling

        // Default Indexer. Returns null for missing keys.
        public ConcurrentDictionary<string, string> oFlags =
            new ConcurrentDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public string this[string sFlagName]
        {
            get => oFlags.TryGetValue(sFlagName, out var value) ? value : null;
            set
            {
                if (null != value) { oFlags[sFlagName] = value; } else { oFlags.TryRemove(sFlagName, out _); }
            }
        }
        private ExchangeFlags _bitFlags;
        public ExchangeFlags BitFlags
        {
            get => _bitFlags;
            internal set
            {
                _bitFlags = value;
            }
        }
        internal void SetBitFlag(ExchangeFlags flagsToAdjust)
        {
            if (flagsToAdjust == ExchangeFlags.ResponseGeneratedByClearinet) Debug.Assert(false);
            BitFlags = (_bitFlags | flagsToAdjust);
        }
        // TODO? ClearBitFlag
        internal void AdjustBitFlag(ExchangeFlags flagsToAdjust, bool state)
        {
            BitFlags = state ? (_bitFlags | flagsToAdjust) : (_bitFlags & ~flagsToAdjust);
        }
        public bool isFlagSet(ExchangeFlags f) => (f == (_bitFlags & f));
        public bool isAnyFlagSet(ExchangeFlags f) => (0 != (_bitFlags & f));
        #endregion

        /// <summary>
        /// Indicates if the client is local. If not, beware the SECURITY IMPLICATIONS of
        /// allowing a remote client to proxy through us.
        /// </summary>
        /// <returns>True if the client is local.</returns>
        public bool ClientIsLoopback()
        {
            // TODO: If the ClientPipe isn't connected to loopback, return false.
            return true;
        }

        public string GetRequestBodyAsString()
        {
            byte[] decompressed = HTTPParser.DecodeBodyFromHeaders(RequestHeaders, RequestBody);
            return Encoding.UTF8.GetString(decompressed); // TODO: Use the charset from the Content-Type header if present.
        }
        public string GetResponseBodyAsString()
        {
            byte[] decompressed = HTTPParser.DecodeBodyFromHeaders(ResponseHeaders, ResponseBody);
            return Encoding.UTF8.GetString(decompressed); // TODO: Use the charset from the Content-Type header if present.
        }

        public string GetResponseBodyAsDataURL()
        {
            if (!ResponseBody.HasData()) return "data:application/octet-stream;";
            string sMime = this.MediaType;
            if (!sMime.HasText()) sMime = "application/octet-stream";
            string sBase64 = Convert.ToBase64String(GetResponseBodyAsDecodedBytes());
            return $"data:{sMime};base64,{sBase64}";
        }

        public byte[] GetRequestBodyAsDecodedBytes()
        {
            return HTTPParser.DecodeBodyFromHeaders(RequestHeaders, RequestBody);
        }
        public byte[] GetResponseBodyAsDecodedBytes()
        {
            return HTTPParser.DecodeBodyFromHeaders(ResponseHeaders, ResponseBody);
        }

        // TODO: Move this somewhere sane. But that'll entail moving GetEncodingTokens, etc.
        // Return a decoded body given a set of headers.


        public ExchangeTimers Timers = new ExchangeTimers();

        // ISSUE: For the core engine, we won't have a ListViewItem;
        // We probably need to have a "Tag" pointer that can be used
        // to hold arbitrary data for the core engine, and then have
        // the UI layer use that to store a ListViewItem.
        public ListViewItem ViewItem { get; internal set; }

        internal bool ShouldHide()
        {
            if (CApp.isClosing) return true;
            if (isFlagSet(ExchangeFlags.Ignored)) return true;
            if (oFlags.ContainsKey("ui-hide")) return true;
            return false;
        }

        /// <summary>
        /// Builds an Exchange object from the given data. 
        /// Note that this method does not assign an ID to the Exchange; call EnsureID() if you want to assign an ID.
        /// </summary>
        /// <param name="bDeepCopy">Should objects (e.g. headers) be deepcopied?</param>
        /// <param name="rqh">Request headers</param>
        /// <param name="arrReqBody">Request Body bytes</param>
        /// <param name="rsp">Response headers</param>
        /// <param name="arrRespBody">Response Body bytes</param>
        /// <param name="ef">Exchange Flags</param>
        /// <returns>The new Exchange</returns>
        public static Exchange BuildFromData(bool bDeepCopy, HTTPRequestHeaders rqh, byte[] arrReqBody, HTTPResponseHeaders rph, byte[] arrRespBody, ExchangeFlags ef)
        {
            if (null == rqh)
            {
                (rqh = new HTTPRequestHeaders
                {
                    HTTPMethod = "GET",
                    HTTPVersion = "HTTP/1.1",
                    UriScheme = "http",
                    RequestPath = $"/{DateTime.Now.Ticks}"
                }).Add("Host", "localhost");
            }
            else
            {
                if (bDeepCopy) rqh = (HTTPRequestHeaders)rqh.Clone();
            }

            if (null == rph)
            {
                (rph = new HTTPResponseHeaders
                {
                    StatusCode = 200,
                    StatusText = "OK",
                    HTTPVersion = "HTTP/1.1"
                }).Add("Connection", "close");
            }
            else
            {
                if (bDeepCopy) rph = (HTTPResponseHeaders)rph.Clone();
            }

            if (null == arrReqBody)
            {
                arrReqBody = Array.Empty<byte>();
            }
            else
            {
                if (bDeepCopy) arrReqBody = arrReqBody.FastClone();
            }

            if (null == arrRespBody)
            {
                arrRespBody = Array.Empty<byte>();
            }
            else
            {
                if (bDeepCopy) arrRespBody = arrRespBody.FastClone();
            }

            Exchange exchBuilt = new Exchange(rqh, arrReqBody);
            exchBuilt.EnsureID();
            exchBuilt.SetBitFlag(ef);
            exchBuilt.ResponseHeaders = rph;
            exchBuilt._arrResponseBody = arrRespBody;
            exchBuilt.state = ExchangeState.Done;

            return exchBuilt;
        }

        public Exchange(HTTPRequestHeaders rqh, byte[] arrReqBody)
        {
            this.RequestHeaders = rqh; // CLONE?
            this._arrRequestBody = arrReqBody; // CLONE?
        }

        public string RequestMethod
        {
            get
            {
                return this.RequestHeaders.HTTPMethod;
            }
            set
            {
                // todo: if headers not present...
                this.RequestHeaders.HTTPMethod = value;
            }
        }

        /// <summary>
        /// Public (Legacy) API. Instruct Clearinet to ignore this exchange
        /// to the extent possible.
        /// </summary>
        public void Ignore()
        {
            SetBitFlag(ExchangeFlags.Ignored | ExchangeFlags.RequestStreamed | ExchangeFlags.ResponseStreamed
                        | ExchangeFlags.RequestBodyDropped | ExchangeFlags.ResponseBodyDropped);

            if (HTTPMethodIs("CONNECT"))
            {
                oFlags["x-no-decrypt"] = "CalledIgnore";
                oFlags["x-no-parse"] = "CalledIgnore";
            }
            else
            {
                // TODO: Is this redundant with the BitFlags?
                oFlags["log-drop-response-body"] = "CalledIgnore";
                oFlags["log-drop-request-body"] = "CalledIgnore";
            }
        }

        public bool isTunnel { get => HTTPMethodIs("CONNECT"); }

        public bool HTTPMethodIs(string sTestFor)
        {
            return this.RequestMethod.OICEquals(sTestFor);
        }
        internal bool HTTPMethodIs(params string[] sMethods)
        {
            return sMethods.Any(m => this.RequestMethod.OICEquals(m));
        }

        public bool WriteMetadataToStream(Stream strmMetadata)
        {
            try
            {
                using (XmlTextWriter oXML = new XmlTextWriter(strmMetadata, Encoding.UTF8))
                {
                    oXML.Formatting = Formatting.Indented;
                    oXML.WriteStartDocument();
                    oXML.WriteStartElement("Session");  // Legacy name for Exchange
                    oXML.WriteAttributeString("SID", this.id.ToString());
                    oXML.WriteAttributeString("BitFlags", $"{(uint)this.BitFlags:X}");

                    if (this.state == ExchangeState.Aborted)
                    {
                        oXML.WriteAttributeString("Aborted", "true");
                    }

                    oXML.WriteStartElement("SessionFlags");
                    foreach (var kvp in this.oFlags)
                    {
                        oXML.WriteStartElement("SessionFlag");
                        oXML.WriteAttributeString("N", kvp.Key);
                        oXML.WriteAttributeString("V", kvp.Value);
                        oXML.WriteEndElement();
                    }
                    oXML.WriteEndElement();     // End Flags

                    Timers?.WriteToSAZMetadata(oXML);

                    // TODO: Write CONNECT info after we support it.
                    /*if (__oTunnel != null)
                    {
                        oXML.WriteStartElement("TunnelInfo");
                        oXML.WriteAttributeString("BytesEgress", __oTunnel.IngressByteCount.ToString());
                        oXML.WriteAttributeString("BytesIngress", __oTunnel.EgressByteCount.ToString());
                        oXML.WriteEndElement();
                    }*/

                    // Write PipeInfo // TODO: This is pretty redundant with the BitFlags. Is there
                    // really an handler old enough that it wants it?
                    oXML.WriteStartElement("PipeInfo");

                    if (this.BitFlags.HasFlag(ExchangeFlags.ResponseStreamed))
                        oXML.WriteAttributeString("Streamed", "true");

                    if (this.BitFlags.HasFlag(ExchangeFlags.ClientPipeReused))
                        oXML.WriteAttributeString("CltReuse", "true");

                    if (this.BitFlags.HasFlag(ExchangeFlags.ServerPipeReused))
                        oXML.WriteAttributeString("Reused", "true");

                    if (this.BitFlags.HasFlag(ExchangeFlags.SentToGateway))
                        oXML.WriteAttributeString("Forwarded", "true");

                    oXML.WriteEndElement(); // </PipeInfo>

                    oXML.WriteEndElement(); // </Session>
                    oXML.WriteEndDocument();
                    oXML.Flush();
                    return true;
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Saving Exchange metadata failed");
                return false;
            }
        }

        internal byte[] FullResponseBytes()
        {
            MemoryStream ms = new MemoryStream();
            if (null != ResponseHeaders)
            {
                byte[] arrHeaders = ResponseHeaders.ToByteArray();
                ms.Write(arrHeaders, 0, arrHeaders.Length);
            }
            if (null != ResponseBody)
            {
                ms.Write(ResponseBody, 0, ResponseBody.Length);
            }
            return ms.ToArray();
        }

        internal byte[] FullRequestBytes()
        {
            MemoryStream ms = new MemoryStream();
            if (null != RequestHeaders)
            {
                byte[] arrHeaders = RequestHeaders.ToByteArray();
                ms.Write(arrHeaders, 0, arrHeaders.Length);
            }
            if (null != RequestBody)
            {
                ms.Write(RequestBody, 0, RequestBody.Length);
            }
            return ms.ToArray();
        }

        // TODO: Rewrite this to the WriteToStream() method in HTTPHeaders, and then call that for both request and response.
        internal void WriteTrafficToStream(Stream sTarget)
        {
            if (null != RequestHeaders)
            {
                byte[] arrHeaders = RequestHeaders.ToByteArray();
                sTarget.Write(arrHeaders, 0, arrHeaders.Length);
            }
            if (null != RequestBody)
            {
                sTarget.Write(RequestBody, 0, RequestBody.Length);
            }
            var arrSplitter = Encoding.ASCII.GetBytes("\r\n\r\n=============================================================\r\n\r\n");
            sTarget.Write(arrSplitter, 0, arrSplitter.Length);
            if (null != ResponseHeaders)
            {
                byte[] arrHeaders = ResponseHeaders.ToByteArray();
                sTarget.Write(arrHeaders, 0, arrHeaders.Length);
            }
            if (null != ResponseBody)
            {
                sTarget.Write(ResponseBody, 0, ResponseBody.Length);
            }
        }

        internal string DescribeRequestBodyForAI()
        {
            if (!RequestBody.HasData()) return "(No request body.)";
            var arrBody = GetRequestBodyAsDecodedBytes();
            if (RequestBody.Length < 512)
            {
                return $"(Request body is the base64-decoding of {Encoding.UTF8.GetString(arrBody)}.)";
            }
            else
            {
                string sBase64 = Convert.ToBase64String(arrBody, 0, 256, Base64FormattingOptions.InsertLineBreaks);
                return $"(Request body starts with the base64-decoding of {sBase64}...)";
            }
        }

        internal string DescribeResponseBodyForAI()
        {
            if (!ResponseBody.HasData()) return "(No response body.)";
            var arrBody = GetResponseBodyAsDecodedBytes();
            if (ResponseBody.Length < 512)
            {
                return $"(Response body is the base64-decoding of {Encoding.UTF8.GetString(arrBody)}.)";
            }
            else
            {
                string sBase64 = Convert.ToBase64String(arrBody, 0, 256, Base64FormattingOptions.InsertLineBreaks);
                return $"(Response body starts with the base64-decoding of {sBase64}...)";
            }

        }
    }

}
