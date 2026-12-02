using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;

namespace Tabby.Dock;

internal sealed class RenderGuard
{
	private enum Stage
	{
		Healthy,
		Repainted,
		NewSurface,
		Software,
		TryingHardware
	}

	private static readonly int PresentFailed;

	private static readonly int DisplaysChanged;

	private const int WmPowerBroadcast = 536;

	private const int WmSessionChange = 689;

	private const int ResumeAutomatic = 18;

	private const int ConsoleConnect = 1;

	private const int RemoteConnect = 3;

	private const int SessionUnlock = 8;

	private const long LastResortGap = 900000L;

	private static readonly bool ForceSoftware;

	private static long _lastResortAt;

	private static readonly List<RenderGuard> Guards;

	private static readonly DispatcherTimer Probe;

	private readonly Window _window;

	private readonly string _name;

	private readonly Func<bool> _onScreen;

	private readonly bool _allowSoftware;

	private readonly Action? _lastResort;

	private readonly Func<string>? _context;

	private readonly DispatcherTimer _timer = new DispatcherTimer(DispatcherPriority.Background);

	private nint _hwnd;

	private HwndTarget? _target;

	private Stage _stage;

	private long _failedAt = -1L;

	private long _stageAt;

	private int _failures;

	private int _staleSeen;

	private TimeSpan _hardwareAgain = TimeSpan.FromMinutes(1L);

	private byte[]? _lastPicture;

	public string State
	{
		get
		{
			if (_failures <= 0)
			{
				return _stage.ToString();
			}
			return $"{_stage}, {_failures} failed frames";
		}
	}

	static RenderGuard()
	{
		PresentFailed = Win32.RegisterWindowMessage("NeedsRePresentOnWake");
		DisplaysChanged = Win32.RegisterWindowMessage("DisplayDevicesAvailabilityChanged");
		ForceSoftware = Environment.GetEnvironmentVariable("TABBY_RENDER") == "software";
		_lastResortAt = LastResortFromParent();
		Guards = new List<RenderGuard>();
		Probe = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromSeconds(30L)
		};
		Probe.Tick += (object? _, EventArgs _) =>
		{
			foreach (RenderGuard item in Guards.ToList())
			{
				item.Poke();
			}
		};
		Probe.Start();
	}

	private RenderGuard(Window window, string name, Func<bool> onScreen, bool allowSoftware, Action? lastResort, Func<string>? context)
	{
		_window = window;
		_name = name;
		_onScreen = onScreen;
		_allowSoftware = allowSoftware;
		_lastResort = lastResort;
		_context = context;
		_timer.Tick += (object? _, EventArgs _) =>
		{
			_timer.Stop();
			Step();
		};
	}

	public static RenderGuard Attach(Window window, string name, Func<bool>? onScreen = null, bool allowSoftware = true, Action? lastResort = null, Func<string>? context = null)
	{
		RenderGuard guard = new RenderGuard(window, name, onScreen ?? ((Func<bool>)(() => window.IsVisible)), allowSoftware, lastResort, context);
		guard._hwnd = new WindowInteropHelper(window).Handle;
		HwndSource hwndSource = HwndSource.FromHwnd(guard._hwnd);
		if (hwndSource != null)
		{
			guard._target = hwndSource.CompositionTarget;
			hwndSource.AddHook(guard.Hook);
		}
		if (ForceSoftware)
		{
			HwndTarget target = guard._target;
			if (target != null)
			{
				target.RenderMode = RenderMode.SoftwareOnly;
				guard._stage = Stage.Software;
			}
		}
		window.Closed += (object? _, EventArgs _) =>
		{
			guard._timer.Stop();
			guard._hwnd = 0;
			guard._target = null;
			Guards.Remove(guard);
		};
		Guards.Add(guard);
		return guard;
	}

	private nint Hook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		if (msg == PresentFailed)
		{
			Failed("a frame didn't reach the screen");
		}
		else if (msg == DisplaysChanged && wParam != 0)
		{
			HardwareSoon("screens available again");
		}
		else
		{
			bool flag = msg == 689;
			if (flag)
			{
				int num = (int)wParam;
				bool flag2 = ((num == 1 || num == 3 || num == 8) ? true : false);
				flag = flag2;
			}
			if (flag)
			{
				HardwareSoon("session back");
			}
			else if (msg == 536 && (int)wParam == 18)
			{
				HardwareSoon("resumed");
			}
		}
		return 0;
	}

	public void Failed(string why, bool seen = false)
	{
		if (_hwnd == 0)
		{
			return;
		}
		_failedAt = Environment.TickCount64;
		if (_failures++ == 0)
		{
			Note(why + ((_context == null) ? "" : (" · " + Safe(_context))));
		}
		switch (_stage)
		{
		case Stage.Healthy:
			if (!_timer.IsEnabled)
			{
				Schedule(250.0);
			}
			break;
		case Stage.TryingHardware:
			Schedule(0.0);
			break;
		case Stage.Software:
			if (seen)
			{
				LastResort();
			}
			break;
		case Stage.Repainted:
		case Stage.NewSurface:
			break;
		}
	}

	public void Repaint()
	{
		if (_hwnd != 0)
		{
			Win32.InvalidateRect(_hwnd, 0, erase: false);
		}
	}

	public void NewSurface()
	{
		HwndTarget target = _target;
		if (target == null)
		{
			return;
		}
		if (_stage == Stage.Software)
		{
			HardwareSoon("screens changed");
			return;
		}
		target.RenderMode = RenderMode.SoftwareOnly;
		_window.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
		{
			if (_target != null && _stage != Stage.Software && !ForceSoftware)
			{
				target.RenderMode = RenderMode.Default;
				Repaint();
			}
		}));
	}

	public void HardwareSoon(string why)
	{
		if (_stage == Stage.Software && !ForceSoftware)
		{
			Note(why);
			_hardwareAgain = TimeSpan.FromMinutes(1L);
			Schedule(1000.0);
		}
		else if (_stage == Stage.Healthy)
		{
			Repaint();
		}
	}

	public void CheckPicture(FrameworkElement part)
	{
		if (_hwnd == 0 || !_onScreen())
		{
			return;
		}
		Motion.AfterFrames(4, () =>
		{
			if (_hwnd != 0 && _onScreen() && part.IsVisible && PresentationSource.FromVisual(part) != null)
			{
				byte[] array = Grab(part);
				if (array != null)
				{
					byte[] lastPicture = _lastPicture;
					bool num = lastPicture != null && ((ReadOnlySpan<byte>)lastPicture.AsSpan()).SequenceEqual((ReadOnlySpan<byte>)array);
					_lastPicture = array;
					if (!num)
					{
						_staleSeen = 0;
					}
					else if (++_staleSeen >= ((_stage != Stage.Software) ? 1 : 2))
					{
						Failed("the screen still shows the old minute", seen: true);
					}
				}
			}
		}, 200);
	}

	private void Step()
	{
		if (_hwnd == 0 || _target == null)
		{
			return;
		}
		if (!_onScreen())
		{
			Stage stage = _stage;
			if ((uint)(stage - 1) <= 1u)
			{
				_stage = Stage.Healthy;
				_failures = 0;
			}
			return;
		}
		bool flag = _failedAt >= _stageAt;
		switch (_stage)
		{
		case Stage.Healthy:
			Repaint();
			Enter(Stage.Repainted, "repainting");
			Schedule(1500.0);
			break;
		case Stage.Repainted:
			if (!flag)
			{
				Healthy("the repaint showed");
				break;
			}
			NewSurface();
			Enter(Stage.NewSurface, "new drawing surface");
			Schedule(2000.0);
			break;
		case Stage.NewSurface:
			if (!flag)
			{
				Healthy("the new surface showed");
				break;
			}
			if (_allowSoftware)
			{
				Software();
				break;
			}
			LastResort();
			Enter(Stage.Healthy, "waiting for the next failure");
			_failures = 0;
			break;
		case Stage.Software:
			TryHardware();
			break;
		case Stage.TryingHardware:
			if (!flag)
			{
				Healthy("the graphics card shows it again");
				break;
			}
			_hardwareAgain = TimeSpan.FromTicks(Math.Min(_hardwareAgain.Ticks * 2, TimeSpan.FromMinutes(15L).Ticks));
			Software();
			break;
		}
	}

	private void Enter(Stage stage, string what)
	{
		_stage = stage;
		_stageAt = Environment.TickCount64 + 1;
		Note(what);
	}

	private void Healthy(string why)
	{
		Note(why);
		_stage = Stage.Healthy;
		_failures = 0;
		_hardwareAgain = TimeSpan.FromMinutes(1L);
	}

	private void Software()
	{
		if (_target != null)
		{
			_target.RenderMode = RenderMode.SoftwareOnly;
			Repaint();
			Enter(Stage.Software, $"drawing without the graphics card; trying it again in {_hardwareAgain.TotalMinutes:0} min");
			Schedule(_hardwareAgain);
		}
	}

	private void TryHardware()
	{
		if (_target != null && !ForceSoftware)
		{
			_target.RenderMode = RenderMode.Default;
			Repaint();
			Enter(Stage.TryingHardware, "trying the graphics card again");
			Schedule(2500.0);
		}
	}

	private void LastResort()
	{
		long tickCount = Environment.TickCount64;
		if (_lastResort == null)
		{
			Note("still not showing; nothing more to try");
		}
		else if (_lastResortAt >= 0 && tickCount - _lastResortAt < 900000)
		{
			Note("still not showing; reloaded lately, not again yet");
		}
		else if (Mouse.LeftButton != MouseButtonState.Pressed)
		{
			_lastResortAt = tickCount;
			Note("still not showing: reloading");
			_lastResort();
		}
	}

	private void Poke()
	{
		if (_hwnd != 0 && _stage == Stage.Healthy && _onScreen() && Win32.GetWindowRect(_hwnd, out var rect))
		{
			Win32.Rect rect2 = new Win32.Rect
			{
				Left = rect.Width / 2,
				Top = rect.Height - 2,
				Right = rect.Width / 2 + 1,
				Bottom = rect.Height - 1
			};
			Win32.InvalidateRect(_hwnd, ref rect2, erase: false);
		}
	}

	private byte[]? Grab(FrameworkElement part)
	{
		if (!Win32.GetWindowRect(_hwnd, out var rect))
		{
			return null;
		}
		Point point = part.PointToScreen(new Point(0.0, 0.0));
		Point point2 = part.PointToScreen(new Point(part.ActualWidth, part.ActualHeight));
		int num = (int)Math.Round(point.X) - rect.Left;
		int num2 = (int)Math.Round(point.Y) - rect.Top;
		int num3 = (int)Math.Round(point2.X - point.X);
		int num4 = (int)Math.Round(point2.Y - point.Y);
		if (num3 < 4 || num4 < 4 || num < 0 || num2 < 0 || num + num3 > rect.Width || num2 + num4 > rect.Height)
		{
			return null;
		}
		return Win32.CaptureWindow(_hwnd, rect.Width, rect.Height, num, num2, num3, num4);
	}

	private void Schedule(double ms)
	{
		Schedule(TimeSpan.FromMilliseconds(Math.Max(1.0, ms)));
	}

	private void Schedule(TimeSpan after)
	{
		_timer.Stop();
		_timer.Interval = after;
		_timer.Start();
	}

	private void Note(string what)
	{
		ScreensLog.Always(null, "render [" + _name + "] " + what);
	}

	private static string Safe(Func<string> f)
	{
		try
		{
			return f();
		}
		catch (Exception ex)
		{
			return ex.GetType().Name;
		}
	}

	private static long LastResortFromParent()
	{
		bool flag = Environment.GetEnvironmentVariable("TABBY_LAST_RESORT") == "1";
		Environment.SetEnvironmentVariable("TABBY_LAST_RESORT", null);
		if (!flag)
		{
			return -1L;
		}
		return Environment.TickCount64;
	}
}
