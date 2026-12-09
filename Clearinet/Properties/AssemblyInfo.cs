using System;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[assembly: AssemblyTitle("Clearinet")]
[assembly: AssemblyProduct("Clearinet")]
[assembly: AssemblyDescription("Web Debugging Utility")]
[assembly: AssemblyConfiguration("")]
[assembly: AssemblyCompany("Clearinet Contributors")]
[assembly: AssemblyCopyright("Copyright ©2026 Clearinet Contributors")]
[assembly: AssemblyTrademark("CLeARINET\u2122")]
[assembly: AssemblyCulture("")]
[assembly: System.Resources.NeutralResourcesLanguage("en-US")]
[assembly: CLSCompliant(false)]
[assembly: ComVisible(false)]
[assembly: AssemblyDelaySign(false)]
[assembly: InternalsVisibleTo("CaptureEngine.Tests")]

[assembly: AssemblyVersion("0.1.5.0")]

// Selected Release Version History
// v0.1.5.0 - Dec-??-2026 - 
// v0.1.4.0 - Dec-08-2026 - Add more built-in custom columns, make progress on Encore (still not done), Improve Inspectors, fix bugs
// v0.1.3.0 - Dec-02-2026 - Add Exchange icons; implement Charset handling; add many APIs for scripting, including final UI binding (RulesString)
// v0.1.2.0 - Nov-30-2026 - Tons of improvements.
// v0.1.1.0 - Nov-20-2026 - Run rules on HTTPS requests/responses inside tunnels. Update progressbar on SAZ Load; Add SAZ save/load events for extensions. Support virtual hostnames and target/certificate override flags. First draft of Rules > HOSTS...
// v0.1.0.3 - Nov-19-2026 - "Oops" - fix the check for SkipDecryptionHostnames
// v0.1.0.2 - Nov-19-2026 - Add DnsCache. Switch to DPI scaling instead of Font scaling. Add decryption-by-processfilter controls. Context menu commands for Image inspector. Various bugfixes.
// v0.1.0.1 - Nov-18-2026 - Add "Reed" Capture Engine. Improve breakpoint debugging experience. Many new Rules. Lots of Autocomplete. New CopyAs features.
// v0.0.3.0 - Nov-01-2026 - Add "Add Column..." to Exchange List header context menu. AddBoundColumn for simple columns (use "cols" in QuickExec), BindPref hooked up for boolean/string fields, BindUIButton can create toolbar toggles for boolean fields; Editing for Raw, Hex, and Header inspectors, Add JXL plumbing, AuthView (Basic,Digest,Moar JWT), about:config highlights changes.
// v0.0.2.9 - Oct-30-2026 - Per-MonitorV2 support via app.config; improve BindUIColumn
// v0.0.2.8 - Oct-29-2026 - Improve QuickExec, Improve Copy for AI and add Copy Response DataURI
// v0.0.2.7 - Oct-28-2026 - Enhance find (EXACT:, REGEX:, Search binaries, navigate between results with < and > keys); add QuickLinks; Enhance HexView with colors, add more settings to Options in preparation for a real proxy engine.
// v0.0.2.6 - Oct-26-2026 - The one with all the "26" - Add Timeline, MezerTools, Add ContextAction, ToolsAction to script, Add KeepOnly, Log formatting via !/_ prefix, Enhance QuickExec, Performance, 
// v0.0.2.5 - Oct-22-2026 - Improve performance, QuickExec, Textransformer, Add hotkey, Workaround DotNetZip bug with encrypted but uncompressed entries
// v0.0.2.4 - Oct-20-2026 - Add CopyAsCURL, ReplayInBrowser, Alt+Click in Exchanges list, Improve timers, Enhance Composer, X-ReplyWithFile
// v0.0.2.3 - Oct-19-2026 - about:config; NetLog(JSONL) format; Improve Hex/Data/Image inspectors; Sign all dependencies.
// v0.0.2.2 - Oct-19-2026 - Add Composer/Replay, add Differ, Improve performance, fix bugs
// v0.0.2.1 - Oct-16-2026 - Add Inspect-in-New-Window
// v0.0.2.0 - Oct-15-2026 - Added Auth and WebView inspectors, QuickExec selection operators
// v0.0.1.9 - Oct-14-2026 - Improvements all over :)
// v0.0.1.6 - Oct-14-2026 - Various ExchangeList improvements
// v0.0.1.5 - Oct-13-2026 - First Alpha release (no capture support)
