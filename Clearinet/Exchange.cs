using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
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

        // Serializes state transitions and pause bookkeeping across transport, UI, and script threads.
        // Monitor locks are reentrant, so callbacks can change state while a transition is being processed.
        private readonly object _stateLock = new object();

        // Non-null only at a manual breakpoint. Completing this task releases asynchronous transport
        // waiters without dedicating a thread to the pause. Each breakpoint gets its own signal.
        private TaskCompletionSource<bool> _pauseCompletion;

        // Prevents repeated Resume calls from queuing multiple workers for the same breakpoint.
        private bool _resumeQueued;

        // The capture engine drives network I/O and marks completion after sending the response.
        // Such exchanges must not also launch the legacy HttpClientBridge state-machine path.
        internal bool IsCaptureEngineOwned { get; set; }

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

        // TODO: Not sure I want it like this, but since I don't yet support upstream proxies, it doesn't matter yet.
        public bool bypassGateway
        {
            get => oFlags.ContainsKey("net-bypassgateway");
            set => oFlags["net-bypassgateway"] = "1";
        }

        // LEGACY API: SyntacticSugar, was "uriContains" in Fiddler.
        public bool uriContains(string s) => urlContains(s);
        public bool urlContains(string s) => fullUrl.OICContains(s);

        public int utilFindInRequest(string sFind, bool bIgnoreCase)
        {
            string body = Parser.GetEntityBodyAsString(RequestHeaders, RequestBody);
            StringComparison comparison = bIgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return body.IndexOf(sFind, comparison);
        }

        public int utilFindInResponse(string sFind, bool bIgnoreCase)
        {
            string body = Parser.GetEntityBodyAsString(ResponseHeaders, ResponseBody);
            StringComparison comparison = bIgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            return body.IndexOf(sFind, comparison);
        }

        public bool utilReplaceInRequest(string sFrom, string sTo)
        {
            string body = Parser.GetEntityBodyAsString(RequestHeaders, RequestBody);
            if (body.IndexOf(sFrom, StringComparison.Ordinal) < 0) return false;

            string replaced = body.Replace(sFrom, sTo);
            if (!String.Equals(body, replaced, StringComparison.Ordinal)) SetRequestBody(Parser.GetEntityBodyBytes(replaced, RequestHeaders, RequestBody));
            return true;
        }

        public bool utilReplaceInResponse(string sFrom, string sTo)
        {
            string body = Parser.GetEntityBodyAsString(ResponseHeaders, ResponseBody);
            if (body.IndexOf(sFrom, StringComparison.Ordinal) < 0) return false;

            string replaced = body.Replace(sFrom, sTo);
            if (!String.Equals(body, replaced, StringComparison.Ordinal)) SetResponseBody(Parser.GetEntityBodyBytes(replaced, ResponseHeaders, ResponseBody));
            return true;
        }

        public bool utilReplaceOnceInResponse(string sFrom, string sTo, bool bIgnoreCase)
        {
            if (sFrom == null) throw new ArgumentNullException(nameof(sFrom));
            if (sFrom.Length == 0) throw new ArgumentException("The value cannot be empty.", nameof(sFrom));

            string body = Parser.GetEntityBodyAsString(ResponseHeaders, ResponseBody);
            StringComparison comparison = bIgnoreCase ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            int index = body.IndexOf(sFrom, comparison);
            if (index < 0) return false;
            if (sTo == null) throw new ArgumentNullException(nameof(sTo));

            string replaced = body.Substring(0, index) + sTo + body.Substring(index + sFrom.Length);
            if (!String.Equals(body, replaced, StringComparison.Ordinal)) SetResponseBody(Parser.GetEntityBodyBytes(replaced, ResponseHeaders, ResponseBody));
            return true;
        }

        public bool utilReplaceRegexInResponse(string sFromRegEx, string sToExpression)
        {
            string body = Parser.GetEntityBodyAsString(ResponseHeaders, ResponseBody);
            Regex regex = new Regex(sFromRegEx);
            if (!regex.IsMatch(body)) return false;

            string replaced = regex.Replace(body, sToExpression);
            if (!String.Equals(body, replaced, StringComparison.Ordinal)) SetResponseBody(Parser.GetEntityBodyBytes(replaced, ResponseHeaders, ResponseBody));
            return true;
        }

        public void utilCreateResponseAndBypassServer()
        {
            utilSetResponseBody(string.Empty);
            state = ExchangeState.AutoTamperResponseBefore;
        }

        public void utilSetRequestBody(string sBody)
        {
            SetRequestBody(Parser.GetEntityBodyBytes(sBody, RequestHeaders, RequestBody));
        }

        private void SetRequestBody(byte[] body)
        {
            RequestBody = body;
            if (null == RequestHeaders) RequestHeaders = new HTTPRequestHeaders();
            RequestHeaders["Content-Length"] = $"{RequestBody.Length}";
            RequestHeaders.Remove("Transfer-Encoding");
        }

        public void utilSetResponseBody(string sBody)
        {
            SetResponseBody(Parser.GetEntityBodyBytes(sBody, ResponseHeaders, ResponseBody));
        }

        private void SetResponseBody(byte[] body)
        {
            ResponseBody = body;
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
                RequestBody = Parser.DecodeBodyFromHeaders(RequestHeaders, RequestBody);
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
                ResponseBody = Parser.DecodeBodyFromHeaders(ResponseHeaders, ResponseBody);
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

        // For silly historical reasons, this is the schemeless-url.
        // TODO: Add a convenience handler that tries to create a DotNet URL object from the string?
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

        // TODO: Probably should be internal?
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
            // TODO: Kill everything, including RST'ing any pipes that might be in a bad state.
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
            get { lock (_stateLock) return _state; }
            set { lock (_stateLock) SetState(value); }
        }

        // Runs a state transition and its callbacks while _stateLock is held. Publish any new pause
        // before notifying subscribers, since a subscriber may immediately call Resume or change state.
        private void SetState(ExchangeState value)
        {
            ExchangeState statePrior = _state;
            if (statePrior == value && (_pauseCompletion != null || value >= ExchangeState.Done)) return;

            TaskCompletionSource<bool> previousPause = _pauseCompletion;
            _state = value;
            _resumeQueued = false;
            // Do not run transport continuations inline inside this transition or its callbacks.
            _pauseCompletion = value == ExchangeState.HandTamperRequest || value == ExchangeState.HandTamperResponse
                ? new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously)
                : null;
            previousPause?.TrySetResult(true);
            if (previousPause != null)
            {
                CApp.UIInvokeAsync(() =>
                {
                    if (CApp.UI.GetFirstSelectedExchange() == this) CApp.UI.actUpdateInspector(true, true);
                });
            }

            if (CApp.isTracing)
            {
                Trace.WriteLine($">>> Exchange #{_id} moved from {statePrior} to {_state}");
            }
            OnStateChanged?.Invoke(this, new StateChangeEventArgs(statePrior, _state));

            // State-change subscribers may redirect processing or enter a breakpoint.
            if (_state != value)
            {
                CApp.UIInvokeAsync(() => CApp.UI.UpdateViewItem(this));
                return;
            }

            switch (_state)
            {
                case ExchangeState.AutoTamperRequestBefore:
                    Timers.ClientDoneRequest = DateTime.Now;

                    CApp.oEncore?.EvaluateRules(this);
                    CApp.oExtensions.CallAutoTamperRequestBefore(this);
                    CApp.UIInvokeAsync(() =>
                    {
                        CApp.UI.UpdateViewItem(this);
                    });

                    if (_state == value)
                    {
                        state = oFlags.ContainsKey("x-breakrequest")
                            ? ExchangeState.HandTamperRequest : ExchangeState.AutoTamperRequestAfter;
                    }
                    break;

                case ExchangeState.HandTamperRequest:
                case ExchangeState.HandTamperResponse:
                    CApp.UIInvokeAsync(() =>
                    {
                        CApp.UI.actFlashWindow();
                        CApp.UI.UpdateViewItem(this);
                        if (CApp.UI.GetFirstSelectedExchange() == this) CApp.UI.actUpdateInspector(true, true);
                    });
                    break;

                case ExchangeState.AutoTamperRequestAfter:
                    if (null != this["X-ReplyWithFile"])
                    {
                        doReplaceResponseWithFile();
                    }

                    if (_state == value) ++state;
                    break;

                case ExchangeState.SendingRequest:
                    if (IsCaptureEngineOwned) break;
                    Task.Run(async () =>
                    {
                        // HttpClientBridge is only available as an alternate transport for debugging/experimentation.
                        if (this.isFlagSet(ExchangeFlags.RequestGeneratedByClearinet)
                            || CApp.Prefs.GetBoolPref("proxy.ephemeral.use_httpclientbridge_transport"))
                        {
                            await new HTTPClientBridge().SendAndReceiveRawAsync(this);
                        }
                    });
                    break;

                case ExchangeState.ReadingResponseHeaders:
                    if (this.bHasResponse) ++state;
                    break;

                case ExchangeState.ReadingResponseBody:
                    Debug.Assert(this.bHasResponse, "ReadingResponseBody state should only be entered if we have response headers.");

                    if (CApp.Prefs.GetBoolPref("proxy.auto_stream_media", true) &&
                        Utilities.MediaTypeShouldStream(this.MediaType))
                    {
                        bBufferResponse = false;
                    }
                    CApp.oExtensions.CallPeekAtResponseHeaders(this);
                    break;

                case ExchangeState.AutoTamperResponseBefore:
                    Timers.ServerDoneResponse = DateTime.Now;

                    if (null != this["X-ReplyWithFile"])
                    {
                        doReplaceResponseWithFile();
                        if (_state != value) break;
                    }
                    CApp.oExtensions.CallAutoTamperResponseBefore(this);

                    CApp.UIInvokeAsync(() =>
                    {
                        CApp.UI.UpdateViewItem(this);
                    });
                    if (_state == value)
                    {
                        state = oFlags.ContainsKey("x-breakresponse")
                            ? ExchangeState.HandTamperResponse : ExchangeState.AutoTamperResponseAfter;
                    }
                    break;

                case ExchangeState.AutoTamperResponseAfter:
                    CApp.oExtensions.CallAutoTamperResponseAfter(this);

                    CApp.UIInvokeAsync(() =>
                    {
                        CApp.UI.UpdateViewItem(this);
                    });
                    if (_state == value) ++state;
                    break;

                case ExchangeState.SendingResponse:
                    if (!IsCaptureEngineOwned)
                    {
                        ++state;
                        Timers.ClientBeginResponse = DateTime.Now;
                    }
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

        /// <summary>
        /// Queues continuation past the current manual request or response breakpoint on the thread pool.
        /// Returns without waiting for processing; does nothing if not paused or resumption is already queued.
        /// </summary>
        /// <remarks>
        /// Commit inspector edits and set or clear any response-breakpoint flag before calling this method.
        /// State callbacks run on the worker, and asynchronous transport waiters continue once the pause ends.
        /// </remarks>
        public void Resume()
        {
            /* TODO: I think this AI code is mostly all wrong. This method should just queue a worker to advance the
             * state machine, and the state machine should call the appropriate commit methods.
             * 
             *  if (x.state == ExchangeState.HandTamperRequest) commitAnyRequestChanges(sender, new CancelEventArgs());
             *   else if (x.state == ExchangeState.HandTamperResponse) commitAnyResponseChanges(sender, new CancelEventArgs());
             *
            */
            lock (_stateLock)
            {
                if (_pauseCompletion == null || _resumeQueued) return;
                _resumeQueued = true;
                TaskCompletionSource<bool> pause = _pauseCompletion;
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        lock (_stateLock)
                        {
                            // A queued worker must not resume a newer breakpoint or an aborted exchange.
                            if (_pauseCompletion == pause) state = _state + 1;
                        }
                    }
                    catch (Exception ex)
                    {
                        Abort();
                        CApp.ReportException(ex, "Resuming Exchange failed");
                    }
                });
            }
        }

        /// <summary>
        /// Used by transports before continuing I/O to await the end of any manual breakpoint without
        /// blocking a thread. Returns immediately when not paused; aborts and throws if canceled or aborted.
        /// </summary>
        /// <param name="token">Cancels the wait and aborts the exchange, such as when capture stops.</param>
        internal async Task WaitForResumeAsync(CancellationToken token)
        {
            // Race cancellation against the pause without canceling the shared signal used by other waiters.
            var cancellation = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            try
            {
                using (token.Register(() => cancellation.TrySetCanceled()))
                {
                    while (true)
                    {
                        Task pause;
                        lock (_stateLock)
                        {
                            token.ThrowIfCancellationRequested();
                            if (_state == ExchangeState.Aborted) throw new OperationCanceledException("The exchange was aborted.");
                            pause = _pauseCompletion?.Task;
                        }
                        if (pause == null) return;
                        Task completed = await Task.WhenAny(pause, cancellation.Task).ConfigureAwait(false);
                        await completed.ConfigureAwait(false);
                        // Resumption callbacks may enter another breakpoint; recheck before releasing the transport.
                    }
                }
            }
            catch (OperationCanceledException)
            {
                Abort();
                throw;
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

                BitFlags |= ExchangeFlags.ResponseGeneratedByClearinet;
                oFlags.TryRemove("x-replywithfile", out _);
                state = ExchangeState.AutoTamperResponseBefore;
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
            byte[] decompressed = Parser.DecodeBodyFromHeaders(RequestHeaders, RequestBody);
            return Parser.GetEntityBodyAsString(RequestHeaders, decompressed);
        }
        public string GetResponseBodyAsString()
        {
            byte[] decompressed = Parser.DecodeBodyFromHeaders(ResponseHeaders, ResponseBody);
            return Parser.GetEntityBodyAsString(ResponseHeaders, decompressed);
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
            return Parser.DecodeBodyFromHeaders(RequestHeaders, RequestBody);
        }
        public byte[] GetResponseBodyAsDecodedBytes()
        {
            return Parser.DecodeBodyFromHeaders(ResponseHeaders, ResponseBody);
        }

        internal static readonly Dictionary<string, Func<Exchange, string>> SimpleGetters =
     new Dictionary<string, Func<Exchange, string>>(StringComparer.OrdinalIgnoreCase)
     {
         ["RequestSize"] = x => (x.RequestHeaders.ToByteArray(true).Length + (x.RequestBody?.Length ?? 0)).ToString("N0"),
         ["RequestBodySize"] = x => x.RequestBody.HasData() ? x.RequestBody.Length.ToString("N0") : "0"
     };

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
            this._state = ExchangeState.Done;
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
