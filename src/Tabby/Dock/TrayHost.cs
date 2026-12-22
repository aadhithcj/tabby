using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Tabby.Dock;

public static class TrayHost
{
	private sealed class Entry
	{
		public string Key = "";

		public nint Window;

		public uint Id;

		public uint Callback;

		public uint Version;

		public string Tip = "";

		public ImageSource? Image;

		public bool Hidden;

		public uint Flags;

		public int Message;

		public long Order;

		public bool Discovered;
	}

	private sealed record KnownIcon(string Exe, uint Uid, Guid Guid, string Tip, string SubKey);

	private sealed record DiscoverResult(List<(string Key, nint Window, uint Id, string Tip, ImageSource? Image)> Found, HashSet<string> Confirmed, Dictionary<uint, string?> Paths);

	[StructLayout(LayoutKind.Sequential)]
	private struct NotifyIconIdentifier
	{
		public int Size;

		public nint Window;

		public uint Id;

		public Guid Guid;
	}

	public enum Press
	{
		Left,
		Right,
		Double,
		Hover
	}

	private delegate nint WndProc(nint hwnd, uint msg, nint w, nint l);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct WndClass
	{
		public uint Style;

		public WndProc Proc;

		public int ClassExtra;

		public int WindowExtra;

		public nint Instance;

		public nint Icon;

		public nint Cursor;

		public nint Background;

		public string? Menu;

		public string? Name;
	}

	private struct Msg
	{
		public nint Window;

		public uint Message;

		public nint W;

		public nint L;

		public uint Time;

		public int X;

		public int Y;
	}

	private static readonly Dictionary<string, Entry> Entries = new Dictionary<string, Entry>();

	private static readonly WndProc Proc = WindowProc;

	private static Thread? _thread;

	private static Dispatcher? _ui;

	private static volatile nint _window;

	private static nint _explorer;

	private static long _order;

	private static long _lastAnnounce;

	private static long _lastAside;

	private static long _startedAt;

	private static int _startupRetries;

	private static bool _announceDue;

	private static long _lastDiscover;

	private static int _discoverBusy;

	private static volatile DiscoverResult? _pendingDiscover;

	private static Win32.Rect _lastBounds;

	private static readonly Dictionary<uint, string?> DiscoverPaths = new Dictionary<uint, string?>();

	private static IReadOnlyList<TrayIcon>? _latest;

	private static int _publishQueued;

	private static volatile bool _stopping;

	private static volatile bool _aside;

	private const int NimAdd = 0;

	private const int NimModify = 1;

	private const int NimDelete = 2;

	private const int NimSetVersion = 4;

	private const uint NifMessage = 1u;

	private const uint NifIcon = 2u;

	private const uint NifTip = 4u;

	private const uint NifState = 8u;

	private const uint NifGuid = 32u;

	private const uint NisHidden = 1u;

	private const uint WmDestroy = 2u;

	private const uint WmClose = 16u;

	private const uint WmCopyData = 74u;

	private const uint WmTimer = 275u;

	private const uint WmApplyDiscover = 32769u;

	private const nuint TickTimerId = 1u;

	private const nuint StartupAnnounceTimerId = 2u;

	public static IReadOnlyList<TrayIcon> Icons { get; private set; } = Array.Empty<TrayIcon>();

	public static bool Running => _window != 0;

	public static event Action? Changed;

	public static void Start()
	{
		_stopping = false;
		if (_thread == null)
		{
			_ui = Dispatcher.CurrentDispatcher;
			_thread = new Thread(Run)
			{
				IsBackground = true,
				Name = "Tabby tray"
			};
			_thread.SetApartmentState(ApartmentState.STA);
			_thread.Start();
		}
	}

	public static void Stop()
	{
		_stopping = true;
		if (_window != 0)
		{
			PostMessage(_window, 16u, 0, 0);
		}
	}

	private static void Run()
	{
		try
		{
			_explorer = Win32.ExplorerTray();
			WndClass c = new WndClass
			{
				Proc = Proc,
				Instance = GetModuleHandle(null),
				Name = "Shell_TrayWnd"
			};
			if (RegisterClass(ref c) == 0)
			{
				int lastWin32Error = Marshal.GetLastWin32Error();
				if (lastWin32Error != 1410)
				{
					throw new InvalidOperationException("Tray: RegisterClass failed " + lastWin32Error);
				}
			}
			nint num = CreateWindowEx(136, "Shell_TrayWnd", "", int.MinValue, 0, 0, 0, 0, 0, 0, c.Instance, 0);
			if (num == 0)
			{
				throw new InvalidOperationException("Tray: CreateWindowEx failed " + Marshal.GetLastWin32Error());
			}
			_window = num;
			_startedAt = Environment.TickCount64;
			_startupRetries = 0;
			_announceDue = false;
			try
			{
				ChangeWindowMessageFilterEx(num, WmCopyData, 1u, 0);
			}
			catch (Exception)
			{
			}
			ToFront();
			SetTimer(num, 1, 700u, 0);
			SetTimer(num, 2, 180u, 0);
			Msg msg;
			while (GetMessage(out msg, 0, 0u, 0u) > 0)
			{
				TranslateMessage(ref msg);
				DispatchMessage(ref msg);
			}
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
		finally
		{
			_window = 0;
			_lastBounds = default;
			_thread = null;
			Entries.Clear();
			Publish();
			if (!_stopping)
			{
				_ui?.BeginInvoke((Func<Task>)(async () =>
				{
					await Task.Delay(1500);
					if (!_stopping)
					{
						Start();
					}
				}));
			}
		}
	}

	private static void Announce()
	{
		if (_aside)
		{
			_announceDue = true;
			return;
		}
		if (_window != 0 && Win32.FindWindow("Shell_TrayWnd", null) != _window)
		{
			ToFront();
		}
		_lastAnnounce = Environment.TickCount64;
		uint msg = RegisterWindowMessage("TaskbarCreated");
		if (msg == 0)
		{
			return;
		}
		uint ownPid = (uint)Environment.ProcessId;
		Dictionary<uint, bool> skipPid = new Dictionary<uint, bool>();
		HashSet<nint> seen = new HashSet<nint>();
		Win32.EnumWindowsProc visit = (nint hwnd, nint _) =>
		{
			if (!seen.Add(hwnd))
			{
				return true;
			}
			Win32.GetWindowThreadProcessId(hwnd, out var pid);
			if (pid == 0 || pid == ownPid)
			{
				return true;
			}
			string cls = Win32.ClassName(hwnd);
			if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "Windows.UI.Core.CoreWindow")
			{
				return true;
			}
			if (!skipPid.TryGetValue(pid, out bool skip))
			{
				string? exe = Win32.ProcessPath(pid);
				string name = (exe != null ? Path.GetFileNameWithoutExtension(exe) : "") ?? "";
				skip = string.Equals(name, "explorer", StringComparison.OrdinalIgnoreCase);
				skipPid[pid] = skip;
			}
			if (!skip)
			{
				SendNotifyMessage(hwnd, msg, 0, 0);
			}
			return true;
		};
		Win32.EnumWindows(visit, 0);
		nint msgOnly = 0;
		for (int guard = 0; guard < 8192; guard++)
		{
			msgOnly = Win32.FindWindowEx((nint)(-3), msgOnly, null, null);
			if (msgOnly == 0)
			{
				break;
			}
			visit(msgOnly, 0);
		}
		foreach (Process process in Process.GetProcesses())
		{
			if (process.Id == (int)ownPid)
			{
				process.Dispose();
				continue;
			}
			try
			{
				foreach (ProcessThread thread in process.Threads)
				{
					Win32.EnumThreadWindows((uint)thread.Id, visit, 0);
				}
			}
			catch (Exception)
			{
			}
			finally
			{
				process.Dispose();
			}
		}
	}

	internal static T Aside<T>(Func<T> call)
	{
		nint window = _window;
		if (window == 0)
		{
			return call();
		}
		_aside = true;
		try
		{
			Win32.SetWindowPos(window, Win32.HwndBottom, 0, 0, 0, 0, 19u);
			return call();
		}
		finally
		{
			Win32.SetWindowPos(window, Win32.HwndTopmost, 0, 0, 0, 0, 19u);
			_lastAside = Environment.TickCount64;
			_aside = false;
		}
	}

	private static void ToFront()
	{
		Win32.SetWindowPos(_window, Win32.HwndTopmost, 0, 0, 0, 0, 19u);
	}

	private static nint Explorer()
	{
		if (_explorer == 0 || !Win32.IsWindow(_explorer))
		{
			_explorer = Win32.ExplorerTray();
		}
		return _explorer;
	}

	internal static void SetBounds(Win32.Rect r)
	{
		nint window = _window;
		if (window != 0 && !r.Equals(_lastBounds))
		{
			_lastBounds = r;
			Win32.SetWindowPos(window, 0, r.Left, r.Top, r.Width, r.Height, 16404u);
		}
	}

	internal static void SetBoundsNow(Win32.Rect r)
	{
		SetBounds(r);
	}

	private static nint WindowProc(nint hwnd, uint msg, nint w, nint l)
	{
		switch (msg)
		{
		case 74u:
			return OnCopyData(w, l);
		case WmApplyDiscover:
			ApplyDiscover();
			return 0;
		case 275u:
			if (w == 2)
			{
				KillTimer(hwnd, 2);
				Announce();
			}
			else
			{
				Tick();
			}
			return 0;
		case 16u:
			if (_stopping)
			{
				DestroyWindow(hwnd);
			}
			return 0;
		case 2u:
			PostQuitMessage(0);
			return 0;
		default:
			if (msg == 273 || (msg >= 1024 && msg < 49152))
			{
				nint num = Explorer();
				if (num != 0)
				{
					Win32.SendMessageTimeout(num, (int)msg, w, l, 2u, 200u, out var result);
					return result;
				}
			}
			return DefWindowProc(hwnd, msg, w, l);
		}
	}

	private static nint OnCopyData(nint w, nint l)
	{
		Win32.CopyData copyData = Marshal.PtrToStructure<Win32.CopyData>(l);
		bool handled = false;
		if (copyData.Id == 1 && copyData.Size >= 296 && copyData.Data != 0)
		{
			try
			{
				Read(copyData.Data, copyData.Size);
				handled = true;
			}
			catch (Exception ex)
			{
				App.Log(ex);
			}
		}
		nint num = Explorer();
		nint result = 0;
		if (num != 0)
		{
			Win32.SendMessageTimeout(num, 74, w, l, 2u, 250u, out result);
		}
		return handled ? 1 : result;
	}

	private static void Read(nint p, int size)
	{
		int num = Marshal.ReadInt32(p, 4);
		nint num2 = (nint)(uint)Marshal.ReadInt32(p, 12);
		uint num3 = (uint)Marshal.ReadInt32(p, 16);
		uint num4 = (uint)Marshal.ReadInt32(p, 20);
		Guid guid = (((num4 & 0x20) != 0 && size >= 960) ? new Guid(Bytes(p, 944, 16)) : Guid.Empty);
		if (Environment.GetEnvironmentVariable("TABBY_TRAY_DUMP") == "1")
		{
			try
			{
				Win32.GetWindowThreadProcessId(num2, out uint rawPid);
				string rawTip = (size >= 288 ? (Marshal.PtrToStringUni(p + 32, 128) ?? "").Split('\0')[0].Trim() : "");
				File.AppendAllText(Path.Combine(Path.GetTempPath(), "tabby-tray-raw.txt"), $"msg={num} hwnd=0x{num2:X} id={num3} flags=0x{num4:X} pid={rawPid} guid={guid} size={size} tip={rawTip}\n");
			}
			catch (Exception)
			{
			}
		}
		string key = ((guid != Guid.Empty) ? ("g" + guid.ToString("N")) : $"{num2:X}:{num3}");
		if (num == 2)
		{
			if (Entries.Remove(key))
			{
				Publish();
			}
			return;
		}
		if (!Entries.TryGetValue(key, out Entry value))
		{
			if ((uint)num > 1u)
			{
				return;
			}
			value = (Entries[key] = new Entry
			{
				Key = key,
				Order = ++_order
			});
		}
		if (num2 != 0)
		{
			value.Window = num2;
		}
		value.Discovered = false;
		value.Id = num3;
		value.Message = num;
		value.Flags = num4;
		bool flag;
		switch (num)
		{
		case 4:
			value.Version = (uint)Marshal.ReadInt32(p, 808);
			return;
		case 0:
		case 1:
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			if ((num4 & 1) != 0)
			{
				value.Callback = (uint)Marshal.ReadInt32(p, 24);
			}
			if ((num4 & 2) != 0)
			{
				value.Image = ToImage((nint)(uint)Marshal.ReadInt32(p, 28));
			}
			if ((num4 & 4) != 0)
			{
				value.Tip = (Marshal.PtrToStringUni(p + 32, 128) ?? "").Split('\0')[0].Trim();
			}
			if ((num4 & 8) != 0 && ((ulong)Marshal.ReadInt32(p, 292) & 1uL) != 0L)
			{
				value.Hidden = ((ulong)Marshal.ReadInt32(p, 288) & 1uL) != 0;
			}
			Publish();
		}
	}

	private static byte[] Bytes(nint p, int offset, int count)
	{
		byte[] array = new byte[count];
		Marshal.Copy(p + offset, array, 0, count);
		return array;
	}

	private static ImageSource? ToImage(nint icon)
	{
		if (icon == 0)
		{
			return null;
		}
		nint num = CopyIcon(icon);
		if (num == 0)
		{
			return null;
		}
		try
		{
			FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(Imaging.CreateBitmapSourceFromHIcon(num, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions()), PixelFormats.Pbgra32, null, 0.0);
			int num2 = formatConvertedBitmap.PixelWidth * 4;
			byte[] pixels = new byte[num2 * formatConvertedBitmap.PixelHeight];
			formatConvertedBitmap.CopyPixels(pixels, num2, 0);
			BitmapSource bitmapSource = BitmapSource.Create(formatConvertedBitmap.PixelWidth, formatConvertedBitmap.PixelHeight, 96.0, 96.0, PixelFormats.Pbgra32, null, pixels, num2);
			bitmapSource.Freeze();
			return bitmapSource;
		}
		catch (Exception)
		{
			return null;
		}
		finally
		{
			Win32.DestroyIcon(num);
		}
	}

	private static void Tick()
	{
		List<string> list = (from e in Entries
			where !Win32.IsWindow(e.Value.Window)
			select e.Key).ToList();
		foreach (string item in list)
		{
			Entries.Remove(item);
		}
		if (list.Count > 0)
		{
			Publish();
		}
		nint currentExplorer = Win32.ExplorerTray();
		if (currentExplorer != _explorer)
		{
			_explorer = currentExplorer;
			if (currentExplorer != 0)
			{
				_announceDue = true;
			}
		}
		if (!_aside && Win32.FindWindow("Shell_TrayWnd", null) != _window)
		{
			ToFront();
			if (Win32.FindWindow("Shell_TrayWnd", null) == _window)
			{
				_announceDue = true;
			}
		}
		long now = Environment.TickCount64;
		if (Entries.Count == 0 && _startupRetries < 3 && now - _startedAt > 1200 && now - _lastAnnounce > 1600 && now - _lastAside > 350 && !_aside)
		{
			_startupRetries++;
			_announceDue = true;
		}
		if (_announceDue && !_aside && now - _lastAside > 250 && now - _lastAnnounce > ((Entries.Count == 0) ? 1600 : 10000))
		{
			_announceDue = false;
			Announce();
		}
		long discoverEvery = (now - _startedAt < 120000) ? 5000 : 30000;
		if (!_aside && now - _startedAt > 3000 && now - _lastAnnounce > 2500 && now - _lastDiscover > discoverEvery)
		{
			_lastDiscover = now;
			try
			{
				Discover();
			}
			catch (Exception ex)
			{
				App.Log(ex);
			}
		}
	}

	// Apps that registered with Explorer before Tabby's tray existed, and ignore "TaskbarCreated",
	// never reach Tabby. Windows keeps a record of every tray icon under NotifyIconSettings, so match
	// those records against running processes and keep the ones Explorer confirms are live.
	private static void Discover()
	{
		if (Interlocked.Exchange(ref _discoverBusy, 1) != 0)
		{
			return;
		}
		HashSet<uint> capturedPids = new HashSet<uint>();
		foreach (Entry e in Entries.Values)
		{
			if (!e.Discovered)
			{
				Win32.GetWindowThreadProcessId(e.Window, out uint pid);
				capturedPids.Add(pid);
			}
		}
		HashSet<string> existingDiscovered = new HashSet<string>();
		foreach (KeyValuePair<string, Entry> kv in Entries)
		{
			if (kv.Value.Discovered)
			{
				existingDiscovered.Add(kv.Key);
			}
		}
		Dictionary<uint, string?> paths = (DiscoverPaths.Count > 400)
			? new Dictionary<uint, string?>()
			: new Dictionary<uint, string?>(DiscoverPaths);
		Task.Run(() =>
		{
			try
			{
				DiscoverResult res = RunDiscover(capturedPids, existingDiscovered, paths);
				_pendingDiscover = res;
				nint window = _window;
				if (window != 0)
				{
					Win32.PostMessage(window, (int)WmApplyDiscover, 0, 0);
				}
			}
			catch (Exception ex)
			{
				App.Log(ex);
			}
			finally
			{
				Interlocked.Exchange(ref _discoverBusy, 0);
			}
		});
	}

	private static DiscoverResult RunDiscover(HashSet<uint> capturedPids, HashSet<string> existingDiscovered, Dictionary<uint, string?> paths)
	{
		List<KnownIcon> known = ReadKnownIcons();
		uint ownPid = (uint)Environment.ProcessId;
		Dictionary<uint, List<nint>> windowsByPid = new Dictionary<uint, List<nint>>();
		Win32.EnumWindowsProc collect = (nint hwnd, nint _) =>
		{
			Win32.GetWindowThreadProcessId(hwnd, out uint pid);
			if (pid != 0 && pid != ownPid && !capturedPids.Contains(pid))
			{
				if (!windowsByPid.TryGetValue(pid, out List<nint> list))
				{
					list = (windowsByPid[pid] = new List<nint>());
				}
				list.Add(hwnd);
			}
			return true;
		};
		Win32.EnumWindows(collect, 0);
		nint msgOnly = 0;
		while ((msgOnly = Win32.FindWindowEx((nint)(-3), msgOnly, null, null)) != 0)
		{
			collect(msgOnly, 0);
		}
		HashSet<string> confirmed = new HashSet<string>();
		List<(string Key, nint Window, uint Id, string Tip, ImageSource? Image)> found = new List<(string, nint, uint, string, ImageSource?)>();
		foreach (var (pid, windows) in windowsByPid)
		{
			if (!paths.TryGetValue(pid, out string? path))
			{
				path = (paths[pid] = Win32.ProcessPath(pid));
			}
			string? file = (path == null) ? ProcessFile(pid) : null;
			foreach (KnownIcon icon in known)
			{
				bool samePath = path != null && string.Equals(icon.Exe, path, StringComparison.OrdinalIgnoreCase);
				// Processes running as SYSTEM (like NVIDIA's display container) hide their path, so fall back to the file name.
				bool sameName = file != null && string.Equals(Path.GetFileName(icon.Exe), file, StringComparison.OrdinalIgnoreCase);
				if (!samePath && !sameName)
				{
					continue;
				}
				foreach (nint window in windows)
				{
					if (!IsLive(window, icon))
					{
						continue;
					}
					string key = (icon.Guid != Guid.Empty) ? ("g" + icon.Guid.ToString("N")) : $"{window:X}:{icon.Uid}";
					confirmed.Add(key);
					if (!existingDiscovered.Contains(key))
					{
						found.Add((key, window, icon.Uid, icon.Tip, Snapshot(icon.SubKey)));
					}
					break;
				}
			}
		}
		return new DiscoverResult(found, confirmed, paths);
	}

	private static void ApplyDiscover()
	{
		DiscoverResult? res = _pendingDiscover;
		_pendingDiscover = null;
		if (res == null)
		{
			return;
		}
		DiscoverPaths.Clear();
		foreach (KeyValuePair<uint, string?> kv in res.Paths)
		{
			DiscoverPaths[kv.Key] = kv.Value;
		}
		bool changed = false;
		foreach (var item in res.Found)
		{
			if (!Entries.ContainsKey(item.Key))
			{
				Entries[item.Key] = new Entry
				{
					Key = item.Key,
					Window = item.Window,
					Id = item.Id,
					Tip = item.Tip,
					Image = item.Image,
					Discovered = true,
					Order = ++_order
				};
				changed = true;
			}
		}
		foreach (string key in Entries.Where((KeyValuePair<string, Entry> e) => e.Value.Discovered && !res.Confirmed.Contains(e.Key)).Select((KeyValuePair<string, Entry> e) => e.Key).ToList())
		{
			Entries.Remove(key);
			changed = true;
		}
		if (changed)
		{
			Publish();
		}
	}

	private static string? ProcessFile(uint pid)
	{
		try
		{
			using Process process = Process.GetProcessById((int)pid);
			return process.ProcessName + ".exe";
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static bool IsLive(nint window, KnownIcon icon)
	{
		NotifyIconIdentifier id = new NotifyIconIdentifier
		{
			Size = Marshal.SizeOf<NotifyIconIdentifier>(),
			Window = window,
			Id = icon.Uid,
			Guid = icon.Guid
		};
		return Shell_NotifyIconGetRect(ref id, out Win32.Rect _) == 0;
	}

	private const string NotifyIconSettings = "Control Panel\\NotifyIconSettings";

	private static List<KnownIcon> ReadKnownIcons()
	{
		List<KnownIcon> list = new List<KnownIcon>();
		using Microsoft.Win32.RegistryKey root = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(NotifyIconSettings);
		if (root == null)
		{
			return list;
		}
		foreach (string name in root.GetSubKeyNames())
		{
			try
			{
				using Microsoft.Win32.RegistryKey key = root.OpenSubKey(name);
				string exe = ResolveKnownFolder(key?.GetValue("ExecutablePath") as string);
				if (exe == null)
				{
					continue;
				}
				uint uid = (key.GetValue("UID") is int u) ? (uint)u : 0u;
				Guid.TryParse(key.GetValue("IconGuid") as string, out Guid guid);
				list.Add(new KnownIcon(exe, uid, guid, (key.GetValue("InitialTooltip") as string) ?? "", name));
			}
			catch (Exception)
			{
			}
		}
		return list;
	}

	private static string? ResolveKnownFolder(string? path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return null;
		}
		if (!path.StartsWith('{'))
		{
			return path;
		}
		int close = path.IndexOf('}');
		if (close < 0 || !Guid.TryParse(path.Substring(0, close + 1), out Guid folder) || SHGetKnownFolderPath(in folder, 0u, 0, out nint buffer) != 0)
		{
			return null;
		}
		try
		{
			return Path.Combine(Marshal.PtrToStringUni(buffer) ?? "", path.Substring(close + 1).TrimStart('\\'));
		}
		finally
		{
			Marshal.FreeCoTaskMem(buffer);
		}
	}

	private static ImageSource? Snapshot(string subKey)
	{
		try
		{
			using Microsoft.Win32.RegistryKey key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(NotifyIconSettings + "\\" + subKey);
			if (!(key?.GetValue("IconSnapshot") is byte[] { Length: > 0 } png))
			{
				return null;
			}
			using MemoryStream stream = new MemoryStream(png);
			BitmapFrame frame = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
			frame.Freeze();
			return frame;
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static int Score(Entry e)
	{
		int score = 0;
		if (!e.Hidden)
		{
			score += 4;
		}
		if (e.Image != null)
		{
			score += 2;
		}
		if (!string.IsNullOrEmpty(e.Tip))
		{
			score += 1;
		}
		return score;
	}

	private static void Publish()
	{
		List<Entry> ordered = (from e in Entries.Values
			where e.Window != 0
			orderby e.Hidden, e.Order
			select e).ToList();
		// Apps like Task Manager re-register tray icons with fresh (negative-looking) IDs on every
		// "TaskbarCreated" broadcast. Multiple registrations can pile up for a single tray window, so
		// merge them back into one icon per tray window / owning process.
		Dictionary<(nint Window, uint Pid), Entry> merged = new Dictionary<(nint, uint), Entry>();
		foreach (Entry entry in ordered)
		{
			Win32.GetWindowThreadProcessId(entry.Window, out uint pid);
			(nint, uint) key = (entry.Window, pid);
			if (merged.TryGetValue(key, out Entry existing))
			{
				if (Score(entry) > Score(existing))
				{
					merged[key] = entry;
				}
			}
			else
			{
				merged[key] = entry;
			}
		}
		List<Entry> surviving = merged.Values.OrderBy((Entry e) => e.Hidden).ThenBy((Entry e) => e.Order).ToList();
		_latest = (from e in surviving
			select new TrayIcon(e.Key, e.Window, e.Id, e.Callback, e.Version, e.Tip, e.Image)).ToList();
		if (Environment.GetEnvironmentVariable("TABBY_TRAY_DUMP") == "1")
		{
			try
			{
				StringBuilder sb = new StringBuilder();
				foreach (Entry e in Entries.Values)
				{
					Win32.GetWindowThreadProcessId(e.Window, out uint pid);
					sb.AppendLine($"{e.Key} | win=0x{e.Window:X} pid={pid} exe={Win32.ProcessPath(pid)} id={e.Id} msg={e.Message} flags=0x{e.Flags:X} ver={e.Version} hidden={e.Hidden} img={e.Image?.Width}x{e.Image?.Height} tip={e.Tip}");
				}
				File.WriteAllText(Path.Combine(Path.GetTempPath(), "tabby-tray-dump.txt"), sb.ToString());
			}
			catch (Exception ex)
			{
				App.Log(ex);
			}
		}
		if (Interlocked.Exchange(ref _publishQueued, 1) != 1)
		{
			_ui?.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
			{
				Interlocked.Exchange(ref _publishQueued, 0);
				Icons = _latest ?? Array.Empty<TrayIcon>();
				Changed?.Invoke();
			}));
		}
	}

	public static void Send(TrayIcon icon, Press press)
	{
		if (icon.CallbackMessage == 0 || !Win32.IsWindow(icon.Window))
		{
			return;
		}
		Win32.GetWindowThreadProcessId(icon.Window, out var pid);
		if (press != Press.Hover)
		{
			AllowSetForegroundWindow(pid);
		}
		Win32.GetCursorPos(out var point);
		int[] array = press switch
		{
			Press.Right => (icon.Version < 4) ? new int[2] { 516, 517 } : new int[3] { 516, 517, 123 }, 
			Press.Double => new int[2] { 515, 514 }, 
			Press.Hover => new int[1] { 512 }, 
			_ => (icon.Version < 4) ? new int[2] { 513, 514 } : new int[3] { 513, 514, 1024 }, 
		};
		foreach (int num in array)
		{
			if (icon.Version >= 4)
			{
				Win32.PostMessage(icon.Window, (int)icon.CallbackMessage, Pair(point.X, point.Y), Pair(num, (int)icon.Id));
			}
			else
			{
				Win32.PostMessage(icon.Window, (int)icon.CallbackMessage, (nint)icon.Id, num);
			}
		}
	}

	private static nint Pair(int low, int high)
	{
		return ((ushort)high << 16) | (ushort)low;
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern ushort RegisterClass(ref WndClass c);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint CreateWindowEx(int ex, string cls, string title, int style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);

	[DllImport("user32.dll")]
	private static extern nint DefWindowProc(nint hwnd, uint msg, nint w, nint l);

	[DllImport("user32.dll")]
	private static extern bool DestroyWindow(nint hwnd);

	[DllImport("user32.dll")]
	private static extern void PostQuitMessage(int code);

	[DllImport("user32.dll")]
	private static extern int GetMessage(out Msg msg, nint hwnd, uint min, uint max);

	[DllImport("user32.dll")]
	private static extern bool TranslateMessage(ref Msg msg);

	[DllImport("user32.dll")]
	private static extern nint DispatchMessage(ref Msg msg);

	[DllImport("user32.dll")]
	private static extern bool PostMessage(nint hwnd, uint msg, nint w, nint l);

	[DllImport("user32.dll")]
	private static extern nint SetTimer(nint hwnd, nint id, uint ms, nint proc);

	[DllImport("user32.dll")]
	private static extern bool KillTimer(nint hwnd, nint id);

	[DllImport("shell32.dll")]
	private static extern int Shell_NotifyIconGetRect(ref NotifyIconIdentifier id, out Win32.Rect rect);

	[DllImport("shell32.dll")]
	private static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);

	[DllImport("user32.dll")]
	private static extern bool ChangeWindowMessageFilterEx(nint hwnd, uint message, uint action, nint changeFilterStruct);

	[DllImport("user32.dll", CharSet = CharSet.Unicode)]
	private static extern uint RegisterWindowMessage(string name);

	[DllImport("user32.dll")]
	private static extern bool SendNotifyMessage(nint hwnd, uint msg, nint w, nint l);

	[DllImport("user32.dll")]
	private static extern bool AllowSetForegroundWindow(uint pid);

	[DllImport("user32.dll")]
	private static extern nint CopyIcon(nint icon);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandle(string? name);
}
