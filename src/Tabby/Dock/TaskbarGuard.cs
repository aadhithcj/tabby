using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;

namespace Tabby.Dock;

internal static class TaskbarGuard
{
	private const string Guard = "--guard";

	private const string Guarding = "--guarding";

	public static void Start()
	{
		try
		{
			Launch("--guard");
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	public static bool Handles(string[] args)
	{
		bool flag = args.Length != 2;
		if (!flag)
		{
			string text = args[0];
			bool flag2 = ((text == "--guard" || text == "--guarding") ? true : false);
			flag = !flag2;
		}
		if (flag || !int.TryParse(args[1], out var result))
		{
			return false;
		}
		try
		{
			if (args[0] == "--guard")
			{
				Launch("--guarding", result);
			}
			else
			{
				Watch(result);
			}
		}
		catch (Exception)
		{
		}
		return true;
	}

	private static void Launch(string mode, int? dock = null)
	{
		string processPath = Environment.ProcessPath;
		if (processPath != null)
		{
			Process.Start(new ProcessStartInfo(processPath, $"{mode} {dock ?? Environment.ProcessId}")
			{
				UseShellExecute = false,
				CreateNoWindow = true
			})?.Dispose();
		}
	}

	private static void Watch(int pid)
	{
		Process processById;
		try
		{
			processById = Process.GetProcessById(pid);
		}
		catch (ArgumentException)
		{
			return;
		}
		try
		{
			using Process process = Process.GetCurrentProcess();
			process.PriorityClass = ProcessPriorityClass.Idle;
		}
		catch (Exception)
		{
		}
		using (processById)
		{
			processById.WaitForExit();
		}
		Thread.Sleep(1500);
		if (Mutex.TryOpenExisting("Tabby.Dock.SingleInstance", out Mutex result))
		{
			result.Dispose();
			return;
		}
		nint num = FindWindow("Shell_TrayWnd", null);
		if (num == 0)
		{
			return;
		}
		bool flag = !IsWindowVisible(num);
		(uint? State, bool KeepHidden) tuple = Saved();
		var (num2, _) = tuple;
		if (!tuple.KeepHidden && num2.HasValue)
		{
			uint valueOrDefault = num2.GetValueOrDefault();
			SetState(num, valueOrDefault);
		}
		if (flag)
		{
			ShowWindow(num, 5);
			nint num3 = 0;
			while ((num3 = FindWindowEx(0, num3, "Shell_SecondaryTrayWnd", null)) != 0)
			{
				ShowWindow(num3, 5);
			}
			SendNotifyMessage(65535, RegisterWindowMessage("TaskbarCreated"), 0, 0);
		}
	}

	private static (uint? State, bool KeepHidden) Saved()
	{
		try
		{
			using JsonDocument jsonDocument = JsonDocument.Parse(File.ReadAllText(Path.Combine(DataFolder.Path, "settings.json")));
			JsonElement rootElement = jsonDocument.RootElement;
			uint? item = ((rootElement.TryGetProperty("TaskbarRestoreState", out var value) && value.ValueKind == JsonValueKind.Number) ? new uint?(value.GetUInt32()) : ((uint?)null));
			bool item2 = rootElement.TryGetProperty("HideWindowsTaskbar", out var value2) && value2.ValueKind == JsonValueKind.True;
			return (State: item, KeepHidden: item2);
		}
		catch (Exception)
		{
			return (State: null, KeepHidden: false);
		}
	}

	private static void SetState(nint tray, uint state)
	{
		AppBar.AppBarData data = new AppBar.AppBarData
		{
			Size = (uint)Marshal.SizeOf<AppBar.AppBarData>(),
			Hwnd = tray,
			Param = (nint)state
		};
		SHAppBarMessage(10u, ref data);
	}

	[DllImport("shell32.dll")]
	private static extern nuint SHAppBarMessage(uint msg, ref AppBar.AppBarData data);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint FindWindow(string? cls, string? title);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern nint FindWindowEx(nint parent, nint after, string? cls, string? title);

	[DllImport("user32.dll")]
	private static extern bool IsWindowVisible(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool ShowWindow(nint hwnd, int cmd);

	[DllImport("user32.dll")]
	private static extern bool SendNotifyMessage(nint hwnd, uint msg, nint w, nint l);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern uint RegisterWindowMessage(string name);
}
