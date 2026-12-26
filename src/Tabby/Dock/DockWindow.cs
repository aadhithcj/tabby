using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class DockWindow : Window
{
	public static readonly List<DockWindow> All = new List<DockWindow>();

	public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(double), typeof(DockWindow), new PropertyMetadata(0.0, (DependencyObject d, DependencyPropertyChangedEventArgs _) =>
	{
		((DockWindow)d).UpdateShape();
	}));

	private DockLayout? _pared;

	private readonly AppBar _appBar = new AppBar();

	private nint _hwnd;

	private AppsIsland? _apps;

	private TogglesIsland? _toggles;

	private TodoIsland? _todo;

	private FitPanel? _fit;

	private GlassSurface _surface = new GlassSurface();

	private Grid? _root;

	private IReadOnlyList<WindowInfo> _allWindows = Array.Empty<WindowInfo>();

	private IReadOnlyList<WindowInfo> _windows = Array.Empty<WindowInfo>();

	private nint _foreground;

	private readonly List<IDisposable> _parts = new List<IDisposable>();

	private readonly List<(Border Island, string Id)> _islands = new List<(Border, string)>();

	private bool _compact;

	private double _wideRest = -1.0;

	private FrameworkElement? _content;

	private Win32.Rect _reserved;

	private Win32.Rect _reservedOn;

	private Win32.Rect _placed;

	private int _reservedHeight = -1;

	private int _barPx;

	private long _reservedAt;

	private bool _rebuildQueued;

	private bool _glassReady;

	private bool _filled;

	private bool _steppedBack;

	private bool _peeking;

	private double _builtScale;

	private Win32.Rect _pillArea;

	private Win32.Rect _barArea;

	private Win32.Rect _envelopeArea;

	private bool _fillMoving;

	private int _fillGen;

	private int _regionGen;

	private readonly DispatcherTimer _wallpaperCheck = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(20L)
	};

	private readonly DispatcherTimer _fillCheck = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(90L)
	};

	private readonly DispatcherTimer _safety = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(1500L)
	};

	private readonly DispatcherTimer _peekWatch = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(90L)
	};

	private string _wallKey = "";

	private int _wallJob;

	private static nint _fgHook;

	private static Win32.WinEventProc? _fgProc;

	private static nint _moveEndHook;

	private static Win32.WinEventProc? _moveEndProc;

	private static nint _moveHookThread;

	private static Win32.WinEventProc? _movedThreadProc;

	private static long _lastMoveHookAt;

	private static WindowTracker? _tracker;

	private static IReadOnlyList<WindowInfo> _lastWindows = Array.Empty<WindowInfo>();

	private static nint _lastForeground;

	private static HashSet<string>? _runningApps;

	private static readonly string[] StepAsideOrder = new string[10] { "gear", "weather", "focus", "media", "stats", "battery", "toggles", "todo", "tray", "water" };

	private readonly HashSet<string> _stepAside = new HashSet<string>();

	private double _stepAsideFor;

	private const int TodoHotkeyId = 2000;

	private int _shellHookMessage = -1;

	private int _taskbarCreated = -1;

	public static readonly string[] DefaultOrder = new string[11]
	{
		"media", "todo", "focus", "water", "stats", "battery", "tray", "toggles", "weather", "clock",
		"gear"
	};

	private BitmapSource? _lastWallpaper;

	private bool _reshapeQueued;

	private Win32.Rect? _region = new Win32.Rect
	{
		Left = -1
	};

	private static DispatcherTimer? _syncSoon;

	private DispatcherTimer? _reserveSoon;

	private int _reserveVersion;

	private DispatcherTimer? _refit;

	private int _refitRound;

	private readonly HashSet<nint> _fitted = new HashSet<nint>();

	private ShowDesktopCorner? _corner;

	private static readonly HashSet<string> NotApps = new HashSet<string> { "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "TaskListThumbnailWnd" };

	private static readonly HashSet<string> Overlays = new HashSet<string> { "CEF-OSC-WIDGET", "NVOpenGLPbuffer" };

	private bool _handedOver;

	public static DockWindow? Current { get; private set; }

	public static DockWindow? Building { get; private set; }

	public double Fill
	{
		get
		{
			return (double)GetValue(FillProperty);
		}
		set
		{
			SetValue(FillProperty, value);
		}
	}

	public DockSettings Settings { get; }

	public bool IsMain { get; }

	public string Device { get; private set; }

	internal Win32.Display Display { get; private set; }

	public string ScreenId
	{
		get
		{
			if (Display.Id.Length <= 0)
			{
				return Device;
			}
			return Display.Id;
		}
	}

	internal Win32.Rect Placed => _placed;

	internal IReadOnlyList<WindowInfo> AllWindows => _allWindows;

	internal RenderGuard? Guard { get; private set; }

	public IDockLayout L
	{
		get
		{
			if (IsMain)
			{
				return Settings;
			}
			ScreenDock valueOrDefault = Settings.Screens.GetValueOrDefault(ScreenId);
			string text = valueOrDefault?.Mode;
			if (!(text == "Minimal"))
			{
				if (text == "Custom" && valueOrDefault.Layout != null)
				{
					return valueOrDefault.Layout;
				}
				return Settings;
			}
			return _pared ?? (_pared = DockLayout.Pared(Settings));
		}
	}

	public string DockName
	{
		get
		{
			if (!IsMain)
			{
				return ScreenLabel(Display);
			}
			return "Main dock";
		}
	}

	public static bool Compacting { get; private set; }

	internal static IReadOnlyList<WindowInfo> OpenWindows => _lastWindows;

	private double Have => (double)Display.Bounds.Width / Math.Max(0.5, Display.Scale) * Metrics.WidthOf(L) - (double)((L.Layout == "Floating") ? 24 : 8);

	public bool SteppedBack => _steppedBack;

	public TogglesIsland? Toggles => _toggles;

	public int BarTopPx
	{
		get
		{
			double scale = Display.Scale;
			if (_placed.Height <= 0)
			{
				if (_barPx > 0)
				{
					return Display.Bounds.Bottom - _barPx;
				}
				return Display.Work.Bottom;
			}
			if (_filled || !L.Minimal)
			{
				return _placed.Bottom - _barPx;
			}
			using (Ui.UseScale(scale))
			{
				Metrics metrics = Metrics.For(L);
				return _placed.Top + AirPx(scale) + (int)Math.Round(Math.Max(0.0, metrics.Bar - metrics.Island) / 2.0 * scale);
			}
		}
	}

	public static DockWindow? Of(DependencyObject? e)
	{
		return ((e == null) ? null : (Window.GetWindow(e) as DockWindow)) ?? Building ?? Current;
	}

	public IDockLayout EditLayout()
	{
		if (IsMain)
		{
			return Settings;
		}
		ScreenDock valueOrDefault = Settings.Screens.GetValueOrDefault(ScreenId);
		bool flag = valueOrDefault == null;
		if (!flag)
		{
			string mode = valueOrDefault.Mode;
			bool flag2 = ((mode == "Minimal" || mode == "Custom") ? true : false);
			flag = !flag2;
		}
		if (flag)
		{
			return Settings;
		}
		if (valueOrDefault.Mode == "Custom" && valueOrDefault.Layout != null)
		{
			return valueOrDefault.Layout;
		}
		valueOrDefault.Layout = DockLayout.From(L);
		valueOrDefault.Mode = "Custom";
		_pared = null;
		return valueOrDefault.Layout;
	}

	internal static string ScreenLabel(Win32.Display d)
	{
		List<Win32.Display> source = Win32.Displays();
		Win32.Display primary = source.FirstOrDefault((Win32.Display x) => x.Primary) ?? d;
		string label = Model(d) + " · " + Side(d);
		List<Win32.Display> list = (from x in source
			where Model(x) + " · " + Side(x) == label
			orderby x.Bounds.Left, x.Bounds.Top
			select x).ToList();
		if (list.Count <= 1)
		{
			return label;
		}
		return $"{label} {list.FindIndex((Win32.Display x) => x.Id == d.Id) + 1}";
		static string Model(Win32.Display x)
		{
			if (x.Name.Length <= 0)
			{
				return "Screen";
			}
			return x.Name;
		}
		string Side(Win32.Display x)
		{
			if (x.Primary)
			{
				return "main";
			}
			double num = (double)(x.Bounds.Left + x.Bounds.Right) / 2.0 - (double)(primary.Bounds.Left + primary.Bounds.Right) / 2.0;
			double num2 = (double)(x.Bounds.Top + x.Bounds.Bottom) / 2.0 - (double)(primary.Bounds.Top + primary.Bounds.Bottom) / 2.0;
			if (!(Math.Abs(num) >= Math.Abs(num2)))
			{
				if (!(num2 < 0.0))
				{
					return "below";
				}
				return "above";
			}
			if (!(num < 0.0))
			{
				return "right";
			}
			return "left";
		}
	}

	internal DockWindow(DockSettings settings, Win32.Display display, bool main)
	{
		IsMain = main;
		if (main)
		{
			Current = this;
			All.Insert(0, this);
		}
		else
		{
			All.Add(this);
		}
		Settings = settings;
		Device = display.Device;
		Display = display;
		Title = (main ? "Tabby Dock" : ("Tabby Dock · " + ScreenLabel(display)));
		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		Background = Brushes.Transparent;
		FontFamily = Ui.Body;
		SetResourceReference(Control.FontWeightProperty, "UiWeight");
		UseLayoutRounding = true;
		Ui.SmoothText(this, clearType: false);
		if (main)
		{
			Ui.Scale = display.Scale;
		}
		double num = Math.Max(0.5, (double)Win32.GetDpiForSystem() / 96.0);
		Left = ((double)display.Bounds.Left + (double)display.Bounds.Width / 2.0) / num - 50.0;
		Top = ((double)display.Bounds.Top + (double)display.Bounds.Height / 2.0) / num - 20.0;
		Width = 100.0;
		Height = 40.0;
		SourceInitialized += OnSourceInitialized;
		Build();
	}

	private void OnSourceInitialized(object? sender, EventArgs e)
	{
		_hwnd = new WindowInteropHelper(this).Handle;
		Win32.AddExStyle(_hwnd, 134217856L, 0L);
		Win32.ExcludeFromPeek(_hwnd);
		HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
		Guard = RenderGuard.Attach(this, IsMain ? "main dock" : ("dock " + Device), () => IsVisible && (!_steppedBack || _peeking) && !_handedOver, allowSoftware: true, () =>
		{
			App.Reload(automatic: true);
		}, DescribeFront);
		Glass.Clear(this);
		_glassReady = true;
		Place(force: true);
		Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
		{
			if (_hwnd != 0 && _corner == null)
			{
				_corner = new ShowDesktopCorner(this);
				_corner.Show();
				_corner.Place(Display, _placed, _barPx);
			}
		}));
		if (_tracker == null)
		{
			_tracker = new WindowTracker();
			_tracker.Changed += (IReadOnlyList<WindowInfo> list, nint fg) =>
			{
				try
				{
					NoteRunning(list);
				}
				catch (Exception ex)
				{
					App.Log(ex);
				}
				OnTracker(list, fg);
			};
			_tracker.Refresh();
		}
		else
		{
			OnWindows(_lastWindows, _lastForeground);
		}
		Attention.Changed += PinChanged;
		if (IsMain)
		{
			Win32.AllowCopyData(_hwnd);
			_shellHookMessage = Win32.RegisterWindowMessage("SHELLHOOK");
			Win32.RegisterShellHookWindow(_hwnd);
			_taskbarCreated = Win32.RegisterWindowMessage("TaskbarCreated");
			if (!Win32.RegisterHotKey(_hwnd, 2000, 16387u, 84u))
			{
				App.Log(new InvalidOperationException("Ctrl+Alt+T is taken by another app; the to-do hotkey is off."));
			}
			if (!Win32.RegisterHotKey(_hwnd, 2001, 16387u, 79u))
			{
				App.Log(new InvalidOperationException("Ctrl+Alt+O is taken by another app; the screen OCR hotkey is off."));
			}
			if (!App.TryMode && AnyTray())
			{
				TrayHost.Start();
				TrayHost.SetBounds(_placed);
			}
		}
		if (_fgHook == 0)
		{
			_movedThreadProc = (nint _, uint _, nint window, int idObject, int idChild, uint _, uint _) =>
			{
				if (idObject != 0 || idChild != 0 || window == 0)
				{
					return;
				}
				long now = Environment.TickCount64;
				if (now - _lastMoveHookAt < 45 || Win32.GetAncestor(window, 2u) != window)
				{
					return;
				}
				_lastMoveHookAt = now;
				ScheduleFillCheck();
			};
			_fgProc = (nint _, uint _, nint fg, int idObject, int idChild, uint _, uint _) =>
			{
				if (idObject == 0 && idChild == 0)
				{
					FollowForegroundMoves(fg);
				}
			};
			_moveEndProc = (nint _, uint _, nint _, int idObject, int idChild, uint _, uint _) =>
			{
				if (idObject == 0 && idChild == 0)
				{
					ScheduleFillCheck();
				}
			};
			_fgHook = Win32.SetWinEventHook(3u, 3u, 0, _fgProc, 0u, 0u, 2u);
			_moveEndHook = Win32.SetWinEventHook(11u, 11u, 0, _moveEndProc, 0u, 0u, 2u);
			FollowForegroundMoves(Win32.GetForegroundWindow());
		}
		_fillCheck.Tick += (object? _, EventArgs _) =>
		{
			_fillCheck.Stop();
			CheckFill();
			CheckFullscreen();
		};
		_safety.Tick += (object? _, EventArgs _) =>
		{
			CheckFill();
			CheckFullscreen();
			_corner?.EnsureVisible(_steppedBack && !_peeking, Display, _placed, _barPx);
		};
		_safety.Start();
		_peekWatch.Tick += (object? _, EventArgs _) =>
		{
			UpdateFullscreenPeek();
		};
		_wallpaperCheck.Tick += (object? _, EventArgs _) =>
		{
			RefreshWallpaper();
		};
		_wallpaperCheck.Start();
	}

	private static void NoteRunning(IReadOnlyList<WindowInfo> list)
	{
		HashSet<string> hashSet = (from p in list.Select((WindowInfo w) => w.Path).OfType<string>()
			where !p.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase)
			select p).ToHashSet(StringComparer.OrdinalIgnoreCase);
		HashSet<string> runningApps = _runningApps;
		_runningApps = hashSet;
		DockWindow current = Current;
		if (current == null)
		{
			_runningApps = null;
			return;
		}
		bool flag = false;
		if (runningApps == null)
		{
			foreach (string item in hashSet)
			{
				if (!current.Settings.Usage.ContainsKey(item))
				{
					current.Settings.Touch(item, opened: true);
					flag = true;
				}
			}
			if (flag)
			{
				current.Settings.Save();
			}
			return;
		}
		foreach (string item2 in hashSet)
		{
			if (!runningApps.Contains(item2))
			{
				current.Settings.Touch(item2, opened: true);
				flag = true;
			}
		}
		foreach (string item3 in runningApps)
		{
			if (!hashSet.Contains(item3))
			{
				current.Settings.Touch(item3, opened: false);
				flag = true;
			}
		}
		if (flag)
		{
			current.Settings.Save();
		}
	}

	private static void OnTracker(IReadOnlyList<WindowInfo> list, nint fg)
	{
		_lastWindows = list;
		_lastForeground = fg;
		Attention.Prune(list, fg);
		foreach (DockWindow item in All.ToList())
		{
			item.OnWindows(list, fg);
		}
	}

	private void OnWindows(IReadOnlyList<WindowInfo> list, nint fg)
	{
		using (Ui.UseScale(Display.Scale))
		{
			_allWindows = list;
			_foreground = fg;
			_windows = Mine(list);
			_apps?.Update(_windows, fg);
			CheckRoom();
			CheckFill();
			CheckFullscreen();
		}
	}

	private IReadOnlyList<WindowInfo> Mine(IReadOnlyList<WindowInfo> list)
	{
		if (Settings.AppsOn == "All" || All.Count < 2)
		{
			return list;
		}
		if (Settings.AppsOn == "MainAll" && IsMain)
		{
			return list;
		}
		HashSet<nint> docked = All.Select((DockWindow d) => d.Display.Handle).ToHashSet();
		nint mine = Display.Handle;
		return list.Where((WindowInfo w) => w.Monitor == mine || (IsMain && !docked.Contains(w.Monitor))).ToList();
	}

	private static bool AnyTray()
	{
		return All.Any((DockWindow d) => d.L.ShowTray);
	}

	private (double Need, double Apps, double Have)? Room()
	{
		if (_content == null || _apps == null || Display.Bounds.Width <= 0)
		{
			return null;
		}
		_apps.Room = null;
		Size availableSize = new Size(double.PositiveInfinity, double.PositiveInfinity);
		_content.Measure(availableSize);
		_apps.Measure(availableSize);
		return (_content.DesiredSize.Width, _apps.DesiredSize.Width, Have);
	}

	private bool FitApps()
	{
		if (_apps != null && _content != null)
		{
			(double, double, double)? tuple = Room();
			if (tuple.HasValue)
			{
				(double, double, double) valueOrDefault = tuple.GetValueOrDefault();
				double num = valueOrDefault.Item1 - valueOrDefault.Item2;
				double num2 = valueOrDefault.Item3 - num;
				if (num2 >= _apps.FullWidth)
				{
					return false;
				}
				if (num2 >= _apps.MinRoom || _rebuildQueued)
				{
					_apps.Room = Math.Max(_apps.MinRoom, num2);
					Note(num2);
					return false;
				}
				bool flag = false;
				using (Ui.UseScale(Display.Scale))
				{
					double num3 = Metrics.For(L).Gap + (double)(L.Minimal ? 7 : 0);
					string[] stepAsideOrder = StepAsideOrder;
					foreach (string text in stepAsideOrder)
					{
						if (_stepAside.Contains(text))
						{
							continue;
						}
						Border border = IslandOf(text);
						if (border != null)
						{
							_stepAside.Add(text);
							flag = true;
							num2 += border.DesiredSize.Width + num3;
							if (num2 >= _apps.MinRoom)
							{
								break;
							}
						}
					}
					if (flag)
					{
						_stepAsideFor = _apps.FullWidth;
						ScreensLog.Note(this, "short of room: stepping aside " + string.Join(", ", _stepAside));
						return true;
					}
					_apps.Room = _apps.MinRoom;
					Note(num2);
					return false;
				}
			}
		}
		return false;
		void Note(double width)
		{
			ScreensLog.Note(this, $"short of room: apps get {width:0} of {_apps.FullWidth:0} DIPs");
		}
	}

	private void CheckRoom()
	{
		if (!(_wideRest < 0.0) && _apps != null && !_rebuildQueued)
		{
			double have = Have;
			double num = _wideRest + _apps.FullWidth;
			if (!_compact && num > have)
			{
				Rebuild();
			}
			else if (_compact && num < have - 40.0)
			{
				Rebuild();
			}
			else if (_compact && (FitApps() || (_stepAside.Count > 0 && _apps.FullWidth < _stepAsideFor - 1.5 * Metrics.For(L).AppButton)))
			{
				Rebuild();
			}
		}
	}

	public void SetTray(bool on)
	{
		if (on || AnyTray())
		{
			TrayHost.Start();
			DockWindow current = Current;
			if (current != null)
			{
				TrayHost.SetBounds(current._placed);
			}
		}
		else
		{
			TrayHost.Stop();
		}
		RebuildAll();
	}

	public void OpenTodo(FrameworkElement? anchor = null)
	{
		Flyout.Toggle("todo", (FrameworkElement)(anchor ?? _todo ?? ((object)_root) ?? ((object)this)), () => new TodoPanel());
	}

	public void ToggleLauncher(bool bypassCooldown = false)
	{
		bool fromFullscreen = false;
		if (_steppedBack && !(Flyout.Open is LauncherPanel))
		{
			SetFullscreenPeek(show: true);
			fromFullscreen = true;
		}
		Border item = _islands.FirstOrDefault(((Border Island, string Id) i) => i.Id == "logo").Island;
		FrameworkElement anchor = (FrameworkElement)((item?.Child as FrameworkElement) ?? item ?? ((object)_root) ?? ((object)this));
		Flyout.Toggle("launcher", anchor, () => new LauncherPanel(), bypassCooldown);
		if (fromFullscreen && !Flyout.IsOpenFor(this))
		{
			SetFullscreenPeek(show: false);
		}
	}

	internal void OnFlyoutClosed()
	{
		if (!_steppedBack || !_peeking)
		{
			return;
		}
		Dispatcher.BeginInvoke((Action)(() =>
		{
			if (_steppedBack && _peeking && !Flyout.IsOpenFor(this) && !PanelMenu.IsOpen && !PreviewWindow.Showing)
			{
				SetFullscreenPeek(show: false);
			}
		}));
	}

	public static DockWindow? OnActiveScreen()
	{
		nint monitor = 0;
		nint num = Win32.ForegroundRoot();
		if (num != 0 && Win32.IsWindowVisible(num) && !Win32.IsIconic(num))
		{
			Win32.GetWindowThreadProcessId(num, out var pid);
			bool flag;
			switch (Win32.ClassName(num))
			{
			case "Progman":
			case "WorkerW":
			case "Shell_TrayWnd":
			case "Shell_SecondaryTrayWnd":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			bool flag2 = flag;
			if (pid != Environment.ProcessId && !flag2)
			{
				monitor = Win32.MonitorFromWindow(num, 2u);
			}
		}
		if (monitor == 0 && Win32.GetCursorPos(out var point))
		{
			monitor = Win32.MonitorFromPoint(point, 2u);
		}
		return All.FirstOrDefault((DockWindow d) => d.Display.Handle == monitor) ?? Current;
	}

	public static void ToggleLauncherHere(bool fromWinKey = false)
	{
		if (Flyout.Open is LauncherPanel launcherPanel)
		{
			launcherPanel.Dismiss();
		}
		else
		{
			OnActiveScreen()?.ToggleLauncher(fromWinKey);
		}
	}

	public static void OpenTodoHere()
	{
		if (Flyout.Open is TodoPanel todoPanel)
		{
			todoPanel.Dismiss();
		}
		else
		{
			OnActiveScreen()?.OpenTodo();
		}
	}

	public static void OpenTrayHere()
	{
		if (Flyout.Open is TrayPanel trayPanel)
		{
			trayPanel.Dismiss();
			return;
		}
		DockWindow? target = OnActiveScreen();
		if (target == null)
		{
			return;
		}
		if (target._steppedBack)
		{
			target.SetFullscreenPeek(show: true);
		}
		FrameworkElement anchor = (FrameworkElement)(target._islands.FirstOrDefault(((Border Island, string Id) i) => i.Id == "tray").Island ?? (object)target._root ?? target);
		Flyout.Toggle("tray", anchor, () => new TrayPanel());
		if (Flyout.Open is TrayPanel opened)
		{
			opened.FocusFirst();
		}
		else if (target._steppedBack && !Flyout.IsOpenFor(target))
		{
			target.SetFullscreenPeek(show: false);
		}
	}

	public static void RebuildAll()
	{
		foreach (DockWindow item in All.ToList())
		{
			item.Rebuild();
		}
	}

	public static void PinChangedAll()
	{
		foreach (DockWindow item in All)
		{
			item.PinChanged();
		}
	}

	public static void RetintAll()
	{
		foreach (DockWindow item in All)
		{
			item.Retint();
		}
	}

	public static void RecolorAll()
	{
		foreach (DockWindow item in All)
		{
			item.Recolor();
		}
	}

	public static void SyncTogglesAll()
	{
		foreach (DockWindow item in All.ToList())
		{
			bool want = item.L.ShowToggles && !item._stepAside.Contains("toggles") && (item.Settings.Toggles.Count > 0 || item.Settings.TogglesMore.Count > 0);
			if ((item._toggles == null) == want)
			{
				item.Rebuild();
			}
			else
			{
				item._toggles?.Sync();
			}
		}
	}

	public void Rebuild()
	{
		if (_rebuildQueued)
		{
			return;
		}
		_rebuildQueued = true;
		Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
		{
			_rebuildQueued = false;
			Build();
			if (_hwnd != 0)
			{
				_wallKey = "";
				Place();
				using (Ui.UseScale(Display.Scale))
				{
					_apps?.Update(_windows, _foreground);
				}
				CheckFill();
			}
		}));
	}

	private void Build()
	{
		Build(compact: false);
	}

	private void Build(bool compact)
	{
		using (Ui.UseScale(Display.Scale))
		{
			foreach (IDisposable part in _parts)
			{
				part.Dispose();
			}
			_parts.Clear();
			_islands.Clear();
			if (!compact)
			{
				_stepAside.Clear();
			}
			_pared = null;
			DockSettings settings = Settings;
			IDockLayout l = L;
			Metrics metrics = Metrics.For(l);
			bool flag = l.Layout == "Floating";
			Building = this;
			Compacting = (_compact = compact);
			try
			{
				double reachLeft = ((!flag && l.AppAlign != "Grouped") ? (metrics.Pad + 4.0) : 0.0);
				IslandButton.Reach = 120.0;
				IslandButton.ReachUp = metrics.Pad + 2.0;
				TabbyIsland tabbyIsland = Register(new TabbyIsland(metrics, reachLeft, 120.0), "logo");
				_apps = Register(new AppsIsland(settings, metrics, 120.0, metrics.Pad + 2.0), "apps");
				_apps.Update(_windows, _foreground);
				Dictionary<string, FrameworkElement> byId = new Dictionary<string, FrameworkElement>();
				if (l.ShowMedia && Wants("media"))
				{
					byId["media"] = Register(new MediaIsland(settings, metrics), "media");
				}
				_todo = ((l.ShowTodo && Wants("todo")) ? Register(new TodoIsland(l, metrics), "todo") : null);
				if (_todo != null)
				{
					byId["todo"] = _todo;
				}
				if (l.ShowFocus && Wants("focus"))
				{
					byId["focus"] = Register(new FocusIsland(metrics), "focus");
				}
				if (l.ShowWater && Wants("water"))
				{
					byId["water"] = Register(new WaterIsland(settings, metrics, l.Minimal), "water");
				}
				if (l.ShowBattery && Wants("battery") && SystemState.Battery().HasBattery)
				{
					byId["battery"] = Register(new BatteryIsland(metrics), "battery");
				}
				if (l.ShowTray && Wants("tray"))
				{
					byId["tray"] = Register(new TrayIsland(metrics), "tray");
				}
				_toggles = null;
				if (l.ShowToggles && Wants("toggles") && (settings.Toggles.Count > 0 || settings.TogglesMore.Count > 0))
				{
					byId["toggles"] = (_toggles = Register(new TogglesIsland(settings, metrics), "toggles"));
				}
				if (l.ShowWeather && Wants("weather"))
				{
					byId["weather"] = Register(new WeatherIsland(settings, metrics), "weather");
				}
				if (l.ShowStats && Wants("stats"))
				{
					byId["stats"] = Register(new StatsIsland(metrics), "stats");
				}
				if (l.ShowClock)
				{
					byId["clock"] = Register(new ClockIsland(metrics), "clock");
				}
				if (l.ShowGear && Wants("gear"))
				{
					byId["gear"] = Register(new GearIsland(metrics), "gear");
				}
				List<FrameworkElement> list = (from id in WidgetOrder(l).Where(byId.ContainsKey)
					select byId[id]).ToList();
				if (IsMain)
				{
					list.Insert(0, new StatusChipIsland(metrics));
				}
				if (IsMain && Updater.ShowOnDock(settings))
				{
					list.Insert(0, new UpdateIsland(metrics));
				}
				foreach (FrameworkElement item2 in list)
				{
					if (item2 is IDisposable item)
					{
						_parts.Add(item);
					}
				}
				Grid root = (_root = new Grid
				{
					Background = Brushes.Transparent
				});
				_surface = new GlassSurface();
				root.Children.Add(_surface);
				_fit = null;
				if (flag || l.AppAlign == "Grouped")
				{
					FrameworkElement frameworkElement = tabbyIsland;
					FrameworkElement apps = _apps;
					List<FrameworkElement> list2 = list;
					int num = 0;
					FrameworkElement[] array = new FrameworkElement[2 + list2.Count];
					array[num] = frameworkElement;
					num++;
					array[num] = apps;
					num++;
					Span<FrameworkElement> span = CollectionsMarshal.AsSpan(list2);
					span.CopyTo(new Span<FrameworkElement>(array).Slice(num, span.Length));
					num += span.Length;
					StackPanel stackPanel = Strip(metrics, new _003C_003Ez__ReadOnlyArray<FrameworkElement>(array), l.Minimal);
					stackPanel.Margin = new Thickness(metrics.Pad + 1.0, 0.0, metrics.Pad + 1.0, 0.0);
					_fit = new FitPanel
					{
						Child = stackPanel
					};
					_fit.ContentWidthChanged += UpdateShape;
					root.Children.Add(_fit);
					_content = stackPanel;
				}
				else
				{
					Grid grid = new Grid
					{
						Margin = new Thickness(metrics.Pad + 2.0, 0.0, metrics.Pad + 2.0, 0.0)
					};
					grid.ColumnDefinitions.Add(new ColumnDefinition
					{
						Width = GridLength.Auto
					});
					grid.ColumnDefinitions.Add(new ColumnDefinition());
					grid.ColumnDefinitions.Add(new ColumnDefinition
					{
						Width = GridLength.Auto
					});
					tabbyIsland.VerticalAlignment = VerticalAlignment.Center;
					if (l.Minimal)
					{
						StackPanel stackPanel2 = new StackPanel
						{
							Orientation = Orientation.Horizontal,
							VerticalAlignment = VerticalAlignment.Center
						};
						stackPanel2.Children.Add(tabbyIsland);
						stackPanel2.Children.Add(Seam(metrics));
						grid.Children.Add(stackPanel2);
					}
					else
					{
						grid.Children.Add(tabbyIsland);
					}
					_apps.Margin = new Thickness(metrics.Gap, 0.0, metrics.Gap, 0.0);
					_apps.HorizontalAlignment = ((l.AppAlign == "Center") ? HorizontalAlignment.Center : HorizontalAlignment.Left);
					_apps.VerticalAlignment = VerticalAlignment.Center;
					Grid.SetColumn(_apps, 1);
					grid.Children.Add(_apps);
					StackPanel element = Strip(metrics, list, l.Minimal);
					Grid.SetColumn(element, 2);
					grid.Children.Add(element);
					root.Children.Add(grid);
					_content = grid;
					double share = Metrics.WidthOf(l);
					if (share < 1.0)
					{
						grid.HorizontalAlignment = HorizontalAlignment.Center;
						root.SizeChanged += (object _, SizeChangedEventArgs e) =>
						{
							grid.Width = Math.Max(0.0, e.NewSize.Width * share - grid.Margin.Left - grid.Margin.Right);
						};
					}
				}
				root.SizeChanged += (object _, SizeChangedEventArgs _) =>
				{
					UpdateShape();
				};
				root.MouseRightButtonUp += (object _, MouseButtonEventArgs e) =>
				{
					if (!e.Handled)
					{
						e.Handled = true;
						ShowDockMenu(root);
					}
				};
				Content = root;
			}
			finally
			{
				Building = null;
				Compacting = false;
			}
			if (!compact)
			{
				(double, double, double)? tuple = Room();
				if (tuple.HasValue)
				{
					(double, double, double) valueOrDefault = tuple.GetValueOrDefault();
					_wideRest = valueOrDefault.Item1 - valueOrDefault.Item2;
					if (valueOrDefault.Item1 > valueOrDefault.Item3)
					{
						Build(compact: true);
						return;
					}
				}
			}
			if (compact && FitApps())
			{
				Build(compact: true);
				return;
			}
			if (_lastWallpaper != null && settings.Blur)
			{
				_surface.SetWallpaper(_lastWallpaper, instant: true);
			}
			UpdateTextMode();
			_builtScale = Display.Scale;
			_region = new Win32.Rect
			{
				Left = -1
			};
			UpdateShape();
		}
		bool Wants(string id)
		{
			return !_stepAside.Contains(id);
		}
	}

	public static List<string> WidgetOrder(IDockLayout l)
	{
		List<string> list = l.WidgetOrder.Where(((IEnumerable<string>)DefaultOrder).Contains).Distinct().ToList();
		for (int i = 0; i < DefaultOrder.Length; i++)
		{
			if (!list.Contains(DefaultOrder[i]))
			{
				int num = -1;
				int num2 = i - 1;
				while (num2 >= 0 && num < 0)
				{
					num = list.IndexOf(DefaultOrder[num2]);
					num2--;
				}
				list.Insert(num + 1, DefaultOrder[i]);
			}
		}
		return list;
	}

	private static StackPanel Strip(Metrics m, IEnumerable<FrameworkElement> items, bool minimal = false)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		foreach (FrameworkElement item in items)
		{
			if (minimal && stackPanel.Children.Count > 0)
			{
				Border border = Seam(m);
				border.SetBinding(UIElement.VisibilityProperty, new Binding("Visibility")
				{
					Source = item
				});
				stackPanel.Children.Add(border);
			}
			if (!(item is StatusChipIsland))
			{
				item.Margin = new Thickness(((stackPanel.Children.Count == 0) | minimal) ? 0.0 : m.Gap, 0.0, 0.0, 0.0);
			}
			item.VerticalAlignment = VerticalAlignment.Center;
			stackPanel.Children.Add(item);
		}
		return stackPanel;
	}

	private static Border Seam(Metrics m)
	{
		return new Border
		{
			Width = 1.0,
			Height = Math.Round(m.Island * 0.5),
			Margin = new Thickness(m.Gap + 2.0, 0.0, m.Gap + 2.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		}.Res(Border.BackgroundProperty, "Seam");
	}

	private void UpdateShape()
	{
		if (_root == null)
		{
			return;
		}
		double actualWidth = _root.ActualWidth;
		double actualHeight = _root.ActualHeight;
		if (actualWidth <= 0.0 || actualHeight <= 0.0)
		{
			return;
		}
		IDockLayout l = L;
		using (Ui.UseScale(Display.Scale))
		{
			Metrics metrics = Metrics.For(l);
			if (l.Layout != "Floating" || _fit == null)
			{
				double num = Metrics.WidthOf(l);
				if (num >= 1.0)
				{
					_surface.SetShape(new Rect(0.0, 0.0, actualWidth, actualHeight), 0.0, 0.0);
					RequestRegion(null);
					return;
				}
				double num2 = Math.Round(actualWidth * num);
				Rect shape = new Rect((actualWidth - num2) / 2.0, 0.0, num2, actualHeight);
				_surface.SetShape(shape, metrics.Radius + metrics.Pad, 1.0);
				double num3 = ((_hwnd != 0 && Win32.GetWindowRect(_hwnd, out var rect) && rect.Width > 0) ? ((double)rect.Width / actualWidth) : VisualTreeHelper.GetDpi(this).DpiScaleX);
				RequestRegion(new Win32.Rect
				{
					Left = (int)Math.Floor(shape.Left * num3),
					Top = 0,
					Right = (int)Math.Ceiling(shape.Right * num3),
					Bottom = (int)Math.Ceiling(actualHeight * num3) + 2
				});
				return;
			}
			double num4 = Math.Clamp(Fill, 0.0, 1.0);
			double num5 = VisualTreeHelper.GetDpi(this).DpiScaleX;
			double num6 = num5;
			if (_hwnd != 0 && Win32.GetWindowRect(_hwnd, out var rect2) && rect2.Width > 0 && rect2.Height > 0)
			{
				num5 = (double)rect2.Width / actualWidth;
				num6 = (double)rect2.Height / actualHeight;
			}
			double num7 = Math.Min(actualHeight, (_barPx > 0) ? ((double)_barPx / num6) : metrics.Bar);
			double num8 = Math.Min(actualWidth, _fit.ContentWidth);
			double num9 = Math.Min(actualHeight, metrics.Bar);
			Rect rect3 = new Rect((actualWidth - num8) / 2.0, (actualHeight - num9) / 2.0, num8, num9);
			Rect rect4 = new Rect(0.0, actualHeight - num7, actualWidth, num7);
			double num10 = (rect4.Y + rect4.Height / 2.0 - (rect3.Y + rect3.Height / 2.0)) * num4;
			TranslateTransform translateTransform = _fit.RenderTransform as TranslateTransform;
			if (translateTransform == null)
			{
				translateTransform = (TranslateTransform)(_fit.RenderTransform = new TranslateTransform());
			}
			translateTransform.Y = Math.Round(num10 * num6) / num6;
			Rect shape2 = new Rect(rect3.X + (rect4.X - rect3.X) * num4, rect3.Y + (rect4.Y - rect3.Y) * num4, rect3.Width + (rect4.Width - rect3.Width) * num4, rect3.Height + (rect4.Height - rect3.Height) * num4);
			_surface.SetShape(shape2, (metrics.Radius + metrics.Pad) * (1.0 - num4), 1.0 - num4, _fillMoving);
			int bottom = (int)Math.Ceiling(actualHeight * num6) + 2;
			_pillArea = new Win32.Rect
			{
				Left = (int)Math.Floor(rect3.Left * num5),
				Top = (int)Math.Floor(rect3.Top * num6),
				Right = (int)Math.Ceiling(rect3.Right * num5),
				Bottom = bottom
			};
			_barArea = new Win32.Rect
			{
				Left = 0,
				Top = (int)Math.Floor(rect4.Top * num6),
				Right = (int)Math.Ceiling(actualWidth * num5),
				Bottom = bottom
			};
			_envelopeArea = new Win32.Rect
			{
				Left = 0,
				Top = Math.Min(_pillArea.Top, _barArea.Top),
				Right = _barArea.Right,
				Bottom = bottom
			};
			DockWindow dockWindow = this;
			Win32.Rect value;
			if (_fillMoving)
			{
				value = _envelopeArea;
			}
			else
			{
				value = ((num4 >= 0.999) ? _barArea : _pillArea);
			}
			dockWindow.RequestRegion(value);
		}
	}

	private void RequestRegion(Win32.Rect? want)
	{
		int gen = ++_regionGen;
		if (_hwnd == 0 || Nullable.Equals(want, _region))
		{
			return;
		}
		if (Grows(_region, want))
		{
			ScreensLog.Note(this, "region grows " + RegionText(_region) + " → " + RegionText(want));
			SetRegion(want);
			if (IsVisible && !_fillMoving)
			{
				RepaintAll();
			}
			return;
		}
		Motion.AfterFrames(3, () =>
		{
			if (gen == _regionGen && _hwnd != 0)
			{
				ScreensLog.Note(this, "region shrinks " + RegionText(_region) + " → " + RegionText(want));
				SetRegion(want);
			}
		});
	}

	private static string RegionText(Win32.Rect? r)
	{
		if (r.HasValue)
		{
			Win32.Rect valueOrDefault = r.GetValueOrDefault();
			if (valueOrDefault.Left >= 0)
			{
				return $"[{valueOrDefault.Left}..{valueOrDefault.Right} x {valueOrDefault.Top}..{valueOrDefault.Bottom}]";
			}
			return "unset";
		}
		return "whole";
	}

	private static bool Grows(Win32.Rect? now, Win32.Rect? want)
	{
		if (now.HasValue)
		{
			Win32.Rect valueOrDefault = now.GetValueOrDefault();
			if (valueOrDefault.Left < 0)
			{
				return true;
			}
			if (want.HasValue)
			{
				Win32.Rect valueOrDefault2 = want.GetValueOrDefault();
				if (valueOrDefault2.Left >= valueOrDefault.Left && valueOrDefault2.Top >= valueOrDefault.Top && valueOrDefault2.Right <= valueOrDefault.Right)
				{
					return valueOrDefault2.Bottom > valueOrDefault.Bottom;
				}
				return true;
			}
			return true;
		}
		return false;
	}

	private static readonly SolidColorBrush ZeroTransparent = MakeZeroTransparent();

	private static SolidColorBrush MakeZeroTransparent()
	{
		SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
		brush.Freeze();
		return brush;
	}

	private void RepaintAll()
	{
		if (_root != null)
		{
			_root.Background = ZeroTransparent;
			Guard?.Repaint();
		}
	}

	private void ReshapeSoon()
	{
		if (!_reshapeQueued)
		{
			_reshapeQueued = true;
			Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
			{
				_reshapeQueued = false;
				UpdateShape();
			}));
		}
	}

	public void RedrawSoon()
	{
		if (_hwnd == 0)
		{
			return;
		}
		Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
		{
			if (_hwnd != 0)
			{
				Guard?.NewSurface();
				Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
				{
					_region = new Win32.Rect
					{
						Left = -1
					};
					UpdateShape();
					InvalidateVisual();
				}));
			}
		}));
	}

	private void SetRegion(Win32.Rect? area)
	{
		if (_hwnd != 0 && !Nullable.Equals(area, _region))
		{
			_region = area;
			Win32.SetRegion(_hwnd, area, IsVisible && !_fillMoving);
		}
	}

	private T Register<T>(T island, string id) where T : Border
	{
		_islands.Add((island, id));
		ThemeManager.PaintIsland(island, id);
		return island;
	}

	public void Retint()
	{
		foreach (var (island, id) in _islands)
		{
			ThemeManager.PaintIsland(island, id);
		}
		_todo?.Recolor();
	}

	public string? IslandIdOf(Border island)
	{
		return _islands.FirstOrDefault(((Border Island, string Id) i) => i.Island == island).Id;
	}

	public Border? IslandOf(string id)
	{
		return _islands.FirstOrDefault(((Border Island, string Id) i) => i.Id == id).Island;
	}

	public void ShowDockMenu(FrameworkElement anchor, bool atMouse = true, bool quit = false)
	{
		List<MenuEntry> list = new List<MenuEntry>
		{
			new MenuEntry("\ue9f5", "Task Manager", () =>
			{
				SystemState.Open("taskmgr.exe");
			}),
			new MenuEntry("\ue713", "Taskbar settings", () =>
			{
				SystemState.Open("ms-settings:taskbar");
			})
		};
		if (quit)
		{
			list.Add(null);
			list.Add(new MenuEntry("\ue72c", "Reload dock", App.Reload));
			list.Add(new MenuEntry("\ue711", "Quit Tabby Taskbar", App.Quit, Danger: true));
		}
		list.Add(null);
		List<DockPreset> presets = Settings.Presets;
		if (presets.Count > 0)
		{
			list.Add(MenuEntry.Header("Presets"));
			foreach (DockPreset item in presets.Take(6))
			{
				DockPreset preset = item;
				list.Add(new MenuEntry("\ue790", preset.Name, () =>
				{
					DockPresets.Apply(this, preset, IsMain);
				}, Danger: false, DockPresets.InUse(this, preset)));
			}
			if (presets.Count > 6)
			{
				list.Add(new MenuEntry("", $"All {presets.Count} presets…", () =>
				{
					OpenCustomize(anchor, "Presets");
				}));
			}
		}
		list.Add(new MenuEntry("\ue710", "Save as a preset…", () =>
		{
			OpenCustomize(anchor, "Presets", startSaving: true);
		}));
		list.Add(null);
		list.Add(new MenuEntry("\ue771", "Customize dock", () =>
		{
			OpenCustomize(anchor);
		}));
		MenuFlyout.Show(anchor, list, null, null, atMouse ? new double?(MenuFlyout.MouseX(anchor)) : ((double?)null));
	}

	public void Recolor()
	{
		_toggles?.Recolor();
		_todo?.Recolor();
		UpdateTextMode();
		PinChanged();
	}

	public void OpenCustomize(FrameworkElement anchor, string? tab = null, bool startSaving = false)
	{
		if (tab != null)
		{
			Settings.CustomizeTab = tab;
		}
		CustomizePanel.StartSavingNext = startSaving;
		if (Flyout.Open is CustomizePanel customizePanel && customizePanel.IsFor(this))
		{
			customizePanel.ShowFromOutside();
			return;
		}
		Flyout.Toggle("customize", anchor, () => new CustomizePanel(this));
	}

	public void OpenCustomizeHere(string? tab = null)
	{
		Border item = _islands.FirstOrDefault(((Border Island, string Id) i) => i.Id == "logo").Island;
		OpenCustomize((FrameworkElement)((item?.Child as FrameworkElement) ?? item ?? ((object)_root) ?? ((object)this)), tab);
	}

	public void OpenWelcome()
	{
		WelcomeWindow.Open(this);
	}

	public FrameworkElement? IslandFor(string id)
	{
		return _islands.FirstOrDefault(((Border Island, string Id) i) => i.Id == id).Island;
	}

	public void HopV()
	{
		Border item = _islands.FirstOrDefault(((Border Island, string Id) i) => i.Id == "logo").Island;
		if (item != null)
		{
			Motion.Hop(item, 10.0);
		}
	}

	public static void AddCustomize(List<MenuEntry?> items, FrameworkElement anchor)
	{
		if (items.Count > 0)
		{
			MenuEntry menuEntry = items[items.Count - 1];
			if ((object)menuEntry != null && !menuEntry.Text.StartsWith("Customize", StringComparison.Ordinal))
			{
				items.Add(null);
			}
		}
		DockWindow dock = Of(anchor);
		DockWindow dockWindow = dock;
		string id = ((dockWindow != null) ? dockWindow._islands.FirstOrDefault(((Border Island, string Id) i) => i.Island == anchor || i.Island.IsAncestorOf(anchor)).Id : null);
		if (dock != null && id != null && CustomizePanel.WidgetCards.Contains(id))
		{
			items.Add(new MenuEntry("\ue713", "Widget settings", () =>
			{
				CustomizePanel.ShowWidgetNext(id);
				dock.OpenCustomize(anchor, "Widgets");
			}));
		}
		items.Add(new MenuEntry("\ue771", "Customize dock", () =>
		{
			Of(anchor)?.OpenCustomize(anchor);
		}));
	}

	public static void SyncScreens()
	{
		_syncSoon?.Stop();
		DockWindow main = Current;
		if (main == null)
		{
			return;
		}
		List<Win32.Display> list = Win32.Displays();
		if (list.Count == 0)
		{
			return;
		}
		Win32.Display display = list.FirstOrDefault((Win32.Display display2) => display2.Primary) ?? list[0];
		if (main.ScreenId != display.Id)
		{
			main.Device = display.Device;
			main.Display = display;
		}
		List<string> list2 = new List<string>();
		List<string> list3 = new List<string>();
		foreach (DockWindow dock in All.Where((DockWindow dockWindow) => !dockWindow.IsMain).ToList())
		{
			if (dock.ScreenId == main.ScreenId || list.All((Win32.Display display2) => display2.Id != dock.ScreenId) || Mode(dock.ScreenId) == "Off")
			{
				list2.Add(dock.Device);
				dock.Close();
			}
		}
		foreach (Win32.Display d in list)
		{
			if (!(d.Id == main.ScreenId) && !All.Any((DockWindow x) => x.ScreenId == d.Id) && !(Mode(d.Id) == "Off"))
			{
				list3.Add(d.Device);
				new DockWindow(main.Settings, d, main: false).Show();
			}
		}
		foreach (DockWindow item in All.ToList())
		{
			item._pared = null;
			item.Place(force: true);
			if (Math.Abs(item.Display.Scale - item._builtScale) > 0.001)
			{
				item.Rebuild();
			}
			item.RedrawSoon();
		}
		Flyout.ForgetGoneScreens((from dockWindow in All
			where !dockWindow.IsMain
			select dockWindow.ScreenId).ToHashSet());
		TaskbarHider.AllowOn(main.Settings.OffScreenTaskbar ? (from display2 in list
			where !display2.Primary && Mode(display2.Id) == "Off"
			select display2.Handle).ToList() : new List<nint>());
		ScreensLog.Note(null, $"sync screens: {list.Count} screens, {All.Count} docks" + ((list3.Count > 0) ? (", added " + string.Join(", ", list3)) : "") + ((list2.Count > 0) ? (", closed " + string.Join(", ", list2)) : ""));
		if (_tracker != null)
		{
			OnTracker(_lastWindows, _lastForeground);
		}
		string Mode(string id)
		{
			return main.Settings.Screens.GetValueOrDefault(id)?.Mode ?? "Main";
		}
	}

	public static void SyncScreensSoon(int ms = 400)
	{
		if (_syncSoon == null)
		{
			_syncSoon = new DispatcherTimer(DispatcherPriority.Background);
			_syncSoon.Tick += (object? _, EventArgs _) =>
			{
				_syncSoon.Stop();
				SyncScreens();
			};
		}
		_syncSoon.Interval = TimeSpan.FromMilliseconds(Math.Max(ms, _syncSoon.IsEnabled ? _syncSoon.Interval.TotalMilliseconds : 0.0));
		_syncSoon.Stop();
		_syncSoon.Start();
	}

	private int AirPx(double scale)
	{
		if (!(L.Layout == "Floating"))
		{
			return 0;
		}
		return (int)Math.Round(Math.Clamp(L.FloatGap, 0.0, 40.0) * scale);
	}

	public void Place(bool force = false)
	{
		if (_hwnd == 0 || _handedOver)
		{
			return;
		}
		List<Win32.Display> source = Win32.Displays();
		Win32.Display display = source.FirstOrDefault((Win32.Display d) => d.Id == ScreenId) ?? source.FirstOrDefault((Win32.Display d) => d.Device == Device) ?? Display;
		Device = display.Device;
		Display = display;
		double scale = display.Scale;
		if (IsMain)
		{
			Ui.Scale = scale;
		}
		Win32.Rect bounds = display.Bounds;
		int num;
		using (Ui.UseScale(scale))
		{
			num = (_barPx = (int)Math.Round(Metrics.For(L).Bar * scale));
		}
		int num2 = num + AirPx(scale) * 2;
		if (!force && _reservedHeight >= 0 && num != _reservedHeight && _reservedOn.Equals(bounds))
		{
			Perf.Note($"height {num}: reserve later");
			ReserveSoon();
		}
		else if (force || num != _reservedHeight || !_reservedOn.Equals(bounds))
		{
			_reserveSoon?.Stop();
			_reserveVersion++;
			if (App.TryMode)
			{
				_reserved = new Win32.Rect
				{
					Left = bounds.Left,
					Right = bounds.Right,
					Top = display.Work.Bottom - num,
					Bottom = display.Work.Bottom
				};
			}
			else
			{
				Stopwatch stopwatch = Stopwatch.StartNew();
				_reserved = _appBar.Reserve(_hwnd, bounds, num);
				Perf.Note($"reserved {num} in {stopwatch.ElapsedMilliseconds} ms");
			}
			ScreensLog.Note(this, $"reserved {num}px on {ScreensLog.R(bounds)} -> {ScreensLog.R(_reserved)}");
			_reservedHeight = num;
			_reservedAt = Environment.TickCount64;
			_reservedOn = bounds;
			RefitSoon();
		}
		Win32.Rect reserved = _reserved;
		reserved.Top = reserved.Bottom - num2;
		if (force || !reserved.Equals(_placed))
		{
			_placed = reserved;
			ScreensLog.Note(this, "placed " + ScreensLog.R(reserved));
			uint flags = (uint)(0x10 | (_steppedBack ? 4 : 64));
			Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, reserved.Left, reserved.Top, reserved.Width, reserved.Height, flags);
			ReshapeSoon();
			if (IsMain)
			{
				TrayHost.SetBounds(reserved);
			}
			Flyout.OnDockChanged(this);
		}
		_corner?.EnsureVisible(_steppedBack && !_peeking, Display, _placed, _barPx);
		Flyout.EnsureAbove(this);
		RefreshWallpaper();
	}

	private void ReserveSoon()
	{
		if (_reserveSoon == null)
		{
			_reserveSoon = new DispatcherTimer(DispatcherPriority.Background)
			{
				Interval = TimeSpan.FromMilliseconds(700L)
			};
			_reserveSoon.Tick += async (object? _, EventArgs _) =>
			{
				_reserveSoon.Stop();
				if (_hwnd != 0 && !_handedOver)
				{
					Win32.Rect mon = _reservedOn;
					int bar = _barPx;
					int version = ++_reserveVersion;
					Stopwatch clock = Stopwatch.StartNew();
					Win32.Rect reserved = await Task.Run(() => _appBar.Reserve(_hwnd, mon, bar));
					Perf.Note($"reserved {bar} in {clock.ElapsedMilliseconds} ms (worker)");
					if (version == _reserveVersion && _hwnd != 0 && !_handedOver)
					{
						_reserved = reserved;
						_reservedHeight = bar;
						_reservedAt = Environment.TickCount64;
						_reservedOn = mon;
						RefitSoon();
						Place();
					}
				}
			};
		}
		_reserveSoon.Stop();
		_reserveSoon.Start();
	}

	private void OnBarsMoved()
	{
		if (_hwnd != 0 && _reservedHeight >= 0)
		{
			Win32.Rect? rect = _appBar.Query(_reservedOn, _reservedHeight);
			if (rect.HasValue && !rect.GetValueOrDefault().Equals(_reserved))
			{
				Place(force: true);
			}
			else
			{
				Place();
			}
		}
	}

	private void RefreshWallpaper()
	{
		if (!_glassReady)
		{
			return;
		}
		if (!Settings.Blur)
		{
			_wallKey = "off";
			_lastWallpaper = null;
			_surface.SetWallpaper(null);
			UpdateTextMode();
			return;
		}
		Win32.Rect mon = Display.Bounds;
		Win32.Rect strip = _placed;
		string known = _wallKey;
		int job = ++_wallJob;
		Thread thread = new Thread(() =>
		{
			WallSource source = Wallpaper.SourceFor(mon);
			string key = $"{source.Signature}|{strip.Left},{strip.Top},{strip.Right},{strip.Bottom}";
			if (!(key == known))
			{
				BitmapSource image = Wallpaper.Render(source, strip);
				Dispatcher.BeginInvoke((Action)(() =>
				{
					if (job == _wallJob && Settings.Blur)
					{
						_wallKey = key;
						_lastWallpaper = image;
						_surface.SetWallpaper(image);
						UpdateTextMode();
					}
				}));
			}
		});
		thread.IsBackground = true;
		thread.Name = "Tabby glass";
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
	}

	private void UpdateTextMode()
	{
		if (_root != null)
		{
			bool flag = (Settings.Blur && _lastWallpaper != null) || Settings.Tint >= 0.97;
			RenderOptions.SetClearTypeHint(_root, flag ? ClearTypeHint.Enabled : ClearTypeHint.Auto);
		}
	}

	private void CheckFill()
	{
		bool flag = false;
		if (L.Layout == "Floating" && _hwnd != 0)
		{
			nint handle = Display.Handle;
			Win32.Rect bounds = Display.Bounds;
			int num = _placed.Bottom - _barPx;
			int num2 = (int)Math.Ceiling(2.0 * Display.Scale);
			foreach (WindowInfo allWindow in _allWindows)
			{
				nint handle2 = allWindow.Handle;
				if (Win32.IsWindowVisible(handle2) && !Win32.IsIconic(handle2) && !Win32.IsCloaked(handle2) && Win32.MonitorFromWindow(handle2, 2u) == handle)
				{
					Win32.Rect rect;
					if (Win32.IsZoomed(handle2))
					{
						flag = true;
						nint zoomedHandle = handle2;
						Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() => FitOnce(zoomedHandle)));
					}
					else if (Win32.FrameBounds(handle2, out rect) && rect.Width > 120 && rect.Bottom >= num - num2 && rect.Top < num && rect.Right > bounds.Left && rect.Left < bounds.Right)
					{
						flag = true;
					}
				}
			}
		}
		if (flag == _filled)
		{
			return;
		}
		_filled = flag;
		if ((_steppedBack && !_peeking) || !IsVisible)
		{
			ScreensLog.Note(this, $"fill -> {flag} (snapped, hidden)");
			BeginAnimation(FillProperty, null);
			_fillMoving = false;
			Fill = (flag ? 1 : 0);
			UpdateShape();
			return;
		}
		ScreensLog.Note(this, $"fill -> {flag} (animated)");
		int gen = ++_fillGen;
		_fillMoving = true;
		UpdateShape();
		Motion.To(this, FillProperty, flag ? 1 : 0, flag ? 420 : 380, Motion.Calm, () =>
		{
			if (gen == _fillGen)
			{
				_fillMoving = false;
				UpdateShape();
				Guard?.Repaint();
			}
		});
	}

	private void CheckFullscreen()
	{
		if (_hwnd == 0 || _handedOver)
		{
			return;
		}
		bool flag = FullscreenOnMyScreen(out var cause);
		if (flag != _steppedBack)
		{
			_steppedBack = flag;
			_peeking = false;
			ScreensLog.Note(this, flag ? $"hide: full screen {Win32.ClassName(cause)} '{Win32.Title(cause)}'" : "show: full screen ended");
			if (flag)
			{
				Flyout.CloseFor(this);
				PreviewWindow.Instance.Dismiss();
				_corner?.Hide();
				Hide();
				_peekWatch.Stop();
				return;
			}
			_peekWatch.Stop();
			BeginAnimation(FillProperty, null);
			_fillMoving = false;
			Fill = (_filled ? 1 : 0);
			_region = new Win32.Rect
			{
				Left = -1
			};
			UpdateShape();
			Show();
			Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, 0, 0, 0, 0, 19u);
			Flyout.EnsureAbove(this);
			_corner?.EnsureVisible(hidden: false, Display, _placed, _barPx);
		}
	}

	private void SetFullscreenPeek(bool show)
	{
		if (_hwnd == 0 || _handedOver || !_steppedBack)
		{
			return;
		}
		if (show)
		{
			_peekWatch.Start();
			if (_peeking)
			{
				Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, 0, 0, 0, 0, 19u);
				Flyout.EnsureAbove(this);
				return;
			}
			_peeking = true;
			ScreensLog.Note(this, "peek: launcher");
			BeginAnimation(FillProperty, null);
			_fillMoving = false;
			Fill = (_filled ? 1 : 0);
			_region = new Win32.Rect
			{
				Left = -1
			};
			UpdateShape();
			Show();
			Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, 0, 0, 0, 0, 19u);
			Flyout.EnsureAbove(this);
			return;
		}
		if (!_peeking)
		{
			return;
		}
		_peeking = false;
		_peekWatch.Stop();
		ScreensLog.Note(this, "hide: full screen launcher closed");
		Flyout.CloseFor(this);
		PreviewWindow.Instance.Dismiss();
		_corner?.Hide();
		Hide();
	}

	private void UpdateFullscreenPeek()
	{
		if (!_steppedBack || !_peeking || _hwnd == 0 || _handedOver)
		{
			_peekWatch.Stop();
			return;
		}
		if (!Flyout.IsOpenFor(this) && !PanelMenu.IsOpen && !PreviewWindow.Showing)
		{
			SetFullscreenPeek(false);
		}
	}

	private void RefitSoon()
	{
		if (_refit == null)
		{
			_refit = new DispatcherTimer(DispatcherPriority.Background);
			_refit.Tick += (object? _, EventArgs _) =>
			{
				Refit();
				_refitRound++;
				if (_refitRound >= 3)
				{
					_refit.Stop();
				}
				else
				{
					_refit.Interval = TimeSpan.FromMilliseconds((_refitRound == 1) ? 700 : 1500);
				}
			};
		}
		_refitRound = 0;
		_refit.Stop();
		_refit.Interval = TimeSpan.FromMilliseconds(250L);
		_refit.Start();
	}

	private void Refit()
	{
		if (_hwnd == 0)
		{
			return;
		}
		foreach (WindowInfo allWindow in _allWindows)
		{
			nint handle = allWindow.Handle;
			if (Win32.IsZoomed(handle) && !Win32.IsIconic(handle) && Win32.IsWindowVisible(handle) && Win32.MonitorFromWindow(handle, 2u) == Display.Handle)
			{
				Fit(handle);
			}
		}
		CheckFill();
	}

	private void Fit(nint h, bool onlyDown = false)
	{
		if (onlyDown && ((ulong)Win32.GetWindowLongPtr(h, -16) & 0xC00000uL) != 12582912)
		{
			return;
		}
		Win32.MonitorInfo info = new Win32.MonitorInfo
		{
			Size = Marshal.SizeOf<Win32.MonitorInfo>()
		};
		if (Win32.GetMonitorInfo(Display.Handle, ref info) && Win32.GetWindowRect(h, out var rect) && Win32.FrameBounds(h, out var rect2))
		{
			int num = info.Work.Bottom - rect2.Bottom;
			if (Math.Abs(num) > 1 && Math.Abs(num) <= 400 && (!onlyDown || num >= 0))
			{
				Win32.SetWindowPos(h, 0, rect.Left, rect.Top, rect.Width, rect.Height + num, 16406u);
			}
		}
	}

	private void FitOnce(nint h)
	{
		_fitted.RemoveWhere((nint x) => !Win32.IsWindow(x) || !Win32.IsZoomed(x));
		if (_fitted.Add(h))
		{
			Fit(h, onlyDown: true);
		}
	}

	private bool FullscreenOnMyScreen(out nint cause)
	{
		nint mine = Display.Handle;
		nint fg = Win32.ForegroundRoot();
		nint found = 0;
		Win32.Rect b = Display.Bounds;
		long screenArea = (long)b.Width * (long)b.Height;
		uint own = (uint)Environment.ProcessId;
		bool trustFrames = _reservedHeight > 0 && Environment.TickCount64 - _reservedAt > 2000;
		Win32.EnumWindows((nint w, nint _) =>
		{
			if (!Win32.IsWindowVisible(w) || Win32.IsIconic(w) || Win32.IsCloaked(w))
			{
				return true;
			}
			if (Win32.MonitorFromWindow(w, 0u) != mine)
			{
				return true;
			}
			Win32.GetWindowThreadProcessId(w, out var pid);
			if (pid == own)
			{
				return true;
			}
			string text = Win32.ClassName(w);
			if ((text == "Progman" || text == "WorkerW") ? true : false)
			{
				return false;
			}
			if (NotApps.Contains(text))
			{
				return true;
			}
			long num = Win32.GetWindowLongPtr(w, -20);
			if (Overlays.Contains(text) || (num & 0x8000020) != 0L)
			{
				return true;
			}
			if (CoversScreen(w, b, trustFrames))
			{
				found = w;
				return false;
			}
			if ((num & 0x80000A8) != 0L)
			{
				return true;
			}
			if (Win32.GetWindow(w, 4u) != 0)
			{
				return true;
			}
			Win32.Rect rect;
			return (w != fg && Win32.FrameBounds(w, out rect) && (long)rect.Width * (long)rect.Height < screenArea / 6) ? true : false;
		}, 0);
		cause = found;
		return found != 0;
	}

	private static bool CoversScreen(nint w, Win32.Rect b, bool trustFrames)
	{
		if (!Win32.FrameBounds(w, out var rect))
		{
			return false;
		}
		if (rect.Left > b.Left + 2 || rect.Top > b.Top + 2 || rect.Right < b.Right - 2 || rect.Bottom < b.Bottom - 2)
		{
			return false;
		}
		if (!trustFrames && Win32.IsZoomed(w) && ((ulong)Win32.GetWindowLongPtr(w, -16) & 0xC00000uL) == 12582912)
		{
			return false;
		}
		return true;
	}

	private string DescribeFront()
	{
		nint foregroundWindow = Win32.GetForegroundWindow();
		string value = ((Win32.MonitorFromWindow(foregroundWindow, 2u) == Display.Handle) ? "this screen" : "another screen");
		nint cause;
		return $"front: {Win32.ClassName(foregroundWindow)} '{Win32.Title(foregroundWindow)}' on {value}; full screen here: {FullscreenOnMyScreen(out cause)}; fill {Fill:0.##}; region {RegionText(_region)}";
	}

	internal string Describe()
	{
		return $"dock '{DockName}' main={IsMain} screen={Device} layout={L.Layout} placed={ScreensLog.R(_placed)} reserved={ScreensLog.R(_reserved)} bar={_barPx}px region={RegionText(_region)} fill={Fill:0.##} filled={_filled} moving={_fillMoving} hiddenForFullscreen={_steppedBack} visible={IsVisible} render={Guard?.State ?? "-"} wpfScale={VisualTreeHelper.GetDpi(this).PixelsPerDip:0.###} screenScale={Display.Scale:0.###} builtScale={_builtScale:0.###}";
	}

	private nint WndProc(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
	{
		if (msg == _shellHookMessage)
		{
			int num = (int)wParam;
			if (num == 32774)
			{
				Attention.Flash(lParam);
				WindowTracker.NotifyShellEvent(lParam, flashed: true);
			}
			else if (num == 1)
			{
				WindowTracker.NotifyShellEvent(lParam, flashed: false);
			}
			else if ((num == 2 || num == 4 || num == 32772) ? true : false)
			{
				Attention.Clear(lParam);
			}
			return 0;
		}
		if (msg == _taskbarCreated)
		{
			Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
			{
				TaskbarHider.Reapply();
				foreach (DockWindow item in All)
				{
					item._appBar.Forget();
					item.Place(force: true);
				}
			}));
			return 0;
		}
		if (msg == 32809)
		{
			if (wParam == 1)
			{
				Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(OnBarsMoved));
			}
			if (wParam == 2)
			{
				Dispatcher.BeginInvoke(new Action(CheckFullscreen));
			}
		}
		else if (msg == 126)
		{
			ScreensLog.Note(this, "WM_DISPLAYCHANGE");
			if (IsMain)
			{
				Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
				{
					SyncScreensSoon();
				}));
			}
		}
		else if (msg == 736)
		{
			ScreensLog.Note(this, $"WM_DPICHANGED {(int)wParam & 0xFFFF} dpi");
			Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
			{
				SyncScreensSoon();
			}));
		}
		else if (msg == 26 && wParam == 20)
		{
			Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(RefreshWallpaper));
		}
		else if (msg == 786 && wParam == 2000)
		{
			OpenTodoHere();
			handled = true;
		}
		else if (msg == 786 && wParam == 2001)
		{
			Dispatcher.BeginInvoke(new Action(OcrOverlay.CaptureFromScreen));
			handled = true;
		}
		else if (msg == 74)
		{
			Win32.CopyData copyData = Marshal.PtrToStructure<Win32.CopyData>(lParam);
			if (copyData.Id == 1447316305)
			{
				Dispatcher.BeginInvoke(new Action(App.Quit));
				handled = true;
				return 1;
			}
			if (copyData.Id == 1447316300 && copyData.Data != 0)
			{
				string name = Marshal.PtrToStringUni(copyData.Data, copyData.Size / 2).TrimEnd('\0');
				Dispatcher.BeginInvoke((Action)(() =>
				{
					App.SetLook(name);
				}));
				handled = true;
				return 1;
			}
			if (copyData.Id == 1447316311)
			{
				Dispatcher.BeginInvoke((Func<bool>)(() => WhatsNewWindow.Open()));
				handled = true;
				return 1;
			}
			if (copyData.Id == 1447316304 && copyData.Data != 0)
			{
				string text = Marshal.PtrToStringUni(copyData.Data, copyData.Size / 2).TrimEnd('\0');
				string[] paths = text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
				Dispatcher.BeginInvoke((Action)(() =>
				{
					App.PinPaths(paths);
				}));
				handled = true;
				return 1;
			}
		}
		return 0;
	}

	public void PinChanged()
	{
		using (Ui.UseScale(Display.Scale))
		{
			_apps?.Update(_windows, _foreground);
			CheckRoom();
		}
	}

	public void HandOver()
	{
		_handedOver = true;
		Title = "Tabby Dock (reloading)";
		IsHitTestVisible = false;
		_safety.Stop();
		_fillCheck.Stop();
		_wallpaperCheck.Stop();
		_corner?.Close();
		_corner = null;
		_appBar.Dispose();
	}

	protected override AutomationPeer OnCreateAutomationPeer()
	{
		return new Access.WindowPeer(this);
	}

	protected override void OnClosed(EventArgs e)
	{
		foreach (IDisposable part in _parts)
		{
			part.Dispose();
		}
		Attention.Changed -= PinChanged;
		_safety.Stop();
		_peekWatch.Stop();
		_fillCheck.Stop();
		_wallpaperCheck.Stop();
		_corner?.Close();
		_corner = null;
		if (IsMain)
		{
			Win32.DeregisterShellHookWindow(_hwnd);
			Win32.UnregisterHotKey(_hwnd, 2000);
			Win32.UnregisterHotKey(_hwnd, 2001);
			TrayHost.Stop();
		}
		All.Remove(this);
		if (Current == this)
		{
			Current = null;
		}
		if (All.Count == 0)
		{
			_tracker?.Dispose();
			_tracker = null;
			if (_moveHookThread != 0)
			{
				Win32.UnhookWinEvent(_moveHookThread);
				_moveHookThread = 0;
			}
			if (_fgHook != 0)
			{
				Win32.UnhookWinEvent(_fgHook);
				_fgHook = 0;
			}
			if (_moveEndHook != 0)
			{
				Win32.UnhookWinEvent(_moveEndHook);
				_moveEndHook = 0;
			}
			_movedThreadProc = null;
			_fgProc = null;
			_moveEndProc = null;
		}
		_appBar.Dispose();
		base.OnClosed(e);
	}

	private static void ScheduleFillCheck()
	{
		foreach (DockWindow item in All)
		{
			item._fillCheck.Stop();
			item._fillCheck.Start();
		}
	}

	private static void FollowForegroundMoves(nint fg)
	{
		if (_moveHookThread != 0)
		{
			Win32.UnhookWinEvent(_moveHookThread);
			_moveHookThread = 0;
		}
		if (fg == 0 || _movedThreadProc == null)
		{
			return;
		}
		uint tid = Win32.GetWindowThreadProcessId(fg, out uint pid);
		if (tid != 0 && pid != (uint)Environment.ProcessId)
		{
			_moveHookThread = Win32.SetWinEventHook(32779u, 32779u, 0, _movedThreadProc, 0u, tid, 2u);
		}
	}
}
