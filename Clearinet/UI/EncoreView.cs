using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Forms;

namespace Clearinet.UI
{
    public partial class EncoreView : UserControl
    {
        // The list of Rules.
        private ReaderWriterLockSlim _rwlRuleLock = new ReaderWriterLockSlim();
        private List<EncoreRule> _listRules = new List<EncoreRule>();
        private bool _bEncoreEnabled = false;
        private bool _bReorderingRules;

        public EncoreView()
        {
            InitializeComponent();
            bool bEnabled = CApp.Prefs.GetBoolPref("app.encore.enabled");
            var bLatencyEnabled = CApp.Prefs.GetBoolPref("app.encore.latency_enabled");

            _bEncoreEnabled = cbEnableEncore.Checked = bEnabled;
            cbEnableLatency.Checked = bLatencyEnabled;
            UpdateRuleEditor();
        }

        private void lvRules_DragDrop(object sender, DragEventArgs e)
        {
            // if there are Clearinet.Exchange[] elements on the clipboard, generate a rule for each.
            if (e.Data.GetDataPresent(typeof(Clearinet.Exchange[])))
            {
                var XCs = (Clearinet.Exchange[])e.Data.GetData(typeof(Clearinet.Exchange[]));
                foreach (var xc in XCs)
                {
                    CreateRuleForExchange(xc);
                }
            }
        }

        private void lvRules_DragEnter(object sender, DragEventArgs e)
        {
            // TODO: Add plain file drops too.
            if (e.Data.GetDataPresent(typeof(Clearinet.Exchange[])))
            {
                e.Effect = DragDropEffects.Copy;
            }
            else
            {
                e.Effect = DragDropEffects.None;
            }
        }

        private void cbEnableEncore_CheckedChanged(object sender, System.EventArgs e)
        {
            _bEncoreEnabled = cbEnableEncore.Checked;
            cbEnableEncore.ForeColor = _bEncoreEnabled ? System.Drawing.Color.Green : System.Drawing.Color.Red;
            CApp.Prefs.SetBoolPref("app.encore.enabled", _bEncoreEnabled);
            gbRuleEditor.Enabled = _bEncoreEnabled && lvRules.SelectedItems.Count > 0;
        }

        private void btnImportForPlayback_Click(object sender, System.EventArgs e)
        {
            var sFilenames = Utilities.ObtainOpenFilenames("Open SAZ", "SAZ Files (*.saz)|*.saz");
            if ((sFilenames?.Length ?? 0) == 0) return;
            foreach (var sFilename in sFilenames)
            {
                actGenerateRulesForSAZ(sFilename);
            }
        }

        private void btnAddRule_Click(object sender, EventArgs e)
        {
            AddRule(new EncoreRule
            {
                _sMatch = "https://example.com/",
                _sAction = "your action here"
            });
        }

        private void AddRule(EncoreRule ER)
        {
            _rwlRuleLock.EnterWriteLock();
            try
            {
                _listRules.Add(ER);
            }
            finally
            {
                _rwlRuleLock.ExitWriteLock();
            }
            UpdateRuleViewItem(ER);
        }


        /// <summary>
        /// Iterate the list of rules in order. If a rule matches, apply its action and if the Action
        /// is considered "Final" (e.g. does more than modify a flag or add a delay) then stop the
        /// iteration at that point.
        /// </summary>
        /// <param name="XC"></param>
        internal void EvaluateRules(Exchange XC)
        {
            if (!_bEncoreEnabled) return;

            try
            {
                _rwlRuleLock.EnterReadLock();

                foreach (var rule in _listRules)
                {
                    if (!rule.IsEnabled) continue;
                    if (rule.isMatch(XC))
                    {
                        XC["ui-backcolor"] = "LightPink";
                        if (rule.hasResponse)
                        {
                            XC.ResponseHeaders = rule._headersResponse.Clone();
                            XC.ResponseBody = rule._arrResponseBody.FastClone();
                            XC.SetBitFlag(ExchangeFlags.ResponseGeneratedByClearinet);
                        }
                        else
                        {
                            // TODO: This isn't really the right way to detect a filepath, because \\UNC\works too.
                            if (rule._sAction.Length > 4 &&
                                rule._sAction[1] == ':' && rule._sAction[2] == '\\')
                            {
                                XC["x-replywithfile"] = rule._sAction;
                            }
                        }
                        if (rule._bDisableAfterMatch)
                        {
                            // Issue: *Technically* we shouldn't be mutating the rule without a write lock, but
                            // the many reason for holding a lock is to lock the *LIST* of rules from being modified
                            // while we're iterating over it. The list itself is not being modified in a way that
                            // would break the iteration.
                            rule.IsEnabled = false;
                            // TODO: we need to update the ListViewItem to reflect the disabled state, and
                            // if the editor is active, we need to update the checkbox there too.
                        }

                        // TODO: We may not want to break here if the Action isn't a "final" one.
                        break;
                    }
                }
            }
            finally
            {
                _rwlRuleLock.ExitReadLock();
            }
        }

        private void actGenerateRulesForSAZ(string sFilename)
        {
            // Load the SAZ file and generate rules for each Exchange.
            try
            {
                var saz = SAZFile.LoadFrom(sFilename);
                foreach (var xc in saz.Exchanges)
                {
                    CreateRuleForExchange(xc);
                    // ISSUE: If the user picked "For playback" then the new rule should DisableOnMatch set
                    // for scenarios where that makes sense (cases where there are duplicate URLs)
                }
            }
            catch (Exception ex)
            {
                CApp.ReportException(ex, $"Failed to load SAZ file {sFilename}");
            }
        }

        private void CreateRuleForExchange(Exchange xc)
        {
            var ER = new EncoreRule();
            ER._sMatch = xc.fullUrl;
            // Display-text only. No impact on actual response.
            ER._sAction = $"Return HTTP/{xc.ResponseHeaders.StatusCode} ({(xc?.ResponseBody?.Length ?? 0):N0} bytes)";
            ER._headersResponse = xc.ResponseHeaders.Clone();
            ER._arrResponseBody = xc.ResponseBody.FastClone();
            AddRule(ER);
        }

        private void btnGroup_Click(object sender, EventArgs e)
        {
            // NYI: grouping isn't strictly needed for this feature.
        }

        private void UpdateRuleEditor()
        {
            if (lvRules.SelectedItems.Count == 0)
            {
                cbxMatchCondition.Text = cbxResponseAction.Text = string.Empty;
                cbMatchOnce.Checked = false;
                gbRuleEditor.Enabled = false;
                return;
            }
            var rule = (EncoreRule)lvRules.SelectedItems[0].Tag;
            _rwlRuleLock.EnterReadLock();
            try
            {
                cbxMatchCondition.Text = rule._sMatch;
                cbxResponseAction.Text = rule._sAction;
                cbMatchOnce.Checked = rule._bDisableAfterMatch;
            }
            finally
            {
                _rwlRuleLock.ExitReadLock();
            }
            gbRuleEditor.Enabled = cbEnableEncore.Checked;
        }

        private void lvRules_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (!_bReorderingRules) UpdateRuleEditor();
        }

        private void btnSaveRule_Click(object sender, EventArgs e)
        {
            if (lvRules.SelectedItems.Count == 0) return;
            var rule = (EncoreRule)lvRules.SelectedItems[0].Tag;
            _rwlRuleLock.EnterWriteLock();
            try
            {
                rule._sMatch = cbxMatchCondition.Text;
                rule._sAction = cbxResponseAction.Text;
                rule._bDisableAfterMatch = cbMatchOnce.Checked;
            }
            finally
            {
                _rwlRuleLock.ExitWriteLock();
            }
            UpdateRuleViewItem(rule);
        }

        private void MoveSelectedRules(int direction)
        {
            var selectedItems = new List<ListViewItem>();
            var selectedRules = new HashSet<EncoreRule>();
            foreach (ListViewItem item in lvRules.SelectedItems)
            {
                selectedItems.Add(item);
                selectedRules.Add((EncoreRule)item.Tag);
            }
            if (selectedItems.Count == 0) return;
            if (direction > 0) selectedItems.Reverse();

            var moves = new List<KeyValuePair<ListViewItem, int>>();
            _rwlRuleLock.EnterWriteLock();
            try
            {
                foreach (var item in selectedItems)
                {
                    var rule = (EncoreRule)item.Tag;
                    int index = _listRules.IndexOf(rule);
                    int target = index + direction;
                    if (target < 0 || target >= _listRules.Count || selectedRules.Contains(_listRules[target])) continue;
                    _listRules[index] = _listRules[target];
                    _listRules[target] = rule;
                    moves.Add(new KeyValuePair<ListViewItem, int>(item, target));
                }
            }
            finally
            {
                _rwlRuleLock.ExitWriteLock();
            }

            var focusedItem = lvRules.FocusedItem;
            _bReorderingRules = true;
            lvRules.BeginUpdate();
            try
            {
                foreach (var move in moves)
                {
                    lvRules.Items.Remove(move.Key);
                    lvRules.Items.Insert(move.Value, move.Key);
                }
                foreach (var item in selectedItems) item.Selected = true;
                if (focusedItem != null) focusedItem.Focused = true;
                (focusedItem ?? selectedItems[0]).EnsureVisible();
            }
            finally
            {
                lvRules.EndUpdate();
                _bReorderingRules = false;
            }
        }

        private void lvRules_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Delete)
            {
                var selectedItems = new List<ListViewItem>();
                foreach (ListViewItem item in lvRules.SelectedItems)
                {
                    selectedItems.Add(item);
                }
                _rwlRuleLock.EnterWriteLock();
                try
                {
                    foreach (var item in selectedItems)
                    {
                        var rule = (EncoreRule)item.Tag;
                        _listRules.Remove(rule);
                        rule.ViewItem = null;
                    }
                }
                finally
                {
                    _rwlRuleLock.ExitWriteLock();
                }
                foreach (var item in selectedItems)
                {
                    lvRules.Items.Remove(item);
                }
                UpdateRuleEditor();
                e.Handled = e.SuppressKeyPress = true;
                return;
            }

            if (e.KeyData == (Keys.X | Keys.Control))
            {
                _rwlRuleLock.EnterWriteLock();
                try
                {
                    foreach (var rule in _listRules)
                    {
                        rule.ViewItem = null;
                    }
                    _listRules.Clear();
                }
                finally
                {
                    _rwlRuleLock.ExitWriteLock();
                }
                lvRules.Items.Clear();
                UpdateRuleEditor();
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (!e.Control && !e.Alt && (e.KeyCode == Keys.OemMinus || e.KeyCode == Keys.Subtract))
            {
                MoveSelectedRules(-1);
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
            if (!e.Control && !e.Alt && (e.KeyCode == Keys.Oemplus || e.KeyCode == Keys.Add))
            {
                MoveSelectedRules(1);
                e.Handled = e.SuppressKeyPress = true;
                return;
            }
        }

        private void cbEnableLatency_CheckedChanged(object sender, EventArgs e)
        {
            var bLatencyEnabled = cbEnableLatency.Checked;
            CApp.Prefs.SetBoolPref("app.encore.latency_enabled", bLatencyEnabled);
            lvRules.Columns[2].Width = bLatencyEnabled ? 100 : 0;
        }

        private void lvRules_ItemChecked(object sender, ItemCheckedEventArgs e)
        {
            if (!(e.Item.Tag is EncoreRule rule)) return;
            _rwlRuleLock.EnterWriteLock();
            try
            {
                rule.IsEnabled = e.Item.Checked;
            }
            finally
            {
                _rwlRuleLock.ExitWriteLock();
            }
        }

        internal void UpdateRuleViewItem(EncoreRule ER)
        {
            if (null == ER.ViewItem)
            {
                var item = new ListViewItem(ER._sMatch);
                item.SubItems.Add(ER._sAction);
                item.SubItems.Add(ER._msLatency.ToString());
                item.SubItems.Add(ER.sRuleComment);
                item.Checked = ER.IsEnabled;
                item.Tag = ER;
                ER.ViewItem = item;
                lvRules.Items.Add(item);
            }
            else
            {
                ER.ViewItem.Text = ER._sMatch;
                ER.ViewItem.SubItems[1].Text = ER._sAction;
                ER.ViewItem.SubItems[2].Text = ER._msLatency.ToString();
                ER.ViewItem.SubItems[3].Text = ER.sRuleComment;
                ER.ViewItem.Checked = ER.IsEnabled;
            }
        }
    }



    internal class EncoreRule
    {
        // Is the rule enabled?
        internal bool IsEnabled { get; set; } = true;

        // Is the rule a match?
        internal string _sMatch;

        // What should happen?
        internal string _sAction;

        // Should action/response be delayed?
        internal int _msLatency;

        // Should the rule be disabled after a match?
        internal bool _bDisableAfterMatch;

        // The response body to return for this rule.
        internal byte[] _arrResponseBody;

        // The headers to return for this rule.
        internal HTTPResponseHeaders _headersResponse;

        // The ListViewItem associated with this rule in the EncoreView.
        internal ListViewItem ViewItem;

        // The comment for this rule, if any. 
        internal string sRuleComment
        {
            get;
            set;
        }

        // Does the ACTION refer to a response that we should just return? If so, then the sAction text
        // is just for the user to read, but the actual Action is "Return _headersResponse and _arrResponseBody".
        internal bool hasResponse
        {
            get
            {
                return (_headersResponse != null);
            }
        }

        internal bool isMatch(Exchange xC)
        {
            // TODO: Implement more sophisticated matching logic here, such as regex or wildcard matching.
            return xC.fullUrl.OICContains(_sMatch);
        }
    }
}
