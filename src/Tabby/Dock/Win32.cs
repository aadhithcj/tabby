using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Tabby.Dock;

internal static class Win32
{
	public struct Rect
	{
		public int Left;

		public int Top;

		public int Right;

		public int Bottom;

		public readonly int Width => Right - Left;

		public readonly int Height => Bottom - Top;
	}

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	public struct MonitorInfo
	{
		public int Size;

		public Rect Monitor;

		public Rect Work;

		public uint Flags;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string Device;
	}

	public struct Margins
	{
		public int Left;

		public int Right;

		public int Top;

		public int Bottom;
	}

	public struct PowerStatus
	{
		public byte AcLine;

		public byte BatteryFlag;

		public byte Percent;

		public byte Reserved;

		public uint LifeTime;

		public uint FullLifeTime;
	}

	public struct Point
	{
		public int X;

		public int Y;
	}

	public delegate bool EnumWindowsProc(nint window, nint state);

	public delegate void WinEventProc(nint hook, uint type, nint window, int idObject, int idChild, uint thread, uint time);

	public struct CopyData
	{
		public nint Id;

		public int Size;

		public nint Data;
	}

	public sealed record Display(nint Handle, string Device, Rect Bounds, Rect Work, double Scale, bool Primary, string Id = "", string Name = "");

	private delegate bool MonitorEnumProc(nint monitor, nint hdc, nint rect, nint data);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct DisplayDevice
	{
		public int Size;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
		public string DeviceName;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string DeviceString;

		public int StateFlags;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string DeviceID;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string DeviceKey;
	}

	[StructLayout(LayoutKind.Explicit, Size = 40)]
	private struct MouseInput
	{
		[FieldOffset(0)]
		public uint Type;

		[FieldOffset(8)]
		public int Dx;

		[FieldOffset(12)]
		public int Dy;

		[FieldOffset(16)]
		public uint Data;

		[FieldOffset(20)]
		public uint Flags;

		[FieldOffset(24)]
		public uint Time;

		[FieldOffset(32)]
		public nint Extra;
	}

	public enum Activation
	{
		Direct,
		Attached,
		AltTab,
		Refused
	}

	public struct WindowPlacement
	{
		public int Length;

		public int Flags;

		public int ShowCmd;

		public Point MinPosition;

		public Point MaxPosition;

		public Rect NormalPosition;
	}

	private struct BitmapHeader
	{
		public int Size;

		public int Width;

		public int Height;

		public short Planes;

		public short BitCount;

		public int Compression;

		public int SizeImage;

		public int XPerMeter;

		public int YPerMeter;

		public int Used;

		public int Important;
	}

	public const int GwlExStyle = -20;

	public const long WsExToolWindow = 128L;

	public const long WsExAppWindow = 262144L;

	public const long WsExNoActivate = 134217728L;

	public const long WsExTransparent = 32L;

	public const uint GwOwner = 4u;

	public const uint GaRoot = 2u;

	public const int WmClose = 16;

	public const int WmGetIcon = 127;

	public const int WmMouseActivate = 33;

	public const int WmDpiChanged = 736;

	public const int WmSettingChange = 26;

	public const int WmDisplayChange = 126;

	public const int SwHide = 0;

	public const int SwShow = 5;

	public const int SwMinimize = 6;

	public const int SwRestore = 9;

	public const uint SwpNoActivate = 16u;

	public const uint SwpNoZOrder = 4u;

	public const uint SwpNoSize = 1u;

	public const uint SwpNoMove = 2u;

	public const uint SwpShowWindow = 64u;

	public static readonly nint HwndTopmost = -1;

	public static readonly nint HwndNoTopmost = -2;

	public const uint SmtoAbortIfHung = 2u;

	public const int WmCopyData = 74;

	private static readonly ConcurrentDictionary<string, string> EdidNames = new ConcurrentDictionary<string, string>();

	public static readonly nint HwndBottom = 1;

	public const uint GwHwndPrev = 3u;

	[DllImport("user32.dll")]
	public static extern bool EnumWindows(EnumWindowsProc callback, nint state);

	[DllImport("user32.dll")]
	public static extern bool EnumThreadWindows(uint threadId, EnumWindowsProc callback, nint state);

	[DllImport("user32.dll")]
	public static extern bool EnumChildWindows(nint parent, EnumWindowsProc callback, nint state);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetWindowText(nint window, StringBuilder text, int max);

	[DllImport("user32.dll")]
	public static extern int GetWindowTextLength(nint window);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int GetClassName(nint window, StringBuilder name, int max);

	[DllImport("user32.dll")]
	public static extern bool IsWindow(nint window);

	[DllImport("user32.dll")]
	public static extern bool IsWindowVisible(nint window);

	[DllImport("user32.dll")]
	public static extern bool IsIconic(nint window);

	[DllImport("user32.dll")]
	public static extern uint GetWindowThreadProcessId(nint window, out uint pid);

	[DllImport("user32.dll")]
	public static extern nint GetWindow(nint window, uint cmd);

	[DllImport("user32.dll")]
	public static extern nint GetAncestor(nint window, uint flags);

	[DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
	public static extern nint GetWindowLongPtr(nint window, int index);

	[DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
	public static extern nint SetWindowLongPtr(nint window, int index, nint value);

	[DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
	public static extern nint GetClassLongPtr(nint window, int index);

	[DllImport("user32.dll")]
	public static extern bool GetWindowRect(nint window, out Rect rect);

	[DllImport("user32.dll")]
	public static extern nint GetForegroundWindow();

	[DllImport("user32.dll")]
	public static extern bool SetForegroundWindow(nint window);

	[DllImport("user32.dll")]
	public static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);

	[DllImport("user32.dll")]
	public static extern bool UnregisterHotKey(nint window, int id);

	[DllImport("user32.dll")]
	public static extern bool ShowWindow(nint window, int cmd);

	[DllImport("user32.dll")]
	public static extern bool ShowWindowAsync(nint window, int cmd);

	[DllImport("user32.dll")]
	public static extern bool PostMessage(nint window, int msg, nint w, nint l);

	[DllImport("user32.dll")]
	public static extern bool SetWindowPos(nint window, nint after, int x, int y, int cx, int cy, uint flags);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint SendMessageTimeout(nint window, int msg, nint w, nint l, uint flags, uint timeout, out nint result);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint SendMessageTimeout(nint window, int msg, nint w, string l, uint flags, uint timeout, out nint result);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint FindWindow(string? cls, string? title);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern nint FindWindowEx(nint parent, nint after, string? cls, string? title);

	[DllImport("user32.dll")]
	public static extern nint MonitorFromPoint(Point point, uint flags);

	[DllImport("user32.dll")]
	public static extern bool GetCursorPos(out Point point);

	[DllImport("user32.dll")]
	public static extern bool IsZoomed(nint window);

	[DllImport("user32.dll")]
	public static extern nint MonitorFromWindow(nint window, uint flags);

	[DllImport("dwmapi.dll")]
	public static extern int DwmGetWindowAttribute(nint window, int attr, out Rect value, int size);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern bool SystemParametersInfo(uint action, uint param, StringBuilder buffer, uint winIni);

	public static nint PrimaryMonitorHandle()
	{
		return MonitorFromPoint(default, 1u);
	}

	public static bool FrameBounds(nint window, out Rect rect)
	{
		if (DwmGetWindowAttribute(window, 9, out rect, Marshal.SizeOf<Rect>()) != 0)
		{
			return GetWindowRect(window, out rect);
		}
		return true;
	}

	[DllImport("user32.dll")]
	public static extern nint SendMessage(nint window, int msg, nint w, ref CopyData l);

	public static nint ExplorerTray()
	{
		uint processId = (uint)Environment.ProcessId;
		nint num = 0;
		while ((num = FindWindowEx(0, num, "Shell_TrayWnd", null)) != 0)
		{
			GetWindowThreadProcessId(num, out var pid);
			if (pid != processId)
			{
				return num;
			}
		}
		return 0;
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern bool GetMonitorInfo(nint monitor, ref MonitorInfo info);

	[DllImport("shcore.dll")]
	public static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);

	[DllImport("user32.dll")]
	public static extern nint SetWinEventHook(uint min, uint max, nint module, WinEventProc proc, uint pid, uint thread, uint flags);

	[DllImport("user32.dll")]
	public static extern bool UnhookWinEvent(nint hook);

	[DllImport("user32.dll")]
	public static extern bool LockWorkStation();

	[DllImport("user32.dll")]
	public static extern bool DestroyIcon(nint icon);

	[DllImport("dwmapi.dll")]
	public static extern int DwmGetWindowAttribute(nint window, int attr, out int value, int size);

	[DllImport("dwmapi.dll")]
	public static extern int DwmSetWindowAttribute(nint window, int attr, ref int value, int size);

	[DllImport("dwmapi.dll")]
	public static extern int DwmExtendFrameIntoClientArea(nint window, ref Margins margins);

	[DllImport("kernel32.dll")]
	public static extern nint OpenProcess(uint access, bool inherit, uint pid);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	public static extern bool QueryFullProcessImageName(nint process, uint flags, StringBuilder name, ref int size);

	[DllImport("kernel32.dll")]
	public static extern bool CloseHandle(nint handle);

	[DllImport("kernel32.dll")]
	public static extern bool GetSystemPowerStatus(out PowerStatus status);

	[DllImport("powrprof.dll")]
	public static extern bool SetSuspendState(bool hibernate, bool force, bool disableWake);

	public static string Title(nint window)
	{
		int windowTextLength = GetWindowTextLength(window);
		if (windowTextLength <= 0)
		{
			return "";
		}
		StringBuilder stringBuilder = new StringBuilder(Math.Min(windowTextLength + 1, 1024));
		GetWindowText(window, stringBuilder, stringBuilder.Capacity);
		return stringBuilder.ToString().Trim();
	}

	public static string ClassName(nint window)
	{
		StringBuilder stringBuilder = new StringBuilder(256);
		GetClassName(window, stringBuilder, stringBuilder.Capacity);
		return stringBuilder.ToString();
	}

	public static bool IsCloaked(nint window)
	{
		if (DwmGetWindowAttribute(window, 14, out int value, 4) == 0)
		{
			return value != 0;
		}
		return false;
	}

	public static string? ProcessPath(uint pid)
	{
		nint num = OpenProcess(4096u, inherit: false, pid);
		if (num == 0)
		{
			return null;
		}
		try
		{
			StringBuilder stringBuilder = new StringBuilder(1024);
			int size = stringBuilder.Capacity;
			return QueryFullProcessImageName(num, 0u, stringBuilder, ref size) ? stringBuilder.ToString() : null;
		}
		finally
		{
			CloseHandle(num);
		}
	}

	public static nint ForegroundRoot()
	{
		nint foregroundWindow = GetForegroundWindow();
		if (foregroundWindow == 0)
		{
			return 0;
		}
		nint num = GetAncestor(foregroundWindow, 2u);
		if (num == 0)
		{
			num = foregroundWindow;
		}
		for (int i = 0; i < 8; i++)
		{
			nint window = GetWindow(num, 4u);
			if (window == 0)
			{
				break;
			}
			nint ancestor = GetAncestor(window, 2u);
			num = ((ancestor != 0) ? ancestor : window);
		}
		return num;
	}

	public static (Rect Bounds, Rect Work, double Scale) PrimaryMonitor()
	{
		Display display = DisplayOf(MonitorFromPoint(default, 1u));
		return (Bounds: display.Bounds, Work: display.Work, Scale: display.Scale);
	}

	[DllImport("user32.dll")]
	private static extern bool EnumDisplayMonitors(nint hdc, nint clip, MonitorEnumProc proc, nint data);

	[DllImport("user32.dll")]
	public static extern uint GetDpiForSystem();

	public static Display DisplayOf(nint monitor)
	{
		MonitorInfo info = new MonitorInfo
		{
			Size = Marshal.SizeOf<MonitorInfo>()
		};
		GetMonitorInfo(monitor, ref info);
		double scale = ((GetDpiForMonitor(monitor, 0, out var x, out var _) == 0) ? ((double)x / 96.0) : 1.0);
		string text = info.Device ?? "";
		var (text2, name) = MonitorIdentity(text);
		return new Display(monitor, text, info.Monitor, info.Work, scale, (info.Flags & 1) != 0, (text2.Length > 0) ? text2 : text, name);
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern bool EnumDisplayDevices(string? device, uint index, ref DisplayDevice dd, uint flags);

	public static (string Id, string Name) MonitorIdentity(string adapterDevice)
	{
		if (adapterDevice.Length == 0)
		{
			return (Id: "", Name: "");
		}
		try
		{
			DisplayDevice dd = new DisplayDevice
			{
				Size = Marshal.SizeOf<DisplayDevice>()
			};
			for (uint num = 0u; EnumDisplayDevices(adapterDevice, num, ref dd, 1u); num++)
			{
				if ((dd.StateFlags & 1) != 0 && !string.IsNullOrEmpty(dd.DeviceID))
				{
					return (Id: dd.DeviceID, Name: EdidNames.GetOrAdd(dd.DeviceID, EdidName));
				}
				dd = new DisplayDevice
				{
					Size = Marshal.SizeOf<DisplayDevice>()
				};
			}
		}
		catch (Exception)
		{
		}
		return (Id: "", Name: "");
	}

	private static string EdidName(string id)
	{
		try
		{
			string[] array = id.Split('#');
			if (array.Length < 3)
			{
				return "";
			}
			using RegistryKey registryKey = Registry.LocalMachine.OpenSubKey($"SYSTEM\\CurrentControlSet\\Enum\\DISPLAY\\{array[1]}\\{array[2]}\\Device Parameters");
			if (!(registryKey?.GetValue("EDID") is byte[] array2) || array2.Length < 128)
			{
				return "";
			}
			for (int i = 54; i <= 108; i += 18)
			{
				if (array2[i] == 0 && array2[i + 1] == 0 && array2[i + 3] == 252)
				{
					return Encoding.ASCII.GetString(array2, i + 5, 13).Split('\n')[0].Trim();
				}
			}
		}
		catch (Exception)
		{
		}
		return "";
	}

	public static List<Display> Displays()
	{
		List<nint> handles = new List<nint>();
		EnumDisplayMonitors(0, 0, (nint m, nint _, nint _, nint _) =>
		{
			handles.Add(m);
			return true;
		}, 0);
		return (from d in handles.Select(DisplayOf)
			orderby d.Primary descending, d.Bounds.Left, d.Bounds.Top
			select d).ToList();
	}

	[DllImport("user32.dll")]
	private static extern uint SendInput(uint count, MouseInput[] inputs, int size);

	[DllImport("user32.dll")]
	private static extern bool AttachThreadInput(uint attach, uint to, bool on);

	[DllImport("user32.dll")]
	private static extern bool BringWindowToTop(nint window);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();

	[DllImport("user32.dll")]
	private static extern nint GetLastActivePopup(nint window);

	[DllImport("user32.dll")]
	private static extern bool IsWindowEnabled(nint window);

	[DllImport("user32.dll")]
	public static extern bool IsHungAppWindow(nint window);

	public static Activation Activate(nint window)
	{
		if (!IsWindow(window))
		{
			return Activation.Refused;
		}
		if (IsIconic(window))
		{
			ShowWindowAsync(window, 9);
		}
		nint lastActivePopup = GetLastActivePopup(window);
		nint foregroundWindow = ((lastActivePopup != 0 && lastActivePopup != window && IsWindowVisible(lastActivePopup) && IsWindowEnabled(lastActivePopup)) ? lastActivePopup : window);
		SendInput(1u, new MouseInput[1], Marshal.SizeOf<MouseInput>());
		if (SetForegroundWindow(foregroundWindow) && IsForeground(window))
		{
			return Activation.Direct;
		}
		nint foregroundWindow2 = GetForegroundWindow();
		uint currentThreadId = GetCurrentThreadId();
		uint windowThreadProcessId = GetWindowThreadProcessId(foregroundWindow2, out var _);
		bool flag = windowThreadProcessId != 0 && windowThreadProcessId != currentThreadId && !IsHungAppWindow(foregroundWindow2) && AttachThreadInput(currentThreadId, windowThreadProcessId, on: true);
		try
		{
			BringWindowToTop(window);
			SetForegroundWindow(foregroundWindow);
		}
		finally
		{
			if (flag)
			{
				AttachThreadInput(currentThreadId, windowThreadProcessId, on: false);
			}
		}
		if (IsForeground(window))
		{
			return Activation.Attached;
		}
		SwitchToThisWindow(window, altTab: true);
		if (!IsForeground(window))
		{
			return Activation.Refused;
		}
		return Activation.AltTab;
	}

	[DllImport("user32.dll")]
	private static extern void SwitchToThisWindow(nint window, bool altTab);

	public static bool IsForeground(nint window)
	{
		nint num = GetForegroundWindow();
		if (num == 0 || window == 0)
		{
			return false;
		}
		nint ancestor = GetAncestor(num, 2u);
		if (ancestor != 0)
		{
			num = ancestor;
		}
		for (int i = 0; i < 8; i++)
		{
			if (num == 0)
			{
				break;
			}
			if (num == window)
			{
				return true;
			}
			num = GetWindow(num, 4u);
		}
		return false;
	}

	public static bool IsInFront(nint window)
	{
		if (window != 0 && IsForeground(window) && !IsIconic(window))
		{
			return IsWindowVisible(window);
		}
		return false;
	}

	public static nint? CoveredBy(nint window)
	{
		if (!FrameBounds(window, out var rect) || rect.Width <= 0 || rect.Height <= 0)
		{
			return null;
		}
		GetWindowThreadProcessId(window, out var pid);
		long num = (long)rect.Width * (long)rect.Height;
		int num2 = 0;
		nint window2 = GetWindow(window, 3u);
		while (window2 != 0 && num2++ < 500)
		{
			if (IsWindowVisible(window2) && !IsIconic(window2) && !IsCloaked(window2) && ((ulong)GetWindowLongPtr(window2, -20) & 0x80000A8uL) == 0L)
			{
				GetWindowThreadProcessId(window2, out var pid2);
				if (pid2 != pid && pid2 != Environment.ProcessId && FrameBounds(window2, out var rect2))
				{
					long num3 = Math.Max(0, Math.Min(rect.Right, rect2.Right) - Math.Max(rect.Left, rect2.Left));
					long num4 = Math.Max(0, Math.Min(rect.Bottom, rect2.Bottom) - Math.Max(rect.Top, rect2.Top));
					if (num3 * num4 * 10 > num)
					{
						return window2;
					}
				}
			}
			window2 = GetWindow(window2, 3u);
		}
		return null;
	}

	public static void Raise(nint window)
	{
		SetWindowPos(window, 0, 0, 0, 0, 0, 16403u);
	}

	[DllImport("user32.dll")]
	public static extern bool GetWindowPlacement(nint window, ref WindowPlacement placement);

	[DllImport("user32.dll")]
	public static extern bool SetWindowPlacement(nint window, ref WindowPlacement placement);

	[DllImport("user32.dll")]
	public static extern bool InvalidateRect(nint window, nint rect, bool erase);

	[DllImport("user32.dll")]
	public static extern bool InvalidateRect(nint window, ref Rect rect, bool erase);

	[DllImport("user32.dll")]
	private static extern bool PrintWindow(nint window, nint dc, uint flags);

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleDC(nint dc);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteDC(nint dc);

	[DllImport("gdi32.dll")]
	private static extern nint SelectObject(nint dc, nint obj);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint obj);

	[DllImport("gdi32.dll")]
	private static extern bool GdiFlush();

	[DllImport("gdi32.dll")]
	private static extern nint CreateDIBSection(nint dc, ref BitmapHeader info, uint usage, out nint bits, nint section, uint offset);

	public static byte[]? CaptureWindow(nint window, int width, int height, int x, int y, int w, int h)
	{
		BitmapHeader info = new BitmapHeader
		{
			Size = 40,
			Width = width,
			Height = -height,
			Planes = 1,
			BitCount = 32
		};
		nint num = CreateCompatibleDC(0);
		if (num == 0)
		{
			return null;
		}
		nint num2 = CreateDIBSection(num, ref info, 0u, out var bits, 0, 0u);
		if (num2 == 0)
		{
			DeleteDC(num);
			return null;
		}
		nint obj = SelectObject(num, num2);
		try
		{
			if (!PrintWindow(window, num, 2u))
			{
				return null;
			}
			GdiFlush();
			byte[] array = new byte[w * h * 4];
			for (int i = 0; i < h; i++)
			{
				Marshal.Copy(bits + ((y + i) * width + x) * 4, array, i * w * 4, w * 4);
			}
			return array;
		}
		finally
		{
			SelectObject(num, obj);
			DeleteObject(num2);
			DeleteDC(num);
		}
	}

	[DllImport("gdi32.dll")]
	private static extern nint CreateRectRgn(int left, int top, int right, int bottom);

	[DllImport("user32.dll")]
	private static extern int SetWindowRgn(nint window, nint region, bool redraw);

	public static void SetRegion(nint window, Rect? area, bool redraw = true)
	{
		nint region;
		if (area.HasValue)
		{
			Rect valueOrDefault = area.GetValueOrDefault();
			region = CreateRectRgn(valueOrDefault.Left, valueOrDefault.Top, valueOrDefault.Right, valueOrDefault.Bottom);
		}
		else
		{
			region = 0;
		}
		SetWindowRgn(window, region, redraw);
	}

	[DllImport("dwmapi.dll", EntryPoint = "#113")]
	private static extern int DwmpActivateLivePreview(int on, nint window, nint keep, uint trigger, nint unused);

	public static void Peek(nint window, nint keep)
	{
		try
		{
			DwmpActivateLivePreview(1, window, keep, 3u, 0);
		}
		catch (Exception)
		{
		}
	}

	public static void ExcludeFromPeek(nint window)
	{
		int value = 1;
		DwmSetWindowAttribute(window, 12, ref value, 4);
	}

	public static void Unpeek()
	{
		try
		{
			DwmpActivateLivePreview(0, 0, 0, 3u, 0);
		}
		catch (Exception)
		{
		}
	}

	[DllImport("user32.dll")]
	public static extern bool RegisterShellHookWindow(nint window);

	[DllImport("user32.dll")]
	public static extern bool DeregisterShellHookWindow(nint window);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	public static extern int RegisterWindowMessage(string name);

	public static bool IsTopmost(nint window)
	{
		return ((ulong)GetWindowLongPtr(window, -20) & 8uL) != 0;
	}

	public static void SetTopmost(nint window, bool on)
	{
		SetWindowPos(window, on ? HwndTopmost : HwndNoTopmost, 0, 0, 0, 0, 19u);
	}

	[DllImport("user32.dll")]
	private static extern bool ChangeWindowMessageFilterEx(nint window, uint message, uint action, nint changeInfo);

	public static void AllowCopyData(nint window)
	{
		if (window != 0)
		{
			try
			{
				ChangeWindowMessageFilterEx(window, 74u, 1u, 0);
			}
			catch (Exception)
			{
			}
		}
	}

	public static void AddExStyle(nint window, long add, long remove = 0L)
	{
		long num = GetWindowLongPtr(window, -20);
		SetWindowLongPtr(window, -20, (nint)((num | add) & ~remove));
	}
}
