using Clearinet;
using Extensions;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Runtime.ExceptionServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CaptureEngine.Tests
{
    [TestClass]
    public sealed class AuthViewTests
    {
        private const string ValidJwt = "eyJhbGciOiJIUzI1NiJ9.eyJzdWIiOiIxMjMifQ.c2ln";
        private const string InvalidJwt = "6.6h1.8v1";

        private static string Inspect(Action<AuthView> assign)
        {
            string text = null;
            ExceptionDispatchInfo failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var view = new AuthView())
                    {
                        assign(view);
                        text = ((TextBox)view.Controls[0]).Text;
                    }
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            failure?.Throw();
            return text;
        }

        [TestMethod]
        public void Body_InvalidLooseCandidateIsNotReported()
        {
            var headers = new HTTPResponseHeaders();
            string report = Inspect(view => view.AssignResponse(headers, Encoding.UTF8.GetBytes("Version " + InvalidJwt)));
            Assert.AreEqual("No authentication artifacts found." + Environment.NewLine, report);
        }

        [TestMethod]
        public void Body_ValidCandidateIsDecodedAndDuplicatesAreSuppressed()
        {
            var headers = new HTTPResponseHeaders();
            headers.Add("Content-Type", "application/json");
            string body = "{\"access_token\":\"" + ValidJwt + "\",\"version\":\"" + InvalidJwt + "\"}";
            string report = Inspect(view => view.AssignResponse(headers, Encoding.UTF8.GetBytes(body)));
            StringAssert.Contains(report, "json field: access_token=" + ValidJwt);
            StringAssert.Contains(report, "JWT source:   json field access_token");
            StringAssert.Contains(report, "JWT: " + ValidJwt);
            StringAssert.Contains(report, "{\"alg\":\"HS256\"}");
            StringAssert.Contains(report, "{\"sub\":\"123\"}");
            StringAssert.Contains(report, "736967");
            Assert.AreEqual(report.IndexOf("JWT: ", StringComparison.Ordinal), report.LastIndexOf("JWT: ", StringComparison.Ordinal));
            Assert.IsFalse(report.Contains(InvalidJwt));
            Assert.IsFalse(report.Contains("Failed to decode JWT"));
        }

        [TestMethod]
        public void InferredFormQueryAndCookieCandidatesMustDecode()
        {
            var headers = new HTTPRequestHeaders("/?version=" + InvalidJwt, new[] { "Host: example.test", "Cookie: version=" + InvalidJwt });
            headers.Add("Content-Type", "application/x-www-form-urlencoded");
            string report = Inspect(view => view.AssignRequest(headers, Encoding.UTF8.GetBytes("version=" + InvalidJwt)));
            Assert.AreEqual("No authentication artifacts found." + Environment.NewLine, report);
        }

        [TestMethod]
        public void InferredFormQueryAndCookieCandidatesStillDisplayWhenDecodable()
        {
            var headers = new HTTPRequestHeaders("/?value=" + ValidJwt, new[] { "Host: example.test", "Cookie: value=" + ValidJwt });
            headers.Add("Content-Type", "application/x-www-form-urlencoded");
            string report = Inspect(view => view.AssignRequest(headers, Encoding.UTF8.GetBytes("value=" + ValidJwt)));
            StringAssert.Contains(report, "Cookie: value=" + ValidJwt);
            StringAssert.Contains(report, "value=" + ValidJwt);
            StringAssert.Contains(report, "form field: value=" + ValidJwt);
            StringAssert.Contains(report, "JWT: " + ValidJwt);
        }

        [TestMethod]
        public void ExplicitTokenFieldsAndBearerHeadersRemainVisibleWithoutJwtDecode()
        {
            var headers = new HTTPRequestHeaders("/?token=" + InvalidJwt, new[] { "Host: example.test", "Authorization: Bearer " + InvalidJwt });
            headers.Add("Content-Type", "application/x-www-form-urlencoded");
            string report = Inspect(view => view.AssignRequest(headers, Encoding.UTF8.GetBytes("access_token=" + InvalidJwt)));
            StringAssert.Contains(report, "Authorization: Bearer " + InvalidJwt);
            StringAssert.Contains(report, "token=" + InvalidJwt);
            StringAssert.Contains(report, "form field: access_token=" + InvalidJwt);
            Assert.IsFalse(report.Contains("JWT source:"));
            Assert.IsFalse(report.Contains("Failed to decode JWT"));
        }
    }
}
