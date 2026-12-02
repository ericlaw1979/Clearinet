#Requires -Version 5.1
param([string]$BuildDirectory = (Join-Path $PSScriptRoot '..\Clearinet\bin\Release'))
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop' -or [Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') {
    throw 'Run with Windows PowerShell in STA mode after building Clearinet.'
}
$core = Join-Path (Resolve-Path -LiteralPath $BuildDirectory).Path 'Clearinet.exe'
$null = [Reflection.Assembly]::LoadFrom($core)
$tests = @'
using System;
using System.Reflection;
using System.Windows.Forms;
using Clearinet;

public static class SelectChildExchangesTests
{
    private const BindingFlags PrivateInstance = BindingFlags.NonPublic | BindingFlags.Instance;
    private static readonly MethodInfo SelectChildren = typeof(frmViewer).GetMethod("actSelectChildExchanges", PrivateInstance);
    private static int assertions;

    public static void Run()
    {
        object preferences = Activator.CreateInstance(typeof(PreferenceBag), PrivateInstance,
            null, new object[] { "SOFTWARE\\Clearinet\\Tests\\" + Guid.NewGuid().ToString("N") }, null);
        typeof(CONFIG).GetProperty("pbPrefs", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, preferences, null);
        var setClosing = typeof(CApp).GetProperty("isClosing").GetSetMethod(true);
        bool wasClosing = CApp.isClosing;
        setClosing.Invoke(null, new object[] { true });
        try
        {
            TestRefererChildren();
            TestChildrenThroughEnd();
            TestRedirect("../target", "http://example.test/target");
            TestRedirect("https://other.test/target", "https://other.test/target");
            TestRedirect("/folder/page", "http://example.test/folder/page");
            TestMissingLocation();
        }
        finally { setClosing.Invoke(null, new object[] { wasClosing }); }
        Console.WriteLine("Select child exchanges: " + assertions + " assertions passed.");
    }

    private static Exchange Create(string url, string method = "GET", string referer = null, int status = 200, string location = null)
    {
        var exchange = new Exchange(new HTTPRequestHeaders(), new byte[0]);
        exchange.fullUrl = url;
        exchange.RequestMethod = method;
        if (referer != null) exchange.RequestHeaders["Referer"] = referer;
        exchange.responseCode = status;
        if (location != null) exchange.ResponseHeaders["Location"] = location;
        return exchange;
    }

    private static ListViewItem Add(frmViewer viewer, Exchange exchange)
    {
        var item = new ListViewItem { Tag = exchange };
        viewer.lvExchanges.Items.Add(item);
        return item;
    }

    private static void TestRefererChildren()
    {
        using (var viewer = new frmViewer())
        {
            viewer.lvExchanges.Sorting = SortOrder.None;
            IntPtr handle = viewer.lvExchanges.Handle;
            const string parentUrl = "http://example.test/page";
            var parent = Add(viewer, Create(parentUrl));
            var child1 = Add(viewer, Create("http://example.test/a", referer: parentUrl));
            var differentMethod = Add(viewer, Create(parentUrl, "POST", parentUrl));
            var unrelatedRedirect = Add(viewer, Create("http://example.test/other", status: 302, location: parentUrl));
            var child2 = Add(viewer, Create("http://example.test/b", referer: parentUrl));
            var reload = Add(viewer, Create(parentUrl, referer: parentUrl));
            var afterReload = Add(viewer, Create("http://example.test/c", referer: parentUrl));
            parent.Selected = true;
            Check(parent.Selected, "Parent is initially selected");
            SelectChildren.Invoke(viewer, null);
            Check(child1.Selected && differentMethod.Selected && child2.Selected, "All referer children before the reload are selected");
            Check(!parent.Selected && !unrelatedRedirect.Selected && !reload.Selected && !afterReload.Selected, "Parent, unrelated redirects, and the reload and its children are not selected");
        }
    }

    private static void TestChildrenThroughEnd()
    {
        using (var viewer = new frmViewer())
        {
            viewer.lvExchanges.Sorting = SortOrder.None;
            IntPtr handle = viewer.lvExchanges.Handle;
            const string parentUrl = "http://example.test/page";
            var parent = Add(viewer, Create(parentUrl));
            var child1 = Add(viewer, Create("http://example.test/a", referer: parentUrl));
            var unrelated = Add(viewer, Create("http://example.test/other"));
            var child2 = Add(viewer, Create("http://example.test/b", referer: parentUrl));
            parent.Selected = true;
            SelectChildren.Invoke(viewer, null);
            Check(!parent.Selected && child1.Selected && !unrelated.Selected && child2.Selected, "Search continues through the end when there is no reload");
        }
    }

    private static void TestRedirect(string location, string target)
    {
        using (var viewer = new frmViewer())
        {
            viewer.lvExchanges.Sorting = SortOrder.None;
            IntPtr handle = viewer.lvExchanges.Handle;
            var parent = Add(viewer, Create("http://example.test/folder/page", status: 302, location: location));
            var refererChild = Add(viewer, Create("http://example.test/asset", referer: "http://example.test/folder/page"));
            var target1 = Add(viewer, Create(target));
            var target2 = Add(viewer, Create(target));
            parent.Selected = true;
            SelectChildren.Invoke(viewer, null);
            Check(!parent.Selected && target1.Selected, "Redirect selects its first target instead of its parent");
            Check(!refererChild.Selected && !target2.Selected, "Redirect ignores referer children and later targets");
        }
    }

    private static void TestMissingLocation()
    {
        using (var viewer = new frmViewer())
        {
            viewer.lvExchanges.Sorting = SortOrder.None;
            IntPtr handle = viewer.lvExchanges.Handle;
            var parent = Add(viewer, Create("http://example.test/page", status: 304));
            var child = Add(viewer, Create("http://example.test/a", referer: "http://example.test/page"));
            parent.Selected = true;
            SelectChildren.Invoke(viewer, null);
            Check(!parent.Selected && !child.Selected, "Redirect without a Location does not select referer children");
        }
    }

    private static void Check(bool condition, string message)
    {
        assertions++;
        if (!condition) throw new Exception(message);
    }
}
'@
$compiler = New-Object CodeDom.Compiler.CompilerParameters
$compiler.ReferencedAssemblies.AddRange([string[]]@($core, 'System.dll', 'System.Core.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll'))
Add-Type -TypeDefinition $tests -CompilerParameters $compiler
[SelectChildExchangesTests]::Run()
