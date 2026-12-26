using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class WindowTracker : IDisposable
{
	private static readonly HashSet<string> SkipClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
	{
		"Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "TaskSwitcherWnd", "ForegroundStaging", "Shell_InputSwitchTopLevelWindow",
		"TaskListThumbnailWnd", "Windows.Internal.Shell.TabProxyWindow"
	};

	private static readonly HashSet<string> SkipProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ShellExperienceHost", "SearchHost", "StartMenuExperienceHost", "TextInputHost", "LockApp", "Widgets" };

	private readonly ConcurrentDictionary<uint, string?> _paths = new ConcurrentDictionary<uint, string>();

	private readonly Win32.WinEventProc _proc;

	private readonly List<nint> _hooks = new List<nint>();

	private readonly DispatcherTimer _debounce;

	private readonly DispatcherTimer _safety;

	private readonly uint _ownPid = (uint)Environment.ProcessId;

	private bool _busy;

	private bool _again;

	private static readonly object _expectGate = new object();

	private static long _expectUntil;

	private static nint _expectWasFg;

	private static string? _expectHint;

	private static HashSet<nint> _expectKnown = new HashSet<nint>();

	public static void ExpectFocus(string? targetOrExe = null)
	{
		HashSet<nint> snapshot = new HashSet<nint>();
		Win32.EnumWindows((nint hwnd, nint _) =>
		{
			if (Win32.IsWindowVisible(hwnd))
			{
				snapshot.Add(hwnd);
			}
			return true;
		}, 0);
		string? hint = null;
		if (!string.IsNullOrWhiteSpace(targetOrExe))
		{
			string? name = Path.GetFileNameWithoutExtension(targetOrExe);
			if (!string.IsNullOrWhiteSpace(name) && !targetOrExe.StartsWith("shell:", StringComparison.OrdinalIgnoreCase))
			{
				hint = name;
			}
		}
		lock (_expectGate)
		{
			_expectUntil = Environment.TickCount64 + 2600;
			_expectWasFg = Win32.GetForegroundWindow();
			_expectHint = hint;
			_expectKnown = snapshot;
		}
	}

	public static void NotifyShellEvent(nint hwnd, bool flashed)
	{
		if (hwnd == 0)
		{
			return;
		}
		long now = Environment.TickCount64;
		string? hint;
		nint wasFg;
		bool isNew;
		lock (_expectGate)
		{
			if (now > _expectUntil)
			{
				return;
			}
			hint = _expectHint;
			wasFg = _expectWasFg;
			isNew = !_expectKnown.Contains(hwnd);
		}
		if (!isNew && !flashed)
		{
			return;
		}
		if (!Win32.IsWindowVisible(hwnd) || Win32.IsCloaked(hwnd))
		{
			return;
		}
		Win32.GetWindowThreadProcessId(hwnd, out uint pid);
		if (pid == 0 || pid == (uint)Environment.ProcessId)
		{
			return;
		}
		if (!flashed && hint != null)
		{
			string? path = Win32.ProcessPath(pid);
			if (path != null && !string.Equals(Path.GetFileNameWithoutExtension(path), hint, StringComparison.OrdinalIgnoreCase))
			{
				return;
			}
		}
		nint curFg = Win32.GetForegroundWindow();
		Win32.GetWindowThreadProcessId(curFg, out uint curFgPid);
		if (curFg != 0 && curFg != wasFg && curFgPid != (uint)Environment.ProcessId && !flashed)
		{
			lock (_expectGate)
			{
				_expectUntil = 0;
			}
			return;
		}
		lock (_expectGate)
		{
			_expectUntil = 0;
		}
		Win32.Activate(hwnd);
	}

	public event Action<IReadOnlyList<WindowInfo>, nint>? Changed;

	public WindowTracker()
	{
		_proc = OnEvent;
		_debounce = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(45L)
		};
		_debounce.Tick += (object? _, EventArgs _) =>
		{
			_debounce.Stop();
			Refresh();
		};
		_safety = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(4L)
		};
		_safety.Tick += (object? _, EventArgs _) =>
		{
			Refresh();
		};
		Hook(3u, 3u);
		Hook(22u, 23u);
		Hook(32768u, 32771u);
		Hook(32780u, 32780u);
		Hook(32791u, 32792u);
		_safety.Start();
	}

	private void Hook(uint min, uint max)
	{
		nint num = Win32.SetWinEventHook(min, max, 0, _proc, 0u, 0u, 2u);
		if (num != 0)
		{
			_hooks.Add(num);
		}
	}

	private void OnEvent(nint hook, uint type, nint window, int idObject, int idChild, uint thread, uint time)
	{
		if (type == 3 || (idObject == 0 && idChild == 0))
		{
			_debounce.Stop();
			_debounce.Start();
		}
	}

	public async void Refresh()
	{
		if (_busy)
		{
			_again = true;
			return;
		}
		_busy = true;
		try
		{
			var (arg, arg2) = await Task.Run((Func<(IReadOnlyList<WindowInfo>, nint)>)Discover);
			CheckExpectedWindow(arg, arg2);
			Changed?.Invoke(arg, arg2);
		}
		catch (Exception)
		{
		}
		finally
		{
			_busy = false;
			if (_again)
			{
				_again = false;
				Refresh();
			}
		}
	}

	private void CheckExpectedWindow(IReadOnlyList<WindowInfo> list, nint fg)
	{
		long now = Environment.TickCount64;
		string? hint;
		nint wasFg;
		HashSet<nint> known;
		lock (_expectGate)
		{
			if (now > _expectUntil)
			{
				return;
			}
			hint = _expectHint;
			wasFg = _expectWasFg;
			known = _expectKnown;
		}
		Win32.GetWindowThreadProcessId(fg, out uint fgPid);
		if (fg != 0 && fg != wasFg && fgPid != _ownPid)
		{
			lock (_expectGate)
			{
				_expectUntil = 0;
			}
			return;
		}
		WindowInfo? hit = list.FirstOrDefault((WindowInfo w) =>
			!known.Contains(w.Handle) &&
			(hint == null || (w.Path != null && string.Equals(Path.GetFileNameWithoutExtension(w.Path), hint, StringComparison.OrdinalIgnoreCase))));
		if (hit != null && hit.Handle != fg)
		{
			lock (_expectGate)
			{
				_expectUntil = 0;
			}
			Win32.Activate(hit.Handle);
		}
	}

	private (IReadOnlyList<WindowInfo>, nint) Discover()
	{
		if (_paths.Count > 512)
		{
			_paths.Clear();
		}
		List<WindowInfo> result = new List<WindowInfo>(32);
		Win32.EnumWindows((nint hwnd, nint _) =>
		{
			if (!IsTaskWindow(hwnd, out uint pid, out string cls))
			{
				return true;
			}
			string text = Win32.Title(hwnd);
			if (text.Length == 0)
			{
				return true;
			}
			if (cls == "ApplicationFrameWindow")
			{
				uint? num = FindUwpProcess(hwnd, pid);
				if (num.HasValue)
				{
					uint valueOrDefault = num.GetValueOrDefault();
					pid = valueOrDefault;
				}
			}
			string orAdd = _paths.GetOrAdd(pid, Win32.ProcessPath);
			if (orAdd != null && SkipProcesses.Contains(Path.GetFileNameWithoutExtension(orAdd)))
			{
				return true;
			}
			result.Add(new WindowInfo(hwnd, text, orAdd, Win32.IsIconic(hwnd), Win32.MonitorFromWindow(hwnd, 2u), AppIds.Of(hwnd)));
			return true;
		}, 0);
		return (result, Win32.ForegroundRoot());
	}

	private bool IsTaskWindow(nint hwnd, out uint pid, out string cls)
	{
		pid = 0u;
		cls = "";
		if (!Win32.IsWindowVisible(hwnd) || Win32.IsCloaked(hwnd))
		{
			return false;
		}
		if (Win32.GetWindowThreadProcessId(hwnd, out pid) == 0 || pid == _ownPid || pid <= 4)
		{
			return false;
		}
		cls = Win32.ClassName(hwnd);
		if (cls.Length == 0 || SkipClasses.Contains(cls))
		{
			return false;
		}
		long num = Win32.GetWindowLongPtr(hwnd, -20);
		bool flag = (num & 0x40000) != 0;
		if (!flag && ((num & 0x80) != 0L || (num & 0x8000000) != 0L))
		{
			return false;
		}
		if (!flag && Win32.GetWindow(hwnd, 4u) != 0)
		{
			return false;
		}
		if (!Win32.IsIconic(hwnd) && Win32.GetWindowRect(hwnd, out var rect) && (rect.Width < 48 || rect.Height < 32))
		{
			return false;
		}
		return Win32.GetWindowTextLength(hwnd) > 0;
	}

	private static uint? FindUwpProcess(nint frame, uint framePid)
	{
		uint? found = null;
		Win32.EnumChildWindows(frame, (nint child, nint _) =>
		{
			Win32.GetWindowThreadProcessId(child, out var pid);
			if (pid != framePid)
			{
				found = pid;
				return false;
			}
			return true;
		}, 0);
		return found;
	}

	public void Dispose()
	{
		_debounce.Stop();
		_safety.Stop();
		foreach (nint hook in _hooks)
		{
			Win32.UnhookWinEvent(hook);
		}
		_hooks.Clear();
	}
}
