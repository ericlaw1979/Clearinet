using Clearinet.CaptureEngine;
using Clearinet.UI;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Clearinet
{
    public partial class frmViewer : Form
    {
        ToolStripMenuItem miHelpTroubleshootFilters = new ToolStripMenuItem("&Troubleshoot Filters");

        public frmViewer()
        {
            InitializeComponent();

            // DeviceDpi requires .NET Framework 4.7+ (supported on 4.8.1) and PerMonitorV2 / System DPI awareness
            // Ensure the ImageList's native HIMAGELIST handle is disposed with the Form
            ImageList exchangeIcons = ExchangeIconStrip.CreateImageList(this.DeviceDpi);
            if (this.components == null) this.components = new System.ComponentModel.Container();
            this.components.Add(exchangeIcons);
            this.lvExchanges.SmallImageList = exchangeIcons;

            // TODO: This is a hack. Eventually we will be smarter.
            lvExchanges.ConfigureColumn(colID.Index, ColumnSortType.Numeric);
            lvExchanges.ConfigureColumn(colResult.Index, ColumnSortType.Numeric);
            lvExchanges.ConfigureColumn(colResponseSize.Index, ColumnSortType.Numeric);

            mruRecents = new MRU(CApp.Prefs.GetInt32Pref("app.ui.mru.max", 12), CONFIG.GetRegistryPath("MRU"));
            if (CONFIG.isViewerMode)
            {
                this.Text = $"Clearinet Viewer";
                tsmiNameViewer.Visible = true;
                this.lvExchanges.EmptyText = "No Exchanges are loaded";
                // Consider: Automatically rename this viewer if another is already running.
                tssbCapture.Enabled = miFileAttach.Enabled = false;
            }
        }

        /// <summary>
        /// Prevent UI flashing. The degree to which this helps with tearing in the Inspector UIs
        /// is AMAZING, but it seems to make things slightly glitchier for the Exchanges list???
        /// </summary>
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x02000000; // WS_EX_COMPOSITED
                return cp;
            }
        }

        /// <summary>
        /// Used to tell the user to Select one or more Exchanges to inspect
        /// </summary>
        private Label lblInspectorInstruction;
        private readonly MRU mruRecents;
        private NotifyIcon trayIcon;
        private FormWindowState trayRestoreState;
        private readonly Stopwatch toolbarStopwatch = new Stopwatch();

        private readonly static System.Windows.Forms.Timer timerReportUpdater = new System.Windows.Forms.Timer();
        private bool _didHandleWindowsShutdown;

        private void miFileExit_Click(object sender, EventArgs e)
        {
            this.Close();
        }

        private void miHelpAbout_Click(object sender, EventArgs e)
        {
            frmAbout f = new frmAbout();
            f.ShowDialog(this);
        }

        #region ACTIONS
        public void actMinimizeToTray()
        {
            if (trayIcon == null)
            {
                trayIcon = new NotifyIcon(components) { Icon = this.Icon };
                trayIcon.MouseClick += trayIcon_MouseClick;
            }
            if (!trayIcon.Visible)
            {
                trayRestoreState = WindowState == FormWindowState.Minimized ? FormWindowState.Normal : WindowState;
            }
            UpdateTrayTooltip();
            trayIcon.Visible = true;
            WindowState = FormWindowState.Minimized;
            Hide();
        }

        private void UpdateTrayTooltip()
        {
            trayIcon.Text = $"Clearinet Web Debugger\nCapture: {(CApp.isAttached ? "Attached" : "Not Attached")}\nExchanges: {lvExchanges.TotalCount:N0}";
        }

        private void trayIcon_MouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            actActivateMainWindow();
        }

        // legacy script api
        public void actRestoreWindow()
        {
            actActivateMainWindow();
        }
        private void actActivateMainWindow()
        {
            if (trayIcon != null && trayIcon.Visible)
            {
                Show();
                WindowState = trayRestoreState;
                trayIcon.Visible = false;
            }
            else
            {
                Show();
            }
            if (!Win32UI.BringWindowToForeground(Handle))
            {
                Debug.Assert(false);
                // CApp.Log.Log("Unable to bring the main Clearinet window to the foreground.");
            }
        }

        /// <summary>
        /// Flashes the window once without activating it.
        /// </summary>
        public void actFlashWindow()
        {
            // TODO: Should we have a variant of this that calls FlashWindowEx to demand the user activate the window to stop the flashing?
            // fwi.dwFlags = FLASHW_ALL | FLASHW_TIMERNOFG; // Flash taskbar & caption until window comes to foreground
            Win32UI.FlashWindow(Handle, true);
        }

        public bool actActivateTab(string sTabTitle)
        {
            return Win32UI.activateTitledTab(sTabTitle, tabsViews);
        }
        public bool ActivateRequestInspector(string sTabTitle)
        {
            return Win32UI.activateTitledTab(sTabTitle, tabsRequest);
        }
        public bool ActivateResponseInspector(string sTabTitle)
        {
            return Win32UI.activateTitledTab(sTabTitle, tabsResponse);
        }

        // Script-friendly shim: accepts a JScript.NET function object. This
        // is messy because JScript.NET doesn't support generics or mapping to delegates,
        // so we have to use reflection to invoke the function.
        public void actSelectExchanges(object oCriteriaChecker, int iMatchAtMost = Int32.MaxValue, bool bClearSelectionFirst = true)
        {
            if (oCriteriaChecker == null) throw new ArgumentNullException(nameof(oCriteriaChecker));

            actSelectExchangesMatchingCriteria(
                (x) => InvokeScriptPredicate(oCriteriaChecker, x),
                iMatchAtMost,
                bClearSelectionFirst
            );
        }

        private static bool InvokeScriptPredicate(object checker, Exchange xc)
        {
            if (checker == null) throw new ArgumentNullException(nameof(checker));
            object result;

            // try Invoke/Call methods (including non-public)
            var flags = System.Reflection.BindingFlags.Instance |
                        System.Reflection.BindingFlags.Public |
                        System.Reflection.BindingFlags.NonPublic;

            foreach (var mi in checker.GetType().GetMethods(flags))
            {
                if (mi.Name != "Invoke" && mi.Name != "Call") continue;

                var p = mi.GetParameters();
                try
                {
                    if (p.Length == 2 && p[0].ParameterType == typeof(object[]) && p[1].ParameterType == typeof(object))
                    {
                        result = mi.Invoke(checker, new object[] { new object[] { xc }, null });
                        return result as bool? ?? false; // CoerceNullableBool(result);
                    }
                }
                catch
                {
                    // try next overload
                }
            }

            throw new ArgumentException(
                "Script callback object is not invokable. Type=" + checker.GetType().FullName,
                nameof(checker));
        }

        // TODO: The word you're looking for is Predicate 

        public void actSelectExchangesMatchingCriteria(Func<Exchange, bool?> oCriteriaChecker, int iMatchAtMost = Int32.MaxValue, bool bClearSelectionFirst = true)
        {
            CApp.PauseReporting = true;
            lvExchanges.BeginUpdate();
            if (bClearSelectionFirst) lvExchanges.SelectNone();
            int iMatches = 0;
            foreach (ListViewItem lvi in lvExchanges.Items)
            {
                Exchange x = lvi.Tag as Exchange;
                if (oCriteriaChecker(x) == true)
                {
                    ++iMatches;
                    lvi.Selected = true;
                    if (iMatches >= iMatchAtMost) break;
                }
            }
            lvExchanges.EndUpdate();

            CApp.PauseReporting = false;
            actUpdateInspector(true, true);
        }

        // legacy script API
        public void actExit()
        {
            this.Close();
        }
        public void actShowTextransform(string sText)
        {
            frmTextWizard oFrm = new frmTextWizard(sText)
            {
                Left = this.Left + 100,
                Top = this.Top + 100
            };
            oFrm.Show(this);
        }
        // Old name for backwards compatibility with scripts that call this method.
        public void actShowTextWizard(string sText)
        {
            actShowTextransform(sText);
        }
        public void actSpawnViewer()
        {
            // Respawn the currently-executing application in Viewer mode.
            Process.Start(Application.ExecutablePath, "-viewer");
        }
        public void actShowOptions()
        {
            frmOptions oFrm = new frmOptions
            {
                Left = this.Left + 100,
                Top = this.Top + 100
            };
            oFrm.ShowDialog(this);
        }

        public void actCopyCURLCommands(Exchange[] arrExch)
        {
            if (arrExch.Length < 1) return;
            try
            {
                string flavor = CApp.Prefs.GetStringPref("app.copy.curl.flavor", "powershell");
                if (!flavor.OICEquals("powershell") && !flavor.OICEquals("cmd"))
                {
                    flavor = "powershell";
                }
                StringBuilder commands = new StringBuilder();
                foreach (Exchange exch in arrExch)
                {
                    commands.AppendLine(FormatCURLCommand(exch, flavor.OICEquals("cmd")));
                }
                PlatformAPI.WriteToClipboard(commands.ToString());
            }
            catch (Exception eX) { CApp.ReportException(eX, "Copy as CURL failed"); }
        }

        public void actCopyPowerShellCommands(Exchange[] arrExch)
        {
            CopyRequestsAsCode(arrExch, RequestCodeExport.FormatPowerShellCommand, "Copy as PowerShell failed");
        }

        public void actCopyFetchCalls(Exchange[] arrExch)
        {
            CopyRequestsAsCode(arrExch, RequestCodeExport.FormatFetchCall, "Copy as JavaScript fetch() failed");
        }

        private static void CopyRequestsAsCode(Exchange[] arrExch, Func<Exchange, string> formatter, string failureTitle)
        {
            if (arrExch.Length < 1) return;
            try
            {
                StringBuilder lines = new StringBuilder();
                foreach (Exchange exch in arrExch)
                {
                    lines.AppendLine(formatter(exch));
                }
                PlatformAPI.WriteToClipboard(lines.ToString());
            }
            catch (Exception eX) { CApp.ReportException(eX, failureTitle); }
        }

        private static string FormatCURLCommand(Exchange exch, bool forCommandPrompt)
        {
            HTTPRequestHeaders headers = exch.RequestHeaders;
            if (headers == null || !headers.HTTPMethod.HasText())
            {
                throw new InvalidDataException($"Exchange #{exch.id} has no request headers or method.");
            }
            StringBuilder command = new StringBuilder("curl.exe --disable");
            StringBuilder config = new StringBuilder("& { $OutputEncoding = New-Object Text.UTF8Encoding; @(");
            bool firstOption = true;
            void AddOption(string name, string value = null)
            {
                command.Append(" --").Append(name);
                if (value != null) command.Append(' ').Append(QuoteCURLCmdArgument(value));
                if (!firstOption) config.Append(", ");
                firstOption = false;
                string line = name;
                if (value != null)
                {
                    line += " = \"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"")
                        .Replace("\r", "\\r").Replace("\n", "\\n").Replace("\t", "\\t") + "\"";
                }
                config.Append('\'').Append(line.Replace("'", "''")).Append('\'');
            }
            AddOption("globoff");
            AddOption("path-as-is");
            AddOption("url", exch.fullUrl);
            AddOption("request", headers.HTTPMethod);
            switch (headers.HTTPVersion)
            {
                case "HTTP/1.0": AddOption("http1.0"); break;
                case "HTTP/1.1": AddOption("http1.1"); break;
                case "HTTP/2":
                case "HTTP/2.0": AddOption("http2"); break;
                case "HTTP/3":
                case "HTTP/3.0": AddOption("http3-only"); break;
                default: throw new InvalidDataException($"Unsupported HTTP version: {headers.HTTPVersion}");
            }
            bool isHead = headers.HTTPMethod.OICEquals("HEAD");
            if (isHead && !exch.RequestBody.HasData()) AddOption("head");

            foreach (HTTPHeaderItem header in headers)
            {
                if (header.Name.OICEquals("Transfer-Encoding")) continue;
                if (header.Name.OICEquals("Content-Length") && !isHead) continue;
                AddOption("header", header.Name + (header.Value.Length == 0 ? ";" : ": " + header.Value));
            }
            // Suppress headers that curl would otherwise add to the request.
            foreach (string name in new[] { "Accept", "User-Agent", "Content-Type", "Expect" })
            {
                if (!headers.Exists(name)) AddOption("header", name + ":");
            }

            byte[] body = exch.RequestBody ?? Array.Empty<byte>();
            if (headers.Exists("Transfer-Encoding"))
            {
                HTTPRequestHeaders transferHeaders = headers.Clone();
                transferHeaders.Remove("Content-Encoding");
                body = Parser.DecodeBodyFromHeaders(transferHeaders, body);
            }
            if (body.Length > 0 || (!isHead && headers.ExistsAny("Content-Length", "Transfer-Encoding")))
            {
                bool shortPlaintext = body.Length <= 1024;
                for (int i = 0; shortPlaintext && i < body.Length; ++i)
                {
                    shortPlaintext = body[i] >= 0x20 && body[i] <= 0x7e;
                }
                AddOption(shortPlaintext ? "data-raw" : "data-binary",
                    shortPlaintext ? Encoding.ASCII.GetString(body) : "@YOURREQUESTBODYBINARYFILEHERE.DAT");
            }
            config.Append(") | curl.exe --disable --config - }");
            return forCommandPrompt ? command.ToString() : config.ToString();
        }

        private static string QuoteCURLCmdArgument(string value)
        {
            if (value.IndexOfAny(new[] { '\0', '\r', '\n' }) >= 0)
            {
                throw new InvalidDataException("CURL command arguments cannot contain NUL characters or line breaks.");
            }
            StringBuilder quoted = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char c in value)
            {
                if (c == '\\')
                {
                    ++backslashes;
                    continue;
                }
                quoted.Append('\\', c == '"' ? backslashes * 2 + 1 : backslashes).Append(c);
                backslashes = 0;
            }
            quoted.Append('\\', backslashes * 2).Append('"');
            StringBuilder escaped = new StringBuilder();
            foreach (char c in quoted.ToString())
            {
                if ("^&|<>()\"%".IndexOf(c) >= 0) escaped.Append('^');
                escaped.Append(c);
            }
            return escaped.ToString();
        }
        #endregion ACTIONS

        private void miTextWizard_Click(object sender, EventArgs e)
        {
            actShowTextransform(null);
        }

        private void miViewStayOnTop_CheckedChanged(object sender, EventArgs e)
        {
            CApp.Prefs.SetBoolPref("app.ui.stayontop", miViewStayOnTop.Checked);
        }
        private void miViewAutoScroll_Click(object sender, EventArgs e)
        {
            CApp.Prefs.SetBoolPref("app.ui.exchangelist.autoscroll", miViewAutoScroll.Checked);
        }
        private void miViewSquish_Click(object sender, EventArgs e)
        {
            actToggleSquish();
        }
        private void miViewMinimize_Click(object sender, EventArgs e)
        {
            actMinimizeToTray();
        }
        private void miViewStatistics_Click(object sender, EventArgs e)
        {
            Win32UI.activateTitledTab("Statistics", tabsViews);
        }

        private void miViewInspectors_Click(object sender, EventArgs e)
        {
            Win32UI.activateTitledTab("Inspectors", tabsViews);
        }
        private void miViewComposer_Click(object sender, EventArgs e)
        {
            Win32UI.activateTitledTab("Composer", tabsViews);
        }
        private void miViewRefresh_Click(object sender, EventArgs e)
        {
            actRefreshUI(false);
            Exchange[] arrEx = GetSelectedExchanges();
            foreach (Exchange xc in arrEx)
            {
                UpdateViewItem(xc);
            }
        }

        public Exchange[] GetSelectedExchanges()
        {
            return lvExchanges.GetSelectedExchanges();
        }

        public Exchange[] GetAllExchanges()
        {
            return lvExchanges.GetAllVisibleExchanges();
        }

        /// <summary>
        /// Update the Inspector and Status bar.
        /// LEGACY API. Do not rename.
        /// </summary>
        public void actRefreshUI(bool bBecauseSelectionChanged)
        {
            // TODO: This should ensure that all inspectors are selected properly,
            // any info shown for the current Exchange in the status bar is correct, etc.
            if (CApp.isClosing) return;
            actUpdateInspector(true, true);

            actReportStatistics();

            int cSelected = lvExchanges.SelectedCount;
            if (cSelected == 1)
            {
                var xc = GetFirstSelectedExchange();
                if (xc.HTTPMethodIs("CONNECT"))
                {
                    if (xc.BitFlags.HasFlag(ExchangeFlags.IsBlindTunnel) && xc.state < ExchangeState.Done)
                    {
                        tslInfo.Text = $"Active blind tunnel to '{xc.host}'. Bytes out: {xc["Tunnel-ByteCount-FromClient"]}, in: {xc["Tunnel-ByteCount-FromServer"]}.";
                    }
                    else
                    {
                        tslInfo.Text = $"Tunnel to {xc.fullUrl}.";
                    }
                }
                else
                {
                    tslInfo.Text = xc?.fullUrl ?? string.Empty;
                }
            }
        }

        private void miFileNewViewer_Click(object sender, EventArgs e)
        {
            actSpawnViewer();
        }

        private void miToolsOptions_Click(object sender, EventArgs e)
        {
            actShowOptions();
        }


        /// <summary>
        /// The main entry point for the application.
        /// </summary>
        [STAThread]
        static void Main(string[] arrArgs)
        {
            // Application.SetUnhandledExceptionMode tells a Windows Forms application how to handle uncaught exceptions on UI threads.
            AppDomain.CurrentDomain.UnhandledException += new UnhandledExceptionEventHandler(frmViewer.UnhandledExceptionHandler);
            frmViewer.RunApp(arrArgs);
        }

        private static void RunApp(string[] arrArgs)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // It seems likely that we'll need to declare DarkMode early before
            // we create any UI.
            // ThemeManager.SetAppToDarkMode();
            CONFIG.RetrieveUrgentSettings();
            frmSplashScreen.CreateAndShow();
            if (!CONFIG.isQuietMode)
            {
                #region SafeMode
                if (Keys.Shift == Control.ModifierKeys)
                {
                    if (DialogResult.Yes ==
                        MessageBox.Show("The SHIFT key is down. Would you like to reset to Clearinet's default appearance?", "Clearinet Safe Mode",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2, MessageBoxOptions.ServiceNotification))
                    {
                        CONFIG.RevertToDefaultAppearance();
                    }
                }
                #endregion SafeMode
            }

            if (CONFIG.isCleanupMode)
            {
                frmSplashScreen.SetStatusText("Cleaning up...");

                if (WinINETInterop.CurrentProxyServer().OICStartsWithAny("127.0.0.1:", "localhost:"))
                {
                    WinINETInterop.RestoreDefaultProxySettings();
                    MessageBox.Show("Clearinet was still running when Windows exited.\n"
                                  + "Stale proxy settings have been reverted.", "Proxy Settings Cleanup");
                }

                frmSplashScreen.CloseSplashScreen();
                return;
            }
            if (CONFIG.isPreuninstallMode)
            {
                frmSplashScreen.SetStatusText("Preparing for uninstall...");

                // Ensure that nobody thinks we're still the proxy.
                if (WinINETInterop.CurrentProxyServer().OICStartsWithAny("127.0.0.1:", "localhost:"))
                {
                    WinINETInterop.RestoreDefaultProxySettings();
                }

                Debug.Assert(null == CApp._captureEngineRuntime);
                // TODO: ARCH: Silly that we have to create a whole CaptureEngineRuntime just to clear the certs.
                // We should have a static method for this.
                var crt = new CaptureEngineRuntime(new CaptureEngineOptions(IPAddress.Loopback, 0));
                crt.ClearAllCerts();

                frmSplashScreen.CloseSplashScreen();
                MessageBox.Show("Certificate cleanup has completed.", "Uninstalling");
                return;
            }

            bool bMutexAcquired;
            Mutex oMutex;

            frmSplashScreen.SetStatusText("Checking for running instance...");
            try
            {
                string sMutexName = CONFIG.isViewerMode ? $"Global\\ClearinetViewer_{Environment.TickCount}" : $"Global\\ClearinetUser_{Environment.UserName}";
                oMutex = new Mutex(false, sMutexName);
            }
            catch (Exception eX)
            {
                frmSplashScreen.CloseSplashScreen();
                CApp.ReportException(eX, "Clearinet", "Failed to obtain mutex for single-instance enforcement.");
                return;
            }
            using (oMutex)
            {
                bMutexAcquired = true;
                if (!oMutex.WaitOne(200))
                {
                    bMutexAcquired = false;
                    frmSplashScreen.CloseSplashScreen();
                    activatePriorInstance(arrArgs);
                    Win32UI.BringTitledWindowToForeground("Clearinet Web Debugger");
                    return;
                }

                frmSplashScreen.SetStatusText("Creating user interface...");

                CApp._frmMain = new frmViewer();

                frmSplashScreen.SetStatusText("Loading extensions...");
                CApp.oExtensions = new Extensions();
                CApp.oTranscoders = new Transcoders();
                doPopulateInspectorTabs(CApp.UI.tabsRequest, CApp.UI.tabsResponse, "MainWindow");

                SAZFile.SupplyPassword = (string sPath) =>
                {
                    var fpo = new frmPrompt.PromptOptions()
                    {
                        Kind = frmPrompt.PromptKind.Password,
                        OwnerWindow = CApp.UI,
                        ReturnNullOnCancel = true,
                        Title = "Password-Protected Session Archive",
                        PromptText = $"The archive '{PlatformAPI.CompactPath(sPath, 50)}' is encrypted.\r\n\r\nEnter the password to load it:"
                    };
                    return frmPrompt.GetUserString(fpo);
                };

                CApp.UI.createHotkeyIPCWindow();            // NB: This must happen *before* the Script Engine is created.
                frmSplashScreen.SetStatusText("Loading script engine...");
                CApp.CreateScriptEngine();
                frmSplashScreen.SetStatusText("Ready to show user interface...");

                Application.Run(CApp._frmMain);
                if (bMutexAcquired) oMutex.ReleaseMutex();  // Holds the mutex until the app exits.
            }
        }

        private static void activatePriorInstance(string[] arrArgs)
        {
            string sMessage = string.Join("\n", arrArgs);
            if (!HiddenExecActionTargetWindow.SendToRunningInstance(sMessage))
            {
                Trace.WriteLine("[Clearinet] Failed to send command to running instance.");
            }
        }

        // Called by both the main UI *and* in InspectInNewWindow
        private static void AddInspectorPageInOrder(List<KeyValuePair<int, TabPage>> pages, int order, TabPage page)
        {
            int index = 0;
            while (index < pages.Count && pages[index].Key <= order)
            {
                index++;
            }
            pages.Insert(index, new KeyValuePair<int, TabPage>(order, page));
        }

        internal static void doPopulateInspectorTabs(TabControl tabsRequest, TabControl tabsResponse, string Context)
        {
            var requestPages = new List<KeyValuePair<int, TabPage>>();
            foreach (Type tRI in CApp.oExtensions.m_RequestInspectors.Values)
            {
                try
                {
                    RequestInspectorBase oRI = (RequestInspectorBase)Activator.CreateInstance(tRI);
                    if ((oRI.GetFlags().HasFlag(InspectorFlags.HideInNewWindow) &&
                        Context == "NewWindow"))
                    {
                        continue;
                    }
                    // Create a Tab with the title, but don't tell the Inspector about
                    // its tab yet. We'll only do that if the user actively selects that tab.
                    TabPage pageNew = new TabPage
                    {
                        Tag = oRI,
                        Text = oRI.TabTitle
                    };
                    if (Context != "NewWindow")
                    {
                        pageNew.Validating += new CancelEventHandler(CApp.UI.commitAnyRequestChanges);
                        pageNew.CausesValidation = true;
                    }
                    AddInspectorPageInOrder(requestPages, oRI.GetOrder(), pageNew);
                }
                catch (Exception eX) { CApp.ReportException(eX, "Inspector failed"); }
            }
            foreach (KeyValuePair<int, TabPage> page in requestPages)
            {
                tabsRequest.TabPages.Add(page.Value);
            }

            var responsePages = new List<KeyValuePair<int, TabPage>>();
            foreach (Type tRI in CApp.oExtensions.m_ResponseInspectors.Values)
            {
                try
                {
                    ResponseInspectorBase oRI = (ResponseInspectorBase)Activator.CreateInstance(tRI);
                    if ((oRI.GetFlags().HasFlag(InspectorFlags.HideInNewWindow) &&
                        Context == "NewWindow") ||
                        (oRI.GetFlags().HasFlag(InspectorFlags.HideInAutoResponder) &&
                        Context == "AutoResponder"))
                    {
                        continue;
                    }
                    // Create a Tab with the title, but don't tell the Inspector about
                    // its tab yet.
                    //
                    // We'll only do that if the user actively selects that tab, so that
                    // we don't create any heavyweight UI for tabs that the user does not
                    // ever use.
                    TabPage pageNew = new TabPage
                    {
                        Tag = oRI,
                        Text = oRI.TabTitle
                    };
                    if (Context != "NewWindow")
                    {
                        pageNew.Validating += new CancelEventHandler(CApp.UI.commitAnyResponseChanges);
                        pageNew.CausesValidation = true;
                    }
                    AddInspectorPageInOrder(responsePages, oRI.GetOrder(), pageNew);
                }
                catch (Exception eX) { CApp.ReportException(eX, "Inspector failed"); }
            }
            foreach (KeyValuePair<int, TabPage> page in responsePages)
            {
                tabsResponse.TabPages.Add(page.Value);
            }
        }

        private void commitAnyRequestChanges(object sender, CancelEventArgs cea)
        {
            if (CApp.isClosing) return;
            var ri = CurrentRequestInspector;
            var xc = GetFirstSelectedExchange();
            if (null != ri && null != xc && ri.CommitAnyChanges(xc))
            {
                SetStatusText($"Committed request changes from '{ri.TabTitle}' at {DateTime.Now:T}");
            }
        }

        private void commitAnyResponseChanges(object sender, CancelEventArgs cea)
        {
            if (CApp.isClosing) return;
            var ri = CurrentResponseInspector;
            var xc = GetFirstSelectedExchange();
            if (null != ri && null != xc && ri.CommitAnyChanges(xc))
            {
                SetStatusText($"Committed response changes from '{ri.TabTitle}' at {DateTime.Now:T}");
            }
        }

        private RequestInspectorBase CurrentRequestInspector => tabsRequest.SelectedTab?.Tag as RequestInspectorBase;

        private ResponseInspectorBase CurrentResponseInspector => tabsResponse.SelectedTab?.Tag as ResponseInspectorBase;

        static void UnhandledExceptionHandler(object sender, UnhandledExceptionEventArgs e)
        {
            Exception ex = (Exception)e.ExceptionObject;
            MessageBox.Show($"An unhandled exception occurred:\r\n\r\n{Utilities.DescribeException(ex)}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }

        /// <summary>
        /// React to changes in the "app.ui" namespace.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="pceaChange"></param>
        private void OnPrefChange(object sender, PrefChangeEventArgs pceaChange)
        {
            if (CApp.isClosing) return;

            // Note: This event handler is called back on a threadpool thread, so if
            // you hope to manipulate the UI, you need to do so from an Invoked delegate
            switch (pceaChange.PrefName)
            {
                case "app.ui.stayontop":
                    CApp.UIInvokeAsync(() => miViewStayOnTop.Checked = TopMost = pceaChange.ValueBool);
                    break;
                case "app.ui.toolbar.lookupcuetext":
                    CApp.UIInvokeAsync(() => Win32UI.SetCueText(tstxtLookup.Control, pceaChange.ValueString));
                    break;
                case "app.ui.rules.autodecompress":
                    CApp.UIInvokeAsync(() =>
                    {
                        miRulesAutoDecode.Checked = pceaChange.ValueBool;
                        tsbDecompress.Checked = pceaChange.ValueBool;
                    });
                    break;
                case "app.ui.rules.hide_connects":
                    CApp.UIInvokeAsync(() => miRulesHideCONNECTs.Checked = pceaChange.ValueBool);
                    break;
                case "app.ui.rules.hide_images":
                    CApp.UIInvokeAsync(() => miRulesHideImages.Checked = pceaChange.ValueBool);
                    break;
                case "app.ui.help.troubleshoot_filters":
                    CApp.UIInvokeAsync(() => miHelpTroubleshootFilters.Checked = pceaChange.ValueBool);
                    break;
            }
        }

        /// <summary>
        /// Set initial UI states based on preferences.
        /// TODO: Do we need to do it this way, or could we attach the watcher earlier?
        /// </summary>
        private void InitializeUIFromPrefs()
        {
            miViewStayOnTop.Checked = CApp.Prefs.GetBoolPref("app.ui.stayontop", false);
            if (miViewStayOnTop.Checked) TopMost = true;

            miViewAutoScroll.Checked = CApp.Prefs.GetBoolPref("app.ui.exchangelist.autoscroll", true);
            lvExchanges.updateIntervalMS = (uint)CApp.Prefs.GetInt32Pref("app.ui.exchangelist.updateinterval", 80);

            int keepOnly = CApp.Prefs.GetInt32Pref("app.ui.exchangelist.keep_only");
            tsddbKeepOnly.Text = "Keep: " + (keepOnly == 0 ? "All Exchanges" : $"{keepOnly} Exchanges");

            // TODO: Does this work properly if we're in the middle of a SuspendLayout?
            // Trace.WriteLine($"[Clearinet] Initializing UI from prefs: splitterMain.SplitPosition={splitterMain.SplitPosition}, splitRequestResponse.SplitPosition={splitRequestResponse.SplitPosition}");
            splitRequestResponse.SplitPosition =
                CApp.Prefs.GetInt32Pref("app.ui.inspector.splitter", splitRequestResponse.SplitPosition);
            splitterMain.SplitPosition = CApp.Prefs.GetInt32Pref("app.ui.main.splitter", splitterMain.SplitPosition);
            // Trace.WriteLine($"[Clearinet] Initialized UI from prefs: splitterMain.SplitPosition={splitterMain.SplitPosition}, splitRequestResponse.SplitPosition={splitRequestResponse.SplitPosition}");

            // Set current state of RULES menu items. 
            // ISSUE: Do we need this? We could do it in the DROPDOWN opening event?
            miRulesRequireAuth.Checked = CApp.Prefs.GetBoolPref("app.ui.rules.ephemeral.require_proxy_auth");
            miRulesAutoDecode.Checked = tsbDecompress.Checked = CApp.Prefs.GetBoolPref("app.ui.rules.autodecompress");
            miRulesHideCONNECTs.Checked = CApp.Prefs.GetBoolPref("app.ui.rules.hide_connects");
            miRulesHideImages.Checked = CApp.Prefs.GetBoolPref("app.ui.rules.hide_images");
            miRulesHosts.Checked = CApp.Prefs.GetBoolPref("app.host_remapping.enabled", false);

            miHelpTroubleshootFilters.Checked = CApp.Prefs.GetBoolPref("app.ui.help.troubleshoot_filters", true);

            txtQuickExec.BackColor = CONFIG.GetColor("app.ui.colors.quickexec", txtQuickExec.BackColor);
            txtQuickExec.ForeColor = CONFIG.GetColor("app.ui.colors.quickexectext", txtQuickExec.ForeColor);

            CApp.Prefs.AddWatcher("app.ui.", OnPrefChange);

            if (CONFIG.isDarkMode)
            {
                ThemeManager.SetAppToDarkMode();
                ThemeManager.ApplyDarkMode(this);

                // Setting the column headers to "Nonclickable" makes them render in dark mode,
                // but it also disables sorting. We can probably fix this by handling the message
                // ourselves in the wndproc, but for now we'll just leave it alone.
                //
                // You'd think this would cause the headers to render in Dark Mode, but it actually
                // does the opposite. 
                // SetWindowTheme(headerHandle, "DarkMode_Explorer", "");
                //
                // lvExchanges.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            }
        }

        private void frmViewer_Load(object sender, EventArgs e)
        {
            // TODO: This entire function needs more exception catching

            try
            {
                CONFIG.RetrieveLayout(this);
                SuspendLayout();
                InitializeUIFromPrefs();

                // one-offs
                rtbLog.Font = new Font("Consolas", CONFIG.flFontSize);
            }
            finally
            {
                ResumeLayout();
            }

            // TODO: Add event handlers for allow back/forward mouse buttons to change between active tabs
            // TODO: Grab system network config
            rtbStatistics.BackColor = rtbLog.BackColor = CONFIG.colorDisabledEdit;
            lvExchanges.ApplyUserColumns(CApp.Prefs.GetStringPref("app.ui.exchangelist.user_columns", string.Empty));
            lvExchanges.ApplyColumnLayout(CApp.Prefs.GetStringPref("app.ui.exchangelist.column_layout", string.Empty));
            Win32UI.SetCueText(tstxtLookup.Control, CApp.Prefs.GetStringPref("app.ui.toolbar.lookupcuetext", "Search MDN..."));
            Win32UI.SetCueText(txtLogSearch, "Search log (Enter to find next)");

            tslVersion.Text = CApp.VersionString.TrimBefore("/");
            var keepOnlyMenu = (ToolStripDropDownMenu)tsddbKeepOnly.DropDown;
            keepOnlyMenu.ShowCheckMargin = false;
            keepOnlyMenu.ShowImageMargin = false;
            foreach (int limit in new[] { 100, 250, 500, 1000, 2500, 5000, 10000, 0 })
            {
                var item = new ToolStripMenuItem(limit == 0 ? "All Exchanges" : $"{limit} Exchanges") { Tag = limit };
                item.Click += tsddbKeepOnly_Click;
                tsddbKeepOnly.DropDownItems.Add(item);
            }

            CApp.ProxyAttach += HandleProxyAttached;
            CApp.ProxyDetach += HandleProxyDetached;
            frmSplashScreen.SetStatusText("Announcing boot...");

            CApp.OnAppBoot();       // ISSUE: We need to figure out whether to wait for the form to SHOW before calling this.
            this.Activate();
            frmSplashScreen.CloseSplashScreen();

            timerReportUpdater.Interval = 200; // MS. TODO: Make Configurable.
            timerReportUpdater.Tick += new EventHandler(timerReportUpdater_Tick);
            CApp.CalculateReport += UpdateStatisticsTab;

            // =========================== Move TODOs ===========================
            // Today, I only use the VS Designer on a 100% DPI device because otherwise
            // the VS designer corrupts the layout. So when working on other devices, I
            // have to manually add these event handlers until I can move them later.
            var logContextMenu = new ContextMenuStrip(components);
            ToolStripItem copyLogItem = logContextMenu.Items.Add("Copy", null, (s1, e1) => rtbLog.Copy());
            logContextMenu.Items.Add("Save...", null, (s1, e1) => SaveLog());
            logContextMenu.Items.Add("Clear Log", null, (s1, e1) => ClearLog());
            logContextMenu.Opening += (s1, e1) => copyLogItem.Enabled = rtbLog.SelectionLength > 0;
            rtbLog.ContextMenuStrip = logContextMenu;

            ToolStripMenuItem tsmiExchangeSelectChildren = new ToolStripMenuItem("Child Exchanges");
            tsmiExchangeSelectChildren.ShortcutKeyDisplayString = "C";
            this.miExchangeSelect.DropDownItems.Insert(0, tsmiExchangeSelectChildren);
            tsmiExchangeSelectChildren.Click += (s1, e1) =>
            {
                actSelectChildExchanges();
            };

            ToolStripMenuItem tsmiExchangeSelectParent = new ToolStripMenuItem("Parent Exchange");
            tsmiExchangeSelectParent.ShortcutKeyDisplayString = "P";
            this.miExchangeSelect.DropDownItems.Insert(0, tsmiExchangeSelectParent);
            tsmiExchangeSelectParent.Click += (s1, e1) =>
            {
                actSelectParentExchange();
            };


            miHelp.DropDownItems.Insert(3, miHelpTroubleshootFilters);
            miHelpTroubleshootFilters.CheckOnClick = true;
            miHelpTroubleshootFilters.CheckedChanged += miHelpTroubleshootFilters_CheckedChanged;

            miRules.DropDownOpening += (s1, e1) =>
            {
                miRulesRequireAuth.Checked = CApp.Prefs.GetBoolPref("app.ui.rules.ephemeral.require_proxy_auth");
                miRulesAutoDecode.Checked = tsbDecompress.Checked = CApp.Prefs.GetBoolPref("app.ui.rules.autodecompress");
                miRulesHideCONNECTs.Checked = CApp.Prefs.GetBoolPref("app.ui.rules.hide_connects");
                miRulesHideImages.Checked = CApp.Prefs.GetBoolPref("app.ui.rules.hide_images");
                miRulesHosts.Checked = CApp.Prefs.GetBoolPref("app.host_remapping.enabled", false);

            };

            // =========================== /End Move TODOs ===========================
            txtQuickExec.LoadHistory();
            CApp.gwHoneyDew.createGig("UpdateStatusBar", () => UpdateStatusBar(false), 250);
            CApp.gwHoneyDew.createGig("UpdateMemoryCounter", () => UpdateMemoryCounter(), 5000);

            CApp.EnsureCaptureEngineRunning();
            CONFIG.WriteCleanupRegistryKey();       // TODO: Is this where we want this?

            CApp.Log.Log($"{CONFIG.POLICIES}\n{CONFIG.OVERRIDES}");
            CApp.Log.Log($"[{DateTime.Now}] {CApp.VersionString} ready. OS: {Environment.OSVersion}. .NET: {Environment.Version}.\nUser: {Environment.UserName}. PID: {Process.GetCurrentProcess().Id}.\nCommandLine: {Environment.CommandLine}");

            // Notify the system that we're the proxy (exits immediately in Viewer mode).
            if (CApp.Prefs.GetBoolPref("app.attach_on_startup", false)  // TODO: Change after we have a proxy
                && !CONFIG.OVERRIDES.NoAttachOnStartup) { CApp.actAttachProxy(); }

            LoadAnyFiles(Environment.GetCommandLineArgs(), bSkipFirst: true);

            Task.Run(async () => await UpdateChecker.CheckForUpdatesAsync());
        }

        private void splitterMain_DoubleClick(object sender, EventArgs e)
        {
            if (splitterMain.SplitPosition > 100)
            {
                splitterMain.SplitPosition = 50;
            }
            else
            {
                splitterMain.SplitPosition = this.ClientSize.Width - 50;
            }
        }

        private void SplitRequestResponse_DoubleClick(object sender, EventArgs e)
        {
            // Toggle size of Inspector tabs to show either Request or Response.
            int tabHeaderHeightRequest = tabsRequest.Height - tabsRequest.DisplayRectangle.Height;
            int tabHeaderHeightResponse = tabsResponse.Height - tabsResponse.DisplayRectangle.Height;

            if (tabsRequest.Height > tabHeaderHeightRequest + 20)
            {
                // Minimize Request tab to just the header
                tabsRequest.Height = tabHeaderHeightRequest + 15;
            }
            else
            {
                // Maximize Request tab
                tabsRequest.Height = pageInspectors.DisplayRectangle.Height - (tabHeaderHeightResponse + 15);
            }
        }

        // TODO: Maybe move to App?
        private void createHotkeyIPCWindow()
        {
            if (CONFIG.isViewerMode) return; // Hotkeys and IPC are not supported in Viewer mode.
            if (null != CApp.messagingWindow) return; // Already created.
            CApp.messagingWindow = new HiddenExecActionTargetWindow(components);
            string globalHotkey = CApp.Prefs.GetStringPref("app.keys.global_hotkey", "Ctrl+Alt+F");
            if (!string.IsNullOrWhiteSpace(globalHotkey))
            {
                CApp.messagingWindow.RegisterHotKey(globalHotkey, actActivateMainWindow);
            }
        }

        private void miHelpViewHelp_Click(object sender, EventArgs e)
        {
            Utilities.LaunchHyperlink(CONFIG.GetURL("Help"));
        }

        private void actDiffExchanges()
        {
            if (lvExchanges.SelectedCount != 2) return;
            Exchange x1 = lvExchanges.SelectedItems[0].Tag as Exchange;
            Exchange x2 = lvExchanges.SelectedItems[1].Tag as Exchange;
            if (null == x1 || null == x2) return;
            CApp.UI.SetStatusText($"Diffing Exchange #{x1.id} and Exchange #{x2.id}...");
            // TODO: Offer a "Smart Diff" that ignores expected value changes (e.g. Date) and orders 
            // the headers first by whether they differ.
            Utilities.DiffExchanges(x1, x2);
        }

        public void actInspectInNewWindow(Exchange xc = null)
        {
            Exchange[] arrXC;
            if (null != xc) { arrXC = new Exchange[] { xc }; }
            else
            {
                arrXC = GetSelectedExchanges();
                if (arrXC?.Length < 1) return;
            }
            int iXOffset = 0;
            int iYOffset = 0;

            // "Tile" the windows so that they don't all appear in the same location. Limit the number of windows to avoid overwhelming the user.
            for (int x = 0; x < Math.Min(arrXC.Length, CApp.Prefs.GetInt32Pref("app.limits.max_new_inspect_windows", 5)); ++x)
            {
                Form f = new frmInspect(arrXC[x]);
                f.Show();
                if (x == 0)
                {
                    iXOffset = f.Left + 40;
                    iYOffset = f.Top + 40;
                }
                else
                {
                    f.Left = iXOffset;
                    f.Top = iYOffset;
                    iXOffset += 40;
                    iYOffset += 40;
                }
            }
        }

        private async void miHelpCheckForUpdates_Click(object sender, EventArgs e)
        {
            await UpdateChecker.CheckForUpdatesAsync(true);
        }

        private void UpdateStatisticsTab(Exchange[] arrExchanges)
        {
            // TODO: Put more interesting statistics here, e.g. unique hosts, MIME types, etc.
            var cRequestHeaderBytes = 0;
            var cRequestBodyBytes = 0;
            var cResponseHeaderBytes = 0;
            var cResponseBodyBytes = 0;
            foreach (Exchange x in arrExchanges)
            {
                bool isCONNECT = x.HTTPMethodIs("CONNECT"); // Data in the Connect body is "fake"
                cRequestHeaderBytes += x.RequestHeaders?.ToString().Length ?? 0;
                if (!isCONNECT) cRequestBodyBytes += x.RequestBody?.Length ?? 0;
                cResponseHeaderBytes += x.ResponseHeaders?.ToString().Length ?? 0;
                if (!isCONNECT) cResponseBodyBytes += x.ResponseBody?.Length ?? 0;
            }

            if (0 == arrExchanges.Length)
            {
                rtbStatistics.Text = "Select one or more Exchanges in the list at the left to see information here.";
                return;
            }
            if (1 == arrExchanges.Length)
            {
                string sPriorDayWarning = string.Empty;
                DateTime dtFirst = arrExchanges[0].Timers.ClientBeginRequest;
                if ((dtFirst.Ticks > 0) && (dtFirst.Date != DateTime.Today))
                {
                    sPriorDayWarning = $"This Exchange was captured on {dtFirst.Date.ToLongDateString()}.\r\n\r\n";
                }

                rtbStatistics.Text = $"{sPriorDayWarning}Exchange Timers\r\n{arrExchanges[0].Timers.ToString(true)}\r\n" +
                $"\r\nRequest Headers:  {cRequestHeaderBytes:N0} bytes" +
                $"\r\nRequest Body:     {cRequestBodyBytes:N0} bytes" +
                $"\r\nResponse Headers: {cResponseHeaderBytes:N0} bytes" +
                $"\r\nResponse Body:    {cResponseBodyBytes:N0} bytes";

                if (arrExchanges[0].HTTPMethodIs("CONNECT"))
                {
                    rtbStatistics.Text += $"\r\n\r\nTunnel Sent:\t\t{arrExchanges[0]["Tunnel-ByteCount-FromClient"]} bytes\r\n"
                        + $"Tunnel Received:\t{arrExchanges[0]["Tunnel-ByteCount-FromServer"]} bytes";
                }

                return;
            }

            rtbStatistics.Text = $"You've selected {arrExchanges.Length} Exchanges\r\n" +
                $"\r\nRequest Headers:  {cRequestHeaderBytes:N0} bytes" +
                $"\r\nRequest Bodies:   {cRequestBodyBytes:N0} bytes" +
                $"\r\nResponse Headers: {cResponseHeaderBytes:N0} bytes" +
                $"\r\nResponse Bodies:  {cResponseBodyBytes:N0} bytes";
        }

        private void timerReportUpdater_Tick(object sender, EventArgs e)
        {
            timerReportUpdater.Stop();
            actUpdateReport();
        }

        private IEnumerable<Exchange> CreateSampleExchanges()
        {
            for (int iX = 0; iX < 15; iX++)
            {
                HTTPRequestHeaders hrh = new HTTPRequestHeaders($"/Item#{iX}", new string[] { $"FirstHeader: {iX}", $"SecondHeader: {iX}{iX}", $"Host: {iX}.com" })
                {
                    HTTPMethod = "POST",
                };
                Exchange x = new Exchange(hrh, Encoding.UTF8.GetBytes($"This is the request body for Exchange #{iX}"))
                {
                    ResponseBody = Encoding.UTF8.GetBytes($"This is the response body for Exchange #{iX}"),
                    ResponseHeaders = new HTTPResponseHeaders(200, "OK, I guess", new string[] { $"FirstHeader: {iX}", $"SecondHeader: {iX}", $"ThirdHeader: {iX}",
                                                        $"FourthLong-{new String('a',512)}z: value{new String('c', 512)}z", "Content-Type: text/plain; charset=utf-16" }),
                };
                hrh["Content-Length"] = x.ResponseBody.Length.ToString();
                x.state = (ExchangeState)(iX);
                yield return x;
            }
        }

        private void miFileLoadSAZ_Click(object sender, EventArgs e)
        {
            var sFilenames = Utilities.ObtainOpenFilenames("Open SAZ", "SAZ Files (*.saz)|*.saz");
            if ((sFilenames?.Length ?? 0) == 0) return;
            foreach (var sFilename in sFilenames)
            {
                actLoadExchangeArchive(sFilename);
            }
        }

        private void miFileImport_Click(object sender, EventArgs e)
        {
            try
            {
                // TODO: This may not scale well, and doesn't handle the old Fiddler-style calling pattern whereby
                // the user picked a format first, then it could prompt or not for a file. I imagined that this might
                // be useful if an Importer could e.g. pull from a database or cloud storage or whatever...
                string sFilename = Utilities.ObtainOpenFilename("Import Exchanges...",
                    $"All Importer formats|{CApp.oTranscoders.GetAllImportFilenameExtensions()}|Any file|*.*");
                if (!sFilename.HasText()) return;
                actImportFile(sFilename);
            }
            catch (Exception eX) { CApp.ReportException(eX, "Import failed"); }
        }

        private void miFileSaveSAZ_Click(object sender, EventArgs e)
        {
            actSaveExchanges(GetAllExchanges());
        }

        public void actSaveAllExchanges(string sFilename, string sPassword = null)
        {
            if (!actSaveExchanges(GetAllExchanges(), sFilename, sPassword))
            {
                CApp.UI.SetStatusText("Save failed.");
            }
        }

        public bool actSaveExchanges(Exchange[] arrExchanges, string sFilename = null, string sPassword = null)
        {
            if (arrExchanges?.Length < 1) return false;
            var bForceEncrypt = CONFIG.POLICIES.SAZRequiresEncryption;
            try
            {
                if (!sFilename.HasText())
                {
                    var sFiletypes = bForceEncrypt ?
                        "Password Protected SAZ|*.saz" :
                        "SAZ file|*.saz|Password Protected SAZ|*.saz";
                    (string sObtainedFilename, int iType) = Utilities.ObtainSaveFilenameAndType("Save All Exchanges...", sFiletypes);
                    sFilename = sObtainedFilename;
                    if (!sFilename.HasText()) return false;

                    if (2 == iType)
                    {
                        bForceEncrypt = true;
                    }
                    else
                    {
                        if (!CApp.Prefs.GetBoolPref("app.saz.warn_about_data_protection", false))
                        {
                            // TODO: This is important enough to have a custom dialog with a link to a help topic.
                            CApp.DoNotifyUser(
                                "Captured Network Data may contain passwords and other private data. Protect access and share only with people you trust.\n\nTo encrypt a SAZ file when supplying the file's name, use the 'Save As Type' dropdown to select 'Password Protected SAZ'.",
                                "Security and Privacy", MessageBoxIcon.Warning);
                            CApp.Prefs.SetBoolPref("app.saz.warn_about_data_protection", true);
                        }
                    }
                }
                if (!sFilename.HasText()) return false;

                if (bForceEncrypt && !sPassword.HasText())
                {
                    sPassword = frmPrompt.GetUserString(new frmPrompt.PromptOptions()
                    {
                        Kind = frmPrompt.PromptKind.Password,
                        OwnerWindow = CApp.UI,
                        ReturnNullOnCancel = true,
                        Title = "Password-Protect Session Archive",
                        PromptText = "Enter a password " + (bForceEncrypt ? "(policy required)" : string.Empty) + " to encrypt this Session Archive:"
                    });
                    if (null == sPassword) return false; // Cancel Save
                    if (!sPassword.HasText())
                    {
                        if (CONFIG.POLICIES.SAZRequiresEncryption)
                        {
                            CApp.DoNotifyUser("SAZRequiresEncryption policy is enabled, but no password was supplied.", "Save Blocked");
                            return false;
                        }
                        sPassword = null;
                    }
                }

                if (!CApp.NotifyBeforeSaveSAZ(sFilename, arrExchanges))
                {
                    return false;
                }

                using (LongRunningOperation lro = new LongRunningOperation($"Saving {arrExchanges.Length:N0} Exchanges...", true))
                {
                    Stopwatch oSW = Stopwatch.StartNew();
                    CApp.UI.SetStatusText($"{(sPassword.HasText() ? "Encrypting" : "Saving")} {arrExchanges.Length:N0} Exchanges...");

                    SAZFile.SaveTo(sFilename, arrExchanges, sPassword, lro: lro);
                    oSW.Stop();
                    CApp.UI.mruRecents.PushFile(sFilename);
                    CApp.Log.Log($"Saved {arrExchanges.Length:N0} Exchanges to '{sFilename}' in {oSW.ElapsedMilliseconds:N0}ms.");
                    CApp.UI.SetStatusText($"{(sPassword.HasText() ? "Encrypted" : "Saved")} {arrExchanges.Length:N0} Exchanges to {PlatformAPI.CompactPath(sFilename, 48)}");
                }
            }
            catch (Exception eX) { CApp.ReportException(eX, "Save failed"); }
            return true;
        }

        private void lvExchanges_DragEnter(object sender, DragEventArgs e)
        {
            if (lvExchanges.IsDraggingExchanges)
            {
                e.Effect = DragDropEffects.None; return;
            }
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effect = DragDropEffects.Link | DragDropEffects.Copy; return;
            }
            // TODO: support dropping text, other files, Exchanges, etc.
            e.Effect = DragDropEffects.None;
        }

        private void lvExchanges_DragDrop(object sender, DragEventArgs e)
        {
            if (lvExchanges.IsDraggingExchanges) return;
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                string[] arrFiles = (string[])e.Data.GetData("FileDrop", false);
                if (null == arrFiles) return;

                e.Effect = DragDropEffects.Copy;

                // For performance reasons, we'll batch the addition of unprocessed (non-archive)/ordinary files
                // so their rows are sorted only once.
                var paths = new List<string>();
                foreach (string sPath in arrFiles)
                {
                    bool isArchive = sPath.OICEndsWith(".saz");
                    bool hasImporter = !isArchive && null != CApp.oTranscoders.GetImporterForExt(Path.GetExtension(sPath));
                    if (isArchive || hasImporter)
                    {
                        // To preserve the drop ordering, insert any pending ordinary files before loading Exchanges from this file.
                        if (paths.Count > 0)
                        {
                            addExchanges(CreateExchangesForFiles(paths));
                            paths.Clear();
                        }
                        // Archive Importers will batch their own Exchanges.
                        if (isArchive) actLoadExchangeArchive(sPath);
                        else actImportFile(sPath);
                        continue;
                    }

                    // Unrecognized file types are added to the Exchanges list as synthetic Exchanges
                    // that contain the file's bytes as the response body.
                    paths.Add(sPath);
                }
                // Flush any remaining ordinary files after the last imported file.
                if (paths.Count > 0) addExchanges(CreateExchangesForFiles(paths));

                CApp.UI.SetStatusText($"Pasted {arrFiles.Length} files from the clipboard as Exchanges.");
            }
        }

        public Exchange GetFirstSelectedExchange()
        {
            return (lvExchanges.SelectedCount == 0) ? null : lvExchanges.SelectedItems[0].Tag as Exchange;
        }

        // Legacy API Name
        public void actInspectSession()
        {
            actInspectExchange();
        }
        // Activate Inspectors tab and try to pick the best two.
        public void actInspectExchange()
        {
            if (this.InvokeRequired)
            {
                this.Invoke((MethodInvoker)actInspectExchange);
                return;
            }
            Exchange xc = GetFirstSelectedExchange();
            if (null == xc) return;

            if (!CApp.NotifyBeforeExchangeInspect(xc)) return;
            SelectBestInspector(tabsRequest, xc);
            SelectBestInspector(tabsResponse, xc);

            tabsViews.SelectedTab = this.pageInspectors;
        }

        private static void SelectBestInspector(TabControl tabs, Exchange exch)
        {
            TabPage bestPage = null;
            int bestScore = int.MinValue;
            foreach (TabPage page in tabs.TabPages)
            {
                if (page.Tag is InspectorBase inspector)
                {
                    int score = inspector.ScoreForExchange(exch);
                    if (null == bestPage || score > bestScore)
                    {
                        bestPage = page;
                        bestScore = score;
                    }
                }
            }

            if (null != bestPage) tabs.SelectedTab = bestPage;
        }

        internal void LoadAnyFiles(string[] arrTokens, bool bSkipFirst = false)
        {
            for (int i = bSkipFirst ? 1 : 0; i < arrTokens.Length; ++i)
            {
                if (arrTokens[i].StartsWith("-") || arrTokens[i].StartsWith("/")) continue;
                if (!arrTokens[i].Contains(".")) continue;
                if (arrTokens[i].OICEndsWith(".saz"))
                {
                    actLoadExchangeArchive(arrTokens[i]);
                }
                else
                {
                    actImportFile(arrTokens[i]);
                }
            }
        }

        private void miFileExportAll_Click(object sender, EventArgs e)
        {
            Exchange[] arrExchanges = GetAllExchanges();
            actExportExchanges(arrExchanges);
        }

        private void miFileExportSelected_Click(object sender, EventArgs e)
        {
            Exchange[] arrExchanges = GetSelectedExchanges();
            actExportExchanges(arrExchanges);
        }

        private void actExportExchanges(Exchange[] arrExchanges)
        {
            if (arrExchanges?.Length < 1) return;
            string sFilename = Utilities.ObtainSaveFilename("Export Exchanges to HAR...", "HAR format|*.har|Any file|*.*");
            if (!sFilename.HasText()) return;
            Utilities.EnsurePathExists(sFilename);

            if (sFilename.OICEndsWithAny(".har", ".json"))
            {
                TranscoderTuple tt = CApp.oTranscoders.GetExporterForExt(Path.GetExtension(sFilename));
                if (null == tt)
                {
                    CApp.DoNotifyUser($"No exporter found for {Path.GetExtension(sFilename)}", "NYI");
                    return;
                }
                IExchangeExporter oExporter = (IExchangeExporter)Activator.CreateInstance(tt.typeTranscoder);

                var dictOptions = new Dictionary<string, object>
                {
                    { "Filename", sFilename }
                };

                using (var lro = new LongRunningOperation($"Exporting {tt.FormatName}...", true))
                {
                    var exchImported = oExporter.ExportExchanges(tt.FormatName, arrExchanges, dictOptions,
                                (s, pcea) =>
                                {
                                    if (pcea.CompletionPercentage > 0) lro.UpdateProgress(pcea.CompletionPercentage);
                                    CApp.Log.Log($"Exporting {tt.FormatName}: {pcea.CurrentStatus} {pcea.CompletionPercentage}%");
                                });

                    CApp.UI.SetStatusText($"Exported {arrExchanges.Length} Exchanges to {PlatformAPI.CompactPath(sFilename, 32)} using the '{tt.FormatName}' exporter.");
                }
            }
        }

        internal void actImportFile(string sPath)
        {
            if (sPath.OICEndsWith(".saz"))
            {
                actLoadExchangeArchive(sPath);
                return;
            }
            // TODO: Can we put importer filenames into the MRU and have the right thing happen?
            TranscoderTuple tt = CApp.oTranscoders?.GetImporterForExt(Path.GetExtension(sPath));
            if (null == tt)
            {
                CApp.DoNotifyUser($"No importer was found for the file type of\n'{Path.GetExtension(sPath)}'.", "Clearinet Import");
                return;
            }
            IExchangeImporter oImporter = (IExchangeImporter)Activator.CreateInstance(tt.typeTranscoder);

            var dictOptions = new Dictionary<string, object>
            {
                { "Filename", sPath }
            };

            using (var lro = new LongRunningOperation($"Importing {tt.FormatName}...", true))
            {
                var exchImported = oImporter.ImportExchanges(tt.FormatName, dictOptions,
                            (s, pcea) =>
                            {
                                if (pcea.CompletionPercentage > 0) lro.UpdateProgress(pcea.CompletionPercentage);
                                CApp.Log.Log($"Importing {tt.FormatName}: {pcea.CurrentStatus} {pcea.CompletionPercentage}%");

                                Application.DoEvents();
                            });

                if (exchImported == null) return;

                CApp.PauseReporting = true;
                addExchanges(exchImported);
                CApp.PauseReporting = false;

                CApp.UI.SetStatusText($"Imported {exchImported.Length} Exchanges from {PlatformAPI.CompactPath(sPath, 32)} using the '{tt.FormatName}' importer.");
                // If we're an unnamed viewer instance, show the file path
                if (CONFIG.isViewerMode && tsmiNameViewer.Text == "Viewer")
                {
                    tsmiNameViewer.Text = Path.GetFileNameWithoutExtension(sPath);
                    tsmiNameViewer.ToolTipText = sPath;
                }
            }
        }

        /// <summary>
        /// LEGACY API. Do not rename. Load a .SAZ file.
        /// </summary>
        /// <param name="sPath"></param>
        public bool actLoadSessionArchive(string sPath)
        {
            return actLoadExchangeArchive(sPath);
        }

        public bool actLoadExchangeArchive(string sPath)
        {
            try
            {
                using (var lro = new LongRunningOperation($"Loading {PlatformAPI.CompactPath(sPath, 32)}...", false))
                {
                    using (SAZFile sazFile = SAZFile.LoadFrom(sPath, lro: lro))
                    {
                        CApp.Log.Log($"Loaded {sazFile.Exchanges.Count} Exchanges from {PlatformAPI.CompactPath(sPath, 32)}. {sazFile.sComment}");
                        SetStatusText($"Loaded {sazFile.Exchanges.Count} Exchanges from {PlatformAPI.CompactPath(sPath, 32)}");
                        mruRecents.PushFile(sPath);

                        // If we're a viewer instance, show the SAZ file path
                        if (CONFIG.isViewerMode && tsmiNameViewer.Text == "Viewer")
                        {
                            tsmiNameViewer.Text = Path.GetFileNameWithoutExtension(sPath);
                            tsmiNameViewer.ToolTipText = sPath;
                        }

                        addExchanges(sazFile.Exchanges);
                        CApp.NotifyAfterLoadSAZ("WebExchangesList", sPath, sazFile.Exchanges.ToArray());
                    }
                    return true;
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "actLoadExchangeArchive Failed");
                return false;
            }
        }

        internal void UpdateViewItem(Exchange xc)
        {
            updateLVI(xc);
        }

        private void addExchanges(IEnumerable<Exchange> exchanges)
        {
            if (lvExchanges.InvokeRequired)
            {
                lvExchanges.Invoke((Action<IEnumerable<Exchange>>)addExchanges, exchanges);
                return;
            }

            foreach (Exchange exchange in exchanges) addExchangeLVI(exchange);
        }

        public void addExchangeLVI(Exchange xc)
        {
            // Already created.
            if (xc.ViewItem != null) return;

            // If the item should be hidden, we will skip creating it except in troubleshooter mode.
            // Note that Exchanges loaded from a SAZ file will not be hidden here, but will be if
            // updateLVI is called. TODO: Decide if that's the correct behavior.
            //
            if (!xc.BitFlags.HasFlag(ExchangeFlags.ImportedFromOtherTool) &&
                !xc.BitFlags.HasFlag(ExchangeFlags.LoadedFromSAZ) &&
                xc.ShouldHide())
            {
                if (CApp.Prefs.GetBoolPref("app.ui.help.troubleshoot_filters", true))
                {
                    //CApp.Log.Log($"Exchange #{xc.id} is hidden by rules. Use the 'Troubleshoot Filters' option in the Help menu to see why.");
                    xc["ui-strikeout"] = "Unhidden because of Help > Troubleshoot Filters";
                    xc["ui-comments"] = $"Hidden by {xc["ui-hide"]}";
                }
                else
                {
                    if (CApp.isTracing) Trace.WriteLine($"Skipping creation of ListViewItem for #{xc.id} because it is hidden by rules.");
                    return; // skip creation.
                }
            }

            if (lvExchanges.InvokeRequired)
            {
                lvExchanges.Invoke((Action<Exchange, bool>)_materializeExchange, xc, false);
            }
            else
            {
                _materializeExchange(xc, false);
            }
        }

        // Called on the UI thread, this creates the ListViewItem and queues it for addition
        // to the Exchanges ListView.
        //
        // TODO: bFinishedAlready is not yet used.
        private void _materializeExchange(Exchange xc, bool bFinishedAlready)
        {
            ListViewItem lvi = new ListViewItem(xc.id.ToString())
            {
                Tag = xc
            };
            xc.ViewItem = lvi;

            lvi.ImageIndex = (int)ExchangeIconStrip.GetIconIndex(xc);
            // Fill the built-in columns.
            lvi.SubItems.AddRange(
                new string[]
                {
                    xc.bHasResponse ? xc.responseCode.ToString() : "-",
                    xc.RequestHeaders?.HTTPMethod ?? String.Empty,
                    xc.RequestHeaders?.UriScheme ?? String.Empty,
                    xc.host,
                    xc.HTTPMethodIs("CONNECT") ? DEFAULTS.sTunnelIdentifier : xc.RequestHeaders?.RequestPath ?? String.Empty,
                    xc.ResponseBody?.Length.ToString("N0") ?? "-",  // Was -1 in legacy. Is that better?
                    xc.MediaType ?? "-",
                    xc["x-processinfo"] ?? String.Empty,
                    xc["ui-comments"] ?? String.Empty
                });

            // TODO: Should we cache a set of empty columns and addRange on them?
            for (int i = 10; i < lvExchanges.Columns.Count; ++i)
            {
                lvi.SubItems.Add(lvExchanges.ComputeColumn(i, xc));
            }

            AddFormatting(lvi, xc);
            lvExchanges.EnqueueItem(lvi);
        }

        private void updateLVI(Exchange xc)
        {
            if (CApp.isClosing) return;

            // If the ViewItem doesn't exist yet, then we're
            // adding, not updating. Go do that.
            if (null == xc.ViewItem)
            {
                addExchangeLVI(xc);
                return;
            }

            // If the item should be hidden based on rules.
            // Note, there's no exception for Exchanges that are imported/loaded because
            // we need to support the user using Script or other means to hide them.
            if (/* TODO: AND DOES NOT have HTTPErrors we need to show && */
                xc.ShouldHide())
            {
                if (CApp.Prefs.GetBoolPref("app.ui.help.troubleshoot_filters", true))
                {
                    //CApp.Log.Log($"Exchange #{xc.id} is hidden by rules. Use the 'Troubleshoot Filters' option in the Help menu to see why.");
                    xc["ui-strikeout"] = "Unhidden because of Help > Troubleshoot Filters";
                    xc["ui-comments"] = $"Hidden by {xc["ui-hide"]}";
                }
                else
                {
                    xc.ViewItem.Remove();
                    xc.ViewItem = null;     // I bet this breaks somebody. ::grimace::
                    return; // skip the update.
                }
            }

            // Otherwise, update the columns and icon.
            ListViewItem lvi = xc.ViewItem;
            lvi.ImageIndex = (int)ExchangeIconStrip.GetIconIndex(xc);
            SetLviSubItemText(lvi, 1, xc.bHasResponse ? xc.responseCode.ToString() : "-");
            SetLviSubItemText(lvi, 2, xc.RequestHeaders.HTTPMethod);
            SetLviSubItemText(lvi, 3, xc.RequestHeaders?.UriScheme);
            SetLviSubItemText(lvi, 4, xc.host);
            SetLviSubItemText(lvi, 5, xc.HTTPMethodIs("CONNECT") ? DEFAULTS.sTunnelIdentifier : xc.RequestHeaders.RequestPath);
            SetLviSubItemText(lvi, 6, xc.ResponseBody?.Length.ToString("N0") ?? "-");
            SetLviSubItemText(lvi, 7, xc.MediaType ?? "-");
            SetLviSubItemText(lvi, 8, xc["x-processinfo"] ?? String.Empty);
            SetLviSubItemText(lvi, 9, xc["ui-comments"] ?? String.Empty);

            // Populate the custom columns (if any).
            for (int i = 10; i < lvi.SubItems.Count; ++i)
            {
                SetLviSubItemText(lvi, i, lvExchanges.ComputeColumn(i, xc));
            }
            Debug.Assert(lvi.SubItems.Count == lvExchanges.Columns.Count, "WAT? The LVI doesn't have the required number of subitems!");

            AddFormatting(lvi, xc);
        }

        // Speculative fix to try to reduce wndproc overhead when updating the ListView.
        // Unclear if this is actually any better, but Copilot suggested it (and Gemini confirms)
        // and it doesn't seem crazy.
        private static void SetLviSubItemText(ListViewItem lvi, int subItemIndex, string value)
        {
            var subItem = lvi.SubItems[subItemIndex];
            if (!String.Equals(subItem.Text, value, StringComparison.Ordinal))
            {
                subItem.Text = value;
            }
        }

        private void AddFormatting(ListViewItem lvi, Exchange xc)
        {
            if (xc["ui-backcolor"] is string sBackColor)
            {
                try
                {
                    Color c = ColorTranslator.FromHtml(sBackColor);
                    lvi.BackColor = c;
                }
                catch { }
            }
            else
            {
                if (xc.BitFlags.HasFlag(ExchangeFlags.LoadedFromSAZ))
                {
                    lvi.BackColor = CONFIG.COLOR_LOADED_FROM_SAZ;
                }
            }


            if (xc["ui-color"] is string sColor)
            {
                try
                {
                    Color c = ColorTranslator.FromHtml(sColor);
                    lvi.ForeColor = c;
                }
                catch { }
            }
            else
            {
                lvi.ForeColor = CONFIG.GetExchangeColor(xc);
            }

            // TODO: PERF: we should consider caching font style variations.
            FontStyle style = FontStyle.Regular;
            if (xc.oFlags.ContainsKey("ui-strikeout")) style |= FontStyle.Strikeout;
            if (xc.oFlags.ContainsKey("ui-italic")) style |= FontStyle.Italic;
            if (xc.oFlags.ContainsKey("ui-bold")) style |= FontStyle.Bold;

            lvi.Font = style == lvExchanges.Font.Style ? null : new Font(lvExchanges.Font, style);
        }

        private void HandleProxyAttached()
        {
            miFileAttach.Checked = true;
            tssbCapture.Text = "Attached";
        }
        private void HandleProxyDetached()
        {
            miFileAttach.Checked = false;
            tssbCapture.Text = "(Detached)";
        }
        private void frmViewer_FormClosing(object sender, FormClosingEventArgs e)
        {
            bool bWindowsIsShuttingDown = (e.CloseReason == CloseReason.WindowsShutDown);
            if (bWindowsIsShuttingDown)
            {
                HandleWindowsShutdown();
            }

            if (!CApp.OnBeforeShutdown())
            {
                e.Cancel = true;    // TODO: Is this gonna work if bWindowsIsShuttingDown?
                return;
            }

            if (!bWindowsIsShuttingDown)
            {
                // Read the comment on the function to see why we skip this
                // during Windows shutdown.
                CONFIG.RemoveCleanupRegistryKey();
            }


            // Freeze/skip any work else we can. TODO: Any more?
            timerReportUpdater.Stop();
            CApp.gwHoneyDew.Dispose();


            CApp.Prefs.SetInt32Pref("app.ui.inspector.splitter", splitRequestResponse.SplitPosition);
            CApp.Prefs.SetInt32Pref("app.ui.main.splitter", splitterMain.SplitPosition);

            CApp.Prefs.SetStringPref("app.ui.exchangelist.user_columns", lvExchanges.GetUserColumns());
            CApp.Prefs.SetStringPref("app.ui.exchangelist.column_layout", lvExchanges.GetColumnLayout());

            txtQuickExec.SaveHistory();
            CApp.OnAppShutdown();
        }

        // Called if Form Closure occurred due to Windows shutdown.
        private void HandleWindowsShutdown()
        {
            if (_didHandleWindowsShutdown) return;
            _didHandleWindowsShutdown = true;

            CApp.Log.Log("Windows shutdown detected.");
        }

        private readonly Queue<Tuple<DateTime, string>> queuedLogEntries = new Queue<Tuple<DateTime, string>>();

        internal void UpdateLog(string sLog)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((Action<string>)UpdateLog, sLog);
                return;
            }
            Debug.Assert(!this.InvokeRequired);
            queuedLogEntries.Enqueue(Tuple.Create(DateTime.Now, sLog));
            FlushLogQueue();
        }

        private void FlushLogQueue()
        {
            if (tabsViews.SelectedTab != pageLog || queuedLogEntries.Count == 0) return;

            bool bAtBottom = Win32UI.IsScrolledToBottom(rtbLog);
            Point scrollPosition = Win32UI.GetScrollPosition(rtbLog);
            int selectionStart = rtbLog.SelectionStart;
            int selectionLength = rtbLog.SelectionLength;
            try
            {
                rtbLog.Select(rtbLog.TextLength, 0);
                while (queuedLogEntries.Count > 0)
                {
                    var entry = queuedLogEntries.Peek();
                    string timestamp = entry.Item1.ToString("HH:mm:ss") + " ";
                    foreach (string line in entry.Item2.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n'))
                    {
                        rtbLog.SelectionFont = rtbLog.Font;
                        rtbLog.SelectionColor = Color.LightGray;
                        rtbLog.SelectedText = timestamp;

                        FontStyle style = FontStyle.Regular;
                        string text = line;
                        if (line.Length > 0)
                        {
                            switch (line[0])
                            {
                                case '_': style = FontStyle.Underline; break;
                                case '/': style = FontStyle.Italic; break;
                                case '!': style = FontStyle.Bold; break;
                            }
                            if (style != FontStyle.Regular) text = line.Substring(1);
                        }
                        using (var font = new Font(rtbLog.Font, style))
                        {
                            rtbLog.SelectionFont = font;
                            rtbLog.SelectionColor = rtbLog.ForeColor;
                            rtbLog.SelectedText = text + "\r\n";
                        }
                    }
                    queuedLogEntries.Dequeue();
                }
            }
            finally
            {
                if (bAtBottom)
                {
                    Win32UI.ScrollToBottom(rtbLog);
                }
                else
                {
                    rtbLog.Select(selectionStart, selectionLength);
                    Win32UI.SetScrollPosition(rtbLog, scrollPosition);
                }
            }
        }

        /// <summary>
        /// Set the status text on the Status Strip at the bottom of the main window.
        /// </summary>
        public void SetStatusText(string sStatus)
        {
            if (this.InvokeRequired)
            {
                this.Invoke((Action<string>)SetStatusText, sStatus);
                return;
            }
            Debug.WriteLine($"SetStatusText: {sStatus}");
            tslInfo.Text = sStatus;
        }

        private void txtQuickExec_OnExecute(ExecuteEventArgs ea)
        {
            string sCommand = ea.Command;
            ea.Handled = CApp.RunExecAction(sCommand);
        }

        private void miHelpDiscuss_Click(object sender, EventArgs e)
        {
            Utilities.LaunchHyperlink(CONFIG.GetURL("HelpDiscuss"));
        }

        private void miHelpBug_Click(object sender, EventArgs e)
        {
            Utilities.LaunchHyperlink(CONFIG.GetURL("HelpBug"));
        }

        /// <summary>
        /// Resize the Exchanges listview.
        /// Legacy API. Do not rename.
        /// </summary>
        public void actToggleSquish()
        {
            if (pnlLeft.Width == 60)
            {
                miViewSquish.Checked = false;
                pnlLeft.Width = Math.Max(CApp.Prefs.GetInt32Pref("app.ui.ephemeral.exchangelist.unsquishedwidth", 350), 350);
            }
            else
            {
                miViewSquish.Checked = true;
                CApp.Prefs.SetInt32Pref("app.ui.ephemeral.exchangelist.unsquishedwidth", pnlLeft.Width);
                pnlLeft.Width = 60;
            }
        }

        private void tsmiNameViewer_Click(object sender, EventArgs e)
        {
            string sNewName = frmPrompt.GetUserString(new frmPrompt.PromptOptions
            {
                Title = "Name this Viewer",
                PromptText = "Enter a name for this viewer:",
                DefaultValue = tsmiNameViewer.Text,
                ReturnNullOnCancel = true,
                Kind = frmPrompt.PromptKind.Default
            });
            if (sNewName.HasText()) tsmiNameViewer.Text = sNewName;
        }

        private void tssbCapture_ButtonClick(object sender, EventArgs e)
        {
            if (CONFIG.isViewerMode) return;
            if (CApp.isAttached) { CApp.actDetachProxy(); return; }
            CApp.actAttachProxy();
        }

        private void miFileAttach_Click(object sender, EventArgs e)
        {
            miFileAttach.Checked = !miFileAttach.Checked;
            if (miFileAttach.Checked) { CApp.actAttachProxy(); } else { CApp.actDetachProxy(); }
        }

        public void actBeginFinding(string sFindText = "")
        {
            if (null == CApp.oFindPanel)
            {
                CApp.oFindPanel = new FindPanel();
                SuspendLayout();
                pnlLeftBottom.Controls.Add(CApp.oFindPanel);
                CApp.oFindPanel.Dock = DockStyle.Fill;
                pnlLeftBottom.Height = 120; // TODO: Set based on DPI?
                pnlLeftBottom.Visible = true;
                ResumeLayout();
            }
            if (sFindText.HasText()) CApp.oFindPanel.txtToFind.Text = sFindText;
            CApp.oFindPanel.txtToFind.SelectAll();
            CApp.oFindPanel.txtToFind.Focus();
        }

        private void miEditFind_Click(object sender, EventArgs e)
        {
            actBeginFinding();
        }
        private void miEditRemoveSelected_Click(object sender, EventArgs e)
        {
            lvExchanges.RemoveSelected();
        }

        public void actRemoveUnselectedExchanges()
        {
            lvExchanges.RemoveUnselected();
        }
        private void miEditRemoveUnselected_Click(object sender, EventArgs e)
        {
            lvExchanges.RemoveUnselected();
        }

        private void tstxtLookup_KeyDown(object sender, KeyEventArgs e)
        {
            // Prevent the beep.
            if (e.KeyCode == Keys.Enter) { e.Handled = e.SuppressKeyPress = true; }
        }

        private void tstxtLookup_KeyUp(object sender, KeyEventArgs e)
        {
            // We need this in KeyUp to prevent a beep.
            if (e.KeyCode == Keys.Enter)
            {
                Utilities.LaunchHyperlink(CApp.Prefs.GetStringPref("app.ui.toolbar.searchurl",
                   "https://developer.mozilla.org/en-US/search?q=$W$").Replace("$W$", tstxtLookup.Text.Trim()));
                tstxtLookup.Clear();
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F) && pageLog.ContainsFocus)
            {
                txtLogSearch.Focus();
                txtLogSearch.SelectAll();
                return true;
            }

            if (keyData == (Keys.Up | Keys.Control))
            {
                NavigateSelectedExchange(-1);
                return true;
            }
            if (keyData == (Keys.Down | Keys.Control))
            {
                NavigateSelectedExchange(1);
                return true;
            }

            // This ridiculousness is needed because otherwise the toolstrip control
            // uses ESC to mean "unfocus this text box"
            if (keyData == Keys.Escape && tstxtLookup.Focused)
            {
                tstxtLookup.Clear();
                return true; // indicate key was handled.
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void NavigateSelectedExchange(int iDirection)
        {
            if (lvExchanges.SelectedCount != 1) return;
            var current = lvExchanges.SelectedIndices[0];
            current += iDirection;
            if (!current.InRange(0, CApp.UI.lvExchanges.TotalCount - 1))
            {
                // Cannot comply, out of range.
                PlatformAPI.MessageBeep(PlatformAPI.BeepType.IconAsterisk);
                return;
            }

            ListViewItem lviNew = CApp.UI.lvExchanges.Items[current];
            lvExchanges.SelectNone();
            lviNew.Selected = lviNew.Focused = true;
            lviNew.EnsureVisible();
        }

        private void miEdit_DropDownOpening(object sender, EventArgs e)
        {
            // Requires 1+ Exchange in the list
            miEditSelectAll.Enabled = miEditRemove.Enabled = miEditFind.Enabled = (lvExchanges.TotalCount > 0);

            // Requires 1+ *selected* Exchange in the list
            miEditCopy.Enabled = miEditMark.Enabled = miEditRemoveSelected.Enabled =
                miEditCopyForAI.Enabled = miEditCopyExchange.Enabled = miEditCopyHeaders.Enabled =
                miEditCopySummary.Enabled = miEditCopyTerseSummary.Enabled = miEditCopyURL.Enabled =
                miEditCopyResponseDataURI.Enabled = (lvExchanges.SelectedCount > 0);

            miEditUnlock.Enabled = (lvExchanges.SelectedCount == 1);
            miEditUnlock.Checked = (GetFirstSelectedExchange()?.oFlags?.ContainsKey("X-Unlocked") == true);

            miEditPasteAsExchanges.Enabled = Clipboard.ContainsImage() | Clipboard.ContainsText() | Clipboard.ContainsFileDropList();

            miEditUndelete.Enabled = lvExchanges.CanUndelete();
        }

        private void miFile_DropDownOpening(object sender, EventArgs e)
        {
            if (lvExchanges.TotalCount > 0)
            {
                miFileSave.Enabled = true;
                miFileSaveSelected.Enabled = (lvExchanges.SelectedCount > 0);
                miFileExport.Enabled = true;
            }
            else
            {
                miFileSave.Enabled = false;
                miFileExport.Enabled = false;
            }
        }

        private void lvExchanges_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (CApp.isClosing) return;
            if (CApp.isTracing) Trace.WriteLine($"Clearinet UI lvExchanges_SelectedIndexChanged: {lvExchanges.SelectedCount} selected.");
            lvExchanges.UpdateActiveItem(); // TODO: Wait, what? Why is this here vs. in the listview?
            actRefreshUI(true);
        }

        private void tabsRequest_SelectedIndexChanged(object sender, EventArgs e)
        {
            actUpdateInspector(true, false);
        }

        private void ShowSelectOne()
        {
            pageInspectors.SuspendLayout();
            pnlTamper.Visible = tabsRequest.Visible = splitRequestResponse.Visible = tabsResponse.Visible = false;
            if (null == lblInspectorInstruction)
            {
                lblInspectorInstruction = new Label
                {
                    TextAlign = ContentAlignment.MiddleCenter,
                    Font = new Font(CApp.UI.Font, FontStyle.Italic),
                    Text = "Please select a single Exchange to inspect",
                    Parent = pageInspectors,
                    ForeColor = Color.FromKnownColor(KnownColor.ControlDarkDark),
                    Dock = DockStyle.Fill
                };
            }
            else
            {
                lblInspectorInstruction.Visible = true;
            }
            pageInspectors.ResumeLayout();
        }

        public void actUpdateInspector(bool bUpdateRequest, bool bUpdateResponse)
        {
            // Don't work if it's not visible.
            if (CApp.isClosing) return;
            if (tabsViews.SelectedTab != pageInspectors) return;

            if (lvExchanges.SelectedCount == 0)
            {
                // CLEAR Inspectors.
                if (tabsRequest.SelectedIndex >= 0) { (tabsRequest.TabPages[tabsRequest.SelectedIndex].Tag as RequestInspectorBase)?.Clear(); }
                if (tabsResponse.SelectedIndex >= 0) { (tabsResponse.TabPages[tabsResponse.SelectedIndex].Tag as ResponseInspectorBase)?.Clear(); }
                ShowSelectOne();
                return;
            }
            if (lvExchanges.SelectedCount != 1)
            {
                ShowSelectOne();
                return;
            }

            Exchange x = lvExchanges.SelectedItems[0].Tag as Exchange;

            pageInspectors.SuspendLayout();
            if (null != lblInspectorInstruction) lblInspectorInstruction.Visible = false;
            tabsRequest.Visible = splitRequestResponse.Visible = tabsResponse.Visible = true;

            if ((ExchangeState.HandTamperRequest == x.state) || (ExchangeState.HandTamperResponse == x.state))
            {
                btnBreakAtResponse.Visible = (x.state == ExchangeState.HandTamperRequest);
                pnlTamper.Visible = true;
            }
            else
            {
                pnlTamper.Visible = false;
            }

            if (bUpdateRequest && (tabsRequest.SelectedIndex > -1))
            {
                var page = tabsRequest.TabPages[tabsRequest.SelectedIndex];
                RequestInspectorBase ibRequest = page.Tag as RequestInspectorBase;
                ibRequest.EnsureTabReady(page);
                if (null != x) ibRequest.AssignExchange(x); else ibRequest.Clear();
            }

            if (bUpdateResponse && (tabsResponse.SelectedIndex > -1))
            {
                var page = tabsResponse.TabPages[tabsResponse.SelectedIndex];
                ResponseInspectorBase ibResponse = page.Tag as ResponseInspectorBase;
                ibResponse.EnsureTabReady(page);
                if (null != x) ibResponse.AssignExchange(x); else ibResponse.Clear();
            }
            pageInspectors.ResumeLayout();
        }

        private void tabsResponse_SelectedIndexChanged(object sender, EventArgs e)
        {
            actUpdateInspector(false, true);
        }

        private void miInspectorScreenshot_Click(object sender, EventArgs e)
        {
            if (mnuInspectors.SourceControl is TabControl tabControl &&
                tabControl.SelectedTab?.Tag is InspectorBase inspector)
            {
                inspector.CopyAsImage(tabControl.SelectedTab);
            }
        }

        private void miInspectorAbout_Click(object sender, EventArgs e)
        {
            if (mnuInspectors.SourceControl is TabControl tabControl &&
                tabControl.SelectedTab?.Tag is InspectorBase inspector)
            {
                inspector.ShowAboutBox();
            }
        }

        private void tabsViews_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (tabsViews.SelectedTab == pageLog)
            {
                FlushLogQueue();
                return;
            }
            if (tabsViews.SelectedTab == pageInspectors)
            {
                actUpdateInspector(true, true);
                return;
            }
            if (tabsViews.SelectedTab == pageComposer)
            {
                // Delay-load the composer UI
                if (0 == pageComposer.Controls.Count)
                {
                    CApp.oComposer = new ComposerView();
                    pageComposer.Controls.Add(CApp.oComposer);
                    CApp.oComposer.Dock = DockStyle.Fill;
                }
                return;
            }
            if (tabsViews.SelectedTab == pageEncore)
            {
                // Delay-load the encore UI
                if (0 == pageEncore.Controls.Count)
                {
                    CApp.oEncore = new EncoreView();
                    pageEncore.Controls.Add(CApp.oEncore);
                    CApp.oEncore.Dock = DockStyle.Fill;
                }
                return;
            }

            if (tabsViews.SelectedTab?.Tag is BindUITab bindtab)
            {
                bindtab.RunDelegate(lvExchanges.GetSelectedExchanges());
            }
        }


        private void mnuFileMRU_DropDownOpening(object sender, EventArgs e)
        {
            try
            {
                mnuFileMRU.DropDownItems.Clear();
                var filenames = mruRecents.GetFiles();

                var items = new List<ToolStripItem>(16);

                if (filenames.Count < 1)
                {
                    items.Add(new ToolStripMenuItem("<empty") { Enabled = false });
                }
                else
                {
                    int ix = 0;
                    foreach (string f in filenames)
                    {
                        var newItem = new ToolStripMenuItem($"&{ix:x}. {PlatformAPI.CompactPath(f, 50)}")
                        {
                            Tag = f
                        };

                        newItem.MouseHover += (s, ea) => CApp.UI.SetStatusText((s as ToolStripMenuItem).Tag as String);
                        newItem.Click += (s, ea) =>
                        {
                            try
                            {
                                string sFilename = (s as ToolStripMenuItem).Tag as String;

                                if (!File.Exists(sFilename))
                                {
                                    if (DialogResult.Yes == MessageBox.Show(
                                        "That file is not available. It may have been moved or deleted, or it\n"
                                        + $"may be on a disconnected drive.\n\nWould you like to remove this file from the list?\n\n    {PlatformAPI.CompactPath(sFilename, 60)}",
                                        "File Not Found", MessageBoxButtons.YesNo, MessageBoxIcon.Question))
                                    {
                                        mruRecents.ForgetFile(sFilename);
                                    }
                                }
                                else
                                {
                                    if (!actLoadExchangeArchive(sFilename))
                                    {
                                        CApp.DoNotifyUser("Failed to load the file.", "Load Failed", MessageBoxIcon.Error);
                                    }
                                }
                            }
                            catch (Exception eX) { CApp.ReportException(eX, "Failed to Load"); }
                        };
                        items.Add(newItem);
                        ix++;
                    }
                }

                items.Add(new ToolStripSeparator());
                items.Add(new ToolStripMenuItem("&Prune Obsolete", image: null, (s, ea) => mruRecents.Prune()));
                items.Add(new ToolStripMenuItem("Clear this &List", image: null, (s, ea) => mruRecents.Purge()));
                mnuFileMRU.DropDownItems.AddRange(items.ToArray());
            }
            catch (Exception eX) { CApp.ReportException(eX, "oops"); }
        }

        private void lvExchanges_DoubleClick(object sender, EventArgs e)
        {
            actInspectExchange();
        }

        public void actSelectAll()
        {
            lvExchanges.SelectAll();
        }

        /// <summary>
        /// Navigate the results of the last find operation.
        /// </summary>
        /// <param name="bNext">True to navigate next, false to navigate to prior.</param>
        internal void actNavigateFindResults(bool bNext)
        {
            if (lvExchanges.TotalCount < 2) return;

            // First, figure out where we are.
            Exchange xcActive = GetFirstSelectedExchange();
            if (null == xcActive) xcActive = (lvExchanges.Items[0].Tag as Exchange);
            if (null == xcActive?.ViewItem) return;

            // We currently mark all matches with a backcolor of CONFIG.colorHighlight, so
            // we are going to navigate to the next/previous item with that backcolor.
            var sSearchColor = ColorTranslator.ToHtml(CONFIG.colorHighlight);
            int ix = xcActive.ViewItem.Index;

            if (bNext)
            {
                ++ix; // Start looking after the current item.
                while (ix < lvExchanges.Items.Count) // Must use Items.Count because pending items aren't yet in .Items collection.
                {
                    Exchange xcMaybe = lvExchanges.Items[ix].Tag as Exchange;
                    // Found it.
                    if (sSearchColor == xcMaybe?["ui-backcolor"])
                    {
                        xcActive.ViewItem.Selected = false;
                        xcMaybe.ViewItem.Focused = true;
                        xcMaybe.ViewItem.Selected = true;
                        xcMaybe.ViewItem.EnsureVisible();
                        return;
                    }
                    ++ix;
                }
            }
            else
            {
                --ix; // Start looking before the current item.
                while (ix >= 0)
                {
                    Exchange xcMaybe = lvExchanges.Items[ix].Tag as Exchange;
                    if (sSearchColor == xcMaybe?["ui-backcolor"])
                    {
                        xcActive.ViewItem.Selected = false;
                        xcMaybe.ViewItem.Focused = true;
                        xcMaybe.ViewItem.Selected = true;
                        xcMaybe.ViewItem.EnsureVisible();
                        return;
                    }
                    --ix;
                }
            }

            CApp.UI.SetStatusText("No more matches.");
        }

        private void lvExchanges_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Modifiers == Keys.Alt)
            {
                switch (e.KeyCode)
                {
                    case Keys.Enter:
                        actInspectInNewWindow();
                        e.SuppressKeyPress = e.Handled = true;
                        return;

                    case Keys.NumPad1:
                    case Keys.D1:
                        actSelectExchangesMatchingCriteria((xc) => xc["ui-bold"] == "Marked" && xc["ui-color"] == "Red");
                        e.SuppressKeyPress = e.Handled = true;
                        return;
                    case Keys.NumPad2:
                    case Keys.D2:
                        actSelectExchangesMatchingCriteria((xc) => xc["ui-bold"] == "Marked" && xc["ui-color"] == "Blue");
                        e.SuppressKeyPress = e.Handled = true;
                        return;
                    case Keys.NumPad3:
                    case Keys.D3:
                        actSelectExchangesMatchingCriteria((xc) => xc["ui-bold"] == "Marked" && xc["ui-color"] == "Green");
                        e.SuppressKeyPress = e.Handled = true;
                        return;
                    case Keys.NumPad4:
                    case Keys.D4:
                        actSelectExchangesMatchingCriteria((xc) => xc["ui-bold"] == "Marked" && xc["ui-color"] == "Gold");
                        e.SuppressKeyPress = e.Handled = true;
                        return;

                    case Keys.OemMinus:
                        actSelectExchangesMatchingCriteria((xc) => xc.oFlags.ContainsKey("ui-strikeout"));
                        e.SuppressKeyPress = e.Handled = true;
                        return;
                }
            }

            // Cannot merge due to support for ShifT+Delete
            if (e.KeyCode == Keys.Delete)
            {
                if (e.Modifiers == Keys.Shift) lvExchanges.RemoveUnselected(); else lvExchanges.RemoveSelected();
                if (null != lvExchanges.FocusedItem)
                {
                    lvExchanges.FocusedItem.Selected = true;
                    lvExchanges.FocusedItem.EnsureVisible();
                }
            }

            if (e.Modifiers == Keys.Control)
            {
                switch (e.KeyCode)
                {
                    case Keys.NumPad1:
                    case Keys.D1:
                        MarkExchanges(lvExchanges.GetSelectedExchanges(), "Red");
                        e.SuppressKeyPress = e.Handled = true;
                        return;
                    case Keys.NumPad2:
                    case Keys.D2:
                        MarkExchanges(lvExchanges.GetSelectedExchanges(), "Blue");
                        e.SuppressKeyPress = e.Handled = true;
                        return;
                    case Keys.NumPad3:
                    case Keys.D3:
                        MarkExchanges(lvExchanges.GetSelectedExchanges(), "Green");
                        e.SuppressKeyPress = e.Handled = true;
                        return;
                    case Keys.NumPad4:
                    case Keys.D4:
                        MarkExchanges(lvExchanges.GetSelectedExchanges(), "Gold");
                        e.SuppressKeyPress = e.Handled = true;
                        return;

                    case Keys.NumPad0:
                    case Keys.D0:
                        UnmarkExchanges(lvExchanges.GetSelectedExchanges());
                        e.SuppressKeyPress = e.Handled = true;
                        return;

                    case Keys.A:
                        actSelectAll();
                        e.SuppressKeyPress = e.Handled = true;
                        return;

                    case Keys.C:
                        e.SuppressKeyPress = e.Handled = true;
                        miEditCopyExchange.PerformClick();
                        return;

                    case Keys.I:
                        e.SuppressKeyPress = e.Handled = true;
                        lvExchanges.InvertSelection();
                        return;

                    case Keys.W:
                        e.SuppressKeyPress = e.Handled = true;
                        miExchangeDiffer.PerformClick();
                        return;

                    case Keys.X:
                        lvExchanges.ClearExchanges();
                        CApp._captureEngineRuntime?.ClearServerSocketPool();
                        e.SuppressKeyPress = e.Handled = true;
                        return;

                    case Keys.Z:
                        lvExchanges.UndeleteItems();
                        e.SuppressKeyPress = e.Handled = true;
                        return;

                    case Keys.Oemplus:
                    case Keys.Add:
                        {
                            float flSize = Math.Min((float)(CONFIG.flFontSize + 1.0), 36f);
                            actSetFontSize(flSize);
                            e.SuppressKeyPress = e.Handled = true;
                            return;
                        }

                    case Keys.OemMinus:
                    case Keys.Subtract:
                        {
                            float flSize = Math.Max((float)(CONFIG.flFontSize - 1.0), 6f);
                            actSetFontSize(flSize);
                            e.SuppressKeyPress = e.Handled = true;
                            return;
                        }
                }
                return; // We don't want CTRL+ other keys below to be processed.
            }

            if (e.Modifiers == (Keys.Control | Keys.Alt))
            {
                if (e.KeyCode == Keys.D0 || e.KeyCode == Keys.NumPad0)
                {
                    actSetFontSize(10f);
                    e.SuppressKeyPress = e.Handled = true;
                    return;
                }
            }

            switch (e.KeyData)
            {
                case Keys.Oemplus:
                    actAddFauxSplitter();
                    e.Handled = e.SuppressKeyPress = true;
                    return;

                case Keys.OemMinus:
                    actMarkStrikeSelected();
                    e.Handled = e.SuppressKeyPress = true;
                    return;

                case Keys.Enter:
                    if (lvExchanges.SelectedCount == 1)
                        actInspectExchange();
                    else
                        actActivateTab("Statistics");
                    e.SuppressKeyPress = e.Handled = true;
                    return;

                case Keys.Space:
                    GetFirstSelectedExchange()?.ViewItem?.EnsureVisible();
                    e.SuppressKeyPress = e.Handled = true;
                    return;

                case Keys.P:
                    actSelectParentExchange();
                    e.SuppressKeyPress = e.Handled = true;
                    return;

                case Keys.C:
                    actSelectChildExchanges();
                    e.SuppressKeyPress = e.Handled = true;
                    return;

                case Keys.G:
                    actResumeSelected();
                    e.SuppressKeyPress = e.Handled = true;
                    return;

                case Keys.OemQuestion:  // QuickSearch on / 
                    txtQuickExec.Focus();
                    txtQuickExec.Text = "?";
                    txtQuickExec.Select(1, 0);
                    e.SuppressKeyPress = e.Handled = true;
                    return;

                case Keys.Oemcomma: // >
                    e.Handled = e.SuppressKeyPress = true;
                    actNavigateFindResults(false);
                    return;

                case Keys.F3:
                case Keys.OemPeriod: // <
                    e.SuppressKeyPress = e.Handled = true;
                    actNavigateFindResults(true);
                    return;

                case Keys.Escape:
                    e.SuppressKeyPress = e.Handled = true;
                    CApp.PauseReporting = true;
                    lvExchanges.SelectNone();
                    CApp.PauseReporting = false;
                    break;

                case Keys.Back:
                    e.SuppressKeyPress = e.Handled = true;
                    lvExchanges.ActivatePreviousItem();
                    break;

                case Keys.R:
                    e.SuppressKeyPress = e.Handled = true;
                    actReplaySelected(e.Modifiers == Keys.Shift);
                    break;

                case Keys.U:
                    e.SuppressKeyPress = e.Handled = true;
                    actReplaySelected(e.Modifiers == Keys.Shift, bUnconditional: true);
                    break;

                case Keys.D:
                    e.SuppressKeyPress = e.Handled = true;
                    actSelectDuplicates();
                    break;

                case Keys.M:
                    e.SuppressKeyPress = e.Handled = true;
                    // Actual handling happens in Keyup to avoid beep from the new dialog
                    break;
            }   // switch
        }

        /// <summary>
        /// Select all children of this Exchange. If I'm a HTTP/3xx, that's just the first
        /// subsequent Exchange with the URL specified in my Location. 
        /// Otherwise, it's all subsequent Exchanges which have the Referer pointing at me until
        /// I encounter my own RequestMethod and URL again (indicating e.g. a reload).
        /// </summary>
        private void actSelectChildExchanges()
        {
            Exchange xc = GetFirstSelectedExchange();
            if (xc == null) return;

            var ixStartAt = lvExchanges.SelectedIndices[0];
            lvExchanges.SelectNone();
            string myUrl = xc.fullUrl;
            string myMethod = xc.RequestMethod;
            bool isRedirect = xc.responseCode.InRange(300, 399);
            string location = isRedirect ? xc.ResponseHeaders?["Location"] : null;
            if (location.HasText() && Uri.TryCreate(myUrl, UriKind.Absolute, out Uri baseUri) &&
                Uri.TryCreate(baseUri, location, out Uri redirectUri))
            {
                location = redirectUri.AbsoluteUri;
            }

            int childCount = 0;
            for (int i = ixStartAt + 1; i < lvExchanges.Items.Count; ++i)
            {
                ListViewItem item = lvExchanges.Items[i];
                if (!(item.Tag is Exchange candidate)) continue;

                if (!isRedirect && candidate.fullUrl.OICEquals(myUrl) && candidate.RequestMethod.OICEquals(myMethod)) break;
                bool isChild = isRedirect
                    ? location.HasText() && candidate.fullUrl.OICEquals(location)
                    : candidate.RequestHeaders?["Referer"].OICEquals(myUrl) == true;
                if (!isChild) continue;

                item.Selected = true;
                if (childCount++ == 0)
                {
                    item.Focused = true;
                    item.EnsureVisible();
                }
                if (isRedirect) break;
            }

            if (childCount == 0)
            {
                SetStatusText("No child Exchanges found.");
                return;
            }
            // Selection change events can overwrite the status text, so update it afterward.
            LazyGigWorker.bookGig("TellUserAboutChild", 10, () => CApp.UI.SetStatusText($"Selected {childCount} likely child Exchange(s) of #{xc.id}."));
        }
        /// <summary>
        /// Find the Exchange that led to the Selected one, either the most recent URL with this Referer,
        /// or the most recent Redirect with a Location pointed at me.
        /// </summary>
        private void actSelectParentExchange()
        {
            Exchange xc = GetFirstSelectedExchange();
            if (xc == null) return;

            string myReferer = xc.RequestHeaders?["Referer"];
            string myUrl = xc.fullUrl;

            for (int i = lvExchanges.SelectedIndices[0] - 1; i >= 0; --i)
            {
                ListViewItem item = lvExchanges.Items[i];
                if (!(item.Tag is Exchange candidate)) continue;

                bool isParent = myReferer.HasText() && candidate.fullUrl.OICEquals(myReferer);
                if (!isParent && candidate.ResponseHeaders != null && candidate.responseCode.InRange(300, 399))
                {
                    string location = candidate.ResponseHeaders["Location"];
                    if (location.HasText())
                    {
                        isParent = location.OICEquals(myUrl);
                        if (!isParent && Uri.TryCreate(candidate.fullUrl, UriKind.Absolute, out Uri baseUri) &&
                            Uri.TryCreate(baseUri, location, out Uri redirectUri))
                        {
                            isParent = redirectUri.AbsoluteUri.OICEquals(myUrl);
                        }
                    }
                }
                if (!isParent) continue;

                lvExchanges.SelectNone();
                item.Selected = item.Focused = true;
                item.EnsureVisible();
                // We can't set the status text right away because it'll get blown away by the selection change event,
                // so we queue it up to run after the UI thread is free.
                LazyGigWorker.bookGig("TellUserAboutParent", 10, () => CApp.UI.SetStatusText($"Selected Exchange #{candidate.id} as likely parent of #{xc.id}."));
                return;
            }

            SetStatusText("No parent Exchange found.");
        }

        private void lvExchanges_KeyUp(object sender, KeyEventArgs e)
        {
            switch (e.KeyData)
            {
                case Keys.M:
                    e.SuppressKeyPress = e.Handled = true;
                    actSetComment();
                    break;
            }
        }

        private void actSelectDuplicates()
        {
            // TODO: Support multiple?
            Exchange xc = CApp.UI.GetFirstSelectedExchange();
            if (null == xc) return;
            string sURL = xc.fullUrl;
            string sMethod = xc.RequestMethod;
            actSelectExchangesMatchingCriteria((x) =>
                x.RequestMethod.OICEquals(sMethod) && x.fullUrl.OICEquals(sURL));
            CApp.UI.SetStatusText($"Selected {lvExchanges.SelectedCount} duplicate Exchanges.");
        }
        private void miExchangeSelectDuplicates_Click(object sender, EventArgs e)
        {
            actSelectDuplicates();
        }

        private void actAddFauxSplitter(bool bPromptForComment = false)
        {
            DateTime dt = DateTime.Now;
            var XC = AddFauxExchange($"/SPLITTER/?{dt:HH-mm-ss.ffff}", "text/plain; charset=utf-8",
                Encoding.UTF8.GetBytes($"User created a split line at\n{dt.ToLongTimeString()}"));
            XC.ResponseHeaders.Add("Date", DateTime.UtcNow.ToString("R"));
            XC.oFlags["ui-backcolor"] = "OrangeRed";
            if (bPromptForComment)
            {
                frmPrompt.PromptOptions po = new frmPrompt.PromptOptions
                {
                    Title = "Add Comment",
                    PromptText = "Enter a comment:",
                    DefaultValue = string.Empty,
                    ReturnNullOnCancel = true,
                };
                var s = frmPrompt.GetUserString(po);
                if (s.HasText())
                {
                    XC["ui-comments"] = s;
                    XC.fullUrl = $"http://localhost/{Utilities.UrlEncode(s, Encoding.UTF8).Ellipsize(128)}";
                }
            }
            else
            {
                XC.oFlags["ui-strikeout"] = "splitter";
            }
            updateLVI(XC);
        }

        // legacy script api
        public void actCaptureScreenshot(bool bCountdown)
        {
            // TODO: Support countdown.
            actAddDesktopScreenshot();
        }
        private void actAddDesktopScreenshot()
        {
            try
            {
                Rectangle bounds = SystemInformation.VirtualScreen;
                using (var screenshot = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb))
                using (var graphics = Graphics.FromImage(screenshot))
                using (var stream = new MemoryStream())
                using (var encoderParameters = new EncoderParameters(1))
                {
                    graphics.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size);
                    var jpegEncoder = Array.Find(ImageCodecInfo.GetImageEncoders(), codec => codec.FormatID == ImageFormat.Jpeg.Guid);
                    if (jpegEncoder == null)
                    {
                        throw new InvalidOperationException("The JPEG image encoder is not available.");
                    }
                    encoderParameters.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 95L);
                    screenshot.Save(stream, jpegEncoder, encoderParameters);
                    AddFauxExchange($"/screenshot/{DateTime.Now:yyyy-MM-dd-HH-mm-ss.ffff}.jpg", "image/jpeg", stream.ToArray()).ResponseHeaders.Add("Date", DateTime.UtcNow.ToString("R"));
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Unable to capture desktop screenshot.");
            }
        }

        public void MarkExchanges(Exchange[] arrXC, string color)
        {
            foreach (var xc in arrXC)
            {
                xc.oFlags["ui-bold"] = "Marked"; // TODO: Do not change this string without updating Alt+Digit search.
                xc.oFlags["ui-color"] = color;
                updateLVI(xc);
            }
        }

        public void UnmarkExchanges(Exchange[] arrXC)
        {
            foreach (var xc in arrXC)
            {
                xc.oFlags.TryRemove("ui-bold", out _);
                xc.oFlags.TryRemove("ui-color", out _);
                xc.oFlags.TryRemove("ui-strikeout", out _);

                updateLVI(xc);
            }
        }

        internal void actSetFontSize(float v)
        {
            // TODO: Should this be resizing the window bounds? Probably not, but it does.
            CONFIG.flFontSize = v;
            this.Font = new Font(this.Font.FontFamily, CONFIG.flFontSize, this.Font.Style);
        }

        private void actReplaySelected(bool bBreakOnRequest, bool bUnconditional = false)
        {
            Exchange[] arrXC = lvExchanges.GetSelectedExchanges();
            if (arrXC.Length < 1) return;
            CApp.UI.SetStatusText($"Replaying {arrXC.Length} Exchanges...");
            Task.Run(async () =>
            {
                for (var ix = 0; ix < arrXC.Length; ++ix)
                {
                    HTTPRequestHeaders rhNew = arrXC[ix].RequestHeaders.Clone();
                    if (bUnconditional)
                    {
                        rhNew.Remove("If-Modified-Since", "If-Unmodified-Since", "If-Match", "If-None-Match", "If-Range");
                    }
                    Exchange XC = new Exchange(rhNew, arrXC[ix].RequestBody.FastClone());
                    XC.BitFlags = ExchangeFlags.RequestGeneratedByClearinet;
                    XC.EnsureID();
                    if (bBreakOnRequest) XC["x-breakrequest"] = "Shift+R replay";
                    XC.state = ExchangeState.AutoTamperRequestBefore;
                }
            });
        }

        private IEnumerable<Exchange> CreateExchangesForFiles(IEnumerable<string> paths)
        {
            foreach (string path in paths)
            {
                Exchange exResult = null;
                try
                {
                    byte[] body = File.ReadAllBytes(path);
                    string contentType = Utilities.MediaTypeFromFilename(path);
                    exResult = CreateFauxExchange($"/clipboard/{Path.GetFileName(path)}", contentType, body);
                    if (exResult != null)
                    {
                        exResult.ResponseHeaders["Last-Modified"] = File.GetLastWriteTimeUtc(path).ToString("R");
                    }
                }
                catch (Exception eX)
                {
                    exResult = CreateFauxExchange($"/clipboard/{Path.GetFileName(path)}", "text/plain; charset=utf-8",
                        Encoding.UTF8.GetBytes($"Unable to create Exchange for file '{path}': {eX.Message}."));
                }
                yield return exResult;
            }
        }

        private bool doPasteFilesAsExchanges()
        {
            try
            {
                var arrFiles = Clipboard.GetFileDropList();
                if (null == arrFiles || arrFiles.Count < 1)
                {
                    return false;
                }
                var paths = new List<string>();
                foreach (string path in arrFiles)
                {
                    if (File.Exists(path)) paths.Add(path);
                }
                addExchanges(CreateExchangesForFiles(paths));
                CApp.UI.SetStatusText($"Pasted {paths.Count} files from the clipboard as Exchanges.");
                return true;
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Unable to paste files.");
                return false;
            }
        }

        private bool doPasteImageAsExchange()
        {
            try
            {
                Image imageToPaste = Clipboard.GetImage();

                if (null == imageToPaste)
                {
                    return false;
                }

                var oMS = new MemoryStream();
                imageToPaste.Save(oMS, ImageFormat.Png);  // Issue: Should we offer configuration of image format?
                AddFauxExchange($"/clipboard/{DateTime.Now:H-mm-ss}.png", "image/png", oMS.ToArray()).ResponseHeaders.Add("Date", DateTime.UtcNow.ToString("R"));
                return true;
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Unable to paste image.");
                return false;
            }
        }

        public Exchange AddFauxExchange(string sRequestPath, string sContentType, byte[] arrBody)
        {
            Exchange exchange = CreateFauxExchange(sRequestPath, sContentType, arrBody);
            addExchangeLVI(exchange);
            return exchange;
        }

        internal static Exchange CreateFauxExchange(string sRequestPath, string sContentType, byte[] arrBody)
        {
            var headersRequest = new HTTPRequestHeaders(sRequestPath, new[] { "Host: localhost" });
            var exchNew = new Exchange(headersRequest, Array.Empty<byte>());

            var headersResponse = new HTTPResponseHeaders(200, "Pasted", new[] { $"Content-Type: {sContentType}", $"Content-Length: {arrBody.Length}" });
            exchNew.ResponseHeaders = headersResponse;
            exchNew.ResponseBody = arrBody.FastClone();
            exchNew.BitFlags = ExchangeFlags.RequestGeneratedByClearinet | ExchangeFlags.ResponseGeneratedByClearinet
                                | ExchangeFlags.ImportedFromOtherTool | ExchangeFlags.ServedFromCache;
            exchNew.EnsureID();
            exchNew.state = ExchangeState.Done;
            exchNew.Timers.AssignNowToAll();
            return exchNew;
        }

        // Paste the clipboard text as a new Exchange; if the text is a data URL, parse it.
        private bool doPasteTextAsExchange()
        {
            try
            {
                string sText = Clipboard.GetText(TextDataFormat.UnicodeText);
                if (!sText.HasText())
                {
                    return false;
                }

                // TODO: Can we handle paste of CURL Commands?

                var headersRequest = new HTTPRequestHeaders($"/clipboard/{DateTime.Now:H-mm-ss}.txt", new[] { "Host: localhost" });
                var exchNew = new Exchange(headersRequest, Array.Empty<byte>())
                {
                    ResponseHeaders = new HTTPResponseHeaders(200, "Pasted", null)
                };
                if (sText.TrimStart().StartsWith("data:"))
                {
                    _FillExchangeFromDataURL(exchNew, sText);
                }
                else
                {
                    var headersResponse = new HTTPResponseHeaders(200, "Pasted", new[] { "Content-Type: text/plain; charset=utf-8", $"Content-Length: {sText.Length}" });
                    exchNew.ResponseHeaders = headersResponse;
                    exchNew.ResponseBody = Encoding.UTF8.GetBytes(sText);
                }

                exchNew.BitFlags = ExchangeFlags.RequestGeneratedByClearinet | ExchangeFlags.ResponseGeneratedByClearinet
                                    | ExchangeFlags.ImportedFromOtherTool | ExchangeFlags.ServedFromCache;
                exchNew.EnsureID();
                exchNew.Timers.AssignNowToAll();
                exchNew.state = ExchangeState.Done;
                addExchangeLVI(exchNew);
                return true;
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Unable to paste text.");
                return false;
            }
        }

        // TODO: We can make this smarter and trim leading and trailing stuff, improving the UX
        // if the user sloppily copies e.g. "<img src=data:.... width=400/>" and then tries to paste it.
        private void _FillExchangeFromDataURL(Exchange exchNew, string sClipboardText)
        {
            // data:[<mediatype>][;base64],<data>
            string payload = sClipboardText.TrimBefore("data:").Trim();
            int comma = payload.IndexOf(',');
            if (comma < 0)
            {
                exchNew.ResponseBody = Array.Empty<byte>();
                exchNew.ResponseHeaders["Content-Type"] = "text/plain";
                exchNew.ResponseHeaders["Content-Length"] = "0";
                return;
            }

            string meta = payload.Substring(0, comma);
            string dataPart = payload.Substring(comma + 1);
            bool isBase64 = meta.EndsWith(";base64", StringComparison.OrdinalIgnoreCase);
            string mimeType = isBase64
                ? meta.Substring(0, meta.Length - ";base64".Length)
                : meta;

            if (!mimeType.HasText()) mimeType = "application/octet-stream";

            byte[] bodyBytes = isBase64
                ? Convert.FromBase64String(dataPart)
                : Encoding.UTF8.GetBytes(Uri.UnescapeDataString(dataPart));

            exchNew.ResponseBody = bodyBytes;
            exchNew.ResponseHeaders["Content-Type"] = mimeType;
            exchNew.ResponseHeaders["Content-Length"] = bodyBytes.Length.ToString();
        }

        private void miEditPasteAsExchanges_Click(object sender, EventArgs e)
        {
            actPasteFromClipboard();
        }

        public bool bindHotkeyToExecAction(string sKeyCombination, string sCommand)
        {
            if (!sKeyCombination.HasText()) return false;
            if (!sCommand.HasText()) return false;
            return CApp.messagingWindow?.RegisterHotKey(sKeyCombination, () => { CApp.RunExecAction(sCommand); }) ?? false;
        }

        public bool actPasteFromClipboard()
        {
            try
            {
                if (Clipboard.ContainsImage()) return doPasteImageAsExchange();
                if (Clipboard.ContainsFileDropList()) return doPasteFilesAsExchanges();
                return doPasteTextAsExchange();
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Failed Paste");
            }
            return false;
        }

        private void miEditSelectAll_Click(object sender, EventArgs e)
        {
            lvExchanges.SelectAll();
        }

        public void actRemoveAllExchanges()
        {
            lvExchanges.ClearExchanges();
        }
        private void miEditRemoveAll_Click(object sender, EventArgs e)
        {
            lvExchanges.ClearExchanges();
        }

        private void frmViewer_KeyDown(object sender, KeyEventArgs e)
        {
            // Focus QuickExec (Ctrl+P)
            if (e.Modifiers == Keys.Control && (e.KeyCode == Keys.P))
            {
                txtQuickExec.Focus();
                e.SuppressKeyPress = e.Handled = true;
                return;
            }
            // Focus Exchange List (Alt+S)
            if (e.KeyData == (Keys.Alt | Keys.S))
            {
                lvExchanges.Focus();
                e.SuppressKeyPress = e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.H && e.Modifiers == Keys.Control)
            {
                Win32UI.activateTitledTab("Headers", tabsRequest);
                Win32UI.activateTitledTab("Headers", tabsResponse);
                tabsViews.SelectedTab = pageInspectors;
                e.SuppressKeyPress = e.Handled = true;
                return;
            }

            // TODO: Support fontsize adjustment with CTRL+Plus, Ctrl+Minus, and so on
        }

        public void actReportStatistics()
        {
            actReportStatistics(false);
        }
        internal void actReportStatistics(bool bNow)
        {
            UpdateStatusBar(false);

            if (CApp.PauseReporting) return;
            if (bNow)
            {
                actUpdateReport();
            }
            else
            {
                if (!timerReportUpdater.Enabled) timerReportUpdater.Start();
            }
        }

        private void UpdateMemoryCounter()
        {
            CurrentProcessMetrics cpm = SelfProcessMetrics.GetMetrics();
            //double mb = Process.GetCurrentProcess().PrivateMemorySize64 / (1024.0 * 1024.0);
            double mb = cpm.PrivateBytes / (1024.0 * 1024.0);

            // Issue: Does the thread emoji look clean, or should we use knot instead? \uD83E\uDEA2 or just tilde? ~5~
            CApp.UIInvokeAsync((MethodInvoker)(() => { tslMemory.Text = $"{mb:N0}mb ({cpm.ThreadCount}\uD83E\uDDF5)"; }), null);
        }

        private void UpdateStatusBar(bool bNow)
        {
            // If updates are paused, we throttle UI updates and start a background task
            // to periodically post updates to the UI thread.
            if (!bNow && (CApp.PauseReporting))
            {
                LazyGigWorker.bookGig("UpdateStatusBar", 250,
                    () => { CApp.UIInvokeAsync((MethodInvoker)_UpdateStatusBar, null); });
                return;
            }

            if (CApp.UI.InvokeRequired)
            {
                CApp.UIInvokeAsync((MethodInvoker)_UpdateStatusBar, null);
                return;
            }

            _UpdateStatusBar();
        }


        private void tsbStopwatch_Click(object sender, EventArgs e)
        {
            if (toolbarStopwatch.IsRunning)
            {
                toolbarStopwatch.Stop();
            }
            else
            {
                toolbarStopwatch.Restart();
            }

            tsbStopwatch.Checked = toolbarStopwatch.IsRunning;
            tsbStopwatch.ToolTipText = toolbarStopwatch.IsRunning
                ? "Stop timer" : "Basic timer. Left-click to start/stop, right-click to clear.";
            UpdateStopwatchButton();
        }

        private void tsbStopwatch_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;

            toolbarStopwatch.Reset();
            tsbStopwatch.Checked = false;
            tsbStopwatch.Text = "\u23F1\uFE0F";
            tsbStopwatch.ToolTipText = "Start timer";
        }

        private void UpdateStopwatchButton()
        {
            tsbStopwatch.Text = "\u23F1\uFE0F " + (toolbarStopwatch.IsRunning
                ? ((long)toolbarStopwatch.Elapsed.TotalSeconds).ToString()
                : toolbarStopwatch.Elapsed.TotalSeconds.ToString("F2"));
        }

        private void _UpdateStatusBar()
        {
            Debug.Assert(!CApp.UI.InvokeRequired);
            if (toolbarStopwatch.IsRunning) UpdateStopwatchButton();
            int cSelected = lvExchanges.SelectedCount;
            var sBottomMarker = (lvExchanges.IsScrolledToBottom() ? "*" : "^");  //TODO: Remove
            if (cSelected < 1)
            {
                tslSelCount.Text = $"{lvExchanges.TotalCount:N0}{sBottomMarker}";
            }
            else
            {
                tslSelCount.Text = $"{sBottomMarker}{cSelected:N0} / {lvExchanges.TotalCount:N0}";
            }
        }

        public void actUpdateReport()
        {
            CApp.OnCalculateReport(GetSelectedExchanges());
        }

        private void miFileSaveSelectedSAZ_Click(object sender, EventArgs e)
        {
            actSaveExchanges(GetSelectedExchanges());
        }

        private void lvExchanges_MouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.XButton1)
            {
                lvExchanges.ActivatePreviousItem();
            }
        }

        private void txtLogSearch_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape)
            {
                if (txtLogSearch.Text.Length > 0)
                {
                    txtLogSearch.Clear();
                }
                else
                {
                    txtLogSearch.Clear();
                    rtbLog.Focus();
                }
                e.SuppressKeyPress = e.Handled = true;
                return;
            }

            if (e.KeyCode != Keys.Enter) return;
            e.SuppressKeyPress = e.Handled = true;

            // TODO: Do we need any of this code, or can we just use the .Search we added to RichTextBoxv5?
            RichTextBoxFinds rtbFindOption = RichTextBoxFinds.None;
            string searchText = txtLogSearch.Text;
            if (searchText.OICStartsWith("exact:"))
            {
                searchText = searchText.Substring(6);
                rtbFindOption |= RichTextBoxFinds.MatchCase;
            }
            if (searchText.OICStartsWith("regex:"))
            {
                searchText = searchText.Substring(6);
                CApp.UI.SetStatusText("TODO: NYI - REGEX search is not yet implemented.");
            }

            if (searchText.Length == 0)
            {
                SetStatusText("Enter text to search the log.");
                return;
            }

            int start = rtbLog.SelectionStart + rtbLog.SelectionLength;
            int match = rtbLog.Find(searchText, start, rtbFindOption);
            if (match < 0 && start > 0)
            {
                match = rtbLog.Find(searchText, 0, rtbFindOption);
            }
            if (match < 0)
            {
                SetStatusText("No matching text found in the log.");
                return;
            }
            SetStatusText("Log match found. Press Enter to find the next match.");
        }

        private void rtbLog_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.A && e.Modifiers == Keys.Control)
            {
                rtbLog.SelectAll();
                e.SuppressKeyPress = e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.X && e.Modifiers == Keys.Control)
            {
                ClearLog();
                e.SuppressKeyPress = e.Handled = true;
                return;
            }

        }

        private void SaveLog()
        {
            var saveSelection = Utilities.ObtainSaveFilenameAndType("Save Log",
                "Text files (*.txt)|*.txt|Rich Text Format (*.rtf)|*.rtf|All files (*.*)|*.*");
            if (!saveSelection.sFilename.HasText()) return;

            try
            {
                if (saveSelection.iChosenType == 2)
                {
                    rtbLog.SaveFile(saveSelection.sFilename, RichTextBoxStreamType.RichText);
                }
                else
                {
                    File.WriteAllText(saveSelection.sFilename, rtbLog.Text);
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Failed to save log");
            }
        }

        private void ClearLog()
        {
            queuedLogEntries.Clear();
            rtbLog.Clear();
        }

        private void miFileSaveRequestFull_Click(object sender, EventArgs e)
        {
            try
            {
                Exchange[] arrExchanges = GetSelectedExchanges();
                if (arrExchanges.Length < 1) { CApp.DoNotifyUser("No Exchanges were selected.", "Nothing to Save"); return; }
                for (int iX = 0; iX < arrExchanges.Length; ++iX)
                {
                    Exchange exch = arrExchanges[iX];
                    string sFilename = Utilities.ObtainSaveFilename($"Export Exchange {exch.id} Request", "Any file|*.*");
                    if (!sFilename.HasText()) return;
                    File.WriteAllBytes(sFilename, exch.FullRequestBytes());
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Request dumping failed");
            }
        }

        private void miFileSaveRequestBody_Click(object sender, EventArgs e)
        {
            try
            {
                Exchange[] arrExchanges = GetSelectedExchanges();
                if (arrExchanges.Length < 1) { CApp.DoNotifyUser("No Exchanges were selected.", "Nothing to Save"); return; }
                for (int iX = 0; iX < arrExchanges.Length; ++iX)
                {
                    Exchange exch = arrExchanges[iX];
                    string sFilename = Utilities.ObtainSaveFilename($"Export Exchange {exch.id} Request Body", "Any file|*.*");
                    if (!sFilename.HasText()) return;
                    File.WriteAllBytes(sFilename, exch.RequestBody);
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Request dumping failed");
            }
        }

        private void miFileSaveResponseFull_Click(object sender, EventArgs e)
        {
            try
            {
                Exchange[] arrExchanges = GetSelectedExchanges();
                if (arrExchanges.Length < 1) { CApp.DoNotifyUser("No Exchanges were selected.", "Nothing to Save"); return; }
                for (int iX = 0; iX < arrExchanges.Length; ++iX)
                {
                    Exchange exch = arrExchanges[iX];
                    string sFilename = Utilities.ObtainSaveFilename($"Export Exchange {exch.id} Response", "Any file|*.*");
                    if (!sFilename.HasText()) return;
                    File.WriteAllBytes(sFilename, exch.FullResponseBytes());
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Response dumping failed");
            }
        }

        private void miFileSaveResponseBody_Click(object sender, EventArgs e)
        {
            try
            {
                Exchange[] arrExchanges = GetSelectedExchanges();
                if (arrExchanges.Length < 1) { CApp.DoNotifyUser("No Exchanges were selected.", "Nothing to Export"); return; }
                for (int iX = 0; iX < arrExchanges.Length; ++iX)
                {
                    SaveExchangeResponseBody(arrExchanges[iX]);
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Response dumping failed");
            }
        }

        private bool SaveExchangeResponseBody(Exchange xc)
        {
            if (!xc.bHasResponse) return false;

            var sFilters = "Any file|*.*";
            var sExt = Path.GetExtension(xc.SuggestedFilename).TrimStart('.');
            if (sExt.HasText())
            {
                sFilters = $"{sExt.ToUpper()} files (*.{sExt})|*.{sExt}|{sFilters}";
            }
            string sFilename = Utilities.ObtainSaveFilenameAndType($"Export Exchange {xc.id} Response Body", sFilters, null, xc.SuggestedFilename).sFilename;
            if (!sFilename.HasText()) return false;
            byte[] arrBody = xc.ResponseBody;
            // TODO: Should we warn if the response body is non-200 (specifically, a HTTP/206 partial response?)
            if (xc.ResponseHeaders?.ExistsAny("Content-Encoding", "Transfer-Encoding") ?? false)
            {
                if (DialogResult.Yes == MessageBox.Show(CApp.UI, "Do you want to decode the response body before saving?", "Decode first?", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question))
                {
                    arrBody = Parser.DecodeBodyFromHeaders(xc.ResponseHeaders, arrBody);
                }
            }
            File.WriteAllBytes(sFilename, arrBody);
            return true;
        }

        private void miEditUndelete_Click(object sender, EventArgs e)
        {
            lvExchanges.UndeleteItems();
        }

        private void mnuExchange_Opening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            miExchangeReplay.Enabled = miExchangeProperties.Enabled =
                mnuExchangeCopy.Enabled = miExchangeSelect.Enabled = (lvExchanges.SelectedCount > 0);
            miExchangeDiffer.Enabled = lvExchanges.SelectedCount == 2;
        }

        private void miExchangeCopyUrl_Click(object sender, EventArgs e)
        {
            Exchange[] arrExch = GetSelectedExchanges();
            if (arrExch.Length < 1) return;
            if (arrExch.Length == 1)
            {
                PlatformAPI.WriteToClipboard(arrExch[0].fullUrl);
                return;
            }
            StringBuilder sbAllUrls = new StringBuilder();
            for (var ix = 0; ix < arrExch.Length; ++ix)
            {
                sbAllUrls.AppendLine(arrExch[ix].fullUrl);
            }
            PlatformAPI.WriteToClipboard(sbAllUrls.ToString());
        }

        private void miExchangeCopyHeaders_Click(object sender, EventArgs e)
        {
            Exchange[] arrExch = GetSelectedExchanges();
            if (arrExch.Length < 1) return;
            StringBuilder sbAllHeaders = new StringBuilder();
            for (var ix = 0; ix < arrExch.Length; ++ix)
            {
                sbAllHeaders.AppendLine(arrExch[ix].RequestHeaders?.ToString());
                sbAllHeaders.AppendLine(arrExch[ix].ResponseHeaders?.ToString());
                sbAllHeaders.AppendLine("==================================");
            }
            PlatformAPI.WriteToClipboard(sbAllHeaders.ToString());
        }

        private void miEditCopyForAI_Click(object sender, EventArgs e)
        {
            Exchange[] arrExch = GetSelectedExchanges();
            if (arrExch.Length < 1) return;
            StringBuilder sbAllHeaders = new StringBuilder();
            for (var ix = 0; ix < arrExch.Length; ++ix)
            {
                sbAllHeaders.AppendLine("```http");
                sbAllHeaders.AppendLine(arrExch[ix].RequestHeaders?.ToString());

                if (arrExch[ix].RequestBody?.Length > 0)
                {
                    sbAllHeaders.AppendLine();
                    sbAllHeaders.AppendLine(arrExch[ix].DescribeRequestBodyForAI());
                    sbAllHeaders.AppendLine();
                }

                sbAllHeaders.AppendLine(arrExch[ix].ResponseHeaders?.ToString());
                if (arrExch[ix].ResponseBody?.Length > 0)
                {
                    sbAllHeaders.AppendLine();
                    sbAllHeaders.AppendLine(arrExch[ix].DescribeResponseBodyForAI());
                    sbAllHeaders.AppendLine();
                }
                sbAllHeaders.AppendLine("```");
            }
            PlatformAPI.WriteToClipboard(sbAllHeaders.ToString());
        }

        private void miEditCopyResponseDataURI_Click(object sender, EventArgs e)
        {
            Exchange[] arrExch = GetSelectedExchanges();
            if (arrExch.Length < 1) return;
            StringBuilder sbAllURIs = new StringBuilder();
            var ix = 0;
            for (; ix < arrExch.Length; ++ix)
            {
                sbAllURIs.AppendLine(arrExch[ix].GetResponseBodyAsDataURL());
            }
            if (1 == ix) sbAllURIs.Length -= Environment.NewLine.Length; // Remove trailing newline if only one exchange
            PlatformAPI.WriteToClipboard(sbAllURIs.ToString());
        }

        private void miEditCopyExchange_Click(object sender, EventArgs e)
        {
            Exchange[] xc = GetSelectedExchanges();
            if (xc.Length < 1) return;

            StringBuilder sbAllExchanges = new StringBuilder();
            for (int i = 0; i < xc.Length; i++)
            {
                sbAllExchanges.AppendLine(xc[i].ToLongString());
                if (i < xc.Length - 1) sbAllExchanges.AppendLine("---------------------");
            }
            PlatformAPI.WriteToClipboard(sbAllExchanges.ToString());
        }

        private void miEditCopyURL_Click(object sender, EventArgs e)
        {
            Exchange[] xc = GetSelectedExchanges();
            if (xc.Length < 1) return;
            if (xc.Length == 1)
            {
                PlatformAPI.WriteToClipboard(xc[0].fullUrl);
                return;
            }
            StringBuilder sbAllUrls = new StringBuilder();
            for (int i = 0; i < xc.Length; i++)
            {
                sbAllUrls.AppendLine(xc[i].fullUrl);
            }
            PlatformAPI.WriteToClipboard(sbAllUrls.ToString());
        }

        private void miEditCopySummary_Click(object sender, EventArgs e)
        {
            Exchange[] arrXC = GetSelectedExchanges();
            if (arrXC.Length < 1) return;

            // Create a stringbuilder, and copy to it a tab-delimited set of columns. On the first line,
            // copy the column titles, and on each subsequent line, copy the values in that column for each exchange.
            StringBuilder sbSummary = new StringBuilder();
            foreach (ColumnHeader column in lvExchanges.Columns)
            {
                sbSummary.Append(column.Text).Append('\t');
            }
            sbSummary.AppendLine();
            foreach (var xc in arrXC)
            {
                ListViewItem oLVI = xc.ViewItem;
                if (null == oLVI) continue;
                for (var x = 0; x < oLVI.SubItems.Count; x++)
                {
                    sbSummary.Append(oLVI.SubItems[x].Text).Append('\t');
                }
                sbSummary.AppendLine();
            }
            PlatformAPI.WriteToClipboard(sbSummary.ToString());
        }

        private void miEditCopyTerseSummary_Click(object sender, EventArgs e)
        {
            Exchange[] xc = GetSelectedExchanges();
            if (xc.Length < 1) return;
            PlatformAPI.WriteToClipboard(SummarizeExchanges(xc));
        }

        private static string SummarizeExchanges(Exchange[] xc)
        {
            StringBuilder sbSummary = new StringBuilder();
            for (int i = 0; i < xc.Length; i++)
            {
                sbSummary.AppendLine($"{xc[i].RequestHeaders?.HTTPMethod} {xc[i].fullUrl}");

                sbSummary.AppendLine($"<- {xc[i].SummarizeResponse()}");
                sbSummary.AppendLine();
            }
            return sbSummary.ToString();
        }

        private void miRulesCustomize_Click(object sender, EventArgs e)
        {
            actCustomizeRules();
        }

        public void actCustomizeRules()
        {
            CApp.scriptRules.EnsureUserScriptExists();
            Utilities.LaunchNative(CONFIG.GetPath("Editor.Code"),
                $"\"{CONFIG.GetPath("RulesScript")}\"");
        }

        private void tsbComment_Click(object sender, EventArgs e)
        {
            // If Shift is down, create a divider and assign a comment
            if (((Control.ModifierKeys & Keys.Shift) == Keys.Shift) ||
                lvExchanges.SelectedCount < 1)
            {
                actAddFauxSplitter(true);
            }
            else actSetComment();
        }

        private void actSetComment(string sNewComment = null)
        {
            Exchange[] arrXC = GetSelectedExchanges();
            if (arrXC.Length < 1) return;
            if (null == sNewComment)
            {
                string sExistingComment = arrXC[0]["ui-comments"];
                frmPrompt.PromptOptions po = new frmPrompt.PromptOptions
                {
                    Title = "Add Comment",
                    PromptText = "Enter a comment for the selected Exchanges:",
                    DefaultValue = sExistingComment,
                    ReturnNullOnCancel = true,
                };
                sNewComment = frmPrompt.GetUserString(po);
            }
            foreach (Exchange xc in arrXC)
            {
                xc["ui-comments"] = sNewComment;
                updateLVI(xc);
            }
        }

        private void tsmiRemoveAll_Click(object sender, EventArgs e)
        {
            lvExchanges.ClearExchanges();
        }

        private void tsmiRemoveDuplicateResponseBodies_Click(object sender, EventArgs e)
        {
            actRemoveDuplicateBodies();
        }

        // Remove any Exchanges that have duplicated response body bytes. Note that this code can
        // fail "open" -- if the body is compressed or chunked, the bytes will be different even
        // if the decompressed content is identical. That's generally going to be okay for our
        // primary scenario ("Give me at least one copy of each asset, but avoid having a ton of dupes").
        private void actRemoveDuplicateBodies()
        {
            CApp.PauseReporting = true;
            lvExchanges.BeginUpdate();
            lvExchanges.SelectNone();
            Stopwatch oSW = Stopwatch.StartNew();
            var iDupes = 0;
            var hasher = SHA256.Create();
            Dictionary<int, byte[]> firstBodies = new Dictionary<int, byte[]>();
            Dictionary<int, HashSet<string>> hashesByLength = new Dictionary<int, HashSet<string>>();
            Exchange[] arrXC = GetAllExchanges();
            // Defer hashing the first body of each length until another body has the same length.
            foreach (Exchange exch in arrXC)
            {
                byte[] body = exch.ResponseBody;
                if (body?.Length < 1) continue;
                if (!hashesByLength.TryGetValue(body.Length, out HashSet<string> setHashes))
                {
                    if (!firstBodies.TryGetValue(body.Length, out byte[] firstBody))
                    {
                        firstBodies.Add(body.Length, body);
                        continue;
                    }

                    setHashes = new HashSet<string>
                    {
                        Convert.ToBase64String(hasher.ComputeHash(firstBody))
                    };
                    hashesByLength.Add(body.Length, setHashes);
                    firstBodies.Remove(body.Length);
                }

                string hashString = Convert.ToBase64String(hasher.ComputeHash(body));
                if (!setHashes.Add(hashString))
                {
                    ListViewItem lvi = exch.ViewItem;
                    if (null != lvi) lvi.Selected = true;
                    ++iDupes;
                }
            }

            lvExchanges.RemoveSelected();
            lvExchanges.EndUpdate();
            CApp.PauseReporting = false;
            actUpdateInspector(true, true);
            CApp.UI.SetStatusText($"Removed {iDupes} duplicate response bodies in {oSW.ElapsedMilliseconds}ms.");
        }

        private void tsmiRemoveImages_Click(object sender, EventArgs e)
        {
            actSelectExchangesMatchingCriteria((exch) => exch.MediaType.OICStartsWith("image/"));
            var icount = lvExchanges.SelectedCount;
            lvExchanges.RemoveSelected();
            CApp.Log.Log($"Removed {icount} image responses.");
        }

        private void tsmiNon200Response_Click(object sender, EventArgs e)
        {
            actSelectExchangesMatchingCriteria((exch) => exch.responseCode != 200);
            var icount = lvExchanges.SelectedCount;
            lvExchanges.RemoveSelected();
            CApp.Log.Log($"Removed {icount} non-HTTP/200 responses.");
        }

        private void tsmiRemoveConnects_Click(object sender, EventArgs e)
        {
            actSelectExchangesMatchingCriteria((exch) => exch.RequestHeaders?.HTTPMethod.OICEquals("CONNECT"));
            var icount = lvExchanges.SelectedCount;
            lvExchanges.RemoveSelected();
            CApp.Log.Log($"Removed {icount} HTTP CONNECT requests.");
        }

        private void miEditCopyCurl_Click(object sender, EventArgs e)
        {
            actCopyCURLCommands(GetSelectedExchanges());
        }

        private void miEditCopyPowerShell_Click(object sender, EventArgs e)
        {
            actCopyPowerShellCommands(GetSelectedExchanges());
        }

        private void miEditCopyFetch_Click(object sender, EventArgs e)
        {
            actCopyFetchCalls(GetSelectedExchanges());
        }

        private void miEditMarkStrikeout_Click(object sender, EventArgs e)
        {
            actMarkStrikeSelected();
        }

        private void actResumeSelected()
        {
            var toResume = GetSelectedExchanges();
            foreach (var xc in toResume)
            {
                xc.Resume();
            }
        }

        private void actMarkStrikeSelected()
        {
            var toMark = GetSelectedExchanges();
            foreach (var exch in toMark)
            {
                exch["ui-strikeout"] = "Edit > Mark > Strikeout";
                updateLVI(exch);
            }
        }

        private void miEditMarkRed_Click(object sender, EventArgs e)
        {
            MarkExchanges(GetSelectedExchanges(), "Red");
        }

        private void miEditMarkBlue_Click(object sender, EventArgs e)
        {
            MarkExchanges(GetSelectedExchanges(), "Blue");
        }

        private void miEditMarkGreen_Click(object sender, EventArgs e)
        {
            MarkExchanges(GetSelectedExchanges(), "Green");
        }

        private void miEditMarkGold_Click(object sender, EventArgs e)
        {
            MarkExchanges(GetSelectedExchanges(), "Gold");
        }

        private void miEditMarkUnmark_Click(object sender, EventArgs e)
        {
            UnmarkExchanges(GetSelectedExchanges());
        }

        private void tabsViews_DragOver(object sender, DragEventArgs e)
        {
            // If dragging a file or Exchanges over the tabset, switch to the tab underneath.
            try
            {
                Point ptOver = tabsViews.PointToClient(new Point(e.X, e.Y));
                if (ptOver.Y < tabsViews.DisplayRectangle.Top) // Only switch if the mouse is over the tab strip, not the tab content area.
                {
                    TabPage tp = Win32UI.GetPageFromPoint(tabsViews, ptOver);
                    if ((null != tp) && (tp != tabsViews.SelectedTab))
                    {
                        tabsViews.SelectedTab = tp;
                        // TODO: If we have multiple rows, things get weird.
                    }
                }
            }
            catch
            {
                // Eat it
            }
        }

        private void miExchangeProperties_Click(object sender, EventArgs e)
        {
            actInspectInNewWindow();
        }

        private void miExchangeDiffer_Click(object sender, EventArgs e)
        {
            actDiffExchanges();
        }

        private void miReplayReplay_Click(object sender, EventArgs e)
        {
            actReplaySelected(Control.ModifierKeys == Keys.Shift);
        }

        private void miReplayWithComposer_Click(object sender, EventArgs e)
        {
            Exchange exch = GetFirstSelectedExchange();
            if (null == exch) return;
            actActivateTab("Composer");
            if (CApp.oComposer != null)
            {
                CApp.oComposer.PopulateFromExchange(exch);
            }
        }

        private void miReplayUnconditionally_Click(object sender, EventArgs e)
        {
            actReplaySelected(false, true);
        }

        private void miReplayWithBreakpoint_Click(object sender, EventArgs e)
        {
            actReplaySelected(true);
        }

        private void miExchangeInsertSplitter_Click(object sender, EventArgs e)
        {
            actAddFauxSplitter();
        }

        private void miExchangeReplayBrowser_Click(object sender, EventArgs e)
        {
            Utilities.LaunchHyperlink(GetFirstSelectedExchange()?.fullUrl);
        }

        private void miExchangeSelectMatchingColumn_Click(object sender, EventArgs e)
        {
            var (lvi, ixCol) = lvExchanges.GetItemAndColumnAt(lvExchanges.PointToClient(mnuExchange.Location));

            if (null == lvi || ixCol < 0)
            {
                CApp.UI.SetStatusText("Column not found.");
                return;
            }
            lvExchanges.selectMatchingColumn(lvi, ixCol, Control.ModifierKeys == Keys.Control);
        }

        private void miExchangeSelect_DropDownOpening(object sender, EventArgs e)
        {
            var (lvi, ixCol) = lvExchanges.GetItemAndColumnAt(lvExchanges.PointToClient(mnuExchange.Location));
            if (null == lvi || ixCol < 0)
            {
                miExchangeSelectMatchingColumn.Text = "(no column found)";
                miExchangeSelectMatchingColumn.Enabled = false;
            }
            else
            {
                miExchangeSelectMatchingColumn.Enabled = true;
                miExchangeSelectMatchingColumn.Text = $"'{lvExchanges.Columns[ixCol].Text}'='{lvi.SubItems[ixCol].Text.Ellipsize(16)}'";
            }
        }

        private void miExchangeCopyColumn_Click(object sender, EventArgs e)
        {
            var (lvi, ixCol) = lvExchanges.GetItemAndColumnAt(lvExchanges.PointToClient(mnuExchange.Location));
            if (null == lvi || ixCol >= 0)
            {
                PlatformAPI.WriteToClipboard(lvi.SubItems[ixCol].Text);
            }
        }

        private void mnuExchangeCopy_DropDownOpening(object sender, EventArgs e)
        {
            var (lvi, ixCol) = lvExchanges.GetItemAndColumnAt(lvExchanges.PointToClient(mnuExchange.Location));
            if (null == lvi || ixCol < 0)
            {
                miExchangeCopyColumn.Text = "(no column found)";
                miExchangeCopyColumn.Enabled = false;
            }
            else
            {
                miExchangeCopyColumn.Enabled = true;
                miExchangeCopyColumn.Text = $"'{lvi.SubItems[ixCol].Text.Ellipsize(24)}'";
            }
        }
        public void AddExtensionToolsMenuItem(ToolStripMenuItem tsmi)
        {
            // TODO: put this in the right place rather than just shoving it at the bottom.
            if (CONFIG.isDarkMode)
            {
                tsmi.ForeColor = Color.White;
                tsmi.BackColor = Color.FromArgb(45, 45, 48);
            }
            miTools.DropDownItems.Add(tsmi);
        }
        public void AddExtensionRulesMenuItem(ToolStripMenuItem tsmi)
        {
            // TODO: put this in the right place rather than just shoving it at the bottom.
            miRules.DropDownItems.Add(tsmi);
        }

        public void AddViewExtraTabsMenuItem(ToolStripMenuItem tsmi)
        {
            if (CONFIG.isDarkMode)
            {
                tsmi.ForeColor = Color.White;
                tsmi.BackColor = Color.FromArgb(45, 45, 48);
            }
            miViewTabs.DropDownItems.Add(tsmi);
        }

        public void AddExtensionTopLevelMenu(ToolStripMenuItem tsmi)
        {
            // Insert the new menu to the left of the Help menu.
            MainMenuStrip.Items.Insert(MainMenuStrip.Items.Count - 1, tsmi);
        }

        private async void tsbScreenshot_Click(object sender, EventArgs e)
        {
            if (!tsbScreenshot.Enabled) return;

            string originalText = tsbScreenshot.Text;
            ToolStripItemDisplayStyle originalDisplayStyle = tsbScreenshot.DisplayStyle;
            tsbScreenshot.Enabled = false;
            if (Control.ModifierKeys == Keys.Control)
            {
                actAddDesktopScreenshot();
                tsbScreenshot.Enabled = true;
                return;
            }
            try
            {
                tsbScreenshot.DisplayStyle = ToolStripItemDisplayStyle.ImageAndText;
                for (int remaining = 4; remaining > 0; --remaining)
                {
                    tsbScreenshot.Text = (remaining > 1) ? $"( {remaining}... )" : "** say cheese! **";
                    tsToolbar.Refresh();
                    await Task.Delay(1000);
                    if (IsDisposed || Disposing || tsbScreenshot.IsDisposed) return;
                }
                tsbScreenshot.DisplayStyle = originalDisplayStyle;
                tsbScreenshot.Text = originalText;
                tsToolbar.Refresh();
                actAddDesktopScreenshot();
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "Screenshot failed.");
            }
            finally
            {
                if (!IsDisposed && !Disposing && !tsbScreenshot.IsDisposed)
                {
                    tsbScreenshot.Text = originalText;
                    tsbScreenshot.DisplayStyle = originalDisplayStyle;
                    tsbScreenshot.Enabled = true;
                }
            }
        }

        private void tsddbKeepOnly_Click(object sender, EventArgs e)
        {
            var item = (ToolStripMenuItem)sender;
            CApp.Prefs.SetInt32Pref("app.ui.exchangelist.keep_only", (int)item.Tag);
            tsddbKeepOnly.Text = $"Keep: {item}";
        }

        private void tsbDecompress_Click(object sender, EventArgs e)
        {
            if (Control.ModifierKeys == Keys.Control)
            {
                tsbDecompress.Checked = !tsbDecompress.Checked;
                CApp.Prefs.SetBoolPref("app.ui.rules.autodecompress", tsbDecompress.Checked);
                CApp.UI.SetStatusText($"{(tsbDecompress.Checked ? "Enabled" : "Disabled")} automatic decompression.");

                return;
            }
            Exchange[] arrXC = GetSelectedExchanges();
            if (arrXC.Length < 1)
            {
                CApp.UI.SetStatusText("No Exchanges selected for decompression. (Ctrl+Click the button to toggle automatic mode.)");
                return;
            }
            foreach (Exchange exch in arrXC)
            {
                exch.utilDecodeRequest();
                exch.utilDecodeResponse();
                updateLVI(exch);
            }
            actUpdateInspector(true, true); // TODO: Should only do this if we're the single thing inspected.
            CApp.UI.SetStatusText($"Decompressed {arrXC.Length:N0} selected Exchanges.");
        }

        private void miViewTabsAboutConfig_Click(object sender, EventArgs e)
        {
            PrefView.CreatePrefsTab(tabsViews);
        }

        internal CancelEventHandler OnWindowsQueryShutdown;

        protected override void WndProc(ref Message m)
        {
            const int WM_SIZE = 0x0005;
            const int SIZE_MINIMIZED = 0x1;

            const int WM_QUERYENDSESSION = 0x0011;

            if ((m.Msg == WM_SIZE) && (SIZE_MINIMIZED == (int)m.WParam)
                && (CApp.Prefs.GetBoolPref("app.ui.minimize_to_tray") || CONFIG.isQuietMode))
            {
                actMinimizeToTray();
                return;
            }

            if (m.Msg == WM_QUERYENDSESSION)
            {
                CancelEventArgs cea = new CancelEventArgs();
                OnWindowsQueryShutdown?.Invoke(this, cea);
                if (cea.Cancel)
                {
                    m.Result = (IntPtr)0; // Prevent shutdown
                    return;
                }
            }

            // Mask out the lower 4 bits of WParam as recommended by Win32 docs for WM_SYSCOMMAND
            if (m.Msg == PlatformAPI.WM_SYSCOMMAND && (m.WParam.ToInt32() & 0xFFF0) == PlatformAPI.SC_CLOSE)
            {
                bool ctrlPressed = (PlatformAPI.GetAsyncKeyState(PlatformAPI.VK_CONTROL) & 0x8000) != 0;
                bool shiftPressed = (PlatformAPI.GetAsyncKeyState(PlatformAPI.VK_SHIFT) & 0x8000) != 0;

                if (ctrlPressed || shiftPressed)
                {
                    CApp.Prefs.SetBoolPref("app.ephemeral.force_shutdown", true);
                }
            }

            base.WndProc(ref m);
        }

        private void rtbLog_LinkClicked(object sender, LinkClickedEventArgs e)
        {
            Utilities.LaunchHyperlink(e.LinkText);
        }

        private void btnRunToComplete_Click(object sender, EventArgs e)
        {
            if (GetFirstSelectedExchange() is Exchange x)
            {
                if (x.state == ExchangeState.HandTamperRequest) commitAnyRequestChanges(sender, new CancelEventArgs());
                else if (x.state == ExchangeState.HandTamperResponse) commitAnyResponseChanges(sender, new CancelEventArgs());
                x.oFlags.TryRemove("x-breakresponse", out _);
                x.Resume();
                pnlTamper.Visible = false;
            }
        }

        private void btnBreakAtResponse_Click(object sender, EventArgs e)
        {
            if (GetFirstSelectedExchange() is Exchange x)
            {
                commitAnyRequestChanges(sender, new CancelEventArgs());
                x["x-breakresponse"] = "BreakAtButton";
                x.Resume();
                pnlTamper.Visible = false;
            }
        }

        private void tslVersion_Click(object sender, EventArgs e)
        {
            miHelpAbout.PerformClick();
        }

        private void miRulesRequireAuth_CheckedChanged(object sender, EventArgs e)
        {
            CApp.Prefs.SetBoolPref("app.ui.rules.ephemeral.require_proxy_auth", miRulesRequireAuth.Checked);
        }

        private void miRulesAutoDecode_CheckedChanged(object sender, EventArgs e)
        {
            CApp.Prefs.SetBoolPref("app.ui.rules.autodecompress", miRulesAutoDecode.Checked);
        }

        private void miRulesHideCONNECTs_CheckedChanged(object sender, EventArgs e)
        {
            CApp.Prefs.SetBoolPref("app.ui.rules.hide_connects", miRulesHideCONNECTs.Checked);
        }

        private void miRulesHideImages_CheckedChanged(object sender, EventArgs e)
        {
            CApp.Prefs.SetBoolPref("app.ui.rules.hide_images", miRulesHideImages.Checked);
        }

        private void miHelpTroubleshootFilters_CheckedChanged(object sender, EventArgs e)
        {
            CApp.Prefs.SetBoolPref("app.ui.help.troubleshoot_filters", miHelpTroubleshootFilters.Checked);
        }

        private void miRulesHosts_Click(object sender, EventArgs e)
        {
            frmHostRemap.ConfigureHOSTS();
        }

        private void tsbBrowse_ButtonClick(object sender, EventArgs e)
        {
            // Get the first selected exchange, and if it has a URL, launch it in the default browser.
            Exchange xc = GetFirstSelectedExchange();
            if (xc.fullUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                Utilities.LaunchHyperlink(xc.fullUrl);
            }
        }

        private void tsbBrowseChrome_Click(object sender, EventArgs e)
        {
            Exchange xc = GetFirstSelectedExchange();
            if (xc.fullUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                Utilities.LaunchNative(CApp.Prefs.GetStringPref("user.paths.browsers.chrome", "chrome.exe"), xc.fullUrl);
            }
        }

        private void tsbBrowseFirefox_Click(object sender, EventArgs e)
        {
            Exchange xc = GetFirstSelectedExchange();
            if (xc.fullUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                Utilities.LaunchNative(CApp.Prefs.GetStringPref("user.paths.browsers.firefox", "firefox.exe"), xc.fullUrl);
            }
        }

        private void tsbBrowseEdge_Click(object sender, EventArgs e)
        {
            Exchange xc = GetFirstSelectedExchange();
            if (xc.fullUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                Utilities.LaunchNative(CApp.Prefs.GetStringPref("user.paths.browsers.edge", "msedge.exe"), xc.fullUrl);
            }
        }
    }
}
