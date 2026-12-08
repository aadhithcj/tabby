using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class PreviewWindow : Window
{
	private static PreviewWindow? _instance;

	private const int Delay = 170;

	private readonly DispatcherTimer _open = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(170L)
	};

	private readonly DispatcherTimer _close = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(180L)
	};

	private readonly StackPanel _row = new StackPanel
	{
		Orientation = Orientation.Horizontal
	};

	private readonly List<(Thumbnail Thumb, FrameworkElement Slot)> _thumbs = new List<(Thumbnail, FrameworkElement)>();

	private readonly IEasingFunction _ease = Motion.Out;

	private readonly HashSet<nint> _closing = new HashSet<nint>();

	private readonly Stopwatch _clock = new Stopwatch();

	private FrameworkElement? _anchor;

	private Func<(string Name, IReadOnlyList<WindowInfo> Windows)>? _source;

	private Action<WindowInfo>? _activate;

	private (FrameworkElement Anchor, Func<(string, IReadOnlyList<WindowInfo>)> Source, Action<WindowInfo> Activate)? _next;

	private int _fromX;

	private int _fromY;

	private int _toX;

	private int _toY;

	private int _w;

	private int _h;

	private bool _animating;

	private bool _openingFade;

	private nint _hwnd;

	private readonly DispatcherTimer _peekTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(100L)
	};

	private WindowInfo? _peekNext;

	private bool _peeking;

	private static readonly Dictionary<string, List<nint>> Orders = new Dictionary<string, List<nint>>();

	private readonly List<(Border Card, WindowInfo Info)> _cards = new List<(Border, WindowInfo)>();

	private List<WindowInfo> _windows = new List<WindowInfo>();

	private string _name = "";

	private Border? _press;

	private Point _pressAt;

	private int _dragFrom = -1;

	private int _dragTo;

	private double[] _lefts = Array.Empty<double>();

	private double[] _widths = Array.Empty<double>();

	private long _followUntil;

	public static PreviewWindow Instance => _instance ?? (_instance = new PreviewWindow());

	public static bool Showing => _instance?.IsVisible ?? false;

	private PreviewWindow()
	{
		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		Background = new SolidColorBrush(Color.FromRgb(14, 15, 18));
		SizeToContent = SizeToContent.WidthAndHeight;
		FontFamily = Ui.Body;
		SetResourceReference(Control.FontWeightProperty, "PanelWeight");
		UseLayoutRounding = true;
		Ui.SmoothText(this, clearType: false);
		Title = "Tabby preview";
		Content = new Border
		{
			Padding = new Thickness(8.0),
			Child = _row
		}.Res(Border.BackgroundProperty, "Preview");
		_open.Tick += (object? _, EventArgs _) =>
		{
			_open.Stop();
			(FrameworkElement, Func<(string, IReadOnlyList<WindowInfo>)>, Action<WindowInfo>)? next = _next;
			if (next.HasValue)
			{
				var (frameworkElement, source, activate) = next.GetValueOrDefault();
				if (frameworkElement.IsMouseOver || frameworkElement.IsMouseCaptured)
				{
					_next = null;
					_anchor = frameworkElement;
					_source = source;
					_activate = activate;
					Build();
					return;
				}
			}
			_next = null;
		};
		_peekTimer.Tick += (object? _, EventArgs _) =>
		{
			Peek();
		};
		_close.Tick += (object? _, EventArgs _) =>
		{
			_close.Stop();
			if (_press == null)
			{
				Dismiss();
			}
		};
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			_close.Stop();
			_open.Stop();
			_next = null;
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			_close.Start();
		};
		DpiChanged += (object _, DpiChangedEventArgs _) =>
		{
			if (IsVisible)
			{
				Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Build));
			}
		};
		SourceInitialized += (object? _, EventArgs _) =>
		{
			_hwnd = new WindowInteropHelper(this).Handle;
			Win32.AddExStyle(_hwnd, 134217856L, 0L);
			Win32.ExcludeFromPeek(_hwnd);
			Glass.Dark(this);
			RenderGuard.Attach(this, "preview", () => IsVisible);
			HwndSource.FromHwnd(_hwnd)?.AddHook(delegate(nint h, int msg, nint w, nint l, ref bool handled)
			{
				if (msg == 33)
				{
					handled = true;
					return 3;
				}
				return 0;
			});
		};
		Closed += (object? _, EventArgs _) =>
		{
			if (_instance == this)
			{
				_instance = null;
			}
		};
	}

	public void Enter(FrameworkElement anchor, Func<(string, IReadOnlyList<WindowInfo>)> source, Action<WindowInfo> activate)
	{
		Flyout open = Flyout.Open;
		if (open == null || !open.IsMenu || !open.IsVisible)
		{
			_close.Stop();
			_open.Stop();
			if (IsVisible && anchor == _anchor)
			{
				_next = null;
				_anchor = anchor;
				_source = source;
				_activate = activate;
				Build();
			}
			else
			{
				_next = (anchor, source, activate);
				_open.Start();
			}
		}
	}

	public void Leave()
	{
		_open.Stop();
		_next = null;
		if (IsVisible)
		{
			_close.Start();
		}
	}

	private void PeekSoon(WindowInfo info)
	{
		if (_press == null)
		{
			if (info.Minimized)
			{
				EndPeek();
				return;
			}
			_peekNext = info;
			_peekTimer.Stop();
			_peekTimer.Start();
		}
	}

	private void Peek()
	{
		_peekTimer.Stop();
		WindowInfo peekNext = _peekNext;
		if ((object)peekNext != null && IsVisible && Win32.IsWindow(peekNext.Handle))
		{
			_peeking = true;
			Win32.Peek(peekNext.Handle, _hwnd);
		}
	}

	private void EndPeek()
	{
		_peekTimer.Stop();
		_peekNext = null;
		if (_peeking)
		{
			_peeking = false;
			Win32.Unpeek();
		}
	}

	public void Dismiss()
	{
		EndPeek();
		_open.Stop();
		_close.Stop();
		_next = null;
		Stop();
		ClearThumbs();
		_closing.Clear();
		if (IsVisible)
		{
			Hide();
		}
	}

	private void Build()
	{
		if (_anchor == null || _source == null || !_anchor.IsVisible)
		{
			return;
		}
		(string, IReadOnlyList<WindowInfo>) tuple = _source();
		string item = tuple.Item1;
		IReadOnlyList<WindowInfo> item2 = tuple.Item2;
		DockWindow dockWindow = DockWindow.Of(_anchor);
		_closing.RemoveWhere((nint h) => !Win32.IsWindow(h));
		List<WindowInfo> windows = item2.Where((WindowInfo w) => !_closing.Contains(w.Handle) && Win32.IsWindow(w.Handle)).ToList();
		_name = item;
		windows = (_windows = Ordered(item, windows));
		_cards.Clear();
		EndPeek();
		ClearThumbs();
		_row.Children.Clear();
		List<(WindowInfo, Border)> list = new List<(WindowInfo, Border)>();
		int width;
		if (windows.Count == 0)
		{
			TextBlock textBlock = Ui.Label(item, 12.5, "Text", bold: true);
			textBlock.Margin = new Thickness(8.0, 2.0, 8.0, 2.0);
			_row.Children.Add(textBlock);
		}
		else
		{
			foreach (WindowInfo info in windows.Take(4))
			{
				StackPanel stackPanel = new StackPanel
				{
					Width = 216.0,
					Margin = new Thickness(3.0)
				};
				TextBlock textBlock2 = Ui.Label(info.Title, 12.0);
				textBlock2.HorizontalAlignment = HorizontalAlignment.Center;
				textBlock2.TextAlignment = TextAlignment.Center;
				textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
				textBlock2.Margin = new Thickness(22.0, 2.0, 22.0, 7.0);
				stackPanel.Children.Add(textBlock2);
				if (dockWindow != null)
				{
					nint num = Win32.MonitorFromWindow(info.Handle, 2u);
					if (num != 0 && num != dockWindow.Display.Handle)
					{
						TextBlock textBlock3 = Ui.Label("On " + DockWindow.ScreenLabel(Win32.DisplayOf(num)), 10.5, "TextFaint");
						textBlock3.HorizontalAlignment = HorizontalAlignment.Center;
						textBlock3.TextTrimming = TextTrimming.CharacterEllipsis;
						textBlock3.Margin = new Thickness(8.0, -5.0, 8.0, 5.0);
						stackPanel.Children.Add(textBlock3);
					}
				}
				Border close = new Border
				{
					Width = 24.0,
					Height = 24.0,
					CornerRadius = new CornerRadius(12.0, 12.0, 12.0, 12.0),
					Opacity = 0.0,
					Child = Ui.Icon("\ue8bb", 10.5, "TextDim"),
					HorizontalAlignment = HorizontalAlignment.Right,
					VerticalAlignment = VerticalAlignment.Top,
					Margin = new Thickness(0.0, -3.0, -3.0, 0.0)
				};
				close.ToolTip = Ui.Tip("Close window", null, "Or middle-click the window");
				close.Press(() =>
				{
					CloseWindow(info);
				}, 1.1, 0.9, close);
				bool onTop = Win32.IsTopmost(info.Handle);
				TextBlock pinIcon = Ui.Icon(onTop ? "\ue840" : "\ue718", 10.5, onTop ? "Accent" : "TextDim");
				Border pin = new Border
				{
					Width = 24.0,
					Height = 24.0,
					CornerRadius = new CornerRadius(12.0),
					Opacity = (onTop ? 1 : 0),
					Child = pinIcon,
					HorizontalAlignment = HorizontalAlignment.Left,
					VerticalAlignment = VerticalAlignment.Top,
					Margin = new Thickness(-3.0, -3.0, 0.0, 0.0)
				};
				pin.ToolTip = Ui.Tip(PinText(), null, "Stays above your other windows");
				pin.Press(() =>
				{
					onTop = !onTop;
					EndPeek();
					Win32.SetTopmost(info.Handle, onTop);
					Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, 0, 0, 0, 0, 19u);
					_close.Stop();
					Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
					{
						if (IsMouseOver)
						{
							_close.Stop();
						}
					}));
					pinIcon.Text = (onTop ? "\ue840" : "\ue718");
					pinIcon.Res(TextBlock.ForegroundProperty, onTop ? "Accent" : "TextDim");
					pin.ToolTip = Ui.Tip(PinText(), null, "Stays above your other windows");
				}, 1.1, 0.9, pin);
				Access.Name(pin, PinText);
				Border border = new Border
				{
					Height = 126.0,
					CornerRadius = new CornerRadius(10.0)
				}.Res(Border.BackgroundProperty, "Island");
				if (info.Minimized)
				{
					border.Child = Ui.Label("Minimized", 11.0, "TextFaint");
				}
				if (border.Child is TextBlock textBlock4)
				{
					textBlock4.HorizontalAlignment = HorizontalAlignment.Center;
				}
				stackPanel.Children.Add(border);
				Grid grid = new Grid();
				grid.Children.Add(stackPanel);
				grid.Children.Add(close);
				grid.Children.Add(pin);
				Border border2 = new Border
				{
					CornerRadius = new CornerRadius(12.0),
					Padding = new Thickness(5.0),
					Child = grid
				};
				Card(border2, info, windows.Count > 1);
				border2.MouseEnter += (object _, MouseEventArgs _) =>
				{
					if (_press == null)
					{
						Motion.Fade(close, 1.0, 120.0);
						if (!onTop)
						{
							Motion.Fade(pin, 1.0, 120.0);
						}
						PeekSoon(info);
					}
				};
				border2.MouseLeave += (object _, MouseEventArgs _) =>
				{
					if (_press == null)
					{
						Motion.Fade(close, 0.0);
						if (!onTop)
						{
							Motion.Fade(pin, 0.0);
						}
						EndPeek();
					}
				};
				_row.Children.Add(border2);
				_cards.Add((border2, info));
				list.Add((info, border));
				string PinText()
				{
					if (!onTop)
					{
						return "Keep on top";
					}
					return "Stop keeping on top";
				}
			}
			if (windows.Count > 4)
			{
				width = windows.Count - 4;
				TextBlock textBlock5 = Ui.Label("+" + width, 13.0, "TextDim", bold: true);
				textBlock5.Margin = new Thickness(10.0, 0.0, 10.0, 0.0);
				_row.Children.Add(textBlock5);
			}
		}
		bool isVisible = IsVisible;
		if (!isVisible)
		{
			Perf.Start();
			Win32.Rect rect = dockWindow?.Display.Bounds ?? Win32.PrimaryMonitor().Bounds;
			double num2 = Math.Max(0.5, (double)Win32.GetDpiForSystem() / 96.0);
			Left = ((double)rect.Left + (double)rect.Width / 2.0) / num2;
			Top = (double)(rect.Bottom + 3000) / num2;
			Show();
			Perf.Watch("Preview", 187.00000000000003);
		}
		UpdateLayout();
		double dpiScaleX = VisualTreeHelper.GetDpi(this).DpiScaleX;
		_w = (int)Math.Ceiling(ActualWidth * dpiScaleX);
		_h = (int)Math.Ceiling(ActualHeight * dpiScaleX);
		Point point = _anchor.PointToScreen(new Point(_anchor.ActualWidth / 2.0, 0.0));
		Win32.Rect rect2 = dockWindow?.Display.Bounds ?? Win32.PrimaryMonitor().Bounds;
		_toX = Math.Clamp((int)point.X - _w / 2, rect2.Left + 8, Math.Max(rect2.Left + 8, rect2.Right - _w - 8));
		_toY = (dockWindow?.BarTopPx ?? rect2.Bottom) - _h - (int)Math.Round(3.0 * dpiScaleX);
		if (Win32.GetWindowRect(_hwnd, out var rect3) & isVisible)
		{
			_fromX = rect3.Left;
			int maxSlide = (int)Math.Round(36.0 * dpiScaleX);
			int deltaX = _toX - _fromX;
			if (Math.Abs(deltaX) > maxSlide)
			{
				_fromX = _toX - Math.Sign(deltaX) * maxSlide;
			}
			_fromY = _toY;
		}
		else
		{
			_fromX = _toX;
			_fromY = (Motion.On ? (_toY + (int)Math.Round(6.0 * dpiScaleX)) : _toY);
		}
		foreach (var (windowInfo, border3) in list)
		{
			if (windowInfo.Minimized && !Win32.IsWindow(windowInfo.Handle))
			{
				continue;
			}
			Thumbnail thumbnail = Thumbnail.Register(_hwnd, windowInfo.Handle);
			if (thumbnail != null)
			{
				if (!thumbnail.SourceSize(out width, out var _))
				{
					thumbnail.Dispose();
					continue;
				}
				border3.Child = null;
				border3.Background = Brushes.Transparent;
				_thumbs.Add((thumbnail, border3));
			}
		}
		if (!Motion.On)
		{
			_fromX = _toX;
			_fromY = _toY;
			_openingFade = false;
			_row.BeginAnimation(UIElement.OpacityProperty, null);
			_row.Opacity = 1.0;
			UpdateThumbs(byte.MaxValue);
			Move(_toX, _toY);
			Stop();
			return;
		}
		_openingFade = !isVisible;
		if (_openingFade)
		{
			Motion.To(_row, UIElement.OpacityProperty, 1.0, 220.0, Motion.Out, null, 0.15);
		}
		else
		{
			_row.BeginAnimation(UIElement.OpacityProperty, null);
			_row.Opacity = 1.0;
		}
		UpdateThumbs(_openingFade ? (byte)45 : byte.MaxValue);
		Move(_fromX, _fromY);
		if (_fromX != _toX || _fromY != _toY || _openingFade)
		{
			_clock.Restart();
			if (!_animating)
			{
				_animating = true;
				CompositionTarget.Rendering += Tick;
			}
		}
		else
		{
			Stop();
		}
	}

	private void Tick(object? sender, EventArgs e)
	{
		double duration = (_openingFade ? 140.0 : 190.0);
		double num = Math.Min(1.0, _clock.Elapsed.TotalMilliseconds / duration);
		double num2 = _ease.Ease(num);
		int x = (int)Math.Round((double)_fromX + (double)(_toX - _fromX) * num2);
		int y = (int)Math.Round((double)_fromY + (double)(_toY - _fromY) * num2);
		byte alpha = (_openingFade ? (byte)Math.Clamp((int)Math.Round(45.0 + 210.0 * num2), 0, 255) : byte.MaxValue);
		Move(x, y);
		UpdateThumbs(alpha);
		if (num >= 1.0)
		{
			_openingFade = false;
			Stop();
		}
	}

	private void Stop()
	{
		if (_animating)
		{
			_animating = false;
			CompositionTarget.Rendering -= Tick;
		}
	}

	private void Move(int x, int y)
	{
		Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, x, y, _w, _h, 16u);
	}

	private void UpdateThumbs(byte opacity)
	{
		double dpiScaleX = VisualTreeHelper.GetDpi(this).DpiScaleX;
		foreach (var (thumbnail, frameworkElement) in _thumbs)
		{
			if (thumbnail.SourceSize(out var width, out var height))
			{
				Point point = frameworkElement.TranslatePoint(default, this);
				double num = frameworkElement.ActualWidth * dpiScaleX;
				double num2 = frameworkElement.ActualHeight * dpiScaleX;
				double num3 = Math.Min(num / (double)width, num2 / (double)height);
				int num4 = (int)((double)width * num3);
				int num5 = (int)((double)height * num3);
				int num6 = (int)(point.X * dpiScaleX + (num - (double)num4) / 2.0);
				int num7 = (int)(point.Y * dpiScaleX + (num2 - (double)num5) / 2.0);
				thumbnail.Update(num6, num7, num6 + num4, num7 + num5, opacity);
			}
		}
	}

	public static List<WindowInfo> Ordered(string name, IEnumerable<WindowInfo> windows)
	{
		List<WindowInfo> list = windows.ToList();
		if (!Orders.TryGetValue(name, out List<nint> order))
		{
			return list;
		}
		return (from x in list.Select((WindowInfo w, int i) => (w: w, i: i)).OrderBy(((WindowInfo w, int i) x) =>
			{
				int num = order.IndexOf(x.w.Handle);
				return (num < 0) ? (order.Count + x.i) : num;
			})
			select x.w).ToList();
	}

	private void CloseWindow(WindowInfo info)
	{
		if (_closing.Contains(info.Handle))
		{
			return;
		}
		AppsIsland.Close(new _003C_003Ez__ReadOnlySingleElementList<WindowInfo>(info));
		_closing.Add(info.Handle);
		if (Motion.On)
		{
			Border item = _cards.FirstOrDefault(((Border Card, WindowInfo Info) c) => c.Info.Handle == info.Handle).Card;
			if (item != null)
			{
				item.IsHitTestVisible = false;
				Motion.Scale(item, 0.86, 160.0, Motion.Out);
				Motion.Fade(item, 0.0, 150.0, After);
				return;
			}
		}
		After();
		void After()
		{
			if (Enumerable.Count(_windows, (WindowInfo w) => !_closing.Contains(w.Handle)) > 0)
			{
				Build();
			}
			else
			{
				Dismiss();
			}
		}
	}

	public void Mark(nint handle)
	{
		if (!IsVisible)
		{
			return;
		}
		Border item = _cards.FirstOrDefault(((Border Card, WindowInfo Info) c) => c.Info.Handle == handle).Card;
		if (item != null)
		{
			Brush background = item.Background;
			if (background is SolidColorBrush solidColorBrush && !background.IsFrozen)
			{
				Color color = (TryFindResource("Accent") as SolidColorBrush)?.Color ?? Colors.White;
				solidColorBrush.BeginAnimation(SolidColorBrush.ColorProperty, null);
				solidColorBrush.Color = Color.FromArgb(80, color.R, color.G, color.B);
				Motion.Color(solidColorBrush, Color.FromArgb((byte)(item.IsMouseOver ? 20 : 0), byte.MaxValue, byte.MaxValue, byte.MaxValue), 900.0);
				Motion.Hop(item, 5.0);
			}
		}
	}

	private void Card(Border hit, WindowInfo info, bool movable)
	{
		SolidColorBrush tint = new SolidColorBrush(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		hit.Background = tint;
		hit.Cursor = Cursors.Hand;
		hit.MouseEnter += (object _, MouseEventArgs _) =>
		{
			if (_press == null)
			{
				Motion.Color(tint, Color.FromArgb(20, byte.MaxValue, byte.MaxValue, byte.MaxValue), 120.0);
			}
		};
		hit.MouseLeave += (object _, MouseEventArgs _) =>
		{
			if (_press == null)
			{
				Motion.Color(tint, Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 200.0);
			}
		};
		hit.MouseDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ChangedButton == MouseButton.Middle)
			{
				e.Handled = true;
			}
		};
		hit.MouseUp += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ChangedButton == MouseButton.Middle && _press == null && hit.IsMouseOver)
			{
				e.Handled = true;
				CloseWindow(info);
			}
		};
		hit.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			_press = hit;
			_pressAt = e.GetPosition(this);
			tint.BeginAnimation(SolidColorBrush.ColorProperty, null);
			tint.Color = Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue);
			Motion.Scale(hit, 0.97, 110.0, Motion.Out);
			hit.CaptureMouse();
		};
		hit.MouseMove += (object _, MouseEventArgs e) =>
		{
			if (_press == hit)
			{
				double num = e.GetPosition(this).X - _pressAt.X;
				if (((_dragFrom < 0) & movable) && Math.Abs(num) > 6.0)
				{
					StartDrag(hit);
				}
				if (_dragFrom >= 0)
				{
					DragTo(num);
				}
			}
		};
		hit.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			if (_press == hit)
			{
				e.Handled = true;
				bool flag = _dragFrom >= 0;
				_press = null;
				hit.ReleaseMouseCapture();
				Motion.Color(tint, Color.FromArgb((byte)(hit.IsMouseOver ? 20 : 0), byte.MaxValue, byte.MaxValue, byte.MaxValue), 180.0);
				if (flag)
				{
					DropCard();
				}
				else
				{
					Motion.Scale(hit, 1.0, 520.0, Motion.Bouncy);
					if (hit.IsMouseOver)
					{
						Action<WindowInfo>? activate = _activate;
						Dismiss();
						activate?.Invoke(info);
					}
				}
			}
		};
		hit.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			if (_press == hit)
			{
				_press = null;
				Motion.Color(tint, Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 180.0);
				if (_dragFrom >= 0)
				{
					DropCard();
				}
				else
				{
					Motion.Scale(hit, 1.0, 300.0, Motion.Spring);
				}
			}
		};
		Access.Button(hit, () =>
		{
			Action<WindowInfo>? activate = _activate;
			Dismiss();
			activate?.Invoke(info);
		});
	}

	private void StartDrag(Border card)
	{
		_dragFrom = (_dragTo = _cards.FindIndex(((Border Card, WindowInfo Info) c) => c.Card == card));
		if (_dragFrom >= 0)
		{
			EndPeek();
			_lefts = _cards.Select(((Border Card, WindowInfo Info) c) => c.Card.TranslatePoint(default, _row).X).ToArray();
			_widths = _cards.Select(((Border Card, WindowInfo Info) c) => c.Card.ActualWidth).ToArray();
			Panel.SetZIndex(card, 10);
			Motion.Scale(card, 1.04, 260.0, Motion.Spring);
			Follow();
		}
	}

	private void DragTo(double dx)
	{
		int count = _cards.Count;
		double num = _widths[_dragFrom];
		dx = Math.Clamp(dx, _lefts[0] - _lefts[_dragFrom] - 12.0, _lefts[count - 1] + _widths[count - 1] - (_lefts[_dragFrom] + num) + 12.0);
		TranslateTransform item = Motion.Fx(_cards[_dragFrom].Card).Move;
		item.BeginAnimation(TranslateTransform.XProperty, null);
		item.X = dx;
		double num2 = _lefts[_dragFrom] + dx + num / 2.0;
		int i;
		for (i = _dragFrom; i < count - 1 && _lefts[i + 1] + _widths[i + 1] / 2.0 < num2; i++)
		{
		}
		while (i > 0 && _lefts[i - 1] + _widths[i - 1] / 2.0 > num2)
		{
			i--;
		}
		if (i == _dragTo)
		{
			return;
		}
		_dragTo = i;
		for (int j = 0; j < count; j++)
		{
			if (j != _dragFrom)
			{
				double to;
				if (j > _dragFrom && j <= i)
				{
					to = 0.0 - num;
				}
				else
				{
					to = ((j < _dragFrom && j >= i) ? num : 0.0);
				}
				Motion.To(Motion.Fx(_cards[j].Card).Move, TranslateTransform.XProperty, to, 300.0, Motion.Spring);
			}
		}
	}

	private void DropCard()
	{
		int from = _dragFrom;
		int to = _dragTo;
		_dragFrom = -1;
		if (from < 0 || from >= _cards.Count)
		{
			return;
		}
		Border card = _cards[from].Card;
		Motion.Scale(card, 1.0, 260.0, Motion.Spring);
		double to2;
		if (to > from)
		{
			to2 = _lefts[to] + _widths[to] - (_lefts[from] + _widths[from]);
		}
		else
		{
			to2 = ((to < from) ? (_lefts[to] - _lefts[from]) : 0.0);
		}
		Follow();
		Motion.To(Motion.Fx(card).Move, TranslateTransform.XProperty, to2, 200.0, Motion.Out, () =>
		{
			Panel.SetZIndex(card, 0);
			foreach (var card2 in _cards)
			{
				TranslateTransform item = Motion.Fx(card2.Card).Move;
				item.BeginAnimation(TranslateTransform.XProperty, null);
				item.X = 0.0;
			}
			if (from != to && _row.Children.Contains(card))
			{
				(Border, WindowInfo) item2 = _cards[from];
				_cards.RemoveAt(from);
				_cards.Insert(to, item2);
				_row.Children.Remove(card);
				_row.Children.Insert(to, card);
				List<nint> shown = _cards.Select(((Border Card, WindowInfo Info) c) => c.Info.Handle).ToList();
				Dictionary<string, List<nint>> orders = Orders;
				string name = _name;
				List<nint> list = new List<nint>();
				list.AddRange(shown);
				list.AddRange(from w in _windows
					select w.Handle into h
					where !shown.Contains(h)
					select h);
				orders[name] = list;
			}
			UpdateLayout();
			if (IsVisible)
			{
				UpdateThumbs(byte.MaxValue);
			}
		});
	}

	private void Follow()
	{
		bool flag = _followUntil > 0;
		_followUntil = Environment.TickCount64 + 700;
		if (!flag)
		{
			CompositionTarget.Rendering += FollowTick;
		}
	}

	private void FollowTick(object? sender, EventArgs e)
	{
		if (IsVisible)
		{
			UpdateThumbs(byte.MaxValue);
		}
		if (_dragFrom >= 0)
		{
			_followUntil = Environment.TickCount64 + 700;
		}
		if (!IsVisible || Environment.TickCount64 >= _followUntil)
		{
			_followUntil = 0L;
			CompositionTarget.Rendering -= FollowTick;
		}
	}

	private void ClearThumbs()
	{
		foreach (var thumb in _thumbs)
		{
			thumb.Thumb.Dispose();
		}
		_thumbs.Clear();
	}
}
