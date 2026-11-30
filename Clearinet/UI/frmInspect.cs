using System;
using System.Linq;
using System.Windows.Forms;

namespace Clearinet.UI
{
    public partial class frmInspect : Form
    {
        private Exchange XC;

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.F5))
            {
                RefreshData();
                return true;
            }
            if (keyData == (Keys.Up | Keys.Control))
            {
                ReassignExchange(-1);
                return true;
            }
            if (keyData == (Keys.Down | Keys.Control))
            {
                ReassignExchange(1);
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ReassignExchange(int iDirection)
        {
            if (XC == null) return;
            int ix = XC.ViewItem?.Index ?? -1;
            if (ix < 0) return;

            ix += iDirection;
            if (!ix.InRange(0, CApp.UI.lvExchanges.TotalCount - 1))
            {
                // Cannot comply, out of range.
                PlatformAPI.MessageBeep(PlatformAPI.BeepType.IconAsterisk);
                return;
            }

            Exchange xcNew = CApp.UI.lvExchanges.Items[ix].Tag as Exchange;
            if (null != xcNew) AssignExchange(xcNew);
        }

        private void RefreshData()
        {
            if (tabsInspect.SelectedTab == pageRequest)
            {
                UpdateInspectors(true, false);
            }
            else if (tabsInspect.SelectedTab == pageResponse)
            {
                UpdateInspectors(false, true);
            }
            else if (tabsInspect.SelectedTab == this.pageProperties)
            {
                rtbProperties.Text = Summarize();
            }
        }

        public frmInspect(Exchange xc)
        {
            InitializeComponent();
            rtbProperties.BackColor = CONFIG.colorDisabledEdit;
            rtbProperties.ForeColor = CONFIG.colorDisabledEditForeColor;
            AssignExchange(xc);
            if (CONFIG.isDarkMode)
            {
                ThemeManager.ApplyDarkMode(this);
            }
        }

        private void AssignExchange(Exchange xc)
        {
            XC = xc;
            rtbProperties.Text = Summarize();
            frmViewer.doPopulateInspectorTabs(tabsInspectRequest, tabsInspectResponse, "NewWindow");
            this.Text = $"Exchange #{XC.id} - {XC.fullUrl}";
        }

        private string Summarize()
        {
            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"ID: {XC.id} {XC.fullUrl}");
            sb.AppendLine($"State: {XC.state}");
            sb.AppendLine();
            sb.AppendLine($"-- FLAGS -------------------");
            sb.AppendLine($"BitFlags: [{XC.BitFlags}]");
            foreach (var flag in XC.oFlags.OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine($"   {flag.Key}: {flag.Value}");
            }
            sb.AppendLine();
            sb.AppendLine($"-- TIMERS ------------------");
            sb.Append(XC.Timers.ToString(true));
            DateTime dtFirst = XC.Timers.ClientBeginRequest;
            if ((dtFirst.Ticks > 0) && (dtFirst.Date != DateTime.Today))
            {
                sb.Append($"\n\nThis Exchange was captured on {dtFirst.Date:D}.");
            }

            return sb.ToString();
        }

        private void UpdateInspectors(bool bRequest, bool bResponse)
        {
            if (CApp.isClosing) return;
            if (bRequest && tabsInspectRequest.SelectedIndex > -1)
            {
                var page = tabsInspectRequest.TabPages[tabsInspectRequest.SelectedIndex];
                RequestInspectorBase ibRequest = page.Tag as RequestInspectorBase;
                ibRequest.EnsureTabReady(page);
                ibRequest?.AssignExchange(XC);
            }
            if (bResponse && tabsInspectResponse.SelectedIndex > -1)
            {
                var page = tabsInspectResponse.TabPages[tabsInspectResponse.SelectedIndex];
                ResponseInspectorBase ibResponse = page.Tag as ResponseInspectorBase;
                ibResponse.EnsureTabReady(page);
                ibResponse?.AssignExchange(XC);
            }
        }
        private void tabsInspectRequest_SelectedIndexChanged(object sender, System.EventArgs e)
        {
            UpdateInspectors(true, false);
        }

        private void tabsInspectResponse_SelectedIndexChanged(object sender, System.EventArgs e)
        {
            UpdateInspectors(false, true);
        }

        private void tabsInspect_SelectedIndexChanged(object sender, EventArgs e)
        {
            RefreshData();
        }
    }
}
