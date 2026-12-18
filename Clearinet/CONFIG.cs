using Microsoft.Win32;
using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Security.Authentication;
using System.Text;
using System.Windows.Forms;

namespace Clearinet
{
    /// <summary>
    /// Configuration class for the Clearinet application. This class contains static properties 
    /// and methods to manage application settings and configurations. 
    /// 
    /// TODO: Generally, many of these should be removed in favor of using the Preferences system,
    /// but they exist here for Fiddler compatibility to reduce the burden of porting extensions.
    /// </summary>
    public static class CONFIG
    {
        public enum ProcessFilter
        {
            All = 0,
            Browsers = 1,
            NonBrowser = 2,
            Remote = 3
        }

        internal static readonly Color COLOR_DEFAULT_DISABLEDEDIT = ColorTranslator.FromHtml("#F0FDF4"); // Slate:#F1F5F9 Greenish: #F0FDF4
        internal static readonly Color COLOR_DARK_DEFAULT_DISABLEDEDIT = ColorTranslator.FromHtml("#0A252C");
        internal static Color COLOR_DATA_RESPONSE = Color.DeepSkyBlue; // Color.OrangeRed; // ColorTranslator.FromHtml("#97F275");

        internal static Color COLOR_LOADED_FROM_SAZ = ColorTranslator.FromHtml("#F2FFF0");

        /// <summary>
        /// Background color for Exchanges responded to by by Encore.
        /// </summary>
        internal static Color COLOR_ENCORE_PLAYED = Color.Lavender;
        internal static Color colorNoResultsFound = Color.Red;
        internal static Color COLOR_DEFAULT_EXCHANGE = Color.Blue;
        internal static string sRootRegistryKey = @"SOFTWARE\Clearinet\App\";

        // TODO: Make Accepted*Protocols configurable by preferences.

        // These are the protocols that we will accept from the webserver.
        internal static SslProtocols oAcceptedServerProtocols = SslProtocols.Tls12 | SslProtocols.Tls13;

        // These are the protocols that we will accept from the client.
        internal static SslProtocols oAcceptedClientProtocols = SslProtocols.Tls | SslProtocols.Tls11 | SslProtocols.Tls12 | SslProtocols.Tls13;

        // This-instance-only override settings (set by command line)
        internal struct structOverrides
        {
            internal bool NoAttachOnStartup;
            internal bool DisableScript;
            internal int ListenPort;

            public override string ToString()
            {
                return $"OVERRIDES:\n\tNoAttachOnStartup={NoAttachOnStartup}\n\tDisableScript={DisableScript}\n\tListenPort={ListenPort}";
            }
        }
        internal static structOverrides OVERRIDES;


        internal class classPolicies
        {
            internal bool DisableScript;
            internal bool SAZRequiresEncryption;

            internal bool ForceViewerMode;
            public override string ToString()
            {
                return $"POLICIES:\n\tDisableScript={DisableScript}\n\tSAZRequiresEncryption={SAZRequiresEncryption}\n\tForceViewerMode={ForceViewerMode}";
            }
        }
        internal static classPolicies POLICIES = new classPolicies();

        public static Color GetColor(string sPref, Color colorDefault)
        {
            string sColor = CApp.Prefs.GetStringPref(sPref, null);
            if (sColor.HasText()) return Utilities.ParseColor(sColor);
            return colorDefault;
        }

        // TODO: Feed from pref.
        internal static Encoding encodingOfHeaders = Encoding.UTF8;

        /// <summary>
        /// Font-size in pixels for app UI.
        /// </summary>
        public static float flFontSize = 10.0F;

        // Quiet mode instance; no UI.
        public static bool isQuietMode { get; set; } = false;

        // Viewer mode instance; no traffic capture.
        public static bool isViewerMode { get; internal set; } = false;

        // Have we been launched by Windows RunOnce because we were not exited cleanly?
        public static bool isCleanupMode { get; internal set; } = false;

        // Have we been launched by the uninstaller to clean up settings and certs?
        public static bool isPreuninstallMode { get; internal set; } = false;


        public static int ListenPort
        {
            get
            {
                if (OVERRIDES.ListenPort > 0) return OVERRIDES.ListenPort;
                return pbPrefs.GetInt32Pref("proxy.listen_port", 8888);
            }
            internal set
            {
                if (value < 1 || value > 65535) throw new ArgumentOutOfRangeException("ListenPort must be between 1 and 65535.");
                pbPrefs.SetInt32Pref("proxy.listen_port", value);
                // TODO: If the proxy is running, we should restart it here.
            }
        }

        /// <summary>
        /// Color for disabled editors app UI.
        /// </summary>
        public static Color colorDisabledEdit = COLOR_DEFAULT_DISABLEDEDIT;
        public static Color colorDisabledEditForeColor = SystemColors.ControlText;

        public static Color colorEdit = SystemColors.Window;
        public static Color colorEditForeColor = SystemColors.ControlText;

        public static Color colorHighlight = Color.Yellow;

        internal static PreferenceBag pbPrefs
        {
            get; private set;
        }
        private static void ApplyCommandLine()
        {
            // Test scenarios.
            if (Assembly.GetEntryAssembly() != typeof(CONFIG).Assembly) return;

            string[] arguments = Environment.GetCommandLineArgs();
            bool automatedTest = false;
            foreach (string sArg in arguments)
            {
                if (!sArg.OICStartsWithAny("/", "-")) continue;

                var sSwitch = sArg.Substring(1);
                if (sSwitch.StartsWith("-")) sSwitch = sSwitch.Substring(1);

                if (!sSwitch.HasText()) continue;

                if (sSwitch.OICEquals("AutomatedTest"))
                {
                    automatedTest = true;
                    continue;
                }

                if (sSwitch.OICEquals("uncleanShutdown"))
                {
                    isCleanupMode = true;
                    return;  // Don't bother with any other arguments.
                }
                if (sSwitch.OICEquals("pre_uninstall"))
                {
                    isPreuninstallMode = true;
                    return;  // Don't bother with any other arguments.
                }

                if (sSwitch.OICStartsWith("port:"))
                {
                    if (int.TryParse(sArg.Substring(sArg.IndexOf("port:", StringComparison.OrdinalIgnoreCase) + 5),
                        NumberStyles.Integer, NumberFormatInfo.InvariantInfo, out int iPort))
                    {
                        OVERRIDES.ListenPort = iPort;
                    }
                    continue;
                }

                if (sSwitch.OICEquals("quiet"))
                {
                    isQuietMode = true;
                    continue;
                }

                if (sSwitch.OICEquals("viewer"))
                {
                    isViewerMode = true;
                    continue;
                }

                if (sSwitch.OICEquals("noattach"))
                {
                    OVERRIDES.NoAttachOnStartup = true;
                    continue;
                }

                if (sSwitch.OICEquals("noscript"))
                {
                    OVERRIDES.DisableScript = true;
                    continue;
                }

                if (automatedTest)
                {
                    Trace.WriteLine($"Automated test: ignoring unknown command-line argument '{sArg}'.");
                    continue;
                }
                _ShowValidArgs($"\n\n'{sSwitch}' is unknown.");
            }
        }

        private static void _InitPreferences()
        {
            pbPrefs = new PreferenceBag(GetRegistryPath("Prefs"));
        }

        public static string GetRegistryPath(string sWhich)
        {
            switch (sWhich)
            {
                case "Policies": return @"SOFTWARE\Policies\Clearinet\";
                case "Prefs": return sRootRegistryKey + @"Prefs\";
                case "Root": return sRootRegistryKey;
                case "UI": return sRootRegistryKey + @"UI\";
                case "MRU": return sRootRegistryKey + @"UI\MRU\";
                default:
                    Debug.Assert(false, "Asked for an undefined path: " + sWhich);
                    return sRootRegistryKey;            // NOTE: Returning the root key would be dangerous if we have a DELETE op.
            }
        }

        public static string GetURL(string sWhich)
        {
            // TODO: Policy/Pref override of baseURL
            switch (sWhich)
            {
                case "Homepage":
                    return "https://clearinet.app/";
                case "GetExtensions":
                    return "https://github.com/ericlaw1979/Clearinet/blob/main/Docs/ExtensionGallery.md";
                case "Help":
                    return "https://github.com/ericlaw1979/Clearinet/blob/main/Docs/HELP.md";
                case "HelpBug":
                    return "https://github.com/ericlaw1979/Clearinet/issues";
                case "HelpColumns":
                    return "https://github.com/ericlaw1979/Clearinet/blob/main/Docs/CustomColumns.md";
                case "HelpDiscuss":
                    return "https://groups.google.com/g/clearinet";
                case "HelpHostRemap":
                    return "https://github.com/ericlaw1979/Clearinet/blob/main/Docs/HOSTREMAP.md";
                case "HelpPrefs":
                    return "https://github.com/ericlaw1979/Clearinet/blob/main/Docs/PREFERENCES.md";
                case "HelpReverseProxy":
                    return "https://github.com/ericlaw1979/Clearinet/blob/main/Docs/ReverseProxy.md";
                case "ReleaseNotes":
                    return "https://github.com/ericlaw1979/Clearinet/releases";
            }
            Debug.Assert(false, "Missing URL in CONFIG");
            Trace.WriteLine($"Failed to find URL `{sWhich}`.");
            return $"https://clearinet.app/?missing_GetURL_code={sWhich}";
        }

        public static string GetPath(string sWhich)
        {
            switch (sWhich)
            {
                case "Captures":
                    return CApp.Prefs.GetStringPref("app.paths.captures",
                                         $"{GetPath("UserFolder")}Captures{Path.DirectorySeparatorChar}");
                case "Editor.Text":
                    return CApp.Prefs.GetStringPref("user.paths.editors.text", "notepad.exe");
                case "Editor.Code":
                    return CApp.Prefs.GetStringPref("user.paths.editors.code", "notepad.exe");
                case "Tools.Diff":
                    return CApp.Prefs.GetStringPref("user.paths.tools.diff", "code.exe");
                case "CommandHistory":
                    return CApp.Prefs.GetStringPref("app.paths.commandhistory",
                                               Path.Combine(GetPath("UserFolder"), "CommandHistory.txt"));
                case "Extensions":
                    return CApp.Prefs.GetStringPref("app.paths.extensions",
                     $"{Application.StartupPath}{Path.DirectorySeparatorChar}Extensions{Path.DirectorySeparatorChar}");
                case "Extensions_User":
                    return CApp.Prefs.GetStringPref("app.paths.extensions_user",
                                               $"{GetPath("UserFolder")}Extensions{Path.DirectorySeparatorChar}");
                case "Transcoders":
                    return CApp.Prefs.GetStringPref("app.paths.transcoders",
                      $"{Application.StartupPath}{Path.DirectorySeparatorChar}ImportExport{Path.DirectorySeparatorChar}");
                case "Transcoders_User":
                    return CApp.Prefs.GetStringPref("app.paths.transcoders_user",
                                                $"{GetPath("UserFolder")}ImportExport{Path.DirectorySeparatorChar}");
                case "RulesScript":          // TODO: REMOVE ALPHA for v1.0
                    return CApp.Prefs.GetStringPref("app.paths.rules.script",
                                                $"{GetPath("UserFolder")}CustomRules_0_1_3_0.js");
                case "SampleRulesScript":    // TODO: REMOVE ALPHA for v1.0
                    return CApp.Prefs.GetStringPref("app.paths.rules.sample_script",
                                                $"{Application.StartupPath}{Path.DirectorySeparatorChar}SampleRulesALPHA.js");
                case "Root": return Application.StartupPath;
                //case "Scripts":
                //    return GetPath("UserFolder") + "Scripts" + Path.DirectorySeparatorChar;
                case "Tools":
                    return CApp.Prefs.GetStringPref("app.paths.tools",
                      $"{Application.StartupPath}{Path.DirectorySeparatorChar}Tools{Path.DirectorySeparatorChar}");
                case "UserFolder":
                    return Environment.GetFolderPath(Environment.SpecialFolder.Personal,
                                                     Environment.SpecialFolderOption.DoNotVerify)
                          + Path.DirectorySeparatorChar + "Clearinet" + Path.DirectorySeparatorChar;
                default:
                    Debug.Assert(false, "Asked for an undefined path: " + sWhich);
                    return Application.StartupPath;
            }
        }

        private static void _ShowValidArgs(string sFooter = "")
        {
            string sValidOptions = "Usage:\n\tclearinet.exe [options] [CaptureToLoad.saz]\n\nOptions:\n\n" +
            "-viewer\t\tOpen a non-proxy 'Viewer' mode\n" +
            "-quiet\t\tShow as little UI as possible\n" +
            "-noattach\tDo not attach as the system proxy on boot\n" +
            "-noscript\t\tDisable the script engine (for troubleshooting)\n" +
            "-port:####\tUse the specified port to listen\n" +
            "-?\t\tShow this list\n" +
            sFooter;

            MessageBox.Show(sValidOptions, "Clearinet Options");
        }

        static CONFIG()
        {
            ApplyCommandLine();
            _InitPreferences();
        }


        /// <summary>
        /// If Windows or Clearinet crashes while it's running, the user's proxy settings might be left
        /// in an unclean state. When Windows next boots, we should start up, quickly check to see if the settings
        /// were pointed at Clearinet, and if so, clean them up and exit again.
        /// 
        /// Ideally, we'd only need to do this for the case where Windows crashes, but for at least some versions
        /// of Windows, if Clearinet tries to detach its proxy settings during Windows shutdown, the WinINET broker
        /// actually ignores the change, so we should do this even on a "normal" Windows shutdown.
        /// 
        /// ISSUE: RunOnce keys are not processed immediately on login, so there is a delay before the uncleanShutdown 
        /// handler runs. https://learn.microsoft.com/en-us/windows/win32/setupapi/run-and-runonce-registry-keys
        /// </summary>
        internal static void WriteCleanupRegistryKey()
        {
            if (isViewerMode) return; // Don't write cleanup key if we're in Viewer mode, since we don't want to overwrite the user's normal settings.
            try
            {
                RegistryKey oReg = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce\", true);
                if (null != oReg)
                {
                    oReg.SetValue("Cleanup after Clearinet",
                    // Write the quoted path to the executable, followed by the --uncleanShutdown switch.
                    $"\"{Application.ExecutablePath}\" --uncleanShutdown");
                }
            }
            catch (Exception eX)
            {
                Debug.Assert(false, Utilities.DescribeException(eX));
            }
        }
        internal static void RemoveCleanupRegistryKey()
        {
            if (isViewerMode) return;
            try
            {
                RegistryKey oReg = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\RunOnce\", true);
                if (null != oReg)
                {
                    oReg.DeleteValue("Cleanup after Clearinet", false);
                }
            }
            catch (Exception eX)
            {
                Debug.Assert(false, Utilities.DescribeException(eX));
            }
        }


        /// <summary>
        /// Settings that must be loaded before we create any forms.
        /// </summary>
        internal static void RetrieveUrgentSettings()
        {
            try
            { // HKLM\SOFTWARE\Policies\Clearinet
                RegistryKey oReg = Registry.LocalMachine.OpenSubKey(GetRegistryPath("Policies"), RegistryKeyPermissionCheck.ReadSubTree);
                if (null != oReg)
                {
                    // Note: All of these must default to FALSE because if the Registry Key doesn't exist, this
                    // code block is not entered!
                    POLICIES.DisableScript = Utilities.GetRegistryBool(oReg, "DisableScript", false);
                    POLICIES.SAZRequiresEncryption = Utilities.GetRegistryBool(oReg, "SAZRequiresEncryption", false);
                    POLICIES.ForceViewerMode = Utilities.GetRegistryBool(oReg, "ForceViewerMode", false);
                    if (POLICIES.ForceViewerMode) isViewerMode = true;
                }
            }
            catch (Exception eX)
            {
                Debug.Assert(false, Utilities.DescribeException(eX));
            }

            try
            { // SOFTWARE\Policies
                RegistryKey oReg = Registry.CurrentUser.OpenSubKey(GetRegistryPath("UI"), RegistryKeyPermissionCheck.ReadSubTree);
                if (null != oReg)
                {
                    CONFIG.flFontSize = (float)Utilities.GetRegistryInt(oReg, "App_FontSize", (int)CONFIG.flFontSize);
                    CONFIG.colorDisabledEdit = Utilities.GetRegistryColor(oReg, "App_ColorDisabledEdit", COLOR_DEFAULT_DISABLEDEDIT);
                    CONFIG.colorHighlight = Utilities.GetRegistryColor(oReg, "App_ColorHighlight", Color.Yellow);
                }
            }
            catch (Exception eX)
            {
                Debug.Assert(false, Utilities.DescribeException(eX));
            }
        }

        internal static void RetrieveLayout(frmViewer f)
        {
            f.Font = new Font(f.Font.FontFamily, CONFIG.flFontSize);
            f.StartPosition = FormStartPosition.Manual;
            try
            {
                RegistryKey oReg = Registry.CurrentUser.OpenSubKey(GetRegistryPath("UI"), RegistryKeyPermissionCheck.ReadSubTree);
                if (null != oReg)
                {
                    f.Bounds = new Rectangle(
                       Utilities.GetRegistryInt(oReg, f.Name + "_Left", f.Left),
                       Utilities.GetRegistryInt(oReg, f.Name + "_Top", f.Top),
                       Utilities.GetRegistryInt(oReg, f.Name + "_Width", f.Width),
                       Utilities.GetRegistryInt(oReg, f.Name + "_Height", f.Height));
                }

                Screen screen = Screen.FromRectangle(f.DesktopBounds);
                Rectangle rectIntersect = Rectangle.Intersect(f.DesktopBounds, screen.WorkingArea);
                if (rectIntersect.IsEmpty || ((rectIntersect.Width * rectIntersect.Height) < (0.25 * f.Width * f.Height)))
                {
                    f.SetDesktopLocation(screen.WorkingArea.Left + 25, screen.WorkingArea.Top + 25);
                }

                if (null != oReg)
                {
                    FormWindowState oFWS = (FormWindowState)oReg.GetValue(f.Name + "_WState", f.WindowState);
                    if (oFWS == FormWindowState.Maximized)
                    {
                        // TODO: fDeferMaximize
                    }
                    oReg.Close();
                }
            }
            catch (Exception eX)
            {
                Debug.WriteLine("[Clearinet] Layout Restoration failed: " + eX.Message);
                Debug.Assert(false);
            }
        }

        internal static void SaveAllSettings(frmViewer f)
        {
            // Don't save settings if we're in Viewer mode, since we don't want to overwrite the user's normal settings.
            if (isViewerMode) return;

            // Open key with Write permissions 
            using (RegistryKey oReg = Registry.CurrentUser.CreateSubKey(GetRegistryPath("UI"), RegistryKeyPermissionCheck.ReadWriteSubTree))
            {
                oReg.SetValue("App_FontSize", (int)CONFIG.flFontSize);
                oReg.SetValue("App_ColorDisabledEdit", ColorTranslator.ToHtml(CONFIG.colorDisabledEdit));
                oReg.SetValue("App_ColorHighlight", ColorTranslator.ToHtml(CONFIG.colorHighlight));

                oReg.SetValue(f.Name + "_WinState", (int)f.WindowState);

                if (f.WindowState != FormWindowState.Normal)
                {
                    Rectangle rectRestoredBounds = f.RestoreBounds;

                    oReg.SetValue(f.Name + "_Left", rectRestoredBounds.Left);
                    oReg.SetValue(f.Name + "_Width", rectRestoredBounds.Width);
                    oReg.SetValue(f.Name + "_Top", rectRestoredBounds.Top);
                    oReg.SetValue(f.Name + "_Height", rectRestoredBounds.Height);
                }
                else
                {
                    oReg.SetValue(f.Name + "_Left", f.Left);
                    oReg.SetValue(f.Name + "_Width", f.Width);
                    oReg.SetValue(f.Name + "_Top", f.Top);
                    oReg.SetValue(f.Name + "_Height", f.Height);
                }
            }

            SaveBaseSettings();
        }

        internal static void SaveBaseSettings()
        {
            // Don't save settings if we're in Viewer mode, since we don't want to overwrite the user's normal settings.
            if (isViewerMode) return;
            using (RegistryKey oReg = Registry.CurrentUser.CreateSubKey(sRootRegistryKey))
            {
                // Write values
            }
        }

        internal static void RevertToDefaultAppearance()
        {
            CApp.Prefs.RemovePref("app.ui.dark_mode");
            CApp.Prefs.RemovePref("app.ui.exchangelist.column_layout");
            CApp.Prefs.RemovePref("app.ui.inspector.splitter");
            CApp.Prefs.RemovePref("app.ui.main.splitter");
            CApp.Prefs.RemovePref("app.ui.appearance.color_disablededit");
            CApp.Prefs.RemovePref("app.ui.appearance.color_highlight");
        }

        /// <summary>
        /// The Exchange coloring is mostly based on the response MIME type, although
        /// the request method is also used to remove less interesting exchanges.
        /// </summary>
        /// <param name="xc"></param>
        /// <returns></returns>
        public static Color GetExchangeColor(Exchange xc)
        {
            if (xc.HTTPMethodIs("CONNECT", "HEAD") || 304 == xc.responseCode)
            {
                return Color.Gray;  // TODO: Configure this color via preferences.
            }
            if (xc.responseCode >= 500)
            {
                return Color.Red;
            }

            string mediaType = xc == null ? string.Empty : xc.MediaType;

            if (mediaType.StartsWith("image/"))
            {
                return Color.DarkGray;   // TODO: Configure this color via preferences, especially for DARK Mode.
            }

            if (mediaType.OICContains("javascript"))
            {
                return Color.DarkGreen;
            }

            if (string.Equals(mediaType, "text/css"))
            {
                return Color.Purple;
            }

            if (mediaType.OICContains("json", "xml", "protobuf", "msgpack", "cbor"))
            {
                return COLOR_DATA_RESPONSE;
            }

            return COLOR_DEFAULT_EXCHANGE;
        }

        #region ToolDetection
        static SynchronizedHashSet<string> sMissingTools = new SynchronizedHashSet<string>();
        static SynchronizedHashSet<string> sAvailableTools = new SynchronizedHashSet<string>();

        // TODO: Cache this at startup and don't recheck the pref.
        public static bool isDarkMode
        {
            get
            {
                return CApp.Prefs.GetBoolPref("app.ui.dark_mode");
            }
        }

        // TODO: We probably want to put a FileSystemWatcher on the Tools folder so that if a tool
        // is added or removed, it calls this method. For now, we'll clear the cache if the user
        // edits their script.
        public static void ClearToolDetectionCache()
        {
            sMissingTools.Clear();
            sAvailableTools.Clear();
        }
        public static bool isToolAvailable(string toolFilename)
        {
            if (sAvailableTools.Contains(toolFilename)) return true;
            if (sMissingTools.Contains(toolFilename)) return false;

            var toolPath = toolFilename;
            try
            {
                // BUG: We actually want IsPathFullyQualified, but that's not supported in this Framework.
                if (!Path.IsPathRooted(toolPath))
                {
                    toolPath = Path.Combine(CONFIG.GetPath("Tools"), toolFilename);
                }
                bool isAvailable = File.Exists(toolPath);
                if (isAvailable)
                {
                    sAvailableTools.Add(toolFilename);
                    return true;
                }
                else
                {
                    sMissingTools.Add(toolFilename);
                    CApp.Log.Log($"/Tool '{toolPath}' is not available.");
                    return false;
                }
            }
            catch (Exception eX)
            {
                Debug.WriteLine($"Error checking tool availability for '{toolPath}': {eX.Message}");
                return false;
            }
        }

        // TODO: This should be smarter.
        internal static string IPv4AsString()
        {
            foreach (var address in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (address.AddressFamily == AddressFamily.InterNetwork)
                {
                    return address.ToString();
                }
            }
            return "0.0.0.0";
        }
        // TODO: This should be smarter.
        internal static string IPv6AsString()
        {
            foreach (var address in Dns.GetHostEntry(Dns.GetHostName()).AddressList)
            {
                if (address.AddressFamily == AddressFamily.InterNetworkV6)
                {
                    return address.ToString();
                }
            }
            return "[::1]";
        }

        #endregion ToolDetection
    }
}
