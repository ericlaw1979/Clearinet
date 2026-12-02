using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace Clearinet
{
    public static class Parser
    {
        /// <summary>
        /// Uses the Content-Type charset, otherwise a Unicode preamble, otherwise UTF-8.
        /// Invalid Content-Type values and unsupported charsets are ignored.
        /// </summary>
        public static Encoding getEntityBodyEncoding(HTTPHeaders headers, byte[] body)
        {
            string contentType = headers?["Content-Type"];
            if (System.Net.Http.Headers.MediaTypeHeaderValue.TryParse(contentType, out var mediaType))
            {
                string charset = mediaType.CharSet?.Trim('"').Trim();
                if (charset.HasText())
                {
                    try
                    {
                        return Encoding.GetEncoding(charset);
                    }
                    catch (ArgumentException)
                    {
                        // Invalid charset names must not prevent preamble detection.
                    }
                    catch (NotSupportedException)
                    {
                        // A recognized charset may be unavailable on this system.
                    }
                }
            }

            // UTF-32 must precede UTF-16 because their little-endian preambles overlap.
            foreach (Encoding encoding in new[] { Encoding.UTF32, Encoding.BigEndianUnicode, Encoding.Unicode, Encoding.UTF8 })
            {
                // If the body starts with an encoding's preamble, use it.
                if (GetEntityBodyPreambleLength(encoding, body) > 0) return encoding;
            }
            return Encoding.UTF8;
        }

        /// <summary>
        /// Return the length of the preamble (aka Byte order marker) if the body starts with that preamble.
        /// </summary>
        /// <returns>0 if the preamble is not present, otherwise, the length of the preamble.</returns>
        internal static int GetEntityBodyPreambleLength(Encoding encoding, byte[] body)
        {
            byte[] preamble = encoding.GetPreamble();
            if (body == null || body.Length < preamble.Length) return 0;
            for (int i = 0; i < preamble.Length; ++i)
            {
                if (body[i] != preamble[i]) return 0;
            }
            return preamble.Length;
        }

        internal static bool ParseHeaderLines(HTTPHeaders headers, string[] arrHeaderLines, int iStartFrom, ref string sErrors)
        {
            bool bResult = true;
            int ixToken, ixHeader;
            ixHeader = iStartFrom;
            HTTPHeaderItem oNewHeader = null;

            while (ixHeader < arrHeaderLines.Length)
            {
                ixToken = arrHeaderLines[ixHeader].IndexOf(':');
                if (ixToken == 0)
                {
                    if ((headers.HTTPVersion == "HTTP/2"))
                        // HTTP/2 allows pseudo-headers like ":method" and ":path" which don't
                        // have a colon separating name and value.
                        ixToken = 1 + arrHeaderLines[ixHeader].Substring(1).IndexOf(':');
                }

                // Per RFC2616, name must be at least one character, but value can be empty.
                if (ixToken > 0)
                {
                    oNewHeader = headers.Add(
                        arrHeaderLines[ixHeader].Substring(0, ixToken),
                        arrHeaderLines[ixHeader].Substring(ixToken + 1).TrimStart(new[] { ' ', '\t' }));

                    // hack. Tracked as Issue #20, fixes #76 for now.
                    if (oNewHeader.Name == ":authority")
                    {
                        headers.Add("host", oNewHeader.Value);
                    }
                }
                else
                {
                    if (0 == ixToken)
                    {
                        bResult = false;
                        oNewHeader = null;
                        sErrors += String.Format("Header missing name #{0}, {1}\n", 1 + ixHeader - iStartFrom, arrHeaderLines[ixHeader]);
                    }
                    else
                    {
                        if (!arrHeaderLines[ixHeader].HasText())
                        {
                            Debug.Assert(false, "The caller gave us a blank line.");
                            break; // Blank line is end of headers
                        }
                        bResult = false;
                        oNewHeader = headers.Add(arrHeaderLines[ixHeader], string.Empty);

                        sErrors += String.Format("Header missing colon #{0}, {1}\n", 1 + ixHeader - iStartFrom, arrHeaderLines[ixHeader]);
                    }
                }

                ixHeader++;

                // Lines starting with whitespace are a continuation of the value of the previous header.
                bool bIsContinuation = ((null != oNewHeader) && (ixHeader < arrHeaderLines.Length) &&
                                        arrHeaderLines[ixHeader].HasLeadingWhitespace());
                while (bIsContinuation)
                {
                    CApp.Log.Log("[Warning] HTTPHeader value was folded. Not all clients handle folded headers.");
                    oNewHeader.Value = (oNewHeader.Value + " " + arrHeaderLines[ixHeader].TrimStart(' ', '\t'));
                    ixHeader++;
                    bIsContinuation = ((ixHeader < arrHeaderLines.Length) && arrHeaderLines[ixHeader].HasLeadingWhitespace());
                }

            }
            return bResult;
        }

        public enum HeadersEndedWith
        {
            Unknown,
            /// <summary>
            /// Headers ended with \r\n\r\n (Standards-Compliant).
            /// </summary>
            CRLFCRLF,
            /// <summary>
            /// Headers ended with \n\r\n (Compat).
            /// </summary>
            LFCRLF,
            /// <summary>
            /// Headers ended with \n\n (Compat).
            /// </summary>
            LFLF,
            /// <summary>
            /// The end of the array was reached without finding the headers' end.
            /// </summary>
            EOF,
            /// <summary>
            /// The failsafe threshold was reached without finding the headers' end.
            /// </summary>
            Oversized
        }

        public static (int ixBody, HeadersEndedWith hew) FindHTTPBodyStart(byte[] byteEntireMessage, int ixStopLookingAfter = 64 * 1024)
        {
            // Scan byteEntireMessage to find where the HTTP Headers end and the body begins, returning the index
            // of thefirst byte of the body, and an enum that describes how the headers ended,
            // choices being CRLFCRLF, LFCRLF or LFLF.
            int ixBody = -1;
            HeadersEndedWith hew = HeadersEndedWith.Unknown;
            for (int i = 0; i < byteEntireMessage.Length && i < ixStopLookingAfter; ++i)
            {
                if (byteEntireMessage[i] == '\n')
                {
                    if (i > 0 && byteEntireMessage[i - 1] == '\r')
                    {
                        // Found CRLF
                        if (i > 1 && byteEntireMessage[i - 2] == '\n')
                        {
                            // Found CRLFCRLF
                            ixBody = i + 1;
                            hew = HeadersEndedWith.CRLFCRLF;
                            break;
                        }
                    }
                    else
                    {
                        // Found LF
                        if (i > 0 && byteEntireMessage[i - 1] == '\n')
                        {
                            // Found LFLF
                            ixBody = i + 1;
                            hew = HeadersEndedWith.LFLF;
                            break;
                        }
                        else if (i > 0 && byteEntireMessage[i - 1] == '\r')
                        {
                            // Found LFCRLF
                            ixBody = i + 1;
                            hew = HeadersEndedWith.LFCRLF;
                            break;
                        }
                    }
                }
            }

            if (ixBody == -1)
            {
                hew = (byteEntireMessage.Length > ixStopLookingAfter) ? HeadersEndedWith.Oversized : HeadersEndedWith.EOF;
                ixBody = byteEntireMessage.Length; // Treat everything as headers if we didn't find the end of headers.
            }

            return (ixBody, hew);
        }

        public static void CrackHost(string sHost, out string sHostname, ref int iPort)
        {
            // Port is after the final colon unless the colon is inside IPv6-literal [brackets]
            int ixColon = sHost.LastIndexOf(':');
            if ((ixColon < 0) || (ixColon < sHost.LastIndexOf(']')))
            {
                // Easy case: http://example/
                sHostname = sHost;
            }
            else
            {
                // Harder cases: http://example:1234/ or http://[::1]:8888/
                if (!int.TryParse(sHost.Substring(1 + ixColon), NumberStyles.Integer, NumberFormatInfo.InvariantInfo, out iPort))
                {
                    // Non-integer, it's not legal.
                    Debug.Assert(false, "Malformed Port in host");
                    iPort = 0;
                }
                sHostname = sHost.Substring(0, ixColon);
                if ((iPort > 65535) || (iPort < 1))
                {
                    Debug.Assert(false, "Illegal port value");
                    iPort = 0;
                }
            }

            // Strip IPv6 Literal brackets.
            if (sHostname.StartsWith("[") && sHostname.EndsWith("]"))
            {
                sHostname = sHostname.Substring(1, sHostname.Length - 2);
            }
        }

        public static (string headers, byte[] body) CrackHttpMessage(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));

            using (var ms = new MemoryStream())
            {
                int b;
                int state = 0;

                // Read character by character until we match a blank line ending.
                while ((b = stream.ReadByte()) != -1)
                {
                    ms.WriteByte((byte)b);

                    // Recognize CRLFCRLF, LFCRLF, and LF LF header terminators.  (TODO: Track HTTP Parse Warning/Error for non-standard terminators.)
                    if (state == 0 && b == '\r') state = 1;
                    else if ((state == 0 || state == 1) && b == '\n') state = 2;
                    else if (state == 2 && b == '\r') state = 3;
                    else if (state == 2 && b == '\n') state = 4;
                    else if (state == 3 && b == '\n') state = 4; // Header terminator matched
                    else state = (b == '\r') ? 1 : 0;

                    if (state == 4) break;
                }

                byte[] headerBytes = ms.ToArray();
                string headers = CONFIG.encodingOfHeaders.GetString(headerBytes);

                // Read the remainder of the stream into the body array
                byte[] body;
                if (stream is MemoryStream remainingMs)
                {
                    // Optimization if underlying stream supports buffer reading directly
                    int remainingLength = (int)(remainingMs.Length - remainingMs.Position);
                    body = new byte[remainingLength];
                    remainingMs.Read(body, 0, remainingLength);
                }
                else
                {
                    using (var bodyMs = new MemoryStream())
                    {
                        stream.CopyTo(bodyMs);
                        body = bodyMs.ToArray();
                    }
                }

                return (headers, body);
            }
        }

        // Parse Request Line (e.g., "GET /index.html HTTP/1.1")
        public static (string method, string path, string version, string sorigin) ParseRequestLine(string requestLine)
        {
            if (string.IsNullOrWhiteSpace(requestLine))
            {
                throw new FormatException("Invalid HTTP request: missing request line.");
            }
            // Split the request line into parts
            string[] parts = requestLine.Split(new[] { ' ' }, 3, StringSplitOptions.None);
            if (parts.Length < 3)
            {
                throw new FormatException($"Malformed HTTP request line: '{requestLine}'");
            }
            string method = parts[0];
            string path = parts[1];
            string version = parts[2];
            // Extract the origin from the path if present (e.g., "http://example.com/path")
            string sorigin = null;

            // Make the path relative.
            // For non-CONNECT requests, check whether the origin was present
            // in the request line. It typically *will* be if the client knows
            // that it's talking to a proxy. But there are both capture and load
            // scenarios where the request path starts with /whatever.html
            if (!method.OICEquals("CONNECT"))
            {
                if (!path.StartsWith("/") && path.Contains(":"))
                {
                    if (path.OICStartsWith("data:"))
                    {
                        sorigin = "data:";
                        path = path.Substring(5); // Strip off the "data:" prefix
                    }
                    else
                    {
                        // https://server.com/path?query 
                        int ixDelimiter = path.IndexOf(':');
                        if (ixDelimiter < (path.Length - 1) && path[ixDelimiter + 1] == '/') ixDelimiter++;
                        if (ixDelimiter < (path.Length - 1) && path[ixDelimiter + 1] == '/') ixDelimiter++;
                        ixDelimiter = path.IndexOf('/', ixDelimiter + 1);
                        if (ixDelimiter > 0)
                        {
                            sorigin = path.Substring(0, ixDelimiter);
                            path = path.Substring(ixDelimiter);
                        }
                        else
                        {   // TODO: HTTP Protocol violation, empty request path (e.g. "http://missingtrailingslash.com")
                            sorigin = path;
                            path = "/";
                        }
                    }
                }
            }
            return (method, path, version, sorigin);
        }

        public static (string method, string path, string version, string[] headers, string sorigin) ParseRequestHeaders(string headerString)
        {
            using (var reader = new StringReader(headerString))
            {
                string requestLine = reader.ReadLine();
                var (method, path, version, sorigin) = ParseRequestLine(requestLine);

                // Parse remaining header lines
                var headerList = new List<string>();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    headerList.Add(line);
                }
                // Strip the trailing one if empty. TODO: do we really need this?
                if (headerList.Count > 0)
                {
                    if (!headerList[headerList.Count - 1].HasText())
                    {
                        headerList.RemoveAt(headerList.Count - 1);
                    }
                }

                return (method, path, version, headerList.ToArray(), sorigin);
            }
        }

        public static (string version, int statusCode, string statusText, string[] headers) ParseResponseHeaders(string headerString)
        {
            using (var reader = new StringReader(headerString))
            {
                string statusLine = reader.ReadLine();
                var (version, statusCode, statusText) = ParseResponseLine(statusLine);

                // Parse remaining header lines
                var headerList = new List<string>();
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    headerList.Add(line);
                }
                // Strip the trailing one.
                if (headerList.Count > 0) headerList.RemoveAt(headerList.Count - 1);

                return (version, statusCode, statusText, headerList.ToArray());
            }
        }

        public static (string version, int statusCode, string statusText) ParseResponseLine(string statusLine)
        {
            if (string.IsNullOrWhiteSpace(statusLine))
            {
                throw new FormatException("Invalid HTTP response: missing status line.\n" + statusLine);
            }

            // Parse Status Line (e.g., "HTTP/1.1 200 OK" or "HTTP/1.1 404 Not Found")
            // Split into maximum 3 parts: Version, StatusCode, ReasonPhrase
            string[] statusParts = statusLine.Split(new[] { ' ' }, 3, StringSplitOptions.None);
            if (statusParts.Length < 2)
            {
                throw new FormatException($"Malformed HTTP status line: '{statusLine}'");
            }

            string version = statusParts[0];

            if (!int.TryParse(statusParts[1], out int statusCode))
            {
                throw new FormatException($"Invalid HTTP status code: '{statusParts[1]}'");
            }

            // Reason phrase can be empty in HTTP/2 or H3 or custom responses
            string statusText = statusParts.Length > 2 ? statusParts[2] : string.Empty;

            return (version, statusCode, statusText);
        }

        internal static string GetEntityBodyAsString(HTTPHeaders headers, byte[] body)
        {
            body = body ?? Array.Empty<byte>();
            Encoding encoding = Parser.getEntityBodyEncoding(headers, body);
            int preambleLength = Parser.GetEntityBodyPreambleLength(encoding, body);
            return encoding.GetString(body, preambleLength, body.Length - preambleLength);
        }

        internal static byte[] GetEntityBodyBytes(string text, HTTPHeaders headers, byte[] originalBody)
        {
            Encoding encoding = Parser.getEntityBodyEncoding(headers, originalBody);
            byte[] body = encoding.GetBytes(text);
            return Parser.GetEntityBodyPreambleLength(encoding, originalBody) > 0 ? encoding.GetPreamble().Append(body) : body;
        }

        public static HTTPRequestHeaders ParseRequest(string sRequest)
        {
            var (method, path, version, headerList, origin) = Parser.ParseRequestHeaders(sRequest);
            HTTPRequestHeaders rqh = new HTTPRequestHeaders(path, headerList)
            {
                HTTPVersion = version,
                HTTPMethod = method
            };
            if ((origin != null) && origin.Contains(":"))
            {
                rqh.UriScheme = origin.TrimAfter(":");
            }
            return rqh;
        }
        public static HTTPResponseHeaders ParseResponse(string sResponse)
        {
            var (version, statusCode, statusText, headerList) = Parser.ParseResponseHeaders(sResponse);
            HTTPResponseHeaders resph = new HTTPResponseHeaders(statusCode, statusText, headerList)
            {
                HTTPVersion = version
            };
            return resph;
        }

        public static byte[] DecodeBodyFromHeaders(in HTTPHeaders headers, in byte[] bodyBytes)
        {
            byte[] decoded = bodyBytes ?? Array.Empty<byte>();
            if (headers == null || !decoded.HasData()) return decoded;

            List<string> transferEncodings = GetEncodingTokens(headers, "Transfer-Encoding");
            for (int i = transferEncodings.Count - 1; i >= 0 && decoded.HasData(); --i)
            {
                decoded = DecodeTransferEncoding(transferEncodings[i], decoded);
            }

            List<string> contentEncodings = GetEncodingTokens(headers, "Content-Encoding");
            for (int i = contentEncodings.Count - 1; i >= 0 && decoded.HasData(); --i)
            {
                decoded = DecodeContentEncoding(contentEncodings[i], decoded);
            }

            return decoded;
        }

        private static List<string> GetEncodingTokens(HTTPHeaders headers, string headerName)
        {
            var tokens = new List<string>();
            if (headers is IEnumerable<HTTPHeaderItem> allHeaders)
            {
                foreach (var header in allHeaders)
                {
                    if (!header.Name.OICEquals(headerName)) continue;
                    AddEncodingTokens(tokens, header.Value);
                }
            }
            else
            {
                AddEncodingTokens(tokens, headers[headerName]);
            }
            return tokens;
        }

        private static void AddEncodingTokens(List<string> tokens, string headerValue)
        {
            if (string.IsNullOrWhiteSpace(headerValue)) return;

            string[] parts = headerValue.Split(',');
            for (int i = 0; i < parts.Length; ++i)
            {
                string token = parts[i]?.Trim();
                if (string.IsNullOrEmpty(token)) continue;

                int parameterDelimiter = token.IndexOf(';');
                if (parameterDelimiter >= 0)
                {
                    token = token.Substring(0, parameterDelimiter).Trim();
                }

                if (!string.IsNullOrEmpty(token)) tokens.Add(token);
            }
        }

        private static byte[] DecodeTransferEncoding(string encoding, byte[] input)
        {
            switch (encoding.ToLowerInvariant())
            {
                case "identity":
                    return input;
                case "chunked":
                    return DecodeChunkedBody(input);
                case "gzip":
                    return Utilities.GzipExpand(input);
                case "deflate":
                    return Utilities.DeflaterExpand(input, true);
                case "br":
                    return Utilities.BrotliExpand(input);
                case "zstd":
                    return Utilities.Zstdexpand(input);
                default:
                    throw new InvalidDataException($"Unsupported Transfer-Encoding token '{encoding}'.");
            }
        }

        private static byte[] DecodeContentEncoding(string encoding, byte[] input)
        {
            switch (encoding.ToLowerInvariant())
            {
                case "identity":
                    return input;
                case "gzip":
                    return Utilities.GzipExpand(input);
                case "deflate":
                    return Utilities.DeflaterExpand(input, true);
                case "br":
                    return Utilities.BrotliExpand(input);
                case "zstd":
                    return Utilities.Zstdexpand(input);
                default:
                    throw new InvalidDataException($"Unsupported Content-Encoding token '{encoding}'.");
            }
        }

        private static byte[] DecodeChunkedBody(byte[] chunkedBody)
        {
            if (!chunkedBody.HasData()) return Array.Empty<byte>();

            using (var input = new MemoryStream(chunkedBody, writable: false))
            using (var output = new MemoryStream(chunkedBody.Length))
            {
                while (true)
                {
                    string chunkSizeLine = ReadHttpLine(input) ?? throw new InvalidDataException("Chunked body ended before a terminating chunk was found.");
                    int extensionDelimiter = chunkSizeLine.IndexOf(';');
                    if (extensionDelimiter >= 0)
                    {
                        chunkSizeLine = chunkSizeLine.Substring(0, extensionDelimiter);
                    }

                    chunkSizeLine = chunkSizeLine.Trim();
                    if (!int.TryParse(chunkSizeLine, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int chunkSize))
                    {
                        throw new InvalidDataException($"Invalid chunk size line '{chunkSizeLine}'.");
                    }

                    if (chunkSize == 0)
                    {
                        SkipChunkTrailers(input);
                        break;
                    }

                    CopyChunkData(input, output, chunkSize);
                    VerifyChunkTerminator(input);
                }

                return output.ToArray();
            }
        }
        private static string ReadHttpLine(Stream input)
        {
            var lineBuilder = new StringBuilder();
            while (true)
            {
                int next = input.ReadByte();
                if (next < 0)
                {
                    return lineBuilder.Length == 0 ? null : lineBuilder.ToString();
                }

                if (next == '\n') return lineBuilder.ToString();
                if (next == '\r')
                {
                    int afterCr = input.ReadByte();
                    if (afterCr < 0 || afterCr == '\n') return lineBuilder.ToString();
                    lineBuilder.Append((char)next);
                    lineBuilder.Append((char)afterCr);
                    continue;
                }

                lineBuilder.Append((char)next);
            }
        }

        private static void SkipChunkTrailers(Stream input)
        {
            while (true)
            {
                string trailer = ReadHttpLine(input);
                if (string.IsNullOrEmpty(trailer)) return;
            }
        }

        private static void CopyChunkData(Stream input, Stream output, int chunkSize)
        {
            int remaining = chunkSize;
            byte[] buffer = new byte[Math.Min(chunkSize, 8192)];
            while (remaining > 0)
            {
                int bytesRead = input.Read(buffer, 0, Math.Min(buffer.Length, remaining));
                if (bytesRead <= 0)
                {
                    throw new InvalidDataException("Chunk data ended before the declared chunk size was reached.");
                }

                output.Write(buffer, 0, bytesRead);
                remaining -= bytesRead;
            }
        }

        private static void VerifyChunkTerminator(Stream input)
        {
            int first = input.ReadByte();
            if (first == '\r')
            {
                int second = input.ReadByte();
                if (second == '\n') return;
                throw new InvalidDataException("Chunk data was not followed by a CRLF terminator.");
            }

            if (first == '\n') return;
            throw new InvalidDataException("Chunk data was not followed by a line terminator.");
        }
    }
}
