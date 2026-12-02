using Clearinet;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Text;

namespace CaptureEngine.Tests
{
    [TestClass]
    public sealed class ExchangeTextUtilitiesTests
    {
        [TestMethod]
        public void FindInRequestAndResponse_UsesRequestedCaseSensitivity()
        {
            Exchange exchange = CreateExchange("first target TARGET", "response Target TARGET");

            Assert.AreEqual(13, exchange.utilFindInRequest("TARGET", false));
            Assert.AreEqual(6, exchange.utilFindInRequest("TARGET", true));
            Assert.AreEqual(16, exchange.utilFindInResponse("TARGET", false));
            Assert.AreEqual(9, exchange.utilFindInResponse("TARGET", true));
            Assert.AreEqual(-1, exchange.utilFindInRequest("missing", true));
        }

        [TestMethod]
        public void ReplaceInRequestAndResponse_ReplacesAllOrdinalMatchesAndUpdatesBodyHeaders()
        {
            Exchange exchange = CreateExchange("ONE one one", "old old");
            exchange.RequestHeaders["Transfer-Encoding"] = "chunked";
            exchange.ResponseHeaders["Transfer-Encoding"] = "chunked";

            Assert.IsTrue(exchange.utilReplaceInRequest("one", "x"));
            Assert.AreEqual("ONE x x", Encoding.UTF8.GetString(exchange.RequestBody));
            Assert.AreEqual("7", exchange.RequestHeaders["Content-Length"]);
            Assert.IsFalse(exchange.RequestHeaders.Exists("Transfer-Encoding"));
            Assert.IsFalse(exchange.utilReplaceInRequest("missing", "x"));

            Assert.IsTrue(exchange.utilReplaceInResponse("old", "new"));
            Assert.AreEqual("new new", Encoding.UTF8.GetString(exchange.ResponseBody));
            Assert.AreEqual("7", exchange.ResponseHeaders["Content-Length"]);
            Assert.IsFalse(exchange.ResponseHeaders.Exists("Transfer-Encoding"));
            Assert.IsFalse(exchange.utilReplaceInResponse("missing", "x"));
        }

        [TestMethod]
        public void ReplaceOnceInResponse_UsesOptionalCaseSensitivity()
        {
            Exchange exchange = CreateExchange(string.Empty, "token TOKEN token");

            Assert.IsTrue(exchange.utilReplaceOnceInResponse("TOKEN", "x", true));
            Assert.AreEqual("x TOKEN token", Encoding.UTF8.GetString(exchange.ResponseBody));
            Assert.IsTrue(exchange.utilReplaceOnceInResponse("TOKEN", "y", false));
            Assert.AreEqual("x y token", Encoding.UTF8.GetString(exchange.ResponseBody));
            Assert.IsFalse(exchange.utilReplaceOnceInResponse("missing", "z", true));
        }

        [TestMethod]
        public void ReplaceRegexInResponse_ReplacesAllMatchesAndReportsNoMatch()
        {
            Exchange exchange = CreateExchange(string.Empty, "item=12; item=34");

            Assert.IsTrue(exchange.utilReplaceRegexInResponse(@"item=(\d+)", "item=[$1]"));
            Assert.AreEqual("item=[12]; item=[34]", Encoding.UTF8.GetString(exchange.ResponseBody));
            Assert.AreEqual("20", exchange.ResponseHeaders["Content-Length"]);
            Assert.IsFalse(exchange.utilReplaceRegexInResponse("missing", "replacement"));
        }

        [DataTestMethod]
        [DataRow("text/plain; charset=windows-1252", 1252)]
        [DataRow("text/plain; CHARSET = \"utf-16\"; other=value", 1200)]
        [DataRow("text/plain; name=\"x;charset=utf-8\"; charset=utf-32", 12000)]
        public void EntityBodyEncoding_UsesDeclaredCharsetBeforePreamble(string contentType, int codePage)
        {
            var headers = new HTTPRequestHeaders();
            headers["content-type"] = contentType;

            Assert.AreEqual(codePage, Parser.getEntityBodyEncoding(headers, Encoding.UTF8.GetPreamble()).CodePage);
        }

        [DataTestMethod]
        [DataRow(12000)]
        [DataRow(1201)]
        [DataRow(1200)]
        [DataRow(65001)]
        public void EntityBodyEncoding_DetectsAllSupportedPreambles(int codePage)
        {
            Encoding encoding = Encoding.GetEncoding(codePage);
            byte[] body = EncodeBody(encoding, "hello", true);

            Assert.AreEqual(codePage, Parser.getEntityBodyEncoding(null, body).CodePage);
            var headers = new HTTPResponseHeaders();
            headers["Content-Type"] = "text/plain";
            Assert.AreEqual(codePage, Parser.getEntityBodyEncoding(headers, body).CodePage);
            Assert.AreEqual(codePage, Parser.getEntityBodyEncoding(headers, encoding.GetPreamble()).CodePage);
            headers["Content-Type"] = "text/plain; charset=\"\"";
            Assert.AreEqual(codePage, Parser.getEntityBodyEncoding(headers, body).CodePage);
        }

        [TestMethod]
        public void EntityBodyEncoding_DefaultsToUtf8ForMissingOrIncompletePreamble()
        {
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(null, null).CodePage);
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(null, Array.Empty<byte>()).CodePage);
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(null, new byte[] { 0xff }).CodePage);
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(null, new byte[] { 0xef, 0xbb }).CodePage);
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(null, Encoding.UTF8.GetBytes("hello")).CodePage);
        }

        [DataTestMethod]
        [DataRow("text/plain; charset=not-a-real-charset")]
        [DataRow("text/plain; charset=\"utf-8")]
        [DataRow("not a content type")]
        [DataRow("text/plain; charset=\"\"")]
        [DataRow("text/plain; charset=\" \"")]
        public void EntityBodyEncoding_InvalidHeaderContinuesSniffing(string contentType)
        {
            var headers = new HTTPResponseHeaders();
            headers["Content-Type"] = contentType;

            foreach (Encoding encoding in new[] { Encoding.UTF32, Encoding.BigEndianUnicode, Encoding.Unicode, Encoding.UTF8 })
            {
                byte[] body = EncodeBody(encoding, "hello", true);
                Assert.AreEqual(encoding.CodePage, Parser.getEntityBodyEncoding(headers, body).CodePage);
            }
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(headers, null).CodePage);
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(headers, Array.Empty<byte>()).CodePage);
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(headers, new byte[] { 0xff }).CodePage);
            Assert.AreEqual(65001, Parser.getEntityBodyEncoding(headers, Encoding.UTF8.GetBytes("hello")).CodePage);
        }

        [DataTestMethod]
        [DataRow(1252, false, true)]
        [DataRow(12000, false, true)]
        [DataRow(1201, false, true)]
        [DataRow(1200, false, true)]
        [DataRow(65001, false, true)]
        [DataRow(12000, true, false)]
        [DataRow(1201, true, false)]
        [DataRow(1200, true, false)]
        [DataRow(65001, true, false)]
        [DataRow(65001, false, false)]
        public void BodyTextMethods_UseDetectedEncodingAndPreserveItOnReplacement(int codePage, bool preamble, bool declareCharset)
        {
            Encoding encoding = Encoding.GetEncoding(codePage);
            const string original = "caf\u00e9 CAF\u00c9 caf\u00e9";
            Exchange exchange = CreateEncodedExchange(encoding, original, preamble, declareCharset);
            string contentType = exchange.ResponseHeaders["Content-Type"];
            byte[] originalRequest = exchange.RequestBody;
            byte[] originalResponse = exchange.ResponseBody;

            Assert.AreEqual(original, exchange.GetRequestBodyAsString());
            Assert.AreEqual(original, exchange.GetResponseBodyAsString());
            Assert.AreEqual(0, exchange.utilFindInRequest("caf\u00e9", false));
            Assert.AreEqual(0, exchange.utilFindInResponse("CAF\u00c9", true));
            Assert.AreEqual(5, exchange.utilFindInResponse("CAF\u00c9", false));
            Assert.IsFalse(exchange.utilReplaceInRequest("missing", "new"));
            Assert.IsFalse(exchange.utilReplaceInResponse("missing", "new"));
            Assert.IsFalse(exchange.utilReplaceOnceInResponse("missing", "new", false));
            Assert.IsFalse(exchange.utilReplaceRegexInResponse("missing", "new"));
            Assert.AreSame(originalRequest, exchange.RequestBody);
            Assert.AreSame(originalResponse, exchange.ResponseBody);

            Assert.IsTrue(exchange.utilReplaceInRequest("caf\u00e9", "\u00e0"));
            CollectionAssert.AreEqual(EncodeBody(encoding, "\u00e0 CAF\u00c9 \u00e0", preamble), exchange.RequestBody);
            Assert.AreEqual(exchange.RequestBody.Length.ToString(), exchange.RequestHeaders["Content-Length"]);
            Assert.AreEqual(contentType, exchange.RequestHeaders["Content-Type"]);

            Assert.IsTrue(exchange.utilReplaceInResponse("caf\u00e9", "\u00e0"));
            CollectionAssert.AreEqual(EncodeBody(encoding, "\u00e0 CAF\u00c9 \u00e0", preamble), exchange.ResponseBody);
            Assert.IsTrue(exchange.utilReplaceOnceInResponse("caf\u00e9", "\u00e0", true));
            CollectionAssert.AreEqual(EncodeBody(encoding, "\u00e0 \u00e0 \u00e0", preamble), exchange.ResponseBody);
            Assert.IsTrue(exchange.utilReplaceRegexInResponse("^(\u00e0)", "<$1>"));
            CollectionAssert.AreEqual(EncodeBody(encoding, "<\u00e0> \u00e0 \u00e0", preamble), exchange.ResponseBody);
            Assert.AreEqual(exchange.ResponseBody.Length.ToString(), exchange.ResponseHeaders["Content-Length"]);
            Assert.AreEqual(contentType, exchange.ResponseHeaders["Content-Type"]);
        }

        [DataTestMethod]
        [DataRow(1252, false, true)]
        [DataRow(12000, true, false)]
        [DataRow(1201, true, false)]
        [DataRow(1200, true, false)]
        [DataRow(65001, true, false)]
        public void GetBodyAsString_DetectsCharsetAfterTransferAndContentDecoding(int codePage, bool preamble, bool declareCharset)
        {
            Encoding encoding = Encoding.GetEncoding(codePage);
            const string original = "caf\u00e9";
            Exchange exchange = CreateEncodedExchange(encoding, original, preamble, declareCharset);
            byte[] wireBody = Utilities.ApplyChunking(Utilities.GzipCompress(exchange.RequestBody));
            exchange.RequestBody = wireBody;
            exchange.ResponseBody = wireBody;
            exchange.RequestHeaders["Transfer-Encoding"] = "chunked";
            exchange.ResponseHeaders["Transfer-Encoding"] = "chunked";
            exchange.RequestHeaders["Content-Encoding"] = "gzip";
            exchange.ResponseHeaders["Content-Encoding"] = "gzip";

            Assert.AreEqual(original, exchange.GetRequestBodyAsString());
            Assert.AreEqual(original, exchange.GetResponseBodyAsString());
            Assert.AreSame(wireBody, exchange.RequestBody);
            Assert.AreSame(wireBody, exchange.ResponseBody);
            Assert.AreEqual("gzip", exchange.RequestHeaders["Content-Encoding"]);
            Assert.AreEqual("chunked", exchange.ResponseHeaders["Transfer-Encoding"]);
        }

        [DataTestMethod]
        [DataRow(1252, false, true)]
        [DataRow(12000, false, true)]
        [DataRow(1201, false, true)]
        [DataRow(1200, false, true)]
        [DataRow(65001, false, true)]
        [DataRow(12000, true, false)]
        [DataRow(1201, true, false)]
        [DataRow(1200, true, false)]
        [DataRow(65001, true, false)]
        [DataRow(65001, false, false)]
        public void SetBody_UsesDetectedEncodingAndPreservesPreamble(int codePage, bool preamble, bool declareCharset)
        {
            Encoding encoding = Encoding.GetEncoding(codePage);
            Exchange exchange = CreateEncodedExchange(encoding, "original", preamble, declareCharset);
            string contentType = exchange.RequestHeaders["Content-Type"];
            exchange.RequestHeaders["Transfer-Encoding"] = "chunked";
            exchange.ResponseHeaders["Transfer-Encoding"] = "chunked";
            exchange.RequestHeaders["Content-Length"] = "999";
            exchange.ResponseHeaders["Content-Length"] = "999";
            const string text = "caf\u00e9";
            byte[] expected = EncodeBody(encoding, text, preamble);

            exchange.utilSetRequestBody(text);
            exchange.utilSetResponseBody(text);

            CollectionAssert.AreEqual(expected, exchange.RequestBody);
            CollectionAssert.AreEqual(expected, exchange.ResponseBody);
            Assert.AreEqual(text, exchange.GetRequestBodyAsString());
            Assert.AreEqual(text, exchange.GetResponseBodyAsString());
            Assert.AreEqual(expected.Length.ToString(), exchange.RequestHeaders["Content-Length"]);
            Assert.AreEqual(expected.Length.ToString(), exchange.ResponseHeaders["Content-Length"]);
            Assert.IsFalse(exchange.RequestHeaders.Exists("Transfer-Encoding"));
            Assert.IsFalse(exchange.ResponseHeaders.Exists("Transfer-Encoding"));
            Assert.AreEqual(contentType, exchange.RequestHeaders["Content-Type"]);
            Assert.AreEqual(contentType, exchange.ResponseHeaders["Content-Type"]);
        }

        [TestMethod]
        public void SetBody_WithNoHeadersOrBody_DefaultsToUtf8AndCreatesHeaders()
        {
            var exchange = new Exchange(null, null) { ResponseBody = null };
            const string text = "caf\u00e9";
            byte[] expected = Encoding.UTF8.GetBytes(text);

            exchange.utilSetRequestBody(text);
            exchange.utilSetResponseBody(text);

            CollectionAssert.AreEqual(expected, exchange.RequestBody);
            CollectionAssert.AreEqual(expected, exchange.ResponseBody);
            Assert.AreEqual("5", exchange.RequestHeaders["Content-Length"]);
            Assert.AreEqual("5", exchange.ResponseHeaders["Content-Length"]);
        }

        private static byte[] EncodeBody(Encoding encoding, string text, bool preamble)
        {
            byte[] body = encoding.GetBytes(text);
            return preamble ? encoding.GetPreamble().Append(body) : body;
        }

        private static Exchange CreateEncodedExchange(Encoding encoding, string text, bool preamble, bool declareCharset)
        {
            Exchange exchange = CreateExchange(string.Empty, string.Empty);
            exchange.RequestBody = EncodeBody(encoding, text, preamble);
            exchange.ResponseBody = EncodeBody(encoding, text, preamble);
            if (declareCharset)
            {
                string contentType = "text/plain; charset=\"" + encoding.WebName + "\"";
                exchange.RequestHeaders["Content-Type"] = contentType;
                exchange.ResponseHeaders["Content-Type"] = contentType;
            }
            return exchange;
        }

        private static Exchange CreateExchange(string requestBody, string responseBody)
        {
            return new Exchange(new HTTPRequestHeaders(), Encoding.UTF8.GetBytes(requestBody))
            {
                ResponseHeaders = new HTTPResponseHeaders(),
                ResponseBody = Encoding.UTF8.GetBytes(responseBody)
            };
        }
    }
}
