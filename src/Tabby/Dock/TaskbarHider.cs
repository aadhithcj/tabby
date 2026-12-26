using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;

namespace Tabby.Dock;

internal static class TaskbarHider
{
	private struct Msg
	{
		public nint Hwnd;

		public uint Message;

		public nint W;

		public nint L;

		public uint Time;

		public int X;

		public int Y;
	}

	private static Thread? _thread;

	private static uint _threadId;

	private static Win32.WinEventProc? _onShow;

	private static readonly object _gate = new object();

	private static HashSet<nint> _allowed = new HashSet<nint>();

	private static readonly object _askGate = new object();

	private static readonly Queue<Action> _askQueue = new Queue<Action>();

	private static Thread? _askThread;

	public static bool IsHidden => _thread != null;

	private static void EnqueueAsk(Action job)
	{
		lock (_askGate)
		{
			_askQueue.Enqueue(job);
			if (_askThread == null)
			{
				_askThread = new Thread(AskLoop)
				{
					IsBackground = true,
					Name = "Tabby taskbar ask"
				};
				_askThread.Start();
			}
			Monitor.PulseAll(_askGate);
		}
	}

	private static void AskLoop()
	{
		while (true)
		{
			Action job;
			lock (_askGate)
			{
				while (_askQueue.Count == 0)
				{
					Monitor.Wait(_askGate);
				}
				job = _askQueue.Dequeue();
			}
			try
			{
				job();
			}
			catch (Exception)
			{
			}
		}
	}

	private static void DrainAsk(TimeSpan timeout)
	{
		using ManualResetEventSlim done = new ManualResetEventSlim(initialState: false);
		EnqueueAsk(done.Set);
		long deadline = Environment.TickCount64 + (long)timeout.TotalMilliseconds;
		while (!done.Wait(5))
		{
			if (Environment.TickCount64 >= deadline)
			{
				break;
			}
			// Pump sent messages so Explorer cannot deadlock waiting on our window during shutdown.
			PeekMessage(out _, 0, 0u, 0u, 4194304u);
		}
	}

	public static void AllowOn(IReadOnlyCollection<nint> monitors)
	{
		lock (_gate)
		{
			if (_allowed.SetEquals(monitors))
			{
				return;
			}
			_allowed = monitors.ToHashSet();
		}
		if (_thread == null)
		{
			return;
		}
		foreach (nint item in Trays())
		{
			if (Allowed(item))
			{
				if (!Win32.IsWindowVisible(item))
				{
					Win32.ShowWindow(item, 8);
				}
			}
			else if (Win32.IsWindowVisible(item))
			{
				Win32.ShowWindow(item, 0);
			}
		}
	}

	private static bool Allowed(nint tray)
	{
		lock (_gate)
		{
			return _allowed.Count > 0 && Win32.ClassName(tray) == "Shell_SecondaryTrayWnd" && _allowed.Contains(Win32.MonitorFromWindow(tray, 2u));
		}
	}

	public static void Hide(DockSettings settings)
	{
		if (_thread != null)
		{
			return;
		}
		HideAll();
		_thread = new Thread(Watch)
		{
			IsBackground = true,
			Name = "Tabby taskbar guard"
		};
		_thread.Start();
		bool needsSave = !settings.TaskbarRestoreState.HasValue;
		EnqueueAsk(() =>
		{
			nint num = Win32.ExplorerTray();
			if (num == 0)
			{
				return;
			}
			uint state = GetState(num);
			if (needsSave)
			{
				Application.Current?.Dispatcher.BeginInvoke((Action)(() =>
				{
					if (!settings.TaskbarRestoreState.HasValue)
					{
						settings.TaskbarRestoreState = state;
						settings.Save();
					}
				}));
			}
			if ((state & 1) == 0)
			{
				SetState(num, 1u);
			}
		});
	}

	public static void Reapply()
	{
		if (_thread != null)
		{
			HideAll();
			EnqueueAsk(() =>
			{
				nint num = Win32.ExplorerTray();
				if (num != 0)
				{
					SetState(num, 1u);
				}
			});
		}
	}

	public static void Restore(DockSettings settings)
	{
		if (_thread != null)
		{
			PostThreadMessage(_threadId, 18u, 0, 0);
			_thread.Join(500);
			_thread = null;
		}
		DrainAsk(TimeSpan.FromMilliseconds(1500));
		nint num = Win32.ExplorerTray();
		if (settings.HideWindowsTaskbar)
		{
			if (num != 0)
			{
				SetState(num, 1u);
			}
			{
				foreach (nint item in Trays())
				{
					Win32.ShowWindow(item, 5);
				}
				return;
			}
		}
		uint? taskbarRestoreState = settings.TaskbarRestoreState;
		if (taskbarRestoreState.HasValue)
		{
			uint valueOrDefault = taskbarRestoreState.GetValueOrDefault();
			if (num != 0)
			{
				SetState(num, valueOrDefault);
			}
		}
		foreach (nint item2 in Trays())
		{
			Win32.ShowWindow(item2, 5);
		}
		settings.TaskbarRestoreState = null;
		settings.Save();
	}

	private static void Watch()
	{
		_threadId = GetCurrentThreadId();
		_onShow = OnShow;
		nint num = Win32.SetWinEventHook(32770u, 32770u, 0, _onShow, 0u, 0u, 2u);
		HideAll();
		Msg msg;
		while (GetMessage(out msg, 0, 0u, 0u) > 0)
		{
			TranslateMessage(ref msg);
			DispatchMessage(ref msg);
		}
		if (num != 0)
		{
			Win32.UnhookWinEvent(num);
		}
	}

	private static void OnShow(nint hook, uint type, nint window, int idObject, int idChild, uint thread, uint time)
	{
		if (idObject == 0 && window != 0)
		{
			string text = Win32.ClassName(window);
			bool flag = ((text == "Shell_TrayWnd" || text == "Shell_SecondaryTrayWnd") ? true : false);
			if (flag && !Allowed(window))
			{
				Win32.ShowWindow(window, 0);
			}
		}
	}

	private static void HideAll()
	{
		foreach (nint item in Trays())
		{
			if (Win32.IsWindowVisible(item) && !Allowed(item))
			{
				Win32.ShowWindow(item, 0);
			}
		}
	}

	private static IEnumerable<nint> Trays()
	{
		nint num = Win32.ExplorerTray();
		if (num != 0)
		{
			yield return num;
		}
		nint next = 0;
		while (true)
		{
			nint num2;
			next = (num2 = Win32.FindWindowEx(0, next, "Shell_SecondaryTrayWnd", null));
			if (num2 != 0)
			{
				yield return next;
				continue;
			}
			break;
		}
	}

	private static uint GetState(nint tray)
	{
		AppBar.AppBarData data = new AppBar.AppBarData
		{
			Size = (uint)Marshal.SizeOf<AppBar.AppBarData>(),
			Hwnd = tray
		};
		return (uint)AppBar.SHAppBarMessage(4u, ref data);
	}

	private static void SetState(nint tray, uint state)
	{
		AppBar.AppBarData data = new AppBar.AppBarData
		{
			Size = (uint)Marshal.SizeOf<AppBar.AppBarData>(),
			Hwnd = tray,
			Param = (nint)state
		};
		AppBar.SHAppBarMessage(10u, ref data);
	}

	[DllImport("user32.dll")]
	private static extern int GetMessage(out Msg msg, nint hwnd, uint min, uint max);

	[DllImport("user32.dll")]
	private static extern bool PeekMessage(out Msg msg, nint hwnd, uint min, uint max, uint remove);

	[DllImport("user32.dll")]
	private static extern bool TranslateMessage(ref Msg msg);

	[DllImport("user32.dll")]
	private static extern nint DispatchMessage(ref Msg msg);

	[DllImport("user32.dll")]
	private static extern bool PostThreadMessage(uint thread, uint msg, nint w, nint l);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();
}
