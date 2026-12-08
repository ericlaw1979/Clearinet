using System;
using System.Collections.Generic;

namespace Clearinet
{
    // This class has methods that return information computed from a single Exchange object. These are used to populate columns in the ELV.
    internal static class ExchangeCalculators
    {
        /// <summary>
        /// A collection of simple delegates used for feeding columns. We probably ought to make this 
        /// an extensibility point such that an extension can provide new ones?
        /// 
        /// NB: As you add to this list, update AddBoundColumn() to indicate if the type is numeric or string.
        /// 
        /// TODO: We should consider whether we want to use a ConditionalWeakTable to store caches of values for expensive-to-compute values
        /// so we don't have to recalculate them every time the column is refreshed. However, it's tricky because right now a callee could
        /// just mutate the content of ResponseBodyBytes without changing its reference (so we'd have a faulty lookup against stale data).
        /// What we *really* want is most of the callees to use a ReadonlyMemory<byte> for the body content, so that any mutation would
        /// require a new allocation and thus a new reference. But that would be a breaking change.
        /// 
        /// </summary>
        internal static readonly Dictionary<string, Func<Exchange, string>> Funcs =
             new Dictionary<string, Func<Exchange, string>>(StringComparer.OrdinalIgnoreCase)
             {
                 ["RequestSize"] = xc => ((xc.RequestHeaders?.ToByteArray(true).Length ?? 0) + (xc.RequestBody?.Length ?? 0)).ToString("N0"),
                 ["RequestBodySize"] = xc => xc.RequestBody.HasData() ? xc.RequestBody.Length.ToString("N0") : "0",

                 ["ResponseSize"] = xc => ((xc.ResponseHeaders?.ToByteArray().Length ?? 0) + (xc.ResponseBody?.Length ?? 0)).ToString("N0"),
                 ["ResponseStatusText"] = xc => ((xc.ResponseHeaders?.StatusText) ?? string.Empty),

                 ["ExchangeBitFlags"] = xc => xc.BitFlags.ToString(),
                 ["md5(ResponseBody)"] = xc => xc.ResponseBody.Hash("MD5"),
                 ["SecurityHeaders"] = xc => SecurityHeaders(xc),

                 ["ImageDimensions"] = xc => ImageDimensions.Read(GetImageBody(xc)),
                 ["ImageFingerprint"] = xc => ImageFingerprint.Read(GetImageBody(xc)),
                 ["PixelCount"] = xc => ImageCalculation(xc, (width, height, size) => ((decimal)width * height).ToString("N0")),
                 ["Bytes/Pixel"] = xc => ImageCalculation(xc, (width, height, size) => (size / ((decimal)width * height)).ToString("N2")),
                 ["AspectRatio"] = xc => ImageCalculation(xc, (width, height, size) => ((decimal)width / height).ToString("N2")),

                 ["CompressionSavings"] = xc => CompressionSavings(xc).ToString("N0"),
                 ["Compression%"] = xc => CompressionSavingsPct(xc).ToString("N1")
             };

        private static byte[] GetImageBody(Exchange xc)
        {
            // For performance reasons, avoid HTTP decoding responses unless they are advertised as images.
            // We'll still sniff the raw body for image types' magic bytes just in case the response is already
            // uncompressed and has an incorrect Content-Type.
            return xc.MediaType.StartsWith("image/") ? xc.GetResponseBodyAsDecodedBytes() : xc.ResponseBody;
        }

        private static string ImageCalculation(Exchange xc, Func<long, long, int, string> calculate)
        {
            byte[] body = GetImageBody(xc);
            return ImageDimensions.TryRead(body, out long width, out long height)
                ? calculate(width, height, body.Length)
                : string.Empty;
        }

        private static int CompressionSavings(Exchange xc)
        {
            if (!xc.ResponseBody.HasData()) return 0;
            // Issue: Technically, we could do compression with Transfer-Encoding, but that's rare.
            // Similarly, we are counting Transfer-Encoding: chunked overhead as a drag on savings, but arguably that's justified
            // because we may only be using chunking because the server is compressing on the fly.
            if (true != xc.ResponseHeaders?.Exists("Content-Encoding")) return 0;
            int iLen = xc.ResponseBody.Length;
            int iUncompressedLen = Parser.DecodeBodyFromHeaders(xc.ResponseHeaders, xc.ResponseBody).Length;
            return iUncompressedLen - iLen;
        }
        private static float CompressionSavingsPct(Exchange xc)
        {
            if (!xc.ResponseBody.HasData()) return 0;
            int cbSavings = CompressionSavings(xc);
            if (cbSavings == 0) return 0;

            float cbOriginal = xc.ResponseBody.Length + cbSavings;
            return (cbSavings / cbOriginal) * 100f;
        }

        private static readonly KeyValuePair<string, string>[] s_SecurityHeaders =
        {
            new KeyValuePair<string, string>("Strict-Transport-Security", "HSTS"),
            new KeyValuePair<string, string>("Content-Security-Policy", "CSP"),
            new KeyValuePair<string, string>("Content-Security-Policy-Report-Only", "CSP-Report-Only"),
            new KeyValuePair<string, string>("X-Frame-Options", "XFO"),
            new KeyValuePair<string, string>("Referrer-Policy", "Referrer-Policy"),
            new KeyValuePair<string, string>("Permissions-Policy", "Permissions-Policy"),
            new KeyValuePair<string, string>("Cross-Origin-Opener-Policy", "COOP"),
            new KeyValuePair<string, string>("Cross-Origin-Embedder-Policy", "COEP"),
            new KeyValuePair<string, string>("Cross-Origin-Resource-Policy", "CORP"),
            new KeyValuePair<string, string>("Access-Control-Allow-Origin", "CORS"),
        };

        private static string SecurityHeaders(Exchange x)
        {
            HTTPResponseHeaders headers = x.ResponseHeaders;
            if (headers == null) return string.Empty;
            var present = new List<string>();
            foreach (var header in s_SecurityHeaders)
            {
                if (headers.Exists(header.Key)) present.Add(header.Value);
            }
            // X-Content-Type-Options has only one meaningful value.
            if (headers.ExistsAndContains("X-Content-Type-Options", "nosniff")) present.Add("nosniff");
            return string.Join(", ", present);
        }
    }
}
