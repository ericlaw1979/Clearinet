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
        [DataRow(Keys.OemMinus, -1)]
        [DataRow(Keys.Subtract, -1)]
        [DataRow(Keys.Oemplus, 1)]
        [DataRow(Keys.Shift | Keys.Oemplus, 1)]
        [DataRow(Keys.Add, 1)]
        public void Reorder_MovesModelAndSameRowAndPreservesPendingEdits(Keys keyCode, int direction)
        {
            WithView(view =>
            {
                for (int i = 0; i < 3; i++) Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                var rules = Rules(view);
                var original = rules.ToArray();
                var list = List(view);
                var selected = list.Items[1];
                selected.Selected = selected.Focused = true;
                var editor = view.Controls["gbRuleEditor"];
                editor.Controls["cbxMatchCondition"].Text = "pending match";
                editor.Controls["cbxResponseAction"].Text = "pending action";
                selected.Checked = false;
                var key = new KeyEventArgs(keyCode);
                Invoke(view, "lvRules_KeyDown", list, key);
                int target = 1 + direction;
                Assert.AreSame(original[1], rules[target]);
                Assert.AreSame(original[target], rules[1]);
                Assert.AreSame(selected, list.Items[target]);
                Assert.AreSame(selected, list.FocusedItem);
                Assert.IsTrue(selected.Selected);
                Assert.IsFalse(selected.Checked);
                Assert.IsFalse(original[1].IsEnabled);
                Assert.AreEqual("pending match", editor.Controls["cbxMatchCondition"].Text);
                Assert.AreEqual("pending action", editor.Controls["cbxResponseAction"].Text);
                for (int i = 0; i < rules.Count; i++) Assert.AreSame(rules[i], list.Items[i].Tag);
                Assert.IsTrue(key.Handled);
                Assert.IsTrue(key.SuppressKeyPress);
                Invoke(view, "lvRules_KeyDown", list, new KeyEventArgs(keyCode));
                Assert.AreSame(selected, list.Items[target], "Moving at the edge must not wrap.");
            });
        }

        [DataTestMethod]
        [DataRow(Keys.OemMinus, -1)]
        [DataRow(Keys.Oemplus, 1)]
        public void Reorder_MultipleSelectionsKeepRelativeOrderAndStopAtEdges(Keys keyCode, int direction)
        {
            WithView(view =>
            {
                for (int i = 0; i < 5; i++) Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                var original = Rules(view).ToArray();
                var list = List(view);
                list.Items[1].Selected = true;
                list.Items[2].Selected = true;
                list.Items[4].Selected = true;
                Invoke(view, "lvRules_KeyDown", list, new KeyEventArgs(keyCode));
                var expected = direction < 0
                    ? new[] { original[1], original[2], original[0], original[4], original[3] }
                    : new[] { original[0], original[3], original[1], original[2], original[4] };
                CollectionAssert.AreEqual(expected, Rules(view));
                Assert.AreEqual(3, list.SelectedItems.Count);
                for (int i = 0; i < expected.Length; i++) Assert.AreSame(expected[i], list.Items[i].Tag);
                foreach (int index in new[] { 1, 2, 4 }) Assert.IsTrue(original[index].ViewItem.Selected);
                foreach (ListViewItem item in list.Items) item.Selected = true;
                Invoke(view, "lvRules_KeyDown", list, new KeyEventArgs(keyCode));
                CollectionAssert.AreEqual(expected, Rules(view));
                foreach (ListViewItem item in list.Items) item.Selected = false;
                Invoke(view, "lvRules_KeyDown", list, new KeyEventArgs(keyCode));
                CollectionAssert.AreEqual(expected, Rules(view));
            });
        }

        [TestMethod]
        public void SelectionAndSave_EditOnlySelectedRuleAndRefreshExistingRow()
        {
            WithView(view =>
            {
                var enabled = (CheckBox)view.Controls["cbEnableEncore"];
                var editor = view.Controls["gbRuleEditor"];
                enabled.Checked = true;
                Assert.IsFalse(editor.Enabled);
                Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                Invoke(view, "btnAddRule_Click", view, EventArgs.Empty);
                var rule = Rules(view)[1];
                rule._sMatch = "original match";
                rule._sAction = "original action";
                rule._bDisableAfterMatch = true;
                rule._headersResponse = new HTTPResponseHeaders();
                rule._arrResponseBody = new byte[] { 4, 5 };
                var headers = rule._headersResponse;
                var body = rule._arrResponseBody;
                var row = rule.ViewItem;
                row.Selected = true;
                Assert.IsTrue(editor.Enabled);
                Assert.AreEqual("original match", editor.Controls["cbxMatchCondition"].Text);
                Assert.AreEqual("original action", editor.Controls["cbxResponseAction"].Text);
                var once = (CheckBox)editor.Controls["cbMatchOnce"];
                Assert.IsTrue(once.Checked);
                editor.Controls["cbxMatchCondition"].Text = "saved match";
                editor.Controls["cbxResponseAction"].Text = "saved action";
                once.Checked = false;
                Assert.AreEqual("original match", rule._sMatch);
                ((Button)editor.Controls["btnSaveRule"]).PerformClick();
                Assert.AreEqual("saved match", rule._sMatch);
                Assert.AreEqual("saved action", rule._sAction);
                Assert.IsFalse(rule._bDisableAfterMatch);
                Assert.AreEqual("saved match", row.Text);
                Assert.AreEqual("saved action", row.SubItems[1].Text);
                Assert.AreSame(row, List(view).Items[1]);
                Assert.AreSame(headers, rule._headersResponse);
                Assert.AreSame(body, rule._arrResponseBody);
                Assert.AreEqual("https://example.com/", Rules(view)[0]._sMatch);
                Assert.AreEqual("your action here", Rules(view)[0]._sAction);
                enabled.Checked = false;
                Assert.IsFalse(editor.Enabled);
                enabled.Checked = true;
                Assert.IsTrue(editor.Enabled);
                row.Selected = false;
                Assert.IsFalse(editor.Enabled);
                Assert.AreEqual(string.Empty, editor.Controls["cbxMatchCondition"].Text);
                Assert.AreEqual(string.Empty, editor.Controls["cbxResponseAction"].Text);
                Assert.IsFalse(once.Checked);
                Invoke(view, "btnSaveRule_Click", view, EventArgs.Empty);
                Assert.AreEqual("saved match", rule._sMatch);
                Rules(view)[0].ViewItem.Selected = true;
                Assert.AreEqual("https://example.com/", editor.Controls["cbxMatchCondition"].Text);
                Assert.AreEqual("your action here", editor.Controls["cbxResponseAction"].Text);
            });
        }

        [TestMethod]
        public void ReorderAndSave_ChangeFirstMatchDuringEvaluation()
        {
            WithView(view =>
            {
                ((CheckBox)view.Controls["cbEnableEncore"]).Checked = true;
                var first = new EncoreRule { _sMatch = "example", _sAction = "first" };
                var second = new EncoreRule { _sMatch = "example.test", _sAction = "second" };
                Invoke(view, "AddRule", first);
                Invoke(view, "AddRule", second);
                var exchange = CreateExchange();
                view.EvaluateRules(exchange);
                Assert.AreEqual("example", exchange["ui-encore-match"]);
                second.ViewItem.Selected = true;
                Invoke(view, "lvRules_KeyDown", List(view), new KeyEventArgs(Keys.Subtract));
                exchange = CreateExchange();
                view.EvaluateRules(exchange);
                Assert.AreEqual("example.test", exchange["ui-encore-match"]);
                var editor = view.Controls["gbRuleEditor"];
                editor.Controls["cbxMatchCondition"].Text = "does-not-match";
                ((Button)editor.Controls["btnSaveRule"]).PerformClick();
                exchange = CreateExchange();
                view.EvaluateRules(exchange);
                Assert.AreEqual("example", exchange["ui-encore-match"]);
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
                bool enabled = CApp.Prefs.GetBoolPref("app.encore.enabled");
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
                finally
                {
                    CApp.Prefs.SetBoolPref("app.encore.enabled", enabled);
                }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.IsTrue(thread.Join(10000), "Encore UI test timed out.");
            failure?.Throw();
        }
    }
}
