// TEMPORARY FILE for testing the script engine. 
// This file will be updated before v1.0. LAST UPDATED for v0.1.3.0
import System;
import System.Windows.Forms;
import Clearinet;

// Howdy! Please don't be scared by this script! :-)
//
// This is the Clearinet Rules file, which creates some of the menu commands and
// other features of the tool. You can edit this file to modify or add new commands.

// If you ever mess CustomRules.js up too badly to fix it, you can just delete the
// CustomRules file and the tool will automatically copy over the default SampleRules.js 
// file included with Clearinet.
//
// Eventually, we'll ship a custom editor for this file, but for now you can use Visual
// Studio Code or any similar tool. Ensure your tool saves this file using UTF-8 Encoding.

// Note that the default language used here is JScript.NET, which is SIMILAR to
// JavaScript, but there are some differences to be aware of. The samples below should
// help you understand them.

// Check out this handy page of examples and instructions: 
//     https://github.com/ericlaw1979/Clearinet/blob/main/Docs/SCRIPT_EXAMPLES.md

// Further examples targeting legacy Fiddler Classic scripting can be found within
// https://gist.github.com/ericlaw1979, but they will require light customization to
// work in Clearinet; see the SCRIPT_EXAMPLES.md file for help on porting.

// JScript.NET Reference:
// https://learn.microsoft.com/en-us/dotnet/api/microsoft.jscript?view=netframework-4.8.1

// =============================
// The Handlers class here holds pretty much everything you 
// will ever add to this file. Do not rename it, or the app
// will not call your code.
// =============================
class Handlers 
{
    // Here, we bind a string variable to a per-Process ("ephemeral") string variable
    // so that its value will survive if the script is changed and recompiled.
    BindPref("cinscript.ephemeral.bpRequestURL")
    public static var bpRequestURL:String = null;
    
    BindPref("cinscript.ephemeral.bpRequestMethod")
    public static var bpRequestMethod:String = null;

    BindPref("cinscript.ephemeral.bpResponseURL")
    public static var bpResponseURL:String = null;
    
    BindPref("cinscript.ephemeral.bpResponseStatus")
    public static var bpResponseStatus:Int32 = null;

//
// ============ EXTEND THE APP UI ============
// By annotating a method with a BindUIColumn attribute you can
// add a new column to the Exchanges list view. By adding a BindUITab
// attribute you can add a new top-level tab to the App UI. By adding a
// BindUIButton, you can add a button to the toolbar. By adding a QuickLinks
// menu, you can add a new item to the top-level menu.
//
    static var sMyInfo: String;

    // This function runs on every compile of the script.
    static function Main() {
        var today: Date = new Date();
        sMyInfo = today.toString();
        // if (!CONFIG.isViewerMode) CApp.PlaySound("C:\\Windows\\Media\\notify.wav");
        // if (!CONFIG.isViewerMode) CApp.alert("Hello from script!\n\n" + sMyInfo+"\n"+CApp.VersionString);
        var sKey = "Win+Shift+G";
        CApp.UI.SetStatusText("Binding '" + sKey + "' to 'paste' returned: " + CApp.UI.bindHotkeyToExecAction(sKey, "paste"));
        CApp.UI.SetStatusText("Your script has compiled and loaded!");
        CApp.UI.lvExchanges.AddBoundColumn("Server", 50, "@response.Server");   // Add a Response Header column.
        CApp.UI.lvExchanges.AddBoundColumn("Accept", 50, "@request.Accept");    // Add a Request Header column.
        CApp.UI.lvExchanges.AddBoundColumn("ui-backcolor", 50, "ui-backcolor"); // Add an Exchange Flag column.
    }
    
    // This function runs when the script is unloaded.
    static function OnRetire() {
        CApp.Log.Log("! The script '" + sMyInfo + "' is retiring at " + new Date());
        CApp.UI.lvExchanges.RemoveBoundColumn("Server");
        CApp.UI.lvExchanges.RemoveBoundColumn("Accept");
        CApp.UI.lvExchanges.RemoveBoundColumn("ui-backcolor");
    }

    // The BindUIButton attribute makes this a toggle on the toolbar.
    BindUIButton("AllowClose", "Allow Clearinet to close without blocking.")
    BindPref("demoscript.ephemeral.allow_close")
    public static var bCanClose: boolean = true;

    // Override Accept-Language header.
    public static RulesOption("Request &Chinese Content")
    var m_RequestChinese: boolean = false;
    
    // Add a Toolbar button
    BindUIButton("SingleBrowserMode \uD83D\uDC40", "Launches a browser pointed at the Clearinet proxy.")
    public static function LaunchSingleInstance() {
        var proxyServer = '127.0.0.1:'+ CONFIG.ListenPort;
        
        // If we're not meant to capture HTTPS, scope the proxy to http:
        if (!CApp.Prefs.GetBoolPref("proxy.capture_connect", true)) {
            proxyServer = 'http=' + proxyServer;
        }
            
        Utilities.LaunchNative('msedge.exe', 
            '--user-data-dir="C:\\temp\\throwaway" --no-first-run --proxy-server="' 
            + proxyServer + '" --proxy-bypass-list="<-loopback>" about:blank');
    }

    // Add a codec to the Textransform tool. This example is trivial, simply uppercasing the input string.
    public static BindTextCodec("to UPPERCASE")
    function codecToUpper(input: String): String {
        return input.ToUpper();
    }

    // Add a column to the Exchanges list view that shows the Content-Encoding header from the response.
    BindUIColumn("Content-Encoding", false)
    public static function FillCTColumn(xc: Exchange): String {
        if (xc.bHasResponse) return xc.ResponseHeaders["Content-Encoding"];
        return String.Empty;
    }

    // Use Numeric sorting
    BindUIColumn("RequestBody", true)
    public static function FillSizeColumn(xc: Exchange): String {
        if (null == xc.RequestBody) return 0;
        return xc.RequestBody.Length.ToString("N0");
    }

    // Add a "Links" top-level menu to the main window.
    QuickLinkMenu("&Links") 
    QuickLinkItem("&Clearinet on GitHub", "https://github.com/ericlaw1979/Clearinet")
    QuickLinkItem("Edge Team's &Demos", "https://github.com/MicrosoftEdge/Demos")
    QuickLinkItem("Eric's &Tests", "https://debugtheweb.com/test/")
    public static function DoLinksMenu(sText: String, sAction: String)
    {
        Utilities.LaunchHyperlink(sAction);
    }

    // Use RulesString/RulesStringValue to create a dropdown set of options in a submenu of the Rules menu. Here,
    // we create a submenu called "User-Agents" that allows the user to select a User-Agent string to use for all requests.
    // The selected value is stored in an ephemeral preference so that recompiling the script doesn't lose the value, but the
    // value is reset when the app restarts. 
    RulesString("&User-Agents", true)
    BindPref("cinscript.ephemeral.UserAgentString")
    // Top Desktop Browsers
    RulesStringValue(0, "&Chrome (Win 11)", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36")
    RulesStringValue(1, "&Edge (Win 11)", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36 Edg/158.0.4370.45")
    RulesStringValue(2, "&Firefox (Win 11)", "Mozilla/5.0 (Windows NT 10.0; Win64; x64; rv:161.0) Gecko/20100101 Firefox/161.0")
    RulesStringValue(3, "&Safari (macOS)", "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.2 Safari/605.1.15")
    RulesStringValue(4, "Chrome (&macOS)", "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Safari/537.36")
    RulesStringValue(5, "Firefox (macOS)", "Mozilla/5.0 (Macintosh; Intel Mac OS X 15.8; rv:161.0) Gecko/20100101 Firefox/161.0")
    // Top Mobile & Tablet Browsers
    RulesStringValue(6, "Safari (&iOS)", "Mozilla/5.0 (iPhone; CPU iPhone OS 18_6 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.0 Mobile/15E148 Safari/604.1")
    RulesStringValue(7, "Safari (i&PadOS)", "Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15 (KHTML, like Gecko) Version/26.2 Safari/605.1.15")
    RulesStringValue(8, "Chrome (&Android)", "Mozilla/5.0 (Linux; Android 10; K) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.8127.93 Mobile Safari/537.36")
    RulesStringValue(9, "Chrome (iOS)", "Mozilla/5.0 (iPhone; CPU iPhone OS 18_7 like Mac OS X) AppleWebKit/605.1.15 (KHTML, like Gecko) CriOS/158.0.8127.86 Mobile/15E148 Safari/604.1")
    // Search Engine Crawlers
    RulesStringValue(10, "&Googlebot (Mobile)", "Mozilla/5.0 (Linux; Android 6.0.1; Nexus 5X Build/MMB29P) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/158.0.0.0 Mobile Safari/537.36 (compatible; Googlebot/2.1; +http://www.google.com/bot.html)")
    RulesStringValue(11, "Googlebot (Desktop)", "Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; Googlebot/2.1; +http://www.google.com/bot.html) Chrome/158.0.0.0 Safari/537.36")
    RulesStringValue(12, "&Bingbot (Desktop)", "Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; bingbot/2.0; +http://www.bing.com/bingbot.htm) Chrome/158.0.0.0 Safari/537.36")
    // AI Crawlers & Agentic / MCP Fetchers
    RulesStringValue(13, "OpenAI &GPTBot (Crawler)", "Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko); compatible; GPTBot/1.4; +https://openai.com/gptbot")
    RulesStringValue(14, "ChatGPT-User (Agent Fetch)", "Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko); compatible; ChatGPT-User/1.0; +https://openai.com/bot")
    RulesStringValue(15, "Anthropic &ClaudeBot (Crawler)", "Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; ClaudeBot/1.0; +claudebot@anthropic.com)")
    RulesStringValue(16, "Claude-User (Agent Fetch)", "Mozilla/5.0 AppleWebKit/537.36 (KHTML, like Gecko; compatible; Claude-User/1.0; +Claude-User@anthropic.com)")
    RulesStringValue(17, "Claude Code (CLI / MCP)", "claude-code/2.1.131 (cli)")
    // Custom Entry prompts the user for a string.
    RulesStringValue(18, "&Custom...", "%CUSTOM%")
    public static var sUserAgentOverride: String = null;

    RulesOption("Some Random Toggler&2")
    BindPref("demoscript.randomToggle#2")
    public static var bRandomToggler2: boolean;

    RulesOption("A Persisted String...")
    BindPref("demoscript.user_persisted_string")
    public static var sString: String = "default value from script";

    // Use BindUITab to add a new tab to the main window. The tab will be called "Flags" and will contain a fixed-width, no-wrap, no-link text area.
    // The HIDDEN token hides this tab until the user selects it from the Extra Tabs menu.
    BindUITab("Flags", "<fixedwidth><nowrap><nolink><hidden>")
    public static function FlagsReport(arrXC: Exchange[]): String {
        var sbOut: System.Text.StringBuilder = new System.Text.StringBuilder();
        for (var i: int = 0; i < arrXC.Length; ++i) {
            sbOut.AppendLine("FLAGS");
            sbOut.AppendFormat("Exchange Flags #{0} (for '{1}')\n", arrXC[i].id, arrXC[i].fullUrl);
            for (var sFlag in arrXC[i].oFlags)
                sbOut.AppendFormat("\t{0}:\t\t{1}\n", sFlag.Key, sFlag.Value);

            sbOut.AppendFormat("\n BitFlags: {0}\n\n", arrXC[i].BitFlags);

            if (arrXC[i].ResponseHeaders.Exists("Content-Encoding")) {
                var strDecoded = arrXC[i].GetResponseBodyAsString();
                sbOut.AppendLine("== Content was compressed.========== \nDecoded content is " + strDecoded.Length.ToString() + " bytes.\n");
                sbOut.AppendLine("Decoded content: " + strDecoded.slice(0, 2048));
            }
        }
        return sbOut.ToString();
    }

    ToolsAction("Decode Selected Exchanges")
    ContextAction("Decode Exchanges")
    public static function DoRemoveEncoding(arrXC: Exchange[]) {
        for (var x: int = 0; x < arrXC.Length; ++x) {
            arrXC[x].utilDecodeRequest();
            arrXC[x].utilDecodeResponse();
        }
        CApp.UI.actUpdateInspector(true, true);
        CApp.UI.SetStatusText("Decoded " + x.ToString() + " Exchanges.");
    }

    ToolsAction("Reset Script")
    public static function DoManualReload() {
        CApp.UI.actFlashWindow();
        CApp.scriptRules.ReloadScript();
    }

    static function OnBoot() {
        CApp.Log.Log("[Script] OnBoot");
    }

    static function OnAttach() {
        CApp.Log.Log("[Script] OnAttach");
    }

    static function OnDetach() {
        CApp.Log.Log("[Script] OnDetach");
    }

    static function OnShutdown() {
        CApp.Log.Log("[Script] OnShutdown");
        // if (!CONFIG.isViewerMode) CApp.alert("Bye! Thanks for playing\n" + sMyInfo);
    }

    static function OnBeforeShutdown(): boolean {
        if (!bCanClose) CApp.alert('Close is disallowed. Use the toolbar button or QuickExec "sesame" to unlock.');
        return bCanClose;
    }

    // ================================================================================
    // Functions called during Exchange processing...
    // ================================================================================
    static function OnBeforeRequest(XC: Exchange) {
        // XC["x-replywithfile"] = "C:\\temp\\foo.html";
        XC["ui-backcolor"] = "LimeGreen";
        
        if (m_RequestChinese && !XC.HTTPMethodIs("CONNECT")) {
            XC.RequestHeaders["Accept-Language"] = "zh-CN";
        }

        if (null != sUserAgentOverride) {
            XC.RequestHeaders["User-Agent"] = sUserAgentOverride;
        }

        // Break if the request's URL contains the string we said to break on...
        if ((null != bpRequestURL) && !XC.HTTPMethodIs("CONNECT") 
            && XC.urlContains(bpRequestURL)) {
            XC["x-breakrequest"]="QuickExec>bpu";
        }

        // Break if the request's method is what we said to break on...
        if (XC.HTTPMethodIs(bpRequestMethod)) {
            XC["x-breakrequest"]="QuickExec>bpm";
        }  
    }

    static function OnPeekAtResponseHeaders(XC: Exchange) {
        CApp.Log.Log("Script>OnPeekAtResponseHeaders for " + XC.ToString());
        // If the URL contains the string we said to break on...
        if ((null != bpResponseURL) && !XC.HTTPMethodIs("CONNECT") 
            && XC.urlContains(bpResponseURL)) {
                // Ensure we don't stream the body until the user can modify it.
                XC.bBufferResponse="rules>bpafter";
                XC["x-breakresponse"] = "rules>bpafter";
        }

        if (XC.responseCode == bpResponseStatus) {
            XC["x-breakresponse"]="QuickExec>bps";
        }
    }

    static function OnBeforeResponse(XC: Exchange) {
        XC["ui-backcolor"] = "#FFF5DD";
    }

    // ================================================================================
    static function OnExecAction(sArgs: String[]): Boolean {
        var sAction = sArgs[0].toLowerCase();
        switch (sAction) {
            case "clear":
                CApp.UI.actRemoveAllExchanges();
            return true;

            case "bpafter":
                if (2>sArgs.Length) {bpResponseURL=null; CApp.UI.SetStatusText("ResponseURL breakpoint cleared"); return false;}
                bpResponseURL = sArgs[1]; 
                CApp.UI.SetStatusText("ResponseURL breakpoint set for "+sArgs[1]);
            return true;

            case "bpu":
                if (2>sArgs.Length) {bpRequestURL=null; CApp.UI.SetStatusText("RequestURL breakpoint cleared"); return false;}
                bpRequestURL = sArgs[1]; 
                CApp.UI.SetStatusText("RequestURL breakpoint set for "+sArgs[1]);
            return true;
            
            case "bpm":
                if (2>sArgs.Length) {bpRequestURL=null; CApp.UI.SetStatusText("Request Method breakpoint cleared"); return false;}
                bpRequestMethod = sArgs[1]; 
                CApp.UI.SetStatusText("RequestMethod breakpoint set for "+sArgs[1]);
            return true;

            case "bps":
                if (2>sArgs.Length) {bpRequestURL=null; CApp.UI.SetStatusText("Response Status breakpoint cleared"); return false;}
                bpResponseStatus = Int32.Parse(sArgs[1]);
                CApp.UI.SetStatusText("ResponseStatus breakpoint set for "+sArgs[1]);
            return true;
            
            case "start":
                CApp.actAttachProxy();
            return true;

            case "stop":
                CApp.actDetachProxy();
            return true;
        
            case "find":
                if (sArgs.length > 1) CApp.UI.actBeginFinding(sArgs[1]); else CApp.UI.actBeginFinding();
            return true;

            case "keeponly":
                if (2 > sArgs.Length) { CApp.UI.SetStatusText("Error: Specify Content-Type to retain."); return false;}

                CApp.UI.actSelectExchanges(
                    function (xc: Exchange): boolean {
                        return xc.MediaType.Contains(sArgs[1].ToLower());
                    },
                    Int32.MaxValue,
                    true);

                CApp.UI.actRemoveUnselectedExchanges();
                CApp.UI.lvExchanges.SelectedItems.Clear();
                CApp.UI.SetStatusText("Removed all except Content-Type: " + sArgs[1]);
            return true;
        
            case "hide":
                CApp.UI.actMinimizeToTray();
            return true;

            case "screenshot":
                // Capture a screenshot and store it in the Exchange list.
                CApp.UI.actCaptureScreenshot(false);
            return true;

            case "show":
                // Show the main window. (Useful from ExecAction.exe scripts)
                CApp.UI.actRestoreWindow();
            return true;

            case "quit":
                CApp.UI.actExit();
            return true;

            case "dump":
                var sDumpFilename:String = CONFIG.GetPath("Captures") + "Clearinet_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".saz";
                CApp.UI.actSaveAllExchanges(sDumpFilename);
                CApp.UI.SetStatusText("Stored all Exchanges in " + sDumpFilename);
                CApp.UI.actRemoveAllExchanges();
            return true;

            case "stayalive":
                CApp.UI.SetStatusText("disallow close");
                bCanClose = false;
            return true;

            case "sesame":
                CApp.UI.SetStatusText("Now allowing close");
                bCanClose = true;
                return true;

            case "tabs":
                CApp.UI.ActivateRequestInspector("Headers");
                CApp.UI.ActivateResponseInspector("Hex");
                CApp.UI.actActivateTab("Inspectors");
            return true;

            case "ver":
                CApp.alert(CApp.VersionString);
            return true;

            case "paste":
                if (CApp.UI.actPasteFromClipboard()) {
                    CApp.UI.actFlashWindow();
                    CApp.PlaySound("C:\\Windows\\Media\\Windows Print complete.wav")
                }
            return true;

            case "log":
                CApp.Log.Log(Array(sArgs).slice(1).join(" "));
            return true;

            default:
                if (sAction.StartsWith("http")) {
                    Utilities.LaunchHyperlink(sArgs[0]);
                    return true;
                }
                // fall through...
        }
        CApp.UI.SetStatusText("Unknown execaction: " + sAction);
        CApp.alert("OnExecAction '" + sAction + "' was called with " + (sArgs.Length - 1).toString() + " arguments.");
        return false;
    } // end of OnExecAction
}