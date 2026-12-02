using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class WaterNudge : Window
{
	private struct LastInput
	{
		public uint Size;

		public uint Time;
	}

	private static DispatcherTimer? _clock;

	private static DateTime _snoozedUntil;

	private static DateTime _toastFor;

	private static WaterNudge? _open;

	private const double GlassW = 46.0;

	private const double GlassH = 60.0;

	private readonly DockSettings _s;

	private readonly DockWindow _dock;

	private readonly Border _card;

	private readonly TranslateTransform _rise = new TranslateTransform(0.0, 36.0);

	private readonly TranslateTransform _level = new TranslateTransform();

	private readonly ScaleTransform _pop = new ScaleTransform(0.92, 0.92);

	private readonly Canvas _water = new Canvas();

	private readonly Grid _glass = new Grid
	{
		Width = 46.0,
		Height = 60.0
	};

	private readonly TextBlock _title;

	private readonly TextBlock _line;

	private readonly StackPanel _buttons = new StackPanel
	{
		Orientation = Orientation.Horizontal,
		Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
	};

	private readonly DispatcherTimer _wiggle = new DispatcherTimer
	{
		Interval = TimeSpan.FromMinutes(3L)
	};

	private nint _hwnd;

	private bool _leaving;

	public static void Start(DockSettings s)
	{
		if (_clock == null)
		{
			_clock = new DispatcherTimer(DispatcherPriority.Background)
			{
				Interval = TimeSpan.FromSeconds(30L)
			};
			_clock.Tick += (object? _, EventArgs _) =>
			{
				Check(s);
			};
			_clock.Start();
		}
	}

	public static void Answered()
	{
		_open?.Leave(drank: false);
	}

	private static void Check(DockSettings s)
	{
		try
		{
			if (_open != null)
			{
				return;
			}
			DateTime now = DateTime.Now;
			string text = DateTime.Today.ToString("yyyy-MM-dd");
			if (s.WaterDay != text)
			{
				s.WaterDay = text;
				s.WaterCount = 0;
				s.LastDrink = now;
				s.Save();
				WaterIsland.RefreshAll();
			}
			int waterReminderMinutes = s.WaterReminderMinutes;
			bool flag = waterReminderMinutes <= 0;
			if (!flag)
			{
				int hour = now.Hour;
				bool flag2 = ((hour < 8 || hour >= 23) ? true : false);
				flag = flag2;
			}
			if (flag || s.WaterCount >= s.WaterGoal || !DockWindow.All.Any((DockWindow d) => d.L.ShowWater))
			{
				return;
			}
			DateTime dateTime = s.LastDrink.AddMinutes(waterReminderMinutes);
			if (now < dateTime || now < _snoozedUntil || IdleSeconds() > 120.0)
			{
				return;
			}
			DockWindow dockWindow = DockWindow.OnActiveScreen() ?? DockWindow.Current;
			if (dockWindow == null)
			{
				return;
			}
			if (dockWindow.SteppedBack)
			{
				if (_toastFor != dateTime)
				{
					_toastFor = dateTime;
					Notify.Show("Time for a glass of water", Line(s), "water");
				}
			}
			else
			{
				_open = new WaterNudge(s, dockWindow);
				_open.Arrive();
			}
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	private static string Line(DockSettings s)
	{
		int num = (int)Math.Max(0.0, (DateTime.Now - s.LastDrink).TotalMinutes);
		string value;
		if (s.WaterCount != 0)
		{
			value = ((num >= 60) ? $"Your last glass was {num / 60} h {num % 60:00} min ago" : $"Your last glass was {num} min ago");
		}
		else
		{
			value = "No water yet today";
		}
		return $"{value} · {s.WaterCount} of {s.WaterGoal} today";
	}

	[DllImport("user32.dll")]
	private static extern bool GetLastInputInfo(ref LastInput info);

	private static double IdleSeconds()
	{
		LastInput info = new LastInput
		{
			Size = (uint)Marshal.SizeOf<LastInput>()
		};
		if (!GetLastInputInfo(ref info))
		{
			return 0.0;
		}
		return (double)((uint)Environment.TickCount - info.Time) / 1000.0;
	}

	private WaterNudge(DockSettings s, DockWindow dock)
	{
		_s = s;
		_dock = dock;
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		SizeToContent = SizeToContent.WidthAndHeight;
		FontFamily = Ui.Body;
		UseLayoutRounding = true;
		Title = "Tabby water";
		string[] water = ThemeManager.Water;
		Geometry geometry = Geometry.Parse("M0,0 L46,0 L41.2,55.5 Q40.8,60 36.6,60 L9.4,60 Q5.2,60 4.8,55.5 Z");
		geometry.Freeze();
		_water.Clip = geometry;
		_water.Width = 46.0;
		_water.Height = 60.0;
		_water.RenderTransform = _level;
		_water.Children.Add(Wave(water[0], water[1], 0.75, 3.2, 1.2, 3.4));
		_water.Children.Add(Wave(water[2], water[3], 0.9, 2.4, 0.0, 2.3));
		Canvas element = new Canvas
		{
			Width = 46.0,
			Height = 60.0,
			Clip = geometry,
			Children = { (UIElement)_water }
		};
		_glass.Children.Add(new Path
		{
			Data = geometry,
			Fill = new SolidColorBrush(Color.FromArgb(26, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		});
		_glass.Children.Add(element);
		_glass.Children.Add(new Path
		{
			Data = geometry,
			Stroke = new SolidColorBrush(Color.FromArgb(215, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			StrokeThickness = 2.0,
			StrokeLineJoin = PenLineJoin.Round
		});
		_glass.Children.Add(new Line
		{
			X1 = 9.0,
			Y1 = 8.0,
			X2 = 11.5,
			Y2 = 44.0,
			Stroke = new SolidColorBrush(Color.FromArgb(90, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			StrokeThickness = 2.2,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		});
		_glass.VerticalAlignment = VerticalAlignment.Top;
		_glass.Margin = new Thickness(2.0, 2.0, 16.0, 0.0);
		_level.Y = LevelY(s.WaterCount);
		_title = Ui.Label("Time for some water", 15.5, "Text", bold: true, display: true);
		_line = Ui.Label(Line(s), 12.0, "TextDim");
		_line.TextWrapping = TextWrapping.Wrap;
		_line.MaxWidth = 230.0;
		_line.Margin = new Thickness(0.0, 3.0, 0.0, 0.0);
		_buttons.Children.Add(Button("I drank one", () =>
		{
			Leave(drank: true);
		}, main: true));
		_buttons.Children.Add(Button("In 10 min", () =>
		{
			Snooze(10);
		}, main: false));
		StackPanel element2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Children = 
			{
				(UIElement)_title,
				(UIElement)_line,
				(UIElement)_buttons
			}
		};
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition()
			},
			Children = { (UIElement)_glass }
		};
		Grid.SetColumn(element2, 1);
		grid.Children.Add(element2);
		Border border = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(13.0),
			Child = Ui.Icon("\ue711", 10.0, "TextDim"),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, -6.0, -6.0, 0.0),
			Background = Brushes.Transparent
		};
		border.Press(() =>
		{
			Snooze(Math.Max(10, _s.WaterReminderMinutes));
		}, 1.12, 0.88, border);
		Access.Name(border, () => "Not now");
		Grid child = new Grid
		{
			Children = 
			{
				(UIElement)grid,
				(UIElement)border
			}
		};
		Border element3 = new Border
		{
			CornerRadius = new CornerRadius(18.0),
			Padding = new Thickness(16.0, 14.0, 16.0, 14.0),
			Child = child,
			BorderThickness = new Thickness(1.0),
			Effect = new DropShadowEffect
			{
				BlurRadius = 26.0,
				ShadowDepth = 4.0,
				Direction = 270.0,
				Opacity = 0.45,
				Color = Colors.Black
			}
		}.Res(Border.BackgroundProperty, "Preview").Res(Border.BorderBrushProperty, "IslandEdge");
		Border element4 = new Border
		{
			CornerRadius = new CornerRadius(20.0),
			Margin = new Thickness(-2.0),
			BorderThickness = new Thickness(2.0),
			IsHitTestVisible = false,
			BorderBrush = new SolidColorBrush(ThemeManager.WithAlpha(ThemeManager.Hex(water[2]), 0.6))
		};
		_card = new Border
		{
			Child = new Grid
			{
				Children = 
				{
					(UIElement)element4,
					(UIElement)element3
				}
			},
			Opacity = 0.0,
			RenderTransformOrigin = new Point(0.5, 1.0),
			RenderTransform = new TransformGroup
			{
				Children = 
				{
					(Transform)_pop,
					(Transform)_rise
				}
			}
		};
		Content = new Grid
		{
			Margin = new Thickness(24.0, 20.0, 24.0, 28.0),
			Children = { (UIElement)_card }
		};
		_wiggle.Tick += (object? _, EventArgs _) =>
		{
			Wiggle();
		};
		SourceInitialized += (object? _, EventArgs _) =>
		{
			_hwnd = new WindowInteropHelper(this).Handle;
			Win32.AddExStyle(_hwnd, 134217856L, 0L);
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
	}

	private Path Wave(string top, string bottom, double alpha, double amp, double phase, double seconds)
	{
		StreamGeometry streamGeometry = new StreamGeometry();
		using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
		{
			streamGeometryContext.BeginFigure(new Point(0.0, 120.0), isFilled: true, isClosed: true);
			for (double num = 0.0; num <= 92.1; num += 2.0)
			{
				streamGeometryContext.LineTo(new Point(num, amp + amp * Math.Sin(Math.PI * 2.0 * num / 46.0 + phase)), isStroked: true, isSmoothJoin: false);
			}
			streamGeometryContext.LineTo(new Point(92.0, 120.0), isStroked: true, isSmoothJoin: false);
		}
		streamGeometry.Freeze();
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush(ThemeManager.WithAlpha(ThemeManager.Hex(top), alpha), ThemeManager.WithAlpha(ThemeManager.Hex(bottom), Math.Min(1.0, alpha + 0.1)), 90.0);
		linearGradientBrush.Freeze();
		TranslateTransform translateTransform = new TranslateTransform((phase > 0.0) ? (-46.0) : 0.0, 0.0);
		if (Motion.On)
		{
			DoubleAnimation doubleAnimation = new DoubleAnimation(translateTransform.X, (translateTransform.X == 0.0) ? (-46.0) : 0.0, TimeSpan.FromSeconds(seconds))
			{
				RepeatBehavior = RepeatBehavior.Forever
			};
			Timeline.SetDesiredFrameRate(doubleAnimation, 30);
			translateTransform.BeginAnimation(TranslateTransform.XProperty, doubleAnimation);
		}
		return new Path
		{
			Data = streamGeometry,
			Fill = linearGradientBrush,
			RenderTransform = translateTransform
		};
	}

	private double LevelY(int count)
	{
		return (1.0 - Math.Clamp((double)count / (double)Math.Max(1, _s.WaterGoal), 0.0, 1.0)) * 52.0 + 2.0;
	}

	private static Border Button(string text, Action click, bool main)
	{
		TextBlock textBlock = Ui.Label(text, 12.5, main ? "Text" : "TextDim", main);
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		Border e = new Border
		{
			Height = 32.0,
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(14.0, 0.0, 14.0, 0.0),
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			Child = textBlock
		}.Res(Border.BackgroundProperty, main ? "Accent" : "Row");
		if (main)
		{
			textBlock.Foreground = Brushes.White;
		}
		return e.Press(click, 1.04, 0.93);
	}

	private void Arrive()
	{
		Win32.Rect bounds = _dock.Display.Bounds;
		double num = Math.Max(0.5, (double)Win32.GetDpiForSystem() / 96.0);
		Left = ((double)bounds.Left + (double)bounds.Width / 2.0) / num;
		Top = (double)(bounds.Bottom + 3000) / num;
		Show();
		UpdateLayout();
		double dpiScaleX = VisualTreeHelper.GetDpi(this).DpiScaleX;
		int num2 = (int)Math.Ceiling(ActualWidth * dpiScaleX);
		int num3 = (int)Math.Ceiling(ActualHeight * dpiScaleX);
		Border border = _dock.IslandOf("water");
		object obj = ((border != null && border.IsVisible) ? ((object)border) : ((object)_dock));
		Point point = ((Visual)obj).PointToScreen(new Point(((FrameworkElement)obj).ActualWidth / 2.0, 0.0));
		Win32.Rect bounds2 = _dock.Display.Bounds;
		int x = Math.Clamp((int)point.X - num2 / 2, bounds2.Left + 4, Math.Max(bounds2.Left + 4, bounds2.Right - num2 - 4));
		int y = _dock.BarTopPx - num3 + (int)Math.Round(18.0 * dpiScaleX);
		Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, x, y, num2, num3, 16u);
		WaterIsland.RefreshAll();
		Motion.To(_card, UIElement.OpacityProperty, 1.0, 260.0, Motion.Out);
		Motion.To(_rise, TranslateTransform.YProperty, 0.0, 900.0, Motion.Bouncy);
		Motion.To(_pop, ScaleTransform.ScaleXProperty, 1.0, 900.0, Motion.Bouncy);
		Motion.To(_pop, ScaleTransform.ScaleYProperty, 1.0, 900.0, Motion.Bouncy);
		Motion.To(_level, TranslateTransform.YProperty, LevelY(_s.WaterCount), 1400.0, Motion.Bouncy, null, 60.0);
		_wiggle.Start();
	}

	private void Wiggle()
	{
		if (!_leaving && Motion.On)
		{
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames();
			(double, int)[] array = new (double, int)[5]
			{
				(-4.0, 90),
				(4.0, 190),
				(-3.0, 290),
				(2.0, 380),
				(0.0, 470)
			};
			for (int i = 0; i < array.Length; i++)
			{
				var (value, num) = array[i];
				doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(num))));
			}
			RotateTransform rotateTransform = new RotateTransform();
			_glass.RenderTransformOrigin = new Point(0.5, 1.0);
			_glass.RenderTransform = rotateTransform;
			rotateTransform.BeginAnimation(RotateTransform.AngleProperty, doubleAnimationUsingKeyFrames);
			Motion.To(_rise, TranslateTransform.YProperty, 0.0, 700.0, Motion.Bouncy, null, -8.0);
			_line.Text = Line(_s);
		}
	}

	private void Snooze(int minutes)
	{
		_snoozedUntil = DateTime.Now.AddMinutes(minutes);
		Leave(drank: false);
	}

	private void Leave(bool drank)
	{
		if (!_leaving)
		{
			_leaving = true;
			_wiggle.Stop();
			if (_open == this)
			{
				_open = null;
			}
			if (!drank)
			{
				Sink(0.0);
				return;
			}
			WaterIsland.Pour(_s);
			_buttons.IsHitTestVisible = false;
			Motion.Fade(_buttons, 0.0);
			_title.Text = ((_s.WaterCount >= _s.WaterGoal) ? "Goal reached, well done" : "Nice, that's one more");
			_line.Text = $"{_s.WaterCount} of {_s.WaterGoal} glasses today";
			Motion.To(_level, TranslateTransform.YProperty, LevelY(_s.WaterCount), 1100.0, Motion.Bouncy);
			Bubbles();
			Sink(1700.0);
		}
	}

	private void Sink(double afterMs)
	{
		DispatcherTimer t = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(Math.Max(1.0, afterMs))
		};
		t.Tick += (object? _, EventArgs _) =>
		{
			t.Stop();
			Motion.To(_rise, TranslateTransform.YProperty, 40.0, 420.0, Motion.Out);
			Motion.To(_pop, ScaleTransform.ScaleXProperty, 0.94, 420.0, Motion.Out);
			Motion.To(_pop, ScaleTransform.ScaleYProperty, 0.94, 420.0, Motion.Out);
			Motion.To(_card, UIElement.OpacityProperty, 0.0, 320.0, Motion.Out, Close);
		};
		t.Start();
	}

	private void Bubbles()
	{
		if (!Motion.On)
		{
			return;
		}
		Random random = new Random();
		for (int i = 0; i < 9; i++)
		{
			double num = 2.5 + random.NextDouble() * 3.5;
			Ellipse bubble = new Ellipse
			{
				Width = num,
				Height = num,
				Fill = new SolidColorBrush(Color.FromArgb(200, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
				IsHitTestVisible = false,
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Top
			};
			TranslateTransform translateTransform = new TranslateTransform(10.0 + random.NextDouble() * 24.0, 52.0);
			bubble.RenderTransform = translateTransform;
			_glass.Children.Insert(_glass.Children.Count - 1, bubble);
			double value = 650.0 + random.NextDouble() * 650.0;
			DoubleAnimation animation = new DoubleAnimation(52.0, LevelY(_s.WaterCount) - 2.0, TimeSpan.FromMilliseconds(value))
			{
				EasingFunction = Motion.Out,
				BeginTime = TimeSpan.FromMilliseconds(i * 70)
			};
			DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(value))
			{
				BeginTime = TimeSpan.FromMilliseconds(i * 70)
			};
			doubleAnimation.Completed += (object? _, EventArgs _) =>
			{
				_glass.Children.Remove(bubble);
			};
			translateTransform.BeginAnimation(TranslateTransform.YProperty, animation);
			bubble.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
		}
	}

	protected override void OnClosed(EventArgs e)
	{
		_wiggle.Stop();
		if (_open == this)
		{
			_open = null;
		}
		base.OnClosed(e);
	}
}
