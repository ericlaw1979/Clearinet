using Clearinet.CaptureEngine;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Clearinet
{
    public partial class frmOptions : Form
    {
        public frmOptions()
        {
            InitializeComponent();
            if (CONFIG.isViewerMode)
            {
                Text = Text += " (Readonly - Viewer Mode)";
                lblUsageNote.Text = "Options cannot be changed in Viewer mode."; // TODO: this is a problem if the user is *forced* into viewer mode.
                btnOk.Enabled = false;
                btnOk.Text = "View Only";
            }

            switch (CApp.Prefs.GetStringPref("app.service_traffic", "allowed"))
            {
                case "allowed":
                    cbxBigSwitch.SelectedIndex = 0;
                    break;
                case "prompt":
                    cbxBigSwitch.SelectedIndex = 1;
                    break;
                default:
                case "forbidden":
                    cbxBigSwitch.SelectedIndex = 2;
                    CApp.Prefs.SetBoolPref("app.updater.check_on_startup", false);
                    break;
            }

            cbCheckForUpdates.Checked = CApp.Prefs.GetBoolPref("app.updater.check_on_startup", true);
            cbAttachOnStartup.Checked = CApp.Prefs.GetBoolPref("app.attach_on_startup", false); // TODO: Change after we have a proxy
            cbEnableIPv6.Checked = CApp.Prefs.GetBoolPref("proxy.enable_ipv6", true);
            cbAutoStream.Checked = CApp.Prefs.GetBoolPref("proxy.auto_stream_media", true);
            cbAllowRemoteConnections.Checked = CApp.Prefs.GetBoolPref("proxy.allow_remote_connections", false);
            cbCaptureCONNECT.Checked = CApp.Prefs.GetBoolPref("proxy.capture_connect", true);
            cbDecryptHTTPS.Checked = CApp.Prefs.GetBoolPref("proxy.decrypt_https", false);
            cbIgnoreUpstreamCertErrors.Checked = CApp.Prefs.GetBoolPref("proxy.unsafe.ignore_cert_errors", false);
            cbChainToGateway.Checked = CApp.Prefs.GetBoolPref("proxy.chain_to_upstream_gateway", true);
            cbDarkMode.Checked = CApp.Prefs.GetBoolPref("app.ui.dark_mode", false);
            cbMinimizeToTray.Checked = CApp.Prefs.GetBoolPref("app.ui.minimize_to_tray", false);

            udListenPort.Value = CONFIG.ListenPort;

            txtToolTextEditor.Text = CONFIG.GetPath("Editor.Text");
            txtToolScriptEditor.Text = CONFIG.GetPath("Editor.Code");
            txtToolDiff.Text = CONFIG.GetPath("Tools.Diff");
            txtToolDiffArgs.Text = CApp.Prefs.GetStringPref("app.tools.diff.args", "--diff %1 %2");
            txtProxyBypass.Text = CApp.Prefs.GetStringPref("proxy.bypass_list", "<-loopback>");
            txtDecryptHosts.Text = CApp.Prefs.GetStringPref("proxy.https.decryption_list", String.Empty);
            cbxDecryptFor.SelectedIndex = CApp.Prefs.GetInt32Pref("proxy.https.decrypt_process_filter", (int)CONFIG.ProcessFilter.All);

            UpdateDecryptionLabel();

            if (CONFIG.isDarkMode) ThemeManager.ApplyDarkMode(this);
        }

        private void UpdateDecryptionLabel()
        {
            bool bSkipMode = CApp.Prefs.GetBoolPref("proxy.https.decryption_list.is_skip_mode", true);
            if (bSkipMode)
            {
                lnkHostDecryptionMode.Text = "Skip dec&ryption for hostnames:";
                lnkHostDecryptionMode.LinkArea = new LinkArea(0, 1 + "Skip decryption".Length);
            }
            else
            {
                lnkHostDecryptionMode.Text = "Only dec&rypt for hostnames:";
                lnkHostDecryptionMode.LinkArea = new LinkArea(0, 1 + "Only decrypt".Length);
            }
        }

        private void lnkHelp_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Utilities.LaunchHyperlink("https://clearinet.app/r/?ClearinetHelpOptions");
        }

        private void btnOk_Click(object sender, EventArgs e)
        {
            // Don't clutter the prefs with default values; if the user
            // adjusts a preference to the non-default, set it, otherwise
            // delete the preference entirely.
            CApp.Prefs.AssignOrRemoveIfDefault("app.attach_on_startup", cbAttachOnStartup.Checked, true);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.enable_ipv6", cbEnableIPv6.Checked, true);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.auto_stream_media", cbAutoStream.Checked, true);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.allow_remote_connections", cbAllowRemoteConnections.Checked, false);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.capture_connect", cbCaptureCONNECT.Checked, true);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.decrypt_https", cbDecryptHTTPS.Checked, false);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.unsafe.ignore_cert_errors", cbIgnoreUpstreamCertErrors.Checked, false);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.chain_to_upstream_gateway", cbChainToGateway.Checked, true);
            CApp.Prefs.AssignOrRemoveIfDefault("app.ui.dark_mode", cbDarkMode.Checked, false);
            CApp.Prefs.AssignOrRemoveIfDefault("app.ui.minimize_to_tray", cbMinimizeToTray.Checked, false);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.bypass_list", txtProxyBypass.Text, "<-loopback>");
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.https.decrypt_process_filter", cbxDecryptFor.SelectedIndex, (int)CONFIG.ProcessFilter.All);
            CApp.Prefs.AssignOrRemoveIfDefault("proxy.https.decryption_list", PrepareHostlist(txtDecryptHosts.Text), String.Empty);
            CApp.RefreshDecryptionHosts();  // TODO: Do only if modified

            if (txtToolTextEditor.Modified) CApp.Prefs.SetStringPref("user.paths.editors.text", txtToolTextEditor.Text.HasText() ? txtToolTextEditor.Text : null);
            if (txtToolScriptEditor.Modified) CApp.Prefs.SetStringPref("user.paths.editors.code", txtToolScriptEditor.Text.HasText() ? txtToolScriptEditor.Text : null);
            if (txtToolDiff.Modified) CApp.Prefs.SetStringPref("user.paths.tools.diff", txtToolDiff.Text.HasText() ? txtToolDiff.Text : null);
            if (txtToolDiffArgs.Modified) CApp.Prefs.SetStringPref("app.tools.diff.args", txtToolDiffArgs.Text.HasText() ? txtToolDiffArgs.Text : null);

            if (cbxBigSwitch.SelectedIndex == 0)
            { // Allow all Web Service calls
                CApp.Prefs.RemovePref("app.service_traffic");
            }
            else if (cbxBigSwitch.SelectedIndex == 1)
            { // Prompt on every Web Service call
                CApp.Prefs.SetStringPref("app.service_traffic", "prompt");
            }
            else
            { // Blocked
                CApp.Prefs.SetStringPref("app.service_traffic", "forbidden");
                cbCheckForUpdates.Checked = false;
            }

            if (cbCheckForUpdates.Checked)
            {
                CApp.Prefs.RemovePref("app.updater.check_on_startup");
            }
            else
            {
                CApp.Prefs.SetBoolPref("app.updater.check_on_startup", false);
            }
        }

        private string PrepareHostlist(string text)
        {
            if (String.IsNullOrWhiteSpace(text)) return String.Empty;

            var hosts = new List<string>();
            var seenHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int tokenStart = -1;

            for (int i = 0; i <= text.Length; i++)
            {
                bool isSeparator = i == text.Length || Char.IsWhiteSpace(text[i]) || text[i] == ',' || text[i] == ';';
                if (isSeparator)
                {
                    if (tokenStart >= 0)
                    {
                        string host = text.Substring(tokenStart, i - tokenStart);
                        if (seenHosts.Add(host)) hosts.Add(host);
                        tokenStart = -1;
                    }
                }
                else if (tokenStart < 0)
                {
                    tokenStart = i;
                }
            }

            return String.Join(";", hosts);
        }

        private void tcOptions_Selecting(object sender, TabControlCancelEventArgs e)
        {
            if (e.TabPage == pageExtensions)
            {
                txtExtensionsList.Text = CApp.oExtensions.ToString(true);
            }
            if (e.TabPage == pageAppearance)
            {
                int iIndex = cbxFontSize.Items.IndexOf(CONFIG.flFontSize.ToString());
                if (iIndex < 0) iIndex = 1;  // Default to 10pt
                cbxFontSize.SelectedIndex = iIndex;
                btnSetColorReadonly.BackColor = CONFIG.colorDisabledEdit;
                btnSetColorMark.BackColor = CONFIG.colorHighlight;
            }
        }

        private void frmOptions_Load(object sender, EventArgs e)
        {
            txtExtensionsList.BackColor = CONFIG.colorDisabledEdit;
        }

        private void btnSetColorReadonly_Click(object sender, EventArgs e)
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.AnyColor = true;
                dlg.FullOpen = true;
                dlg.CustomColors = new int[] { ColorTranslator.ToOle(CONFIG.COLOR_DEFAULT_DISABLEDEDIT) };
                dlg.Color = CONFIG.colorDisabledEdit;
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    btnSetColorReadonly.BackColor = dlg.Color;

                    // BUG: This shouldn't take effect until the user pressed SAVE,
                    // but they can't click SAVE in Viewer mode... hrmph.
                    CONFIG.colorDisabledEdit = dlg.Color;
                }
            }
        }

        private void btnSetColorMark_Click(object sender, EventArgs e)
        {
            using (ColorDialog dlg = new ColorDialog())
            {
                dlg.AnyColor = true; dlg.FullOpen = true;
                dlg.Color = CONFIG.colorHighlight;
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    btnSetColorMark.BackColor = dlg.Color;

                    // BUG: This shouldn't take effect until the user pressed OK,
                    // but they can't in Viewer mode... hrmph.
                    CONFIG.colorHighlight = dlg.Color;
                }
            }
        }

        private void cbxFontSize_SelectionChangeCommitted(object sender, EventArgs e)
        {
            CApp.UI.actSetFontSize(float.Parse(cbxFontSize.SelectedItem.ToString()));
        }

        private void cbIgnoreUpstreamCertErrors_CheckedChanged(object sender, EventArgs e)
        {
            cbIgnoreUpstreamCertErrors.ForeColor = cbIgnoreUpstreamCertErrors.Checked ? Color.Red : SystemColors.ControlText;
        }

        private void lnkGetExtensions_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            Utilities.LaunchHyperlink(CONFIG.GetURL("GetExtensions"));
        }

        private void btnPickTextEditor_Click(object sender, EventArgs e)
        {
            var sNew = Utilities.ObtainOpenFilename("Select Text Editor", "Executable Files|*.exe|All Files|*.*", txtToolTextEditor.Text);
            if (sNew.HasText()) { txtToolTextEditor.Text = sNew; txtToolTextEditor.Modified = true; }
        }

        private void btnPickScriptEditor_Click(object sender, EventArgs e)
        {
            var sNew = Utilities.ObtainOpenFilename("Select Script Editor", "Executable Files|*.exe|All Files|*.*", txtToolScriptEditor.Text);
            if (sNew.HasText()) { txtToolScriptEditor.Text = sNew; txtToolScriptEditor.Modified = true; }
        }

        private void btnPickDiffTool_Click(object sender, EventArgs e)
        {
            var sNew = Utilities.ObtainOpenFilename("Select Diff Tool", "Executable Files|*.exe|All Files|*.*", txtToolDiff.Text);
            if (sNew.HasText()) { txtToolDiff.Text = sNew; txtToolDiff.Modified = true; }
        }

        private void miClearLeafCerts_Click(object sender, EventArgs e)
        {
            // TODO: We shouldn't be doing it like this. We should ask the CaptureEngine for the provider
            // and it should create it on demand if it needs to.
            CertEnrollCertificateProvider certMaker = new CaptureEngine.CertEnrollCertificateProvider();
            certMaker.ClearCache(false);
        }

        private void miHTTPSResetAllCerts_Click(object sender, EventArgs e)
        {
            // We need to disable HTTPS decryption on the running instance because
            // otherwise we could end up recreating the certificates while we're in the middle
            // of blowing them away.
            cbDecryptHTTPS.Checked = false;
            CApp.Prefs.SetBoolPref("proxy.decrypt_https", false);


            // TODO: We shouldn't be doing it like this. We should ask the CaptureEngine for the provider
            // and it should create it on demand if it needs to.
            CertEnrollCertificateProvider certMaker = new CaptureEngine.CertEnrollCertificateProvider();
            certMaker.ClearCache(true);
            certMaker.EnsureRootTrust();
        }

        private void btnHTTPSActions_Click(object sender, EventArgs e)
        {
            Point pvOrigin = btnHTTPSActions.PointToScreen(new Point(0, btnHTTPSActions.Height));
            mnuHTTPSActions.Show(pvOrigin, ToolStripDropDownDirection.BelowRight);
        }

        private void lnkHostDecryptionMode_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            bool bSkipMode = CApp.Prefs.GetBoolPref("proxy.https.decryption_list.is_skip_mode", true);
            bSkipMode = !bSkipMode;
            CApp.Prefs.SetBoolPref("proxy.https.decryption_list.is_skip_mode", bSkipMode);
            UpdateDecryptionLabel();
        }

        private void cbDecryptHTTPS_Click(object sender, EventArgs e)
        {
            if (!cbDecryptHTTPS.Checked || CONFIG.isViewerMode) return;

            try
            {
                var certificateProvider = new CaptureEngine.CertEnrollCertificateProvider();
                if (!certificateProvider.EnsureRootTrust())
                    throw new InvalidOperationException("The Clearinet root certificate could not be trusted.");
            }
            catch (Exception eX)
            {
                cbDecryptHTTPS.Checked = false;
                CApp.ReportException(eX, "HTTPS Decryption", "Failed to create or trust the Clearinet root certificate.");
            }
        }
    }
}
