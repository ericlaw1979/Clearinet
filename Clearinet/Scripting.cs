using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace Clearinet
{
    // TODO: This is only public because we don't yet have a facade for script/extension access to the Clearinet API.
    // Once we have a proper facade, this class should be internal.
    public class JScriptEngine : IDisposable
    {
        private readonly string _scriptPath;
        private readonly FileSystemWatcher _watcher;
        // TODO: Do we actually need this? Do we have multi-threading concerns to worry about?
        //
        // Script compilation is only called from the main UI thread, and the FileSystemWatcher
        // events are also raised on the main UI thread due to our use of SynchronizingObject.
        private readonly object _syncLock = new object();

        private Assembly _compiledAssembly;
        /// <summary>
        /// The Handlers class from the script file.
        /// </summary>
        private Type _typeHandlers;
        private bool _isDisposed;

        /// <summary>
        /// The Script is ready after successful compilation.
        /// </summary>
        private bool _isReadyForCalls = false;

        public event RulesBeforeCompileHandler BeforeRulesCompile;

        public event RulesAfterCompileHandler AfterRulesCompile;

        public event RulesCompileFailedHandler RulesCompileFailed;

        /// <summary>
        /// Tracks script-created menu items and their backing methods for removal on reload.
        /// </summary>
        private static readonly Dictionary<ToolStripItem, MethodInfo> htMenuScripts = new Dictionary<ToolStripItem, MethodInfo>();
        private static readonly Dictionary<ToolStripItem, FieldInfo> htMenuFields = new Dictionary<ToolStripItem, FieldInfo>();

        private static readonly Dictionary<ToolStripItem, MethodInfo> htButtonScripts = new Dictionary<ToolStripItem, MethodInfo>();

        // todo: any reason to keep the toggle buttons separate?
        private static readonly Dictionary<ToolStripItem, FieldInfo> htButtonFields = new Dictionary<ToolStripItem, FieldInfo>();


        /// <summary>
        /// Stores backing-field preference values keyed by field metadata.
        /// </summary>
        private static readonly Dictionary<FieldInfo, string> dictPrefBackedFields = new Dictionary<FieldInfo, string>();

        // nyi
        private readonly List<PreferenceBag.PrefWatcher> listPrefWatchers = new List<PreferenceBag.PrefWatcher>();

        private readonly List<BindUITab> listBoundTabs = new List<BindUITab>();
        private readonly List<ColumnHeader> listBoundColumns = new List<ColumnHeader>();

        private readonly List<BindTextCodec> listBoundTextCodecs = new List<BindTextCodec>();

        private Action<Exchange> _methodOnBeforeRequest;
        private Action<Exchange> _methodOnBeforeResponse;
        // TODO: WebSockets NYI private Action<WebSocketMessage> _methodOnWebSocketMessage;
        private Action<Exchange> _methodOnPeekAtRequestHeaders;
        private Action<Exchange> _methodOnPeekAtResponseHeaders;
        private Action<Exchange> _methodOnReturningError;
        private Action<Exchange> _methodOnExchangeCompleted;

        private MethodInfo _methodExecAction;

        private static ulong tcLatestScriptLoad = 0;

        internal void EnsureUserScriptExists()
        {
            if (!File.Exists(_scriptPath))
            {
                string directory = Path.GetDirectoryName(_scriptPath);

                CApp.Log.Log($"Creating: `{_scriptPath}` from SampleRules.");
                File.Copy(CONFIG.GetPath("SampleRulesScript"), _scriptPath);
            }
        }

        internal JScriptEngine(string scriptPath)
        {
            if (CONFIG.OVERRIDES.DisableScript)
            {
                CApp.Log.Log($"Script engine is disabled by command-line argument.");
                return;
            }
            if (CONFIG.POLICIES.DisableScript)
            {
                CApp.Log.Log($"Script engine is disabled by system policy.");
                return;
            }
            try
            {
                Debug.Assert(scriptPath.HasText());
                _scriptPath = Path.GetFullPath(scriptPath);
                string directory = Path.GetDirectoryName(_scriptPath);
                string fileName = Path.GetFileName(_scriptPath);

                // If we boot and the script file doesn't exist, ensure that its folder exists so that
                // we can watch for any new script file that may be created later.
                // If the script file doesn't exist, we will either load the sample script or copy it
                // to the target folder, depending on the "scripting.delay_create" preference.
                //
                if (!File.Exists(_scriptPath))
                {
                    if (!CApp.Prefs.GetBoolPref("scripting.delay_create", true))
                    {
                        EnsureUserScriptExists();
                    }
                    else
                    {
                        // Ensure we still create the directory so we can watch the path
                        // for changes.
                        // else adding the watcher will fail with a DirectoryNotFoundException.
                        Directory.CreateDirectory(directory);
                    }
                }

                try
                {
                    _watcher = new FileSystemWatcher(directory, fileName)
                    {
                        NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.CreationTime,
                        SynchronizingObject = CApp.UI, // Ensure events are raised on the UI thread
                        EnableRaisingEvents = true
                    };

                    // FileSystemWatcher frequently fires multiple events for a single save.
                    // We handle this using a debounced event handler.
                    _watcher.Changed += OnScriptFileChanged;
                }
                catch (Exception ex)
                {
                    CApp.ReportException(ex, "Failed to initialize script file watcher",
                        $"There was a problem initializing the script file watcher for {PlatformAPI.CompactPath(_scriptPath, 50)}.");
                }

                CompileScript();
            }
            catch (Exception ex)
            {
                CApp.ReportException(ex, "Failed to initialize script engine",
                    $"There was a problem initializing the script engine for {PlatformAPI.CompactPath(_scriptPath, 50)}.");
            }
        }

        public void UnloadScript()
        {
            // TODO: Free all of the listPrefWatchers here. We want to do this before we go write a bunch of preferences 
            // just below here.
            // listWeaklyHeldWatchers.ForEach(w => w.Dispose());

            // For each entry in dictFieldBackingPrefs, we will store the field's value in the backing preference.
            // This ensures that when the script is reloaded, the field's value is restored from the backing preference.
            //
            // Note: Because changes in Bound UI will update the field immediately, this may be redundant. However, because
            // the script may have changed the field's value without the user interacting with the UI, we store the "final"
            // value here.
            //
            foreach (var kvp in dictPrefBackedFields)
            {
                FieldInfo field = kvp.Key;
                string prefName = kvp.Value;
                if (field.FieldType == typeof(bool))
                {
                    bool bValue = (bool)field.GetValue(null);
                    CApp.Prefs.SetBoolPref(prefName, bValue);
                }
                else if (field.FieldType == typeof(string))
                {
                    CApp.Prefs.SetStringPref(prefName, (string)field.GetValue(null));
                }
                else
                {
                    CApp.Log.Log($"!Warning: Field '{field.Name}' is not a boolean or string. Cannot store its value in backing preference '{prefName}'.");
                }
            }
            dictPrefBackedFields.Clear();

            CallMethod("OnRetire");

            lock (_syncLock)
            {
                _isReadyForCalls = false;
                _clearCachedHandlerMethods();
                _clearPriorScriptColumns();
                _clearPriorScriptButtons();
                _clearPriorScriptMenus();
                _clearPriorScriptTabs();
                // Anything else?

                // TODO: The old script engine is still alive and clearing here doesn't
                // drop the reference to the old script. TODO: Notify any open textransform to refresh?
                listBoundTextCodecs.Clear();
            }
        }

        public void ReloadScript()
        {
            tcLatestScriptLoad = Utilities.GetTickCount();

            lock (_syncLock)
            {
                try
                {
                    BeforeRulesCompile?.Invoke(_scriptPath);
                    CompileScript();
                    AfterRulesCompile?.Invoke();
                }
                catch (Exception ex)
                {
                    // TODO: Need to extract line/column info from the exception
                    RulesCompileFailed?.Invoke(ex.Message, 0, 0, 0);
                }
            }
        }

        private void OnScriptFileChanged(object sender, FileSystemEventArgs e)
        {
            // Wait briefly for any editor write handles to release
            Thread.Sleep(50);

            // TODO: Putting this here is a bit of a hack, but I don't wanna put a new Watcher for such a rare case.
            CONFIG.ClearToolDetectionCache();

            // Debounce rapid successive events.
            if ((Utilities.GetTickCount() - tcLatestScriptLoad) <
                (uint)CApp.Prefs.GetInt32Pref("scripting.msReloadDebounce", 2000))
            {
                return;
            }
            ReloadScript();
        }

        private void CompileScript()
        {
            try
            {
                // If the user doesn't have their own customrules.js file, we'll just load the
                // sample rules. If the user later uses Rules > Customize, we'll create it at that
                // time.
                var _sActualPath = _scriptPath;
                if (!File.Exists(_sActualPath))
                {
                    _sActualPath = CONFIG.GetPath("SampleRulesScript");
                    CApp.Log.Log($"User's script doesn't exist; using default script: `{_sActualPath}`.");
                }

                CApp.Log.Log($"CompileScript(`{_sActualPath}`)");
                // Clear any prior script state before compiling the new script.
                UnloadScript();
                string scriptContent;
                using (var stream = new FileStream(_sActualPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var reader = new StreamReader(stream))
                {
                    scriptContent = reader.ReadToEnd();
                }
                // TODO: What if scriptContent is empty? Should we treat that as a valid script with no handlers, or throw an error?

                var provider = new Microsoft.JScript.JScriptCodeProvider();
                var compilerParameters = new System.CodeDom.Compiler.CompilerParameters
                {
                    GenerateInMemory = true,
                    // We must GenerateExecutable for global script statements/functions to compile properly
                    GenerateExecutable = true
                };

                #region ADD_REFERENCES
                // Add all assemblies that Rules can use.
                compilerParameters.ReferencedAssemblies.Add("System.dll");
                compilerParameters.ReferencedAssemblies.Add("System.Windows.Forms.dll");
                compilerParameters.ReferencedAssemblies.Add(Assembly.GetExecutingAssembly().Location); // Clearinet

                // TODO: Document this preference and the SECURITY IMPACT of unqualified paths.
                string[] slAdditionalAssemblies = CApp.Prefs.GetStringPref("scripting.references", string.Empty).Split(';');
                foreach (string sPath in slAdditionalAssemblies)
                {
                    string sPathTrimmed = sPath.Trim();
                    if (string.IsNullOrEmpty(sPathTrimmed)) continue;
                    compilerParameters.ReferencedAssemblies.Add(sPathTrimmed);
                }
                #endregion ADD_REFERENCES

                // Compile the script.
                CompilerResults results = provider.CompileAssemblyFromSource(compilerParameters, scriptContent);

                if (results.Errors.HasErrors)
                {
                    var errorMsg = "JScript Compilation Errors:\n";
                    foreach (System.CodeDom.Compiler.CompilerError error in results.Errors)
                    {
                        errorMsg += $"Line {error.Line}, Col {error.Column}: {error.ErrorText}\n";
                        //RulesCompileFailed?.Invoke(ex.Message, error.Line, error.Column, error.Column + 1); // TODO: Determine end column if possible
                    }

                    throw new InvalidOperationException(errorMsg); // TODO: Somebody needs to catch this!
                }

                _compiledAssembly = results.CompiledAssembly;

                _typeHandlers = _compiledAssembly.GetType("Handlers");
                _isReadyForCalls = (null != _typeHandlers);
                if (_isReadyForCalls)
                {
                    _bindUIElements();
                    _cacheHandlerMethods();

                    CApp.Log.Log($"Script compilation succeeded.");

                    _RunMainMethod();
                }
            }
            catch (Exception ex)
            {
                _isReadyForCalls = false;
                _clearCachedHandlerMethods();
                CApp.ReportException(ex, "Script Failed to Compile",
                    $"There appears to be an error in your script file ({PlatformAPI.CompactPath(_scriptPath, 50)}).");
            }
        }

        private void _bindUIElements()
        {
            // This method iterates through all public static fields in the Handlers class,
            // looking for functions that have a Bind* attribute. e.g.
            //   public static BindUIButton("SingleBrowserMode \uD83D\uDC40")
            //   function LaunchSingleInstance() {
            //   Utilities.LaunchNative('msedge.exe', '--user-data-dir="%temp%\\throwaway" --no-first-run --proxy-server=127.0.0.1:' + CONFIG.ListenPort.ToString() + " about:blank");
            //

            // Look at each public static method in the Handlers class and bind targets based on the attributes we find.
            foreach (MethodInfo method in _typeHandlers.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                BindTextCodec textCodec = method.GetCustomAttribute<BindTextCodec>(false);
                if (textCodec != null) { doBindTextCodec(method, textCodec); continue; }

                BindUIColumn column = method.GetCustomAttribute<BindUIColumn>(false);
                if (column != null) { doBindUIColumn(method, column); continue; }

                BindUIButton button = method.GetCustomAttribute<BindUIButton>(false);
                if (button != null) { doBindUIButton(method, button); continue; }

                BindUITab tab = method.GetCustomAttribute<BindUITab>(false);
                if (tab != null) { doBindUITab(method, tab); continue; }

                ContextAction contextAction = method.GetCustomAttribute<ContextAction>(false);
                if (contextAction != null) { doBindUIContextAction(method, contextAction); /* fallthrough, can also be ToolsAction */ }

                ToolsAction toolsAction = method.GetCustomAttribute<ToolsAction>(false);
                if (toolsAction != null) { doBindUIToolsAction(method, toolsAction); continue; }

                QuickLinkMenu quickLinkMenu = method.GetCustomAttribute<QuickLinkMenu>(false);
                if (quickLinkMenu != null) { doBindUIQuickLinkMenu(method, quickLinkMenu); continue; }
            }

            foreach (FieldInfo field in _typeHandlers.GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                if (field.FieldType == typeof(bool))       // Boolean-based rules
                {
                    // If the field has a BindPref attribute, we need to load the backing preference
                    // and set the field value accordingly, BEFORE binding any UI to it.
                    BindPref bp = field.GetCustomAttribute<BindPref>(false);
                    if (bp != null)
                    {
                        dictPrefBackedFields.Add(field, bp._sPref);
                        bool bValue = CApp.Prefs.GetBoolPref(bp._sPref, (bool)field.GetValue(null));
                        field.SetValue(null, bValue);
                    }

                    BindUIButton fieldButton = field.GetCustomAttribute<BindUIButton>(false);
                    if (fieldButton != null) { doBindUIButtonToField(field, fieldButton); continue; }  // ISSUE: Do we want to allow binding to both a menu and a toolbar button?

                    RulesOption fieldRulesOption = field.GetCustomAttribute<RulesOption>(false);
                    if (fieldRulesOption != null) { doBindRulesOption(field, fieldRulesOption); continue; }
                }
                else if (field.FieldType == typeof(string))
                {
                    // If the field has a BindPref attribute, we need to load the backing preference
                    // and set the field value accordingly, BEFORE binding any UI to it.
                    BindPref bp = field.GetCustomAttribute<BindPref>(false);
                    if (bp != null)
                    {
                        dictPrefBackedFields.Add(field, bp._sPref);
                        string sValue = CApp.Prefs.GetStringPref(bp._sPref, (string)field.GetValue(null));
                        field.SetValue(null, sValue);
                    }

                    // The string field will either be a RulesOption (plain string), or a RulesString (string with a submenu of options).
                    // We check for RulesOption first, then RulesString.
                    RulesOption fieldRulesOption = field.GetCustomAttribute<RulesOption>(false);
                    if (fieldRulesOption != null)
                    {
                        doBindRulesOption(field, fieldRulesOption); continue;
                    }
                    else
                    {
                        RulesString fieldRulesString = field.GetCustomAttribute<RulesString>(false);
                        if (null != fieldRulesString)
                        {
                            // If it's a RulesString, then grovel for all of the RulesStringValue attributes that
                            // are applied to this field, and create a submenu for them.
                            RulesStringValue[] arrRSVs = (RulesStringValue[])Attribute.GetCustomAttributes(field, typeof(RulesStringValue));
                            if ((null != arrRSVs) && (arrRSVs.Length > 0))
                            {
                                Array.Sort<RulesStringValue>(arrRSVs);
                                doBindRulesSubmenu(field, fieldRulesString, arrRSVs);
                            }
                        }
                    }
                }
                else
                {
                    if (null != field.GetCustomAttribute<BindUIButton>(false) ||
                        null != field.GetCustomAttribute<RulesOption>(false) ||
                            null != field.GetCustomAttribute<BindPref>(false))
                        CApp.Log.Log($"!Warning: Fields attributed by BindPref/BindUIButton/RulesOption must be boolean; '{field.Name}' is a '{field.FieldType}'. Skipping.");
                }

            }
        }

        private void doBindUIQuickLinkMenu(MethodInfo mi, QuickLinkMenu b)
        {
            if ((mi.GetParameters().Length != 2) || ((mi.GetParameters())[0].ParameterType != typeof(string)) ||
                                                    ((mi.GetParameters())[1].ParameterType != typeof(string)))
            {
                CApp.Log.LogFormat($"!Warning: QuickLinkMenu `{b.MenuTitle}`must defined as `function(sText: string, sAction: string)`. Skipping.");
                return;
            }
            QuickLinkItem[] arrQLI = (QuickLinkItem[])Attribute.GetCustomAttributes(mi, typeof(QuickLinkItem));
            if (arrQLI?.Length < 1)
            {
                CApp.Log.LogFormat($"!Warning: QuickLinkMenu `{b.MenuTitle}` has no QuickLinkItem attributes defined on `{mi.Name}`. Skipping.");
                return;
            }
            else
            {
                Array.Sort<QuickLinkItem>(arrQLI);
            }

            ToolStripMenuItem tsmi = new ToolStripMenuItem
            {
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Text = b.MenuTitle,
                Tag = mi
            };

            CApp.UI.AddExtensionTopLevelMenu(tsmi);
            htMenuScripts.Add(tsmi, null);

            ToolStripMenuItem tsmiItem;
            foreach (QuickLinkItem qli in arrQLI)
            {
                tsmiItem = new ToolStripMenuItem(qli.ItemText)
                {
                    Tag = qli.ItemAction
                };
                tsmi.DropDownItems.Add(tsmiItem);
                htMenuScripts.Add(tsmiItem, mi);
                tsmiItem.Click += new EventHandler(doQuickLinkClick);
            }
        }

        private void doQuickLinkClick(object sender, EventArgs e)
        {
            try
            {
                ToolStripMenuItem tsmi = (ToolStripMenuItem)sender;
                MethodInfo mi = (MethodInfo)htMenuScripts[tsmi];
                mi.Invoke(null, new object[] { tsmi.Text, tsmi.Tag as String });
            }
            catch (Exception eX)
            {
                if ((eX is TargetInvocationException) && (eX.InnerException != null)) eX = eX.InnerException;
                CApp.ReportException(eX, "Your QuickLink function failed.");
            }
        }

        private void doBindUIContextAction(MethodInfo mi, ContextAction b)
        {
            ParameterInfo[] parameters = mi.GetParameters();
            if (parameters.Length != 1 || parameters[0].ParameterType != typeof(Exchange[]))
            {
                CApp.Log.Log($"!Warning: BindUIColumn({b._sTitle}) function must be defined as `function(xc: Exchange[]):`. Skipping.");
                return;
            }

            ToolStripMenuItem tsmi = new ToolStripMenuItem
            {
                Text = b._sTitle,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Tag = mi
            };

            tsmi.Click += (sender, ea) =>
            {
                try
                {
                    mi.Invoke(null, new object[] { CApp.UI.GetSelectedExchanges() });
                }
                catch (Exception eX)
                {
                    CApp.ReportException(eX, $"Script ContextAction failed: {mi.Name}");
                }
            };
            CApp.UI.lvExchanges.AddExtensionMenuItem(tsmi);
            htMenuScripts[tsmi] = mi;
        }

        private void doBindUIToolsAction(MethodInfo mi, ToolsAction b)
        {
            ParameterInfo[] parameters = mi.GetParameters();
            b.bPassSelectedExchanges = (parameters.Length == 1 && parameters[0].ParameterType == typeof(Exchange[]));

            ToolStripMenuItem tsmi = new ToolStripMenuItem
            {
                Text = b._sTitle,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Tag = mi
            };

            tsmi.Click += (sender, ea) =>
            {
                try
                {
                    if (b.bPassSelectedExchanges)
                    {
                        mi.Invoke(null, new object[] { CApp.UI.GetSelectedExchanges() });
                    }
                    else
                    {
                        mi.Invoke(null, null);
                    }
                }
                catch (Exception eX)
                {
                    CApp.ReportException(eX, $"Script ToolsAction failed: {mi.Name}");
                }
            };
            CApp.UI.AddExtensionToolsMenuItem(tsmi);
            htMenuScripts[tsmi] = mi;
        }

        private void doBindTextCodec(MethodInfo mi, BindTextCodec b)
        {
            ParameterInfo[] parameters = mi.GetParameters();
            if (parameters.Length != 1 || parameters[0].ParameterType != typeof(string) || mi.ReturnType != typeof(string))
            {
                CApp.Log.Log($"!Warning: BindTextCode({b.Name}) function must be defined as `function(from:string):string`. Skipping.");
                return;
            }

            Func<string, string> CodecMethod =
                (Func<string, string>)Delegate.CreateDelegate(typeof(Func<string, string>), mi);

            b.Method = CodecMethod;

            listBoundTextCodecs.Add(b);
        }

        private void doBindRulesSubmenu(FieldInfo fiField, RulesString rs, RulesStringValue[] arrRSVs)
        {
            ToolStripMenuItem tsmiMenu;
            tsmiMenu = new ToolStripMenuItem(rs.Name);
            htMenuFields.Add(tsmiMenu, fiField);
            CApp.UI.AddExtensionRulesMenuItem(tsmiMenu);

            string sCurrentValue = (string)fiField.GetValue(null);

            if (null != sCurrentValue)
            {
                // Look for the matching menu item, or one with a value "%CUSTOM%".
                bool bFoundCurrentItem = false;
                foreach (RulesStringValue oRSV in arrRSVs)
                {
                    if (sCurrentValue == oRSV.Value) { bFoundCurrentItem = true; break; }
                }
                if (!bFoundCurrentItem) { sCurrentValue = "%CUSTOM%"; }

            }
            else
            {
                // If the value isn't set yet, look for a RulesStringValue with Default=true.
                foreach (RulesStringValue oRSV in arrRSVs)
                {
                    if (oRSV.IsDefault)
                    {
                        if ("%CUSTOM%" != oRSV.Value) fiField.SetValue(null, oRSV.Value);
                        sCurrentValue = oRSV.Value;
                        break;
                    }
                }
            }

            bool bFoundItem = false;
            ToolStripMenuItem tsmiNew;
            foreach (RulesStringValue oRSV in arrRSVs)
            {
                tsmiNew = new ToolStripMenuItem(oRSV.MenuText)
                {
                    Tag = oRSV.Value,
                    CheckOnClick = true
                };

                bool bCheckThisOne = (!bFoundItem && (sCurrentValue == oRSV.Value));
                if (bCheckThisOne)
                {
                    bFoundItem = true;
                    tsmiNew.Checked = true;
                }
                tsmiNew.Click += new EventHandler(HandleRulesStringClick);
                htMenuFields.Add(tsmiNew, fiField);
                tsmiMenu.DropDownItems.Add(tsmiNew);
            }

            if (rs.OfferDisabledOption)
            {
                htMenuScripts.Add(tsmiMenu.DropDownItems.Add("-"), null);
                tsmiNew = new ToolStripMenuItem("Disabled")
                {
                    Tag = null,
                    CheckOnClick = true
                };
                if (!bFoundItem)
                {
                    tsmiNew.Checked = true;
                }
                tsmiNew.Click += new EventHandler(HandleRulesStringClick);
                htMenuFields.Add(tsmiNew, fiField);
                tsmiMenu.DropDownItems.Add(tsmiNew);
            }
        }

        private void HandleRulesStringClick(object sender, EventArgs e)
        {
            try
            {
                ToolStripMenuItem tsmi = (ToolStripMenuItem)sender;
                ToolStripMenuItem tsmiParent = (ToolStripMenuItem)tsmi.OwnerItem;
                FieldInfo fiField = null;
                foreach (var kvp in htMenuFields)
                {
                    if (kvp.Key == tsmiParent)
                    {
                        fiField = kvp.Value;
                        break;
                    }
                }
                if (fiField == null)
                {
                    CApp.Log.Log($"!Warning: Could not find backing field for RulesString menu item '{tsmi.Text}'.");
                    return;
                }
                string sNewValue = (string)tsmi.Tag; // may be null for "Disabled"

                if ("%CUSTOM%" == sNewValue)
                {
                    // Prompt the user for a new value
                    frmPrompt.PromptOptions fpo = new frmPrompt.PromptOptions
                    {
                        ReturnNullOnCancel = true,
                        Kind = frmPrompt.PromptKind.Default,
                        OwnerWindow = CApp.UI,
                        Title = $"Set {fiField.Name}",
                        PromptText = $"Enter a new value for {fiField.Name}:",
                        DefaultValue = (string)fiField.GetValue(null)
                    };
                    sNewValue = frmPrompt.GetUserString(fpo);
                }

                fiField.SetValue(null, sNewValue);
                // Uncheck all other items in the same menu
                foreach (ToolStripItem item in tsmiParent.DropDownItems)
                {
                    if (item is ToolStripMenuItem menuItem && menuItem != tsmi)
                    {
                        menuItem.Checked = false;
                    }
                }
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, $"RulesString click failed.");
            }
        }

        private void doBindRulesOption(FieldInfo fieldInfo, RulesOption b)
        {
            ToolStripMenuItem tsmi;

            if (fieldInfo.FieldType == typeof(bool))
            {
                tsmi = new ToolStripMenuItem
                {
                    Text = b._sTitle,
                    ToolTipText = b._sTooltip ?? $"Toggle {b._sTitle}",
                    CheckOnClick = true,
                    DisplayStyle = ToolStripItemDisplayStyle.Text,
                    Checked = (bool)fieldInfo.GetValue(null),
                    Tag = fieldInfo
                };

                tsmi.Click += (sender, args) =>
                {
                    try
                    {
                        fieldInfo.SetValue(null, tsmi.Checked);
                        if (fieldInfo.GetCustomAttribute<BindPref>(false) is BindPref bp)
                        {
                            CApp.Prefs.SetBoolPref(bp._sPref, tsmi.Checked);
                        }
                    }
                    catch (Exception eX)
                    {
                        CApp.ReportException(eX, $"RulesOption toggle failed: {fieldInfo.Name}");
                    }
                };
            }
            else if (fieldInfo.FieldType == typeof(string))
            {
                tsmi = new ToolStripMenuItem
                {
                    Text = b._sTitle,
                    ToolTipText = b._sTooltip ?? $"Set {b._sTitle}...",
                    DisplayStyle = ToolStripItemDisplayStyle.Text,
                    Tag = fieldInfo
                };

                tsmi.Click += (sender, args) =>
                {
                    try
                    {
                        frmPrompt.PromptOptions fpo = new frmPrompt.PromptOptions
                        {
                            ReturnNullOnCancel = true,
                            Kind = frmPrompt.PromptKind.Default,
                            OwnerWindow = CApp.UI,
                            Title = $"Set {b._sTitle}",
                            PromptText = $"Enter a new value for {b._sTitle}:",
                            DefaultValue = (string)fieldInfo.GetValue(null)

                        };
                        string sNewValue = frmPrompt.GetUserString(fpo);
                        if (null != sNewValue)
                        {
                            fieldInfo.SetValue(null, sNewValue);
                            if (fieldInfo.GetCustomAttribute<BindPref>(false) is BindPref bp)
                            {
                                CApp.Prefs.SetStringPref(bp._sPref, sNewValue);
                            }
                        }
                    }
                    catch (Exception eX)
                    {
                        CApp.ReportException(eX, $"RulesOption set failed: {fieldInfo.Name}");
                    }
                };
            }
            else
            {
                Debug.Assert(false);
                return;
            }

            CApp.UI.AddExtensionRulesMenuItem(tsmi);
            htMenuScripts[tsmi] = null;
        }


        private void doBindUIButtonToField(FieldInfo fieldInfo, BindUIButton b)
        {
            ToolStripButton tsb = new ToolStripButton
            {
                Text = b._sText,
                ToolTipText = b._sTooltip ?? $"Toggle {b._sText}",
                CheckOnClick = true,
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Checked = (bool)fieldInfo.GetValue(null),
                Tag = fieldInfo
            };

            tsb.Click += (sender, args) =>
            {
                try
                {
                    fieldInfo.SetValue(null, tsb.Checked);
                    if (fieldInfo.GetCustomAttribute<BindPref>(false) is BindPref bp)
                    {
                        CApp.Prefs.SetBoolPref(bp._sPref, tsb.Checked);
                    }
                }
                catch (Exception eX)
                {
                    CApp.ReportException(eX, $"Toolbar toggle failed: {fieldInfo.Name}");
                }
            };
            var tsToolbar = CApp.UI.tsToolbar;
            tsToolbar.Items.Insert(tsToolbar.Items.IndexOf(CApp.UI.tssAfterExt), tsb);
            htButtonFields[tsb] = fieldInfo;
        }

        private void doBindUIButton(MethodInfo mi, BindUIButton b)
        {
            ToolStripButton tsb = new ToolStripButton
            {
                Text = b._sText,
                ToolTipText = b._sTooltip ?? $"Invoke {b._sText} script function",
                DisplayStyle = ToolStripItemDisplayStyle.Text,
                Tag = mi
            };

            tsb.Click += (sender, args) =>
            {
                try
                {
                    mi.Invoke(null, null);
                }
                catch (Exception eX)
                {
                    CApp.ReportException(eX, $"Script toolbar action failed: {mi.Name}");
                }
            };
            var tsToolbar = CApp.UI.tsToolbar;
            tsToolbar.Items.Insert(tsToolbar.Items.IndexOf(CApp.UI.tssAfterExt), tsb);
            htButtonScripts[tsb] = mi;
        }

        private void doBindUIColumn(MethodInfo mi, BindUIColumn b)
        {
            ParameterInfo[] parameters = mi.GetParameters();
            if (parameters.Length != 1 || parameters[0].ParameterType != typeof(Exchange) || mi.ReturnType != typeof(string))
            {
                CApp.Log.Log($"!Warning: BindUIColumn({b._sTitle}) function must be defined as `function(xc: Exchange):string`. Skipping.");
                return;
            }

            Func<Exchange, string> columnProvider =
                (Func<Exchange, string>)Delegate.CreateDelegate(typeof(Func<Exchange, string>), mi);

            ColumnHeader column = CApp.UI.lvExchanges.AddBoundColumn(
                b._sTitle,
                b._initialWidth,
                b._sortNumerically ? ColumnSortType.Numeric : ColumnSortType.Text,
                columnProvider
            );

            listBoundColumns.Add(column);
        }

        private void _clearPriorScriptColumns()
        {
            foreach (ColumnHeader column in listBoundColumns)
            {
                CApp.UI.lvExchanges.RemoveBoundColumn(column);
            }
            listBoundColumns.Clear();
        }

        private void doBindUITab(MethodInfo mi, BindUITab b)
        {
            ParameterInfo[] parameters = mi.GetParameters();
            if (parameters.Length != 1 || parameters[0].ParameterType != typeof(Exchange[]) || (mi.ReturnType != typeof(string)))
            {
                CApp.Log.LogFormat($"!Warning: BindUITab `{b._sTitle}` must be defined as `function(arrXC: Exchange[]):string`. Skipping.");
                return;
            }

            listBoundTabs.Add(b);

            // If the tab was marked as hidden, we don't create a tab page, but instead
            // create a menu item that will create the tab on demand.
            if (b._sOptions?.OICContains("<hidden>") == true)
            {
                // Remove the option so we don't keep it hidden if the user asks for it.
                b._sOptions = b._sOptions.Replace("<hidden>", string.Empty);
                b._tsmi = new ToolStripMenuItem(b._sTitle);
                b._tsmi.Click += (s, ea) =>
                {
                    if (null == b._pageTab) doBindUITab(mi, b);
                    CApp.UI.tabsViews.SelectedTab = b._pageTab;
                    return;
                };
                CApp.UI.AddViewExtraTabsMenuItem(b._tsmi);
                return;
            }

            TabPage page = new TabPage
            {
                Text = b._sTitle,
                Tag = b
            };

            RichTextBoxV5 rtb = new RichTextBoxV5
            {
                Dock = DockStyle.Fill,
                ReadOnly = true,
                BackColor = CONFIG.colorDisabledEdit,
                ForeColor = CONFIG.colorDisabledEditForeColor,
                BorderStyle = BorderStyle.None,
                WordWrap = !(b._sOptions?.OICContains("<nowrap>") == true)
            };
            if (b._sOptions?.OICContains("<fixedwidth>") == true) rtb.Font = new System.Drawing.Font("Consolas", 10f);
            if (b._sOptions?.OICContains("<nolink>") == true)
                rtb.DetectUrls = false;
            else
                rtb.LinkClicked += (s, e) => Utilities.LaunchHyperlink(e.LinkText);
            if (b._sOptions?.OICContains("<html>") == true) CApp.Log.Log($"!Script tab `{b._sTitle}` is marked as HTML but this is not yet supported.");
            page.Controls.Add(rtb);

            CalculateReportHandler reportHandler = (arrExchanges) =>
            {
                try
                {
                    if (page == CApp.UI.tabsViews.SelectedTab)
                    {
                        object oResult = mi.Invoke(null, new object[] { arrExchanges });
                        rtb.Text = oResult as string ?? String.Empty;
                    }
                }
                catch (Exception eX)
                {
                    CApp.ReportException(eX, $"Script tab report failed: {mi.Name}");
                }
            };

            b._delegate = reportHandler;
            b._pageTab = page;
            CApp.CalculateReport += reportHandler;
            CApp.UI.tabsViews.TabPages.Add(page);
        }

        private void _clearPriorScriptTabs()
        {
            foreach (BindUITab tab in listBoundTabs)
            {
                if (null != tab._delegate) CApp.CalculateReport -= tab._delegate;
                if (null != tab._pageTab)
                {
                    CApp.UI.tabsViews.TabPages.Remove(tab._pageTab);
                    tab._pageTab.Dispose();
                }
                if (null != tab._tsmi)
                {
                    tab._tsmi.GetCurrentParent()?.Items.Remove(tab._tsmi);
                    tab._tsmi.Dispose();
                }
            }
            listBoundTabs.Clear();
        }

        private void _clearPriorScriptButtons()
        {
            // First, clear any existing buttons that were added by a previous script.
            foreach (ToolStripItem item in htButtonScripts.Keys)
            {
                item.GetCurrentParent()?.Items.Remove(item);
                item.Dispose();
            }
            htButtonScripts.Clear();

            foreach (ToolStripItem item in htButtonFields.Keys)
            {
                item.GetCurrentParent()?.Items.Remove(item);
                item.Dispose();
            }
            htButtonFields.Clear();
        }

        private void _clearPriorScriptMenus()
        {
            foreach (ToolStripItem item in htMenuScripts.Keys)
            {
                item.GetCurrentParent()?.Items.Remove(item);
                item.Dispose();
            }
            htMenuScripts.Clear();

            foreach (ToolStripItem item in htMenuFields.Keys)
            {
                item.GetCurrentParent()?.Items.Remove(item);
                item.Dispose();
            }
            htMenuFields.Clear();
        }

        private void _cacheHandlerMethods()
        {
            _methodOnBeforeRequest = _typeHandlers.GetMethod("OnBeforeRequest")?.CreateDelegate(typeof(Action<Exchange>)) as Action<Exchange>;
            _methodOnBeforeResponse = _typeHandlers.GetMethod("OnBeforeResponse")?.CreateDelegate(typeof(Action<Exchange>)) as Action<Exchange>;
            _methodOnPeekAtRequestHeaders = _typeHandlers.GetMethod("OnPeekAtRequestHeaders")?.CreateDelegate(typeof(Action<Exchange>)) as Action<Exchange>;
            _methodOnPeekAtResponseHeaders = _typeHandlers.GetMethod("OnPeekAtResponseHeaders")?.CreateDelegate(typeof(Action<Exchange>)) as Action<Exchange>;
            _methodOnReturningError = _typeHandlers.GetMethod("OnReturningError")?.CreateDelegate(typeof(Action<Exchange>)) as Action<Exchange>;
            _methodOnExchangeCompleted = _typeHandlers.GetMethod("OnExchangeCompleted")?.CreateDelegate(typeof(Action<Exchange>)) as Action<Exchange>;
            _methodExecAction = _typeHandlers.GetMethod("OnExecAction");
        }

        private void _clearCachedHandlerMethods()
        {
            _methodExecAction = null;
            _methodOnBeforeRequest = _methodOnBeforeResponse = _methodOnPeekAtRequestHeaders
                = _methodOnPeekAtResponseHeaders = _methodOnReturningError = _methodOnExchangeCompleted = null;
            //_methodOnWebSocketMessage = null;
        }

        internal void RunOnBeforeRequest(Exchange exchange)
        {
            _methodOnBeforeRequest?.Invoke(exchange);
        }
        internal void RunOnBeforeResponse(Exchange exchange)
        {
            _methodOnBeforeResponse?.Invoke(exchange);
        }

        internal void RunOnPeekAtRequestHeaders(Exchange exchange)
        {
            _methodOnPeekAtRequestHeaders?.Invoke(exchange);
        }

        internal void RunOnPeekAtResponseHeaders(Exchange exchange)
        {
            _methodOnPeekAtResponseHeaders?.Invoke(exchange);
        }

        internal void RunOnExchangeCompleted(Exchange exchange)
        {
            _methodOnExchangeCompleted?.Invoke(exchange);
        }

        internal void RunOnReturningError(Exchange exchange)
        {
            _methodOnReturningError?.Invoke(exchange);
        }

        private void _RunMainMethod()
        {
            try
            {
                _typeHandlers.GetMethod("Main")?.Invoke(null, null);
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "JScript main() failed.", "There was a problem with your script.");
            }
        }

        public bool CallMethod(string sMethodName)
        {
            return CallMethod(sMethodName, null, out _);
        }

        public bool CallMethod(string sMethodName, object[] arrArgs, out object oRes)
        {
            oRes = null;
            if (!this._isReadyForCalls) return false;
            Debug.Assert(null != this._typeHandlers);

            try
            {
                MethodInfo method = _typeHandlers.GetMethod(sMethodName);
                if (null == method) return false;  // Didn't find it.

                oRes = method.Invoke(null, arrArgs);
                return true;
            }
            catch (Exception eX)
            {
                CApp.DoNotifyUser("Error in your Script.\n\n" +
                    eX.Message + "\n" + eX.StackTrace + "\n\n" + eX.InnerException, $"Error calling {sMethodName}");
            }
            return false;
        }

        internal bool RunExecAction(string[] arrArgs)
        {
            if (!_isReadyForCalls || (null == _methodExecAction)) return false;
            try
            {
                if (arrArgs.Length > 0)
                {
                    object o = _methodExecAction.Invoke(null, new object[] { arrArgs });
                    if (o is bool v) return v;
                    return false;
                }

                return false;
            }
            catch (Exception eX)
            {
                CApp.ReportException(eX, "QuickExec failure");
                return false;
            }
        }

        internal string[] AvailableTextCodecs()
        {
            return listBoundTextCodecs.ConvertAll(b => b.Name).ToArray();
        }

        internal bool RunTextCodec(string codecName, string input, out string sOutput, out byte[] arrLatestOutput)
        {
            sOutput = string.Empty;
            arrLatestOutput = null;
            if (!_isReadyForCalls) return false;
            Debug.Assert(null != this._typeHandlers);
            foreach (BindTextCodec b in listBoundTextCodecs)
            {
                if (b.Name.Equals(codecName, StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        sOutput = b.Method.Invoke(input);
                        return true;
                    }
                    catch (Exception eX)
                    {
                        CApp.DoNotifyUser("Error in your Script.\n\n" +
                            eX.Message + "\n" + eX.StackTrace + "\n\n" + eX.InnerException, $"Error calling {b.Name}");
                        return false;
                    }
                }
            }
            return false;
        }

        /*
        /// <summary>
        /// Executes a static method defined inside the script file.
        /// </summary>
        /// <param name="methodName">Name of the function/method in the script.</param>
        /// <param name="args">Parameters to pass to the function.</param>
        /// <returns>Return value from the script function.</returns>
        public object ExecuteMethod(string methodName, params object[] args)
        {
            if (!_isReadyForCalls)
                throw new InvalidOperationException("Script is not ready for calls. Ensure it compiled successfully.");
            lock (_syncLock)
            {
                MethodInfo method = _typeHandlers.GetMethod(methodName, BindingFlags.Public | BindingFlags.Static);
                if (method == null)
                    throw new MissingMethodException($"Method '{methodName}' was not found in the script.");
                return method.Invoke(null, args);
            }
        }*/

        internal void DoOnBoot()
        {
            CallMethod("OnBoot");
        }
        internal void DoOnAttach()
        {
            CallMethod("OnAttach");
        }
        internal void DoOnDetach()
        {
            CallMethod("OnDetach");
        }
        internal void DoOnShutdown()
        {
            CallMethod("OnShutdown");
        }

        public void Dispose()
        {
            // TODO: Do we tear down the Bound UI, or are we just gonna let the app exit?
            if (!_isDisposed)
            {
                _watcher?.Dispose();
                _isDisposed = true;
            }
        }

    }
}