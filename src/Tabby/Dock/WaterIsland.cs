using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class WaterIsland : Border, IDisposable
{
	private readonly DockSettings _s;

	private readonly Metrics _m;

	private readonly double _w;

	private readonly double _h;

	private readonly double _amp;

	private readonly Canvas _water = new Canvas
	{
		IsHitTestVisible = false
	};

	private readonly TranslateTransform _level = new TranslateTransform();

	private readonly TextBlock _count;

	private readonly TextBlock _goal;

	private readonly Grid _body = new Grid();

	private readonly DispatcherTimer _minute = new DispatcherTimer
	{
		Interval = TimeSpan.FromMinutes(1L)
	};

	private readonly DropShadowEffect _glow = new DropShadowEffect
	{
		BlurRadius = 18.0,
		ShadowDepth = 0.0,
		Opacity = 0.0,
		Color = Color.FromRgb(79, 182, 232)
	};

	private bool _thirsty;

	private long _pulsedAt;

	private readonly List<(TranslateTransform Move, DoubleAnimation Anim, double From, double To, double Seconds)> _waves = new List<(TranslateTransform, DoubleAnimation, double, double, double)>();

	private readonly List<AnimationClock> _clocks = new List<AnimationClock>();

	private bool _moving;

	private readonly DispatcherTimer _calm = new DispatcherTimer();

	private readonly Border _hold;

	private readonly DispatcherTimer _holdTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(500L)
	};

	private long _downAt;

	private bool _down;

	private bool _held;

	private static readonly List<WaterIsland> Live = new List<WaterIsland>();

	public static void Pour(DockSettings s)
	{
		WaterIsland any = Live.FirstOrDefault();
		if (any != null)
		{
			any.Drink(1, fromCard: true);
			{
				foreach (WaterIsland item in Live.Where((WaterIsland w) => w != any))
				{
					item.Shown(poured: true);
				}
				return;
			}
		}
		s.WaterCount++;
		s.LastDrink = DateTime.Now;
		s.Save();
	}

	public static void RefreshAll()
	{
		foreach (WaterIsland item in Live)
		{
			item.Shown(poured: false);
		}
	}

	private void Shown(bool poured)
	{
		CheckDay();
		Render(poured);
		if (poured)
		{
			Stir(3.0);
			Bubbles();
		}
	}

	public WaterIsland(DockSettings s, Metrics m, bool minimal)
	{
		_s = s;
		_m = m;
		Live.Add(this);
		_w = Math.Round(m.Island * (DockWindow.Compacting ? 1.7 : 2.2));
		_h = m.Island - 2.0;
		_amp = Math.Max(2.0, m.Island * 0.07);
		Width = _w;
		Height = m.Island;
		CornerRadius = new CornerRadius(m.Radius);
		BorderThickness = new Thickness(1.0);
		this.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
		Cursor = Cursors.Hand;
		_body.Clip = new RectangleGeometry(new Rect(0.0, 0.0, _w - 2.0, _h), m.Radius - 1.0, m.Radius - 1.0);
		_water.RenderTransform = _level;
		string[] water = ThemeManager.Water;
		_glow.Color = ThemeManager.Hex(water[2]);
		_water.Children.Add(Wave(water[0], water[1], 0.5, _amp * 1.35, 1.4, 0.0 - _w, 0.0, 5.2));
		_water.Children.Add(Wave(water[2], water[3], 0.62, _amp, 0.0, 0.0, 0.0 - _w, 3.6));
		_body.Children.Add(_water);
		if (minimal)
		{
			_water.Opacity = 0.42;
		}
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		};
		Path element = new Path
		{
			Data = Geometry.Parse("M6,0 C6,0 0,7.2 0,10.6 C0,14 2.7,16 6,16 C9.3,16 12,14 12,10.6 C12,7.2 6,0 6,0 Z"),
			Stretch = Stretch.Uniform,
			Height = m.Font + 1.0,
			Fill = Brushes.White,
			Opacity = 0.92,
			Margin = new Thickness(0.0, 0.0, 7.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		_count = Ui.DockLabel("", m.Font + 2.0, "Text", bold: true, display: true);
		_goal = Ui.DockLabel("", m.Font - 1.5, "Text", bold: false, display: true);
		_goal.Opacity = 0.72;
		_goal.Margin = new Thickness(1.0, 2.0, 0.0, 0.0);
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(_count);
		stackPanel.Children.Add(_goal);
		_body.Children.Add(stackPanel);
		_hold = new Border
		{
			Height = 3.0,
			Width = 0.0,
			CornerRadius = new CornerRadius(1.5),
			Opacity = 0.0,
			IsHitTestVisible = false,
			HorizontalAlignment = HorizontalAlignment.Left,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(m.Radius * 0.6, 0.0, 0.0, 4.0),
			Background = new SolidColorBrush(Color.FromArgb(230, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		};
		_body.Children.Add(_hold);
		Grid grid = new Grid();
		if (IslandButton.Reach > 0.0)
		{
			grid.Children.Add(IslandButton.Apron());
		}
		grid.Children.Add(_body);
		Child = grid;
		Access.Button(this, () =>
		{
			Drink(1);
		});
		Access.Name(this, () => $"Water, {_s.WaterCount} of {_s.WaterGoal} glasses");
		_holdTimer.Tick += (object? _, EventArgs _) =>
		{
			HoldComplete();
		};
		_calm.Tick += (object? _, EventArgs _) =>
		{
			_calm.Stop();
			Settle();
		};
		Loaded += (object _, RoutedEventArgs _) =>
		{
			Stir(4.0);
		};
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(this, 1.04);
			Stir(0.0);
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			if (_down)
			{
				CancelHold();
			}
			Motion.Scale(this, 1.0);
			Stir(2.5);
		};
		MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			StartHold();
		};
		MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			if (_down)
			{
				bool flag = Environment.TickCount64 - _downAt < 480;
				bool held = _held;
				CancelHold();
				Motion.Scale(this, IsMouseOver ? 1.04 : 1.0, 560.0, Motion.Bouncy);
				if ((!held & flag) && IsMouseOver)
				{
					Drink(1);
				}
			}
		};
		MouseRightButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			ShowMenu();
		};
		_minute.Tick += (object? _, EventArgs _) =>
		{
			CheckDay();
		};
		_minute.Start();
		CheckDay();
		Render(animate: false);
	}

	private Path Wave(string top, string bottom, double alpha, double amp, double phase, double from, double to, double seconds)
	{
		StreamGeometry streamGeometry = new StreamGeometry();
		using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
		{
			double y = _h + amp * 4.0;
			streamGeometryContext.BeginFigure(new Point(0.0, y), isFilled: true, isClosed: true);
			for (double num = 0.0; num <= _w * 2.0 + 0.1; num += 2.0)
			{
				streamGeometryContext.LineTo(new Point(num, amp + amp * Math.Sin(Math.PI * 2.0 * num / _w + phase)), isStroked: true, isSmoothJoin: false);
			}
			streamGeometryContext.LineTo(new Point(_w * 2.0, y), isStroked: true, isSmoothJoin: false);
		}
		streamGeometry.Freeze();
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush(ThemeManager.WithAlpha(ThemeManager.Hex(top), alpha), ThemeManager.WithAlpha(ThemeManager.Hex(bottom), alpha + 0.18), 90.0);
		linearGradientBrush.Freeze();
		TranslateTransform translateTransform = new TranslateTransform(from, 0.0);
		Path result = new Path
		{
			Data = streamGeometry,
			Fill = linearGradientBrush,
			RenderTransform = translateTransform
		};
		if (Motion.On)
		{
			DoubleAnimation doubleAnimation = new DoubleAnimation(from, to, TimeSpan.FromSeconds(seconds))
			{
				RepeatBehavior = RepeatBehavior.Forever
			};
			Timeline.SetDesiredFrameRate(doubleAnimation, 30);
			doubleAnimation.Freeze();
			_waves.Add((translateTransform, doubleAnimation, from, to, seconds));
		}
		return result;
	}

	private void Stir(double seconds)
	{
		if (_waves.Count == 0)
		{
			return;
		}
		if (!_moving)
		{
			_moving = true;
			foreach (var wave in _waves)
			{
				double num = Math.Clamp((wave.Move.X - wave.From) / (wave.To - wave.From), 0.0, 1.0);
				AnimationClock animationClock = wave.Anim.CreateClock();
				wave.Move.ApplyAnimationClock(TranslateTransform.XProperty, animationClock);
				animationClock.Controller?.Seek(TimeSpan.FromSeconds(num * wave.Seconds), TimeSeekOrigin.BeginTime);
				_clocks.Add(animationClock);
			}
		}
		_calm.Stop();
		if (!(seconds <= 0.0))
		{
			_calm.Interval = TimeSpan.FromSeconds(seconds);
			_calm.Start();
		}
	}

	private double LevelY(int count)
	{
		return (1.0 - Math.Clamp((double)count / (double)Math.Max(1, _s.WaterGoal), 0.0, 1.0)) * (_h + _amp * 2.4) - _amp * 2.0;
	}

	private void StartHold()
	{
		_down = true;
		_held = false;
		_downAt = Environment.TickCount64;
		Motion.Scale(this, 0.96, 120.0, Motion.Out);
		_holdTimer.Stop();
		_holdTimer.Start();
		if (Motion.On)
		{
			double toValue = _w - 2.0 - _m.Radius * 1.2;
			DoubleAnimation animation = new DoubleAnimation(0.0, toValue, TimeSpan.FromMilliseconds(380L))
			{
				BeginTime = TimeSpan.FromMilliseconds(120L)
			};
			_hold.BeginAnimation(FrameworkElement.WidthProperty, animation);
			_hold.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(100L))
			{
				BeginTime = TimeSpan.FromMilliseconds(120L)
			});
			if (_s.WaterCount > 0)
			{
				_level.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(LevelY(_s.WaterCount - 1), TimeSpan.FromMilliseconds(380L))
				{
					BeginTime = TimeSpan.FromMilliseconds(120L),
					EasingFunction = new SineEase
					{
						EasingMode = EasingMode.EaseInOut
					}
				});
			}
		}
	}

	private void HoldComplete()
	{
		_holdTimer.Stop();
		_held = true;
		Motion.Fade(_hold, 0.0, 220.0, () =>
		{
			_hold.BeginAnimation(FrameworkElement.WidthProperty, null);
		});
		if (_s.WaterCount > 0)
		{
			Drink(-1);
			Motion.Scale(this, 1.06, 160.0, Motion.Out);
			DispatcherTimer t = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(160L)
			};
			t.Tick += (object? _, EventArgs _) =>
			{
				t.Stop();
				Motion.Scale(this, IsMouseOver ? 1.04 : 1.0, 560.0, Motion.Bouncy);
			};
			t.Start();
		}
		else
		{
			Shake();
		}
	}

	private void CancelHold()
	{
		_down = false;
		_holdTimer.Stop();
		if (!_held)
		{
			Motion.Fade(_hold, 0.0, 160.0, () =>
			{
				_hold.BeginAnimation(FrameworkElement.WidthProperty, null);
			});
			Motion.To(_level, TranslateTransform.YProperty, LevelY(_s.WaterCount), 700.0, Motion.Bouncy);
		}
	}

	private void Shake()
	{
		if (Motion.On)
		{
			TranslateTransform item = Motion.Fx(this).Move;
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames();
			(double, int)[] array = new (double, int)[5]
			{
				(-4.0, 60),
				(4.0, 130),
				(-3.0, 200),
				(2.0, 260),
				(0.0, 320)
			};
			for (int i = 0; i < array.Length; i++)
			{
				var (value, num) = array[i];
				doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(value, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(num))));
			}
			item.BeginAnimation(TranslateTransform.XProperty, doubleAnimationUsingKeyFrames);
		}
	}

	private void Render(bool animate)
	{
		_count.Text = _s.WaterCount.ToString(CultureInfo.CurrentCulture);
		_goal.Text = "/" + _s.WaterGoal;
		double num = LevelY(_s.WaterCount);
		if (animate)
		{
			Motion.To(_level, TranslateTransform.YProperty, num, 1100.0, Motion.Bouncy);
		}
		else
		{
			_level.Y = num;
		}
		WaterIsland waterIsland = this;
		object toolTip;
		if (_s.WaterCount >= _s.WaterGoal)
		{
			toolTip = "Daily water goal reached";
		}
		else
		{
			toolTip = (_thirsty ? "Time for a glass of water" : $"{_s.WaterCount} of {_s.WaterGoal} glasses today · click to add, hold to undo");
		}
		waterIsland.ToolTip = toolTip;
	}

	public void Drink(int delta)
	{
		Drink(delta, fromCard: false);
	}

	private void Drink(int delta, bool fromCard)
	{
		CheckDay();
		_s.WaterCount = Math.Max(0, _s.WaterCount + delta);
		if (delta > 0)
		{
			_s.LastDrink = DateTime.Now;
		}
		_s.Save();
		SetThirsty(on: false);
		Render(animate: true);
		Stir((!IsMouseOver) ? 3 : 0);
		if (delta > 0)
		{
			Bubbles();
		}
		if (fromCard)
		{
			return;
		}
		foreach (WaterIsland item in Live.Where((WaterIsland w) => w != this))
		{
			item.Shown(delta > 0);
		}
		if (delta > 0)
		{
			WaterNudge.Answered();
		}
	}

	private void Bubbles()
	{
		if (!Motion.On)
		{
			return;
		}
		Random random = new Random();
		for (int i = 0; i < 6; i++)
		{
			double num = 2.5 + random.NextDouble() * 3.0;
			Ellipse b = new Ellipse
			{
				Width = num,
				Height = num,
				Fill = new SolidColorBrush(Color.FromArgb(170, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
				IsHitTestVisible = false,
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Bottom
			};
			TranslateTransform translateTransform = new TranslateTransform(8.0 + random.NextDouble() * (_w - 20.0), 0.0);
			b.RenderTransform = translateTransform;
			_body.Children.Insert(1, b);
			double value = 700.0 + random.NextDouble() * 600.0;
			DoubleAnimation animation = new DoubleAnimation(0.0, (0.0 - _h) * (0.5 + random.NextDouble() * 0.4), TimeSpan.FromMilliseconds(value))
			{
				EasingFunction = Motion.Out,
				BeginTime = TimeSpan.FromMilliseconds(i * 60)
			};
			DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.0, TimeSpan.FromMilliseconds(value))
			{
				BeginTime = TimeSpan.FromMilliseconds(i * 60)
			};
			doubleAnimation.Completed += (object? _, EventArgs _) =>
			{
				_body.Children.Remove(b);
			};
			translateTransform.BeginAnimation(TranslateTransform.YProperty, animation);
			b.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
		}
	}

	private void CheckDay()
	{
		string text = DateTime.Today.ToString("yyyy-MM-dd");
		if (_s.WaterDay != text)
		{
			_s.WaterDay = text;
			_s.WaterCount = 0;
			_s.LastDrink = DateTime.Now;
			_s.Save();
			Render(animate: true);
		}
		int waterReminderMinutes = _s.WaterReminderMinutes;
		int num;
		if (waterReminderMinutes > 0)
		{
			int hour = DateTime.Now.Hour;
			if (hour >= 8 && hour < 23 && _s.WaterCount < _s.WaterGoal)
			{
				num = (((DateTime.Now - _s.LastDrink).TotalMinutes >= (double)waterReminderMinutes) ? 1 : 0);
				goto IL_00ca;
			}
		}
		num = 0;
		goto IL_00ca;
		IL_00ca:
		bool thirsty = (byte)num != 0;
		SetThirsty(thirsty);
		if (_thirsty && Environment.TickCount64 - _pulsedAt > 300000)
		{
			Pulse(2);
		}
	}

	private void SetThirsty(bool on)
	{
		if (on == _thirsty)
		{
			return;
		}
		_thirsty = on;
		if (on)
		{
			Effect = _glow;
		}
		if (on)
		{
			Pulse(4);
		}
		else
		{
			Motion.To(_glow, DropShadowEffect.OpacityProperty, 0.0, 300.0, null, () =>
			{
				if (!_thirsty)
				{
					Effect = null;
				}
			});
		}
		Render(animate: false);
	}

	private void Pulse(int times)
	{
		_pulsedAt = Environment.TickCount64;
		if (!Motion.On)
		{
			_glow.BeginAnimation(DropShadowEffect.OpacityProperty, null);
			_glow.Opacity = 0.6;
			return;
		}
		DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
		{
			FillBehavior = FillBehavior.HoldEnd
		};
		double num = 0.0;
		SineEase easingFunction = new SineEase
		{
			EasingMode = EasingMode.EaseInOut
		};
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(_glow.Opacity, KeyTime.FromTimeSpan(TimeSpan.Zero)));
		for (int i = 0; i < times; i++)
		{
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(num += 1.4)), easingFunction));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.15, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(num += 1.4)), easingFunction));
		}
		doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.6, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(num + 0.9)), easingFunction));
		Timeline.SetDesiredFrameRate(doubleAnimationUsingKeyFrames, 20);
		_glow.BeginAnimation(DropShadowEffect.OpacityProperty, doubleAnimationUsingKeyFrames);
	}

	private void ShowMenu()
	{
		List<MenuEntry> list = new List<MenuEntry>
		{
			new MenuEntry("\ue710", "Add a glass", () =>
			{
				Drink(1);
			}),
			new MenuEntry("\ue7a7", "Undo last glass", () =>
			{
				Drink(-1);
			}),
			new MenuEntry("\ue72c", "Reset today", () =>
			{
				Drink(-_s.WaterCount);
			}),
			null
		};
		int[] array = new int[5] { 0, 30, 45, 60, 90 };
		foreach (int num2 in array)
		{
			int value = num2;
			list.Add(new MenuEntry("\uea8f", (value == 0) ? "No reminders" : $"Remind every {value} min", () =>
			{
				_s.WaterReminderMinutes = value;
				_s.Save();
				CheckDay();
			}, Danger: false, _s.WaterReminderMinutes == value));
		}
		DockWindow.AddCustomize(list, this);
		MenuFlyout.Show(this, list, $"Water · {_s.WaterCount} of {_s.WaterGoal}");
	}

	private void Settle()
	{
		if (!_moving)
		{
			return;
		}
		_moving = false;
		List<double> list = _waves.Select(((TranslateTransform Move, DoubleAnimation Anim, double From, double To, double Seconds) w) => w.Move.X).ToList();
		foreach (AnimationClock clock in _clocks)
		{
			clock.Controller?.Remove();
		}
		_clocks.Clear();
		for (int num = 0; num < _waves.Count; num++)
		{
			_waves[num].Move.ApplyAnimationClock(TranslateTransform.XProperty, null);
			_waves[num].Move.X = list[num];
		}
	}

	public void Dispose()
	{
		Live.Remove(this);
		_minute.Stop();
		_holdTimer.Stop();
		_calm.Stop();
		Settle();
	}
}
