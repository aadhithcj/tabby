using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public class Flyout : Window
{
	private sealed class FitRoot : Decorator
	{
		private bool _queued;

		public event Action? Grew;

		protected override Size MeasureOverride(Size available)
		{
			if (Child == null)
			{
				return default;
			}
			Child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			Size desiredSize = Child.DesiredSize;
			if ((desiredSize.Width > available.Width + 0.5 || desiredSize.Height > available.Height + 0.5) && !_queued)
			{
				_queued = true;
				Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)(() =>
				{
					_queued = false;
					Grew?.Invoke();
				}));
			}
			return new Size(Math.Min(desiredSize.Width, available.Width), Math.Min(desiredSize.Height, available.Height));
		}

		protected override Size ArrangeOverride(Size final)
		{
			if (Child == null)
			{
				return final;
			}
			Size desiredSize = Child.DesiredSize;
			double x = Math.Max(0.0, (final.Width - desiredSize.Width) / 2.0);
			Child.Arrange(new Rect(x, final.Height - desiredSize.Height, desiredSize.Width, desiredSize.Height));
			return final;
		}
	}

	private static readonly Dictionary<string, Flyout> Cache = new Dictionary<string, Flyout>();

	private readonly bool _gpu = Gpu;

	private int _regionW;

	private int _regionH;

	private bool _parked;

	private nint _before;

	protected readonly Border Card;

	private readonly Grid _host;

	private readonly ScaleTransform _scale = new ScaleTransform();

	private readonly TranslateTransform _move = new TranslateTransform();

	private FrameworkElement? _anchor;

	private DockWindow? _dock;

	private double? _atX;

	private nint _hwnd;

	private long _hiddenAt;

	private int _generation;

	private bool _hiding;

	private bool _closed;

	private Win32.Rect _placed;

	private double _autoMaxHeight = double.NaN;

	protected Func<bool>? KeepOpen;

	public static Flyout? Open { get; private set; }

	public static bool Gpu { get; set; } = true;

	protected bool IsOpen => !_closed && IsVisible && !_parked;

	protected bool Reusable { get; set; } = true;

	protected bool SmoothOpen { get; set; }

	public bool IsMenu => !Reusable;

	protected double CardGap { get; set; } = 10.0;

	protected DockWindow? Dock => _dock ?? DockWindow.Current;

	internal nint PreviousWindow => _before;

	public event Action? Shown;

	public event Action? Dismissed;

	public event Action? Gone;

	public Flyout(double width = double.NaN)
	{
		WindowStyle = WindowStyle.None;
		AllowsTransparency = !_gpu;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		SizeToContent = SizeToContent.Manual;
		WindowStartupLocation = WindowStartupLocation.Manual;
		UseLayoutRounding = true;
		FontFamily = Ui.Body;
		SetResourceReference(Control.FontWeightProperty, "PanelWeight");
		Title = "Tabby";
		Card = new Border
		{
			Width = width,
			CornerRadius = new CornerRadius(20.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(14.0)
		}.Res(Border.BackgroundProperty, "Flyout").Res(Border.BorderBrushProperty, "FlyoutEdge");
		Ui.SmoothText(Card, clearType: true);
		Border border = new Border
		{
			Effect = Ui.Shadow(32.0),
			IsHitTestVisible = false,
			CacheMode = new BitmapCache()
		}.Res(Border.BackgroundProperty, "Flyout");
		border.SetBinding(Border.CornerRadiusProperty, new Binding("CornerRadius")
		{
			Source = Card
		});
		_host = new Grid
		{
			Margin = new Thickness(26.0, 22.0, 26.0, 30.0),
			VerticalAlignment = VerticalAlignment.Bottom,
			RenderTransform = new TransformGroup
			{
				Children = 
				{
					(Transform)_scale,
					(Transform)_move
				}
			}
		};
		_host.Children.Add(border);
		_host.Children.Add(Card);
		FitRoot fitRoot = new FitRoot
		{
			Child = _host
		};
		fitRoot.Grew += () =>
		{
			if (IsOpen && !_hiding)
			{
				Place(growOnly: true);
			}
		};
		Content = fitRoot;
		Deactivated += (object? _, EventArgs _) =>
		{
			Func<bool>? keepOpen = KeepOpen;
			if (keepOpen == null || !keepOpen())
			{
				Dismiss();
			}
		};
		Closed += (object? _, EventArgs _) =>
		{
			_closed = true;
			_hiding = false;
			_parked = false;
			if (Open == this)
			{
				Open = null;
			}
			foreach (string k in Cache.Where((KeyValuePair<string, Flyout> c) => c.Value == this).Select((KeyValuePair<string, Flyout> c) => c.Key).ToList())
			{
				Cache.Remove(k);
			}
			Dock?.OnFlyoutClosed();
		};
		PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				if (!OnEscape())
				{
					Dismiss();
				}
				e.Handled = true;
			}
		};
		PreviewMouseDown += (object _, MouseButtonEventArgs e) =>
		{
			Point position = e.GetPosition(Card);
			if (!(position.X >= 0.0) || !(position.Y >= 0.0) || !(position.X <= Card.ActualWidth) || !(position.Y <= Card.ActualHeight))
			{
				e.Handled = true;
				Dismiss();
			}
		};
		SourceInitialized += (object? _, EventArgs _) =>
		{
			_hwnd = new WindowInteropHelper(this).Handle;
			Win32.AddExStyle(_hwnd, 128L, 0L);
			if (_gpu)
			{
				Glass.Clear(this);
			}
			RenderGuard.Attach(this, GetType().Name, () => IsOpen);
		};
		DpiChanged += (object _, DpiChangedEventArgs _) =>
		{
			if (IsOpen && !_hiding)
			{
				Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
				{
					Place(growOnly: false);
				}));
			}
		};
	}

	protected override AutomationPeer OnCreateAutomationPeer()
	{
		return new Access.WindowPeer(this, () => !IsOpen);
	}

	protected virtual void OnOpening()
	{
	}

	protected virtual bool OnEscape()
	{
		return false;
	}

	private static string KeyFor(string key, FrameworkElement anchor)
	{
		DockWindow dockWindow = DockWindow.Of(anchor);
		if (dockWindow == null || dockWindow.IsMain)
		{
			return key;
		}
		return key + "@" + dockWindow.ScreenId;
	}

	public static void CloseFor(DockWindow dock)
	{
		Flyout open = Open;
		if (open != null && open._dock == dock)
		{
			open.Dismiss(instant: true);
		}
	}

	public static bool IsOpenFor(DockWindow dock)
	{
		Flyout? open = Open;
		return open != null && open.IsOpen && !open._hiding && open.Dock == dock;
	}

	public static void OnDockChanged(DockWindow dock)
	{
		Flyout? open = Open;
		if (open != null && open.IsOpen && !open._hiding && open.Dock == dock)
		{
			open.Place(growOnly: false);
		}
	}

	public static void EnsureAbove(DockWindow dock)
	{
		Flyout? open = Open;
		if (open != null && open.IsOpen && !open._hiding && open._hwnd != 0 && open.Dock == dock)
		{
			Win32.SetWindowPos(open._hwnd, Win32.HwndTopmost, 0, 0, 0, 0, 19u);
		}
	}

	public static void ForgetGoneScreens(ISet<string> liveScreens)
	{
		foreach (string item in Cache.Keys.Where((string k) => k.Contains('@') && !liveScreens.Contains(k.Substring(k.IndexOf('@') + 1))).ToList())
		{
			if (Cache.Remove(item, out Flyout value) && !value._closed)
			{
				value.Close();
			}
		}
	}

	public static void Toggle(string key, FrameworkElement anchor, Func<Flyout> create, bool bypassCooldown = false)
	{
		key = KeyFor(key, anchor);
		if (Cache.TryGetValue(key, out Flyout value) && (value._closed || (value._gpu != Gpu && !value.IsOpen)))
		{
			Cache.Remove(key);
			if (!value._closed)
			{
				value.Close();
			}
		}
		if (!Cache.TryGetValue(key, out Flyout value2))
		{
			value2 = (Cache[key] = create());
		}
		try
		{
			if (value2.IsOpen && !value2._hiding)
			{
				value2.Dismiss();
			}
			else if (bypassCooldown || value2._anchor != anchor || Environment.TickCount64 - value2._hiddenAt >= 300)
			{
				value2.ShowAt(anchor);
			}
		}
		catch (Exception ex)
		{
			App.Log(new InvalidOperationException($"Flyout '{key}' ({value2.GetType().Name}) toggle failed: {ex.Message}", ex));
			Cache.Remove(key);
			if (Open == value2)
			{
				Open = null;
			}
			if (!value2._closed)
			{
				try
				{
					value2.Close();
				}
				catch (Exception)
				{
				}
			}
		}
	}

	public static void Warm(string key, Func<Flyout> create)
	{
		if (Cache.TryGetValue(key, out Flyout existing))
		{
			if (!existing._closed)
			{
				return;
			}
			Cache.Remove(key);
		}
		Flyout flyout = (Cache[key] = create());
		flyout.Prepare();
	}

	private void Prepare()
	{
		if (_closed)
		{
			return;
		}
		new WindowInteropHelper(this).EnsureHandle();
		try
		{
			OnOpening();
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
		_host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		Size desiredSize = _host.DesiredSize;
		double dpiScaleX = VisualTreeHelper.GetDpi(this).DpiScaleX;
		Win32.Display? d = Dock?.Display;
		int offX = (d?.Bounds.Left ?? 0) - 32000;
		int offY = (d?.Bounds.Top ?? 0) - 32000;
		Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, offX, offY, (int)Math.Ceiling(desiredSize.Width * dpiScaleX), (int)Math.Ceiling(desiredSize.Height * dpiScaleX), 16u);
		ShowActivated = false;
		if (_hwnd != 0)
		{
			Win32.AddExStyle(_hwnd, Win32.WsExNoActivate, 0L);
		}
		_host.Opacity = 0.0;
		Show();
		Hide();
		ShowActivated = true;
		if (Open != this)
		{
			_parked = true;
			_placed = default;
			Snapshot(on: false);
		}
	}

	private void Park()
	{
		_parked = true;
		_placed = default;
		_scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
		_scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
		ScaleTransform scale = _scale;
		double scaleX = (_scale.ScaleY = 1.0);
		scale.ScaleX = scaleX;
		_move.BeginAnimation(TranslateTransform.YProperty, null);
		_move.Y = 0.0;
		if (IsKeyboardFocusWithin)
		{
			Keyboard.ClearFocus();
		}
		FocusManager.SetFocusedElement(this, null);
		Gone?.Invoke();
		Snapshot(on: false);
		_host.BeginAnimation(UIElement.OpacityProperty, null);
		_host.Opacity = 0.0;
		if (_hwnd != 0)
		{
			Win32.AddExStyle(_hwnd, Win32.WsExNoActivate, 0L);
		}
		if (IsVisible)
		{
			Hide();
		}
	}

	private bool HandBack()
	{
		nint before = _before;
		if (before == 0 || before == _hwnd || !Win32.IsWindow(before) || !Win32.IsWindowVisible(before) || Win32.IsIconic(before))
		{
			return false;
		}
		Win32.Activate(before);
		return true;
	}

	public static void CloseAll()
	{
		Open?.Dismiss(instant: true);
	}

	public static void Forget(string key)
	{
		foreach (string item in Cache.Keys.Where((string k) => k == key || k.StartsWith(key + "@", StringComparison.Ordinal)).ToList())
		{
			if (Cache.Remove(item, out Flyout value) && !value._closed)
			{
				value.Close();
			}
		}
	}

	public static void ForgetAllBut(Flyout? keep)
	{
		foreach (string item in (from c in Cache
			where c.Value != keep
			select c.Key).ToList())
		{
			if (Cache.Remove(item, out Flyout value) && !value._closed)
			{
				value.Close();
			}
		}
		App.WarmPanels();
	}

	public void ShowAt(FrameworkElement anchor, double? atX = null)
	{
		if (_closed)
		{
			App.Log(new InvalidOperationException($"Flyout '{GetType().Name}' ShowAt called after window closed."));
			return;
		}
		Perf.Start();
		nint num = 0;
		Flyout open = Open;
		if (open != null && open != this)
		{
			if (!atX.HasValue && Window.GetWindow(anchor) == open && anchor.IsVisible && PresentationSource.FromVisual(anchor) != null)
			{
				atX = anchor.PointToScreen(new Point(anchor.ActualWidth / 2.0, 0.0)).X / VisualTreeHelper.GetDpi(anchor).DpiScaleX;
			}
			num = open._before;
			open.Dismiss(instant: true, handBack: false);
		}
		PreviewWindow.Instance.Dismiss();
		Open = this;
		_anchor = anchor;
		_dock = DockWindow.Of(anchor);
		_atX = atX;
		_hiding = false;
		_generation++;
		OnOpening();
		Perf.Mark("content");
		_host.BeginAnimation(UIElement.OpacityProperty, null);
		_host.Opacity = 0.0;
		_scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
		_scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
		double num3 = (SmoothOpen ? 10.0 : Math.Min(14.0, CardGap + 6.0));
		double startScale = (SmoothOpen ? 0.95 : 0.92);
		_move.BeginAnimation(TranslateTransform.YProperty, null);
		_move.Y = num3;
		_scale.ScaleX = (_scale.ScaleY = startScale);
		new WindowInteropHelper(this).EnsureHandle();
		if (_hwnd != 0)
		{
			Win32.AddExStyle(_hwnd, 0L, Win32.WsExNoActivate);
		}
		ShowActivated = true;
		nint num4 = Win32.ForegroundRoot();
		if (num != 0)
		{
			_before = num;
		}
		else if (num4 != _hwnd)
		{
			_before = num4;
		}
		_parked = false;
		_host.InvalidateMeasure();
		Place(growOnly: false);
		if (!IsVisible)
		{
			Show();
			_host.InvalidateMeasure();
			Place(growOnly: false);
		}
		Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
		{
			if (IsOpen && !_hiding)
			{
				Place(growOnly: false);
			}
		}));
		Perf.Mark("shown");
		if (_hwnd != 0)
		{
			Win32.Activate(_hwnd);
		}
		Activate();
		Perf.Mark("active");
		int generation = _generation;
		Snapshot(on: true);
		var openEase = (SmoothOpen ? Motion.Smooth : Motion.Spring);
		double openMs = (SmoothOpen ? 340.0 : 460.0);
		double fadeMs = (SmoothOpen ? 210.0 : 130.0);
		double fromScale = (SmoothOpen ? 0.95 : 0.92);
		Motion.To(_host, UIElement.OpacityProperty, 1.0, fadeMs, Motion.Out, null, 0.0);
		Motion.To(_scale, ScaleTransform.ScaleXProperty, 1.0, openMs, openEase, null, fromScale);
		Motion.To(_scale, ScaleTransform.ScaleYProperty, 1.0, openMs, openEase, null, fromScale);
		Motion.To(_move, TranslateTransform.YProperty, 0.0, openMs, openEase, () =>
		{
			if (generation == _generation && !_hiding)
			{
				Snapshot(on: false);
			}
		}, num3);
		Shown?.Invoke();
		Perf.Watch(GetType().Name, Motion.Ms(openMs).TotalMilliseconds);
	}

	protected void Refit()
	{
		if (IsOpen && !_hiding)
		{
			Place(growOnly: false);
		}
	}

	protected void RefitGrow()
	{
		if (IsOpen && !_hiding)
		{
			Place(growOnly: true);
		}
	}

	private void Place(bool growOnly)
	{
		if (_hwnd != 0)
		{
			DockWindow? dock = Dock;
			Win32.Display display = dock?.Display ?? Win32.DisplayOf(Win32.PrimaryMonitorHandle());
			double scale = display.Scale;
			if (!double.IsNaN(_autoMaxHeight))
			{
				if (Card.MaxHeight == _autoMaxHeight)
				{
					Card.MaxHeight = double.PositiveInfinity;
				}
				_autoMaxHeight = double.NaN;
			}
			_host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			Size desiredSize = _host.DesiredSize;
			Thickness margin = _host.Margin;
			int num = (int)Math.Ceiling(desiredSize.Width * scale);
			int num2 = (int)Math.Ceiling(desiredSize.Height * scale);
			if (growOnly)
			{
				num = Math.Max(num, _placed.Width);
				num2 = Math.Max(num2, _placed.Height);
			}
			double? atX = _atX;
			double num3;
			if (atX.HasValue)
			{
				double valueOrDefault = atX.GetValueOrDefault();
				num3 = valueOrDefault * scale;
			}
			else
			{
				FrameworkElement anchor = _anchor;
				num3 = ((anchor == null || !anchor.IsVisible || PresentationSource.FromVisual(anchor) == null) ? ((double)display.Bounds.Left + (double)display.Bounds.Width / 2.0) : anchor.PointToScreen(new Point(anchor.ActualWidth / 2.0, 0.0)).X);
			}
			int num6 = dock?.BarTopPx ?? display.Work.Bottom;
			Win32.Rect bounds = display.Bounds;
			num6 = Math.Clamp(num6, bounds.Top + (int)Math.Round(60.0 * scale), bounds.Bottom);
			int numTopMargin = (int)Math.Round(margin.Top * scale);
			int numBotMargin = (int)Math.Round(margin.Bottom * scale);
			int numGap = (int)Math.Round(CardGap * scale);
			int topClear = bounds.Top + (int)Math.Round(8.0 * scale);
			int maxContentPx = Math.Max((int)Math.Round(120.0 * scale), num6 - numGap - topClear);
			double maxCardDip = (double)maxContentPx / Math.Max(0.5, scale);
			if (desiredSize.Height - margin.Top - margin.Bottom > maxCardDip + 0.5)
			{
				Card.MaxHeight = maxCardDip;
				_autoMaxHeight = maxCardDip;
				_host.InvalidateMeasure();
				_host.Measure(new Size(double.PositiveInfinity, maxCardDip + margin.Top + margin.Bottom));
				desiredSize = _host.DesiredSize;
				num = (int)Math.Ceiling(desiredSize.Width * scale);
				num2 = (int)Math.Ceiling(desiredSize.Height * scale);
			}
			int maxWinH = maxContentPx + numTopMargin + numBotMargin;
			if (num2 > maxWinH)
			{
				num2 = maxWinH;
			}
			int num4 = bounds.Left - (int)Math.Round(margin.Left * scale) + (int)Math.Round(8.0 * scale);
			int num5 = Math.Clamp(max: Math.Max(num4, bounds.Right - num + (int)Math.Round(margin.Right * scale) - (int)Math.Round(8.0 * scale)), value: (int)Math.Round(num3 - (double)num / 2.0), min: num4);
			int num7 = num6 - numGap + numBotMargin;
			Win32.Rect rect = new Win32.Rect
			{
				Left = num5,
				Top = num7 - num2,
				Right = num5 + num,
				Bottom = num7
			};
			double num8 = Math.Max(1.0, desiredSize.Width - margin.Left - margin.Right);
			_host.RenderTransformOrigin = new Point(Math.Clamp(((num3 - (double)num5) / scale - margin.Left) / num8, 0.0, 1.0), 1.0);
			ClipAt(rect.Width, num6 - rect.Top);
			if (!rect.Equals(_placed) || !Win32.GetWindowRect(_hwnd, out var rect2) || !rect2.Equals(rect))
			{
				_placed = rect;
				Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, rect.Left, rect.Top, rect.Width, rect.Height, 16u);
			}
		}
	}

	private void Snapshot(bool on)
	{
		if (!on)
		{
			_host.CacheMode = null;
		}
		else if (_host.CacheMode == null)
		{
			_host.CacheMode = new BitmapCache(VisualTreeHelper.GetDpi(this).DpiScaleX)
			{
				SnapsToDevicePixels = true
			};
		}
	}

	private void ClipAt(int width, int height)
	{
		if (_gpu && (width != _regionW || height != _regionH))
		{
			_regionW = width;
			_regionH = height;
			Win32.SetRegion(_hwnd, new Win32.Rect
			{
				Left = 0,
				Top = 0,
				Right = width,
				Bottom = Math.Max(1, height)
			});
		}
	}

	public void Dismiss(bool instant = false, bool handBack = true)
	{
		int generation;
		if (IsOpen && !_hiding)
		{
			_hiding = true;
			_hiddenAt = Environment.TickCount64;
			if (Open == this)
			{
				Open = null;
			}
			Dismissed?.Invoke();
			generation = _generation;
			if (instant)
			{
				Finish();
				return;
			}
			Snapshot(on: true);
			Motion.To(_host, UIElement.OpacityProperty, 0.0, 110.0, Motion.Retreat, Finish);
			Motion.To(_scale, ScaleTransform.ScaleXProperty, 0.97, 130.0, Motion.Retreat);
			Motion.To(_scale, ScaleTransform.ScaleYProperty, 0.97, 130.0, Motion.Retreat);
			Motion.To(_move, TranslateTransform.YProperty, 6.0, 130.0, Motion.Retreat);
		}
		void Finish()
		{
			if (generation == _generation && !_closed)
			{
				_hiding = false;
				DockWindow? dock = Dock;
				if (!Reusable)
				{
					Close();
				}
				else
				{
					if (handBack && IsActive)
					{
						HandBack();
					}
					Park();
				}
				dock?.OnFlyoutClosed();
			}
		}
	}
}
