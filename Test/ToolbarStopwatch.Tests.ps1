#Requires -Version 5.1
param([string]$BuildDirectory = (Join-Path $PSScriptRoot '..\Clearinet\bin\Release'))
$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSEdition -ne 'Desktop' -or [Threading.Thread]::CurrentThread.ApartmentState -ne 'STA') {
	throw 'Run with powershell.exe -NoProfile -NonInteractive -STA -File .\Test\ToolbarStopwatch.Tests.ps1'
}
$core = Join-Path (Resolve-Path -LiteralPath $BuildDirectory).Path 'Clearinet.exe'
$null = [Reflection.Assembly]::LoadFrom($core)
$tests = @'
using System;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Clearinet;

public sealed class StopwatchTestViewer : frmViewer
{
	protected override void OnLoad(EventArgs e) { }
}

public static class ToolbarStopwatchTests
{
	private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;
	private const BindingFlags PrivateStatic = BindingFlags.Static | BindingFlags.NonPublic;
	private const string Icon = "\u23F1\uFE0F";
	private static int assertions;

	private static void Check(bool condition, string message)
	{
		++assertions;
		if (!condition) throw new Exception(message);
	}

	private static void PumpUntil(Func<bool> done)
	{
		Stopwatch timeout = Stopwatch.StartNew();
		while (!done() && timeout.Elapsed.TotalSeconds < 8)
		{
			Application.DoEvents();
			Thread.Sleep(10);
		}
		Check(done(), "Timed out waiting for the stopwatch UI to update.");
	}

	private static void PumpFor(int milliseconds)
	{
		Stopwatch wait = Stopwatch.StartNew();
		PumpUntil(() => wait.ElapsedMilliseconds >= milliseconds);
	}

	public static void Run()
	{
		object preferences = Activator.CreateInstance(typeof(PreferenceBag), PrivateInstance,
			null, new object[] { "SOFTWARE\\Clearinet\\Tests\\" + Guid.NewGuid().ToString("N") }, null);
		typeof(CONFIG).GetProperty("pbPrefs", PrivateStatic).SetValue(null, preferences, null);
		FieldInfo main = typeof(CApp).GetField("_frmMain", PrivateStatic);
		object originalMain = main.GetValue(null);
		var worker = (GigWorker)typeof(CApp).GetField("gwHoneyDew", PrivateStatic).GetValue(null);
		MethodInfo cancel = typeof(GigWorker).GetMethod("cancelGig", PrivateInstance);
		MethodInfo refresh = typeof(frmViewer).GetMethod("UpdateStatusBar", PrivateInstance);
		object gig = null;
		CultureInfo originalCulture = Thread.CurrentThread.CurrentCulture;
		using (var viewer = new StopwatchTestViewer())
		{
			try
			{
				main.SetValue(null, viewer);
				viewer.Show();
				var button = (ToolStripButton)viewer.tsToolbar.Items["tsbStopwatch"];
				var clock = (Stopwatch)typeof(frmViewer).GetField("toolbarStopwatch", PrivateInstance).GetValue(viewer);
				Check(button != null && button.Available, "Stopwatch button is missing from the toolbar.");
				Check(button.Text == Icon && !button.Checked && !clock.IsRunning, "Incorrect initial state.");
				Check(button.AccessibleName == "Stopwatch", "Missing accessible button name.");
				gig = typeof(GigWorker).GetMethod("createGig", PrivateInstance).Invoke(worker,
					new object[] { "ToolbarStopwatchTest", (Action)(() => refresh.Invoke(viewer, new object[] { false })), (uint)250 });

				button.PerformClick();
				Check(clock.IsRunning && button.Checked && button.Text == Icon + " 0", "First click did not start at zero.");
				Check(button.ToolTipText == "Stop stopwatch", "Running tooltip is incorrect.");
				for (int second = 1; second <= 3; second++)
				{
					string expected = Icon + " " + second;
					PumpUntil(() => button.Text == expected);
					Check(clock.Elapsed.TotalSeconds >= second, "Counter rounded up before a whole second elapsed.");
				}

				PumpUntil(() => clock.Elapsed.TotalSeconds >= 3.25);
				button.PerformClick();
				Check(!clock.IsRunning && !button.Checked, "Second click did not stop.");
				string stopped = Icon + " " + clock.Elapsed.TotalSeconds.ToString("F2");
				Check(button.Text == stopped, "Stopped result does not show measured seconds to two decimal places.");
				Check(clock.Elapsed.TotalSeconds >= 3.25, "Stopped result lost elapsed time.");
				Check(button.ToolTipText == "Start stopwatch (resets elapsed time)", "Stopped tooltip is incorrect.");
				PumpFor(650);
				Check(button.Text == stopped, "A queued refresh overwrote the stopped result.");

				button.PerformClick();
				Check(clock.IsRunning && button.Text == Icon + " 0" && clock.Elapsed.TotalSeconds < 1,
					"Third click resumed instead of restarting from zero.");
				button.PerformClick();
				Check(!clock.IsRunning && button.Text == Icon + " " + clock.Elapsed.TotalSeconds.ToString("F2"),
					"Rapid start/stop did not retain the precise result.");

				Thread.CurrentThread.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
				button.PerformClick();
				PumpFor(50);
				button.PerformClick();
				Check(button.Text == Icon + " " + clock.Elapsed.TotalSeconds.ToString("F2"),
					"Stopped result did not respect the UI number culture.");
				Check(button.Text.Contains(","), "Stopped result is missing its localized decimal separator.");

				MethodInfo mouseDown = typeof(ToolStripItem).GetMethod("HandleMouseDown", PrivateInstance);
				var rightClick = new MouseEventArgs(MouseButtons.Right, 1, 1, 1, 0);
				for (int state = 0; state < 3; state++)
				{
					if (state == 1)
					{
						button.PerformClick();
						PumpUntil(() => button.Text == Icon + " 1");
					}
					mouseDown.Invoke(button, new object[] { rightClick });
					typeof(ToolStripItem).GetMethod("HandleMouseUp", PrivateInstance).Invoke(button, new object[] { rightClick });
					Check(!clock.IsRunning && clock.Elapsed == TimeSpan.Zero && !button.Checked,
						"Right-click did not stop and reset the stopwatch. State=" + state
						+ "; running=" + clock.IsRunning + "; elapsed=" + clock.Elapsed + "; checked=" + button.Checked);
					Check(button.Text == Icon && button.ToolTipText == "Start stopwatch",
						"Right-click did not restore the icon-only idle display.");
					PumpFor(650);
					Check(button.Text == Icon, "A queued refresh restored the numbers after clearing.");
				}
				button.PerformClick();
				Check(clock.IsRunning && button.Text == Icon + " 0", "Left-click after clearing did not start at zero.");
				mouseDown.Invoke(button, new object[] { new MouseEventArgs(MouseButtons.Left, 1, 1, 1, 0) });
				Check(clock.IsRunning && button.Checked, "Left mouse press unexpectedly cleared the stopwatch.");
				mouseDown.Invoke(button, new object[] { rightClick });
			}
			finally
			{
				if (gig != null) cancel.Invoke(worker, new object[] { gig });
				PumpFor(300);
				main.SetValue(null, originalMain);
				Thread.CurrentThread.CurrentCulture = originalCulture;
			}
		}
		Console.WriteLine("Passed {0} toolbar stopwatch assertions.", assertions);
	}
}
'@
$compiler = New-Object CodeDom.Compiler.CompilerParameters
$compiler.ReferencedAssemblies.AddRange([string[]]@($core, 'System.dll', 'System.Core.dll', 'System.Windows.Forms.dll', 'System.Drawing.dll'))
Add-Type -TypeDefinition $tests -CompilerParameters $compiler
[ToolbarStopwatchTests]::Run()
