using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Controls;

namespace Tabby.Dock;

public static class TrayApps
{
	public sealed record Owner(string Name, string? Exe, int Pid, string? Id, bool Shell);

	private static readonly Dictionary<int, Owner> ByPid = new Dictionary<int, Owner>();

	private static DockSettings? S => DockWindow.Current?.Settings;

	public static event Action? Changed;

	public static Owner Of(TrayIcon icon)
	{
		Win32.GetWindowThreadProcessId(icon.Window, out var pid);
		int num = (int)pid;
		if (ByPid.TryGetValue(num, out Owner value))
		{
			return value;
		}
		string text = icon.Tip.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault() ?? "App";
		string? exe = null;
		string? text2 = null;
		try
		{
			exe = (num > 0) ? Win32.ProcessPath(pid) : null;
			if (!string.IsNullOrEmpty(exe))
			{
				text2 = Path.GetFileNameWithoutExtension(exe).ToLowerInvariant();
				text = Path.GetFileNameWithoutExtension(exe);
				string? desc = FileVersionInfo.GetVersionInfo(exe).FileDescription;
				if (!string.IsNullOrWhiteSpace(desc))
				{
					text = desc.Trim();
				}
			}
			else if (num > 0)
			{
				using Process process = Process.GetProcessById(num);
				text2 = process.ProcessName.ToLowerInvariant();
				text = process.ProcessName;
			}
		}
		catch (Exception)
		{
		}
		if (text.Length > 40)
		{
			text = text.Substring(0, 38).TrimEnd() + "…";
		}
		bool flag = num == 0 || num == Environment.ProcessId;
		if (!flag)
		{
			bool flag2 = ((text2 == null || text2 == "explorer") ? true : false);
			flag = flag2;
		}
		bool shell = flag;
		if (ByPid.Count > 200)
		{
			ByPid.Clear();
		}
		return ByPid[num] = new Owner(text, exe, num, text2, shell);
	}

	public static bool OnDock(TrayIcon icon)
	{
		Owner owner = Of(icon);
		if ((object)owner != null && !owner.Shell)
		{
			string id = owner.Id;
			if (id != null)
			{
				return S?.TrayOnDock.Contains(id) ?? false;
			}
		}
		return false;
	}

	public static bool Hidden(TrayIcon icon)
	{
		Owner owner = Of(icon);
		if ((object)owner != null && !owner.Shell)
		{
			string id = owner.Id;
			if (id != null)
			{
				return S?.TrayHidden.Contains(id) ?? false;
			}
		}
		return false;
	}

	public static List<TrayIcon> DockIcons()
	{
		DockSettings s = S;
		if (s != null)
		{
			List<string> trayOnDock = s.TrayOnDock;
			if (trayOnDock != null && trayOnDock.Count > 0)
			{
				return (from i in TrayHost.Icons.Where(OnDock)
					orderby s.TrayOnDock.IndexOf(Of(i).Id)
					select i).ToList();
			}
		}
		return new List<TrayIcon>();
	}

	public static void SetOnDock(TrayIcon icon, bool on)
	{
		DockSettings s = S;
		if (s == null)
		{
			return;
		}
		Owner owner = Of(icon);
		if ((object)owner == null || owner.Shell)
		{
			return;
		}
		string id = owner.Id;
		if (id != null)
		{
			s.TrayOnDock.Remove(id);
			if (on)
			{
				s.TrayOnDock.Add(id);
				s.TrayHidden.Remove(id);
			}
			s.Save();
			Changed?.Invoke();
		}
	}

	public static void SetHidden(TrayIcon icon, bool hidden)
	{
		DockSettings s = S;
		if (s == null)
		{
			return;
		}
		Owner owner = Of(icon);
		if ((object)owner == null || owner.Shell)
		{
			return;
		}
		string id = owner.Id;
		if (id != null)
		{
			s.TrayHidden.Remove(id);
			if (hidden)
			{
				s.TrayHidden.Add(id);
				s.TrayOnDock.Remove(id);
			}
			s.Save();
			Changed?.Invoke();
		}
	}

	public static void Send(TrayIcon icon, TrayHost.Press press, DockWindow? from)
	{
		if (icon.CallbackMessage == 0)
		{
			if (press == TrayHost.Press.Left || press == TrayHost.Press.Double)
			{
				OpenOwner(icon);
			}
			return;
		}
		if (press != TrayHost.Press.Hover)
		{
			DockWindow? dockWindow = from ?? DockWindow.Current;
			if (dockWindow != null)
			{
				TrayHost.SetBoundsNow(dockWindow.Placed);
			}
		}
		TrayHost.Send(icon, press);
	}

	// Icons found through Windows' own records (the app never told Tabby how to click them):
	// bring the app forward, or start it again so a single-instance app shows itself.
	private static void OpenOwner(TrayIcon icon)
	{
		Win32.GetWindowThreadProcessId(icon.Window, out var pid);
		if (pid == 0)
		{
			return;
		}
		nint best = 0;
		Win32.EnumWindows((nint hwnd, nint _) =>
		{
			Win32.GetWindowThreadProcessId(hwnd, out var owner);
			if (owner == pid && Win32.IsWindowVisible(hwnd) && GetWindow(hwnd, 4u) == 0 && GetWindowTextLength(hwnd) > 0)
			{
				best = hwnd;
				return false;
			}
			return true;
		}, 0);
		if (best != 0)
		{
			Win32.Activate(best);
			return;
		}
		string? aumid = AppUserModelId(pid);
		if (aumid != null)
		{
			SystemState.Open("shell:AppsFolder\\" + aumid);
			return;
		}
		string? path = Win32.ProcessPath(pid);
		if (path != null)
		{
			SystemState.Open(path);
		}
	}

	private static string? AppUserModelId(uint pid)
	{
		nint process = OpenProcess(4096u, inherit: false, pid);
		if (process == 0)
		{
			return null;
		}
		try
		{
			int length = 256;
			StringBuilder id = new StringBuilder(length);
			return (GetApplicationUserModelId(process, ref length, id) == 0) ? id.ToString() : null;
		}
		finally
		{
			CloseHandle(process);
		}
	}

	[DllImport("user32.dll")]
	private static extern nint GetWindow(nint hwnd, uint cmd);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetWindowTextLength(nint hwnd);

	[DllImport("kernel32.dll")]
	private static extern nint OpenProcess(uint access, bool inherit, uint pid);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern int GetApplicationUserModelId(nint process, ref int length, StringBuilder id);

	public static StackPanel Tip(TrayIcon icon)
	{
		string[] array = icon.Tip.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
		if (array.Length == 0)
		{
			return Ui.Tip(Of(icon).Name);
		}
		return Ui.Tip(array[0], (array.Length > 1) ? string.Join("\n", array[1..]) : null);
	}

	public static void End(int pid)
	{
		try
		{
			using Process process = Process.GetProcessById(pid);
			process.Kill();
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}
}
