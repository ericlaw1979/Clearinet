using Clearinet;
using Clearinet.UI;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Windows.Forms;

namespace CaptureEngine.Tests
{
    [TestClass]
    [DoNotParallelize]
    public sealed class EncoreViewTests
    {
        [TestMethod]
        public void AddRule_AddsModelAndCompleteRow()
        {
            WithView(view =>
            {
                Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                var rules = Rules(view);
                var list = List(view);
                Assert.AreEqual(1, rules.Count);
                Assert.AreEqual(1, list.Items.Count);
                Assert.AreSame(rules[0], list.Items[0].Tag);
                Assert.AreSame(list.Items[0], rules[0].ViewItem);
                Assert.AreEqual("https://example.com/", rules[0]._sMatch);
                Assert.AreEqual("your action here", rules[0]._sAction);
                Assert.AreEqual(4, list.Items[0].SubItems.Count);
                Assert.AreEqual("0", list.Items[0].SubItems[2].Text);
                Assert.IsTrue(list.Items[0].Checked);
            });
        }

        [TestMethod]
        public void DroppedExchange_AddsRuleWithIndependentResponseCopies()
        {
            WithView(view =>
            {
                var exchange = CreateExchange();
                exchange.ResponseHeaders = new HTTPResponseHeaders();
                exchange.ResponseHeaders.StatusCode = 201;
                exchange.ResponseBody = new byte[] { 1, 2, 3 };
                var data = new DataObject();
                data.SetData(typeof(Exchange[]), new[] { exchange });
                Invoke(view, "lvRules_DragDrop", view,
                    new DragEventArgs(data, 0, 0, 0, DragDropEffects.Copy, DragDropEffects.Copy));
                var rules = Rules(view);
                Assert.AreEqual(1, rules.Count);
                Assert.AreEqual(1, List(view).Items.Count);
                Assert.AreEqual(exchange.fullUrl, rules[0]._sMatch);
                Assert.AreEqual("Return HTTP/201 (3 bytes)", rules[0]._sAction);
                Assert.AreSame(List(view).Items[0], rules[0].ViewItem);
                Assert.AreNotSame(exchange.ResponseHeaders, rules[0]._headersResponse);
                Assert.AreNotSame(exchange.ResponseBody, rules[0]._arrResponseBody);
                exchange.ResponseHeaders.StatusCode = 500;
                exchange.ResponseBody[0] = 9;
                Assert.AreEqual(201, rules[0]._headersResponse.StatusCode);
                CollectionAssert.AreEqual(new byte[] { 1, 2, 3 }, rules[0]._arrResponseBody);
            });
        }

        [TestMethod]
        public void Delete_RemovesAllSelectedRulesAndKeepsUnselectedRule()
        {
            WithView(view =>
            {
                for (int i = 0; i < 3; i++) Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                var rules = Rules(view);
                var first = rules[0];
                var remaining = rules[1];
                var last = rules[2];
                var list = List(view);
                list.Items[0].Selected = true;
                list.Items[2].Selected = true;
                Assert.AreEqual(2, list.SelectedItems.Count);
                var key = new KeyEventArgs(Keys.Delete);
                Invoke(view, "lvRules_KeyDown", list, key);
                Assert.AreEqual(1, rules.Count);
                Assert.AreSame(remaining, rules[0]);
                Assert.AreEqual(1, list.Items.Count);
                Assert.AreSame(remaining, list.Items[0].Tag);
                Assert.IsNull(first.ViewItem);
                Assert.IsNull(last.ViewItem);
                Assert.IsTrue(key.SuppressKeyPress);
            });
        }

        [TestMethod]
        public void Clear_RemovesAllRulesAndAllowsAddingAgain()
        {
            WithView(view =>
            {
                Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                var removed = Rules(view).ToArray();
                var key = new KeyEventArgs(Keys.Control | Keys.X);
                Invoke(view, "lvRules_KeyDown", List(view), key);
                Assert.AreEqual(0, Rules(view).Count);
                Assert.AreEqual(0, List(view).Items.Count);
                foreach (var rule in removed) Assert.IsNull(rule.ViewItem);
                Assert.IsTrue(key.SuppressKeyPress);
                Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                Assert.AreEqual(1, Rules(view).Count);
                Assert.AreSame(Rules(view)[0], List(view).Items[0].Tag);
            });
        }

        [TestMethod]
        public void CheckboxAndRefresh_KeepModelAndExistingRowInSync()
        {
            WithView(view =>
            {
                Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                var rule = Rules(view)[0];
                var row = rule.ViewItem;
                row.Checked = false;
                Assert.IsFalse(rule.IsEnabled);
                row.Checked = true;
                Assert.IsTrue(rule.IsEnabled);
                rule._sMatch = "https://updated.test/";
                rule._sAction = "updated action";
                rule._msLatency = 123;
                rule.sRuleComment = "updated comment";
                rule.IsEnabled = false;
                view.UpdateRuleViewItem(rule);
                Assert.AreEqual(1, List(view).Items.Count);
                Assert.AreSame(row, List(view).Items[0]);
                Assert.AreEqual(rule._sMatch, row.Text);
                Assert.AreEqual(rule._sAction, row.SubItems[1].Text);
                Assert.AreEqual("123", row.SubItems[2].Text);
                Assert.AreEqual("updated comment", row.SubItems[3].Text);
                Assert.IsFalse(row.Checked);
            });
        }

        [DataTestMethod]
        [DataRow(false)]
        [DataRow(true)]
        public void AutoTamperRequestBefore_PreservesRequestProcessing(bool encoreLoaded)
        {
            WithView(view =>
            {
                var previousEncore = CApp.oEncore;
                var previousExtensions = CApp.oExtensions;
                try
                {
                    CApp.oEncore = encoreLoaded ? view : null;
                    CApp.oExtensions = new Clearinet.Extensions();
                    var exchange = CreateExchange();
                    exchange["x-breakrequest"] = "test";
                    exchange.state = ExchangeState.AutoTamperRequestBefore;
                    Assert.AreEqual(ExchangeState.HandTamperRequest, exchange.state);
                    Assert.AreEqual("http://example.test/", exchange.fullUrl);
                    Assert.IsNull(exchange.ResponseHeaders);
                    Assert.AreEqual(0, exchange.RequestBody.Length);
                }
                finally
                {
                    CApp.oEncore = previousEncore;
                    CApp.oExtensions = previousExtensions;
                }
            });
        }

        private static Exchange CreateExchange()
        {
            return new Exchange(new HTTPRequestHeaders("/", new[] { "Host: example.test" }), Array.Empty<byte>())
            {
                IsCaptureEngineOwned = true
            };
        }

        private static List<EncoreRule> Rules(EncoreView view)
        {
            return (List<EncoreRule>)typeof(EncoreView).GetField("_listRules", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(view);
        }

        private static ListView List(EncoreView view)
        {
            return (ListView)view.Controls["lvRules"];
        }

        private static void Invoke(EncoreView view, string method, params object[] arguments)
        {
            typeof(EncoreView).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic).Invoke(view, arguments);
        }

        private static void WithView(Action<EncoreView> test)
        {
            ExceptionDispatchInfo failure = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var view = new EncoreView())
                    {
                        var handle = List(view).Handle;
                        test(view);
                    }
                }
                catch (Exception exception)
                {
                    failure = ExceptionDispatchInfo.Capture(exception);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.IsTrue(thread.Join(10000), "Encore UI test timed out.");
            failure?.Throw();
        }
    }
}
