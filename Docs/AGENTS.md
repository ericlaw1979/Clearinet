Please see the [Technical Overview](/docs/TECHNICAL_OVERVIEW.md] for information about
the Clearinet project.

Porting extensions from the legacy Fiddler extension API to the new Clearinet extension API is designed to be straightforward.

### Paths
- Replace References to `Fiddler.exe` with references to `Clearinet.exe`.
- Extensions are loaded from the \Extensions\ subfolders of the app's folder and the user's Documents\Clearinet\ folder (Fiddler used the `Scripts` subfolder)
- Extension DLLs' filenames must start with "CAE-" (ClearinetAppExtension) to load.
- Transcoder DLLs' filenames must start with "CAT-" (ClearinetAppTranscoder) to load.

### Namespace Mappings
- Replace `using Fiddler;` with `using Clearinet`

### Class & Interface Mappings
- Replace `FiddlerApplication` with `CApp`.
- Replace `Session` with `Exchange` in almost all comments, variable names, class names, etc. The only exception is in Flag Names and inside SAZ archives, where the old noun is retained for compatibility.
- Replace `IFiddlerExtension` with `IAppExtension`.
- Replace `ProfferFormat` with `OfferFormat`
- Replace `uriContains` with `urlContains`
- Replace timers' `FiddlerGotRequestHeaders` with `ProxyGotRequestHeaders`
- Replace timers' `FiddlerBeginRequest` with `ProxyBeginRequest`
- Replace timers' `ServerGotRequest` with `ProxyDoneRequest`
- Replace timers' `FiddlerGotResponseHeaders` with `ProxyGotResponseHeaders`
- Replace `ProgressCallbackEventArgs` with `ProgressEventArgs`
- Replace `Log.LogString` with `Log.Log`
- Replace `Utilities.IsNullOrEmpty()` with `HasText()` and `HasData()` extension methods on string and byte[] respectively.
- Replace `Utilities.emptyByteArray` with `Array.Empty<byte>()`
- Remove `SessionTimers.EnableHighResolutionTimers` (the app now checks CApp.Prefs.GetBoolPref("app.high_resolution_clock", true) at boot time)
- IHandleExecAction is not yet implemented.
- `IAutoTamper2` and `IAutoTamper3` were merged into the `IAutoTamper` interface. Implementers should leave the Peek methods unimplemented if they aren't needed.
- The tool no longer uses a standalone Be.Hexedit control, instead using \Extensions\Controls\HttpHexBox.cs

- In Fiddler, each Inspector inherited from Inspector2 (an abstract base class) AND then implemented either 
  IRequestInspector2 or IResponseInspector2 to add an accessor for the proper type of Headers. In Clearinet,
  your Inspector extension simply inherits from either RequestInspectorBase or ResponseInspectorBase. 

### Preference names
- Preference names that started with `fiddler.ui` should be changed to start with `app.ui`

### Threading implications
Fiddler's UI would set `CheckForIllegalCrossThreadCalls=false` which would allow any thread to manipulate UI elements, potentially causing corruption. Clearinet's UI does not set this, meaning that any cross-thread call will result in an immediate exception. 
To fix this, code should call the UI's `UIInvokeAsync` method if Winforms UI interaction is needed.

### Other deltas vs. Fiddler Classic
- Raw Inspector allows searching in case-sensitive manner with `exact:` prefix
- Attempting to create a Header with an empty name will now throw an exception. Fiddler would not throw an exception.

### UI
- Legacy Fiddler used Tahoma and Lucida Console fonts for its UI. Clearinet uses Segoe UI and Consolas, respectively, for proportional and monospaced text.