using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class WelcomeWindow : Window
{
	private static WelcomeWindow? _open;

	private const int Steps = 4;

	private readonly DockWindow _dock;

	private readonly DockSettings _s;

	private readonly double _w;

	private readonly Color _accent;

	private readonly Border _card;

	private readonly ContentControl _stage = new ContentControl();

	private readonly TextBlock _title = Text("", 28.0, byte.MaxValue, bold: true, display: true);

	private readonly TextBlock _sub = Text("", 13.5, 215);

	private readonly TextBlock _stepText = Text("", 11.0, 160, bold: true);

	private readonly StackPanel _progress = new StackPanel
	{
		Orientation = Orientation.Horizontal,
		VerticalAlignment = VerticalAlignment.Center
	};

	private readonly Border _back;

	private readonly Border _later;

	private readonly Border _next;

	private readonly TextBlock _nextText;

	private readonly Logo _logo = new Logo(46.0);

	private readonly ScaleTransform _pop = new ScaleTransform(0.92, 0.92);

	private readonly TranslateTransform _rise = new TranslateTransform(0.0, 50.0);

	private nint _hwnd;

	private int _step = -1;

	private bool _closing;

	private IDockLayout E => _dock.EditLayout();

	public static void Open(DockWindow dock, bool flipThrough = false)
	{
		WelcomeWindow open = _open;
		if (open != null)
		{
			open.Activate();
			return;
		}
		WelcomeWindow w = (_open = new WelcomeWindow(dock));
		w.Arrive();
		if (!flipThrough)
		{
			return;
		}
		DispatcherTimer turn = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(3L)
		};
		turn.Tick += (object? _, EventArgs _) =>
		{
			if (w._closing || w._step >= 3)
			{
				turn.Stop();
			}
			else
			{
				w.Go(w._step + 1);
			}
		};
		turn.Start();
	}

	private WelcomeWindow(DockWindow dock)
	{
		_dock = dock;
		_s = dock.Settings;
		_accent = Glow.Accent;
		_w = Math.Round(600.0 * Math.Max(1.0, Ui.PanelText));
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		SizeToContent = SizeToContent.WidthAndHeight;
		FontFamily = Ui.Body;
		UseLayoutRounding = true;
		Title = "Welcome to Tabby Taskbar";
		StackPanel stackPanel = new StackPanel
		{
			Children = { (UIElement)Hero() }
		};
		_stage.Margin = new Thickness(26.0, 18.0, 26.0, 0.0);
		double num = 0.0;
		Func<FrameworkElement>[] array = new Func<FrameworkElement>[4] { HelloPage, LookPage, WidgetsPage, HomePage };
		for (int i = 0; i < array.Length; i++)
		{
			FrameworkElement frameworkElement = array[i]();
			frameworkElement.Measure(new Size(_w - 52.0, double.PositiveInfinity));
			num = Math.Max(num, frameworkElement.DesiredSize.Height);
		}
		_stage.Height = Math.Ceiling(num) + 4.0;
		stackPanel.Children.Add(_stage);
		Grid grid = new Grid
		{
			Margin = new Thickness(26.0, 16.0, 22.0, 22.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(_progress);
		_back = Ghost("Back", () =>
		{
			Go(_step - 1);
		});
		Grid.SetColumn(_back, 1);
		grid.Children.Add(_back);
		_later = Ghost("Maybe later", () =>
		{
			Finish(false);
		});
		_later.ToolTip = Ui.Tip("Maybe later", null, "The tour comes back the next time Tabby starts");
		Grid.SetColumn(_later, 2);
		grid.Children.Add(_later);
		_nextText = new TextBlock
		{
			FontFamily = Ui.Body,
			FontSize = Ui.T(14.0),
			FontWeight = Ui.PanelStrong,
			Foreground = Glow.InkOn(_accent),
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock arrow = new TextBlock
		{
			Text = "\ue72a",
			FontFamily = Ui.Icons,
			FontSize = 11.0,
			Foreground = Glow.InkOn(_accent),
			Margin = new Thickness(9.0, 1.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		_next = new Border
		{
			Height = 42.0,
			Padding = new Thickness(22.0, 0.0, 20.0, 0.0),
			CornerRadius = new CornerRadius(21.0),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			Child = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center,
				Children = 
				{
					(UIElement)_nextText,
					(UIElement)arrow
				}
			},
			Background = new LinearGradientBrush(Glow.Lighten(_accent, 0.12), Glow.Mix(_accent, Colors.Black, 0.08), 0.0),
			Effect = new DropShadowEffect
			{
				BlurRadius = 18.0,
				ShadowDepth = 2.0,
				Direction = 270.0,
				Opacity = 0.5,
				Color = _accent
			}
		};
		_next.Press(Next, 1.05);
		_next.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.To(Motion.Fx(arrow).Move, TranslateTransform.XProperty, 4.0, 360.0, Motion.Bouncy);
		};
		_next.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.To(Motion.Fx(arrow).Move, TranslateTransform.XProperty, 0.0, 360.0, Motion.Spring);
		};
		Access.Name(_next, () => _nextText.Text);
		Grid.SetColumn(_next, 3);
		grid.Children.Add(_next);
		stackPanel.Children.Add(grid);
		_card = new Border
		{
			Width = _w,
			CornerRadius = new CornerRadius(26.0),
			BorderThickness = new Thickness(1.0),
			Child = stackPanel,
			Background = new LinearGradientBrush(Color.FromRgb(27, 27, 36), Color.FromRgb(16, 16, 21), 90.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			Effect = new DropShadowEffect
			{
				BlurRadius = 44.0,
				ShadowDepth = 10.0,
				Direction = 270.0,
				Opacity = 0.55,
				Color = Colors.Black
			},
			RenderTransformOrigin = new Point(0.5, 1.0),
			Opacity = 0.0,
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
			Margin = new Thickness(40.0, 30.0, 40.0, 40.0),
			Children = { (UIElement)_card }
		};
		Ui.SmoothText(this, clearType: false);
		PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				Finish(null);
				e.Handled = true;
			}
			else
			{
				Key key = e.Key;
				if ((key == Key.Return || key == Key.Right) ? true : false)
				{
					Next();
					e.Handled = true;
				}
				else if (e.Key == Key.Left && _step > 0)
				{
					Go(_step - 1);
					e.Handled = true;
				}
			}
		};
		SourceInitialized += (object? _, EventArgs _) =>
		{
			_hwnd = new WindowInteropHelper(this).Handle;
			Win32.AddExStyle(_hwnd, 128L, 0L);
		};
		Closed += (object? _, EventArgs _) =>
		{
			if (_open == this)
			{
				_open = null;
			}
		};
	}

	private FrameworkElement Hero()
	{
		Canvas element = Glow.Sky(_w, 170.0, _accent);
		_logo.Lit(on: true);
		_logo.VerticalAlignment = VerticalAlignment.Top;
		_logo.Margin = new Thickness(0.0, 4.0, 18.0, 0.0);
		TranslateTransform translateTransform = new TranslateTransform();
		_logo.RenderTransform = translateTransform;
		Glow.Loop(translateTransform, TranslateTransform.YProperty, -5.0, 2.2);
		_title.TextWrapping = TextWrapping.Wrap;
		_sub.TextWrapping = TextWrapping.Wrap;
		_sub.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		_stepText.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
		StackPanel element2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Top,
			Children = 
			{
				(UIElement)_stepText,
				(UIElement)_title,
				(UIElement)_sub
			}
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(28.0, 28.0, 60.0, 0.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.Children.Add(_logo);
		Grid.SetColumn(element2, 1);
		grid.Children.Add(element2);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(12.0, 5.0, 12.0, 5.0),
			Background = new SolidColorBrush(Color.FromArgb(46, 0, 0, 0)),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 14.0, 14.0, 0.0),
			Child = Text("Skip", 12.0, 220, bold: true)
		};
		border.Press(() =>
		{
			Finish(null);
		}, 1.06, 0.92, border);
		border.ToolTip = Ui.Tip("Skip", null, "Everything here is in Customize too");
		Access.Name(border, () => "Skip");
		return new Border
		{
			CornerRadius = new CornerRadius(25.0, 25.0, 0.0, 0.0),
			ClipToBounds = true,
			Child = new Grid
			{
				Height = 170.0,
				Children = 
				{
					(UIElement)element,
					(UIElement)grid,
					(UIElement)border
				}
			}
		}.Also((Border b) =>
		{
			b.Clip = new RectangleGeometry(new Rect(0.0, 0.0, _w - 2.0, 170.0), 25.0, 25.0);
		});
	}

	private void Next()
	{
		if (_step < 3)
		{
			Go(_step + 1);
		}
		else
		{
			Finish(true);
		}
	}

	private void Go(int step)
	{
		if (step < 0 || step >= 4 || step == _step)
		{
			return;
		}
		int step2 = _step;
		_step = step;
		var (text, text2, func) = step switch
		{
			0 => ("Welcome to Tabby Taskbar", "A faster, calmer taskbar that's all yours. Let's make it feel like home. It takes less than a minute.", (Func<FrameworkElement>)HelloPage), 
			1 => ("Pick your look", "Watch your taskbar change as you choose. Nothing is final.", LookPage), 
			2 => ("Choose your widgets", "Tap to add or take away. Each one opens with a click.", WidgetsPage), 
			_ => ("Make it home", "Two last touches, then a one-minute tour if you'd like.", HomePage), 
		};
		_stepText.Text = ((step == 0) ? "HELLO" : $"STEP {step} OF {3}");
		_title.Text = text;
		_sub.Text = text2;
		FrameworkElement frameworkElement = func();
		_stage.Content = frameworkElement;
		_back.Visibility = ((step == 0) ? Visibility.Collapsed : Visibility.Visible);
		_later.Visibility = ((step != 3) ? Visibility.Collapsed : Visibility.Visible);
		TextBlock nextText = _nextText;
		nextText.Text = step switch
		{
			0 => "Let's set it up", 
			3 => "Show me around", 
			_ => "Next", 
		};
		Progress();
		if (step2 >= 0 && Motion.On)
		{
			double value = ((step2 < step) ? 30 : (-30));
			UIElement[] array = new UIElement[2] { _title, _sub };
			for (int i = 0; i < array.Length; i++)
			{
				Motion.To(array[i], UIElement.OpacityProperty, 1.0, 260.0, Motion.Out, null, 0.0);
			}
			Motion.To(frameworkElement, UIElement.OpacityProperty, 1.0, 240.0, Motion.Out, null, 0.0);
			Motion.To(Motion.Fx(frameworkElement).Move, TranslateTransform.XProperty, 0.0, 520.0, Motion.Spring, null, value);
		}
	}

	private void Progress()
	{
		_progress.Children.Clear();
		for (int i = 0; i < 4; i++)
		{
			int at = i;
			Border child = new Border
			{
				Height = 6.0,
				Width = ((i == _step) ? 26 : 8),
				CornerRadius = new CornerRadius(3.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
				Cursor = Cursors.Hand,
				Background = ((i <= _step) ? new SolidColorBrush(_accent) : new SolidColorBrush(Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue)))
			};
			Border border = new Border
			{
				Padding = new Thickness(0.0, 10.0, 0.0, 10.0),
				Background = Brushes.Transparent,
				Child = child
			};
			border.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
			{
				Go(at);
			};
			_progress.Children.Add(border);
		}
	}

	private FrameworkElement HelloPage()
	{
		string text = (_s.WinKeyOpensV ? "Press the Windows key" : "Click the glowing logo");
		return new StackPanel
		{
			Children = 
			{
				(UIElement)Feature("\ue721", "#2EE6C5", "Find anything, fast", text + " and type: apps, files, settings, open windows, even quick sums."),
				(UIElement)Feature("\ue7c4", "#5EC8F2", "Every window at a glance", "Rest on an app to peek at its windows. Pin one on top, or flip through them with the wheel."),
				(UIElement)Feature("\ueca5", "#FFB547", "Widgets that help", "Tasks, weather, music, focus and water reminders, right on your taskbar."),
				(UIElement)Feature("\ue790", "#3DD9B3", "Truly yours", "Styles, colors and layouts, all changed live. Everything you set is kept.")
			}
		};
	}

	private static FrameworkElement Feature(string glyph, string hex, string title, string text)
	{
		Color color = ThemeManager.Hex(hex);
		Border tile = Glow.Tile(glyph, color, 42.0, 17.0);
		tile.VerticalAlignment = VerticalAlignment.Top;
		StackPanel element = new StackPanel
		{
			Margin = new Thickness(14.0, 1.0, 0.0, 0.0),
			Children = 
			{
				(UIElement)Text(title, 15.0, byte.MaxValue, bold: true, display: true),
				(UIElement)Text(text, 12.5, 175).Also((TextBlock t) =>
				{
					t.TextWrapping = TextWrapping.Wrap;
					t.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
				})
			}
		};
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.Children.Add(tile);
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		SolidColorBrush wash = new SolidColorBrush(Color.FromArgb(0, color.R, color.G, color.B));
		Border border = new Border();
		border.Padding = new Thickness(10.0, 8.0, 12.0, 8.0);
		border.CornerRadius = new CornerRadius(16.0);
		border.Background = wash;
		border.Child = grid;
		border.Margin = new Thickness(-10.0, 0.0, -10.0, 2.0);
		border.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.Color(wash, Color.FromArgb(26, color.R, color.G, color.B), 200.0);
			Motion.Scale(tile, 1.08, 420.0, Motion.Bouncy);
		};
		border.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Color(wash, Color.FromArgb(0, color.R, color.G, color.B), 260.0);
			Motion.Scale(tile, 1.0, 420.0, Motion.Spring);
		};
		return border;
	}

	private FrameworkElement LookPage()
	{
		StackPanel stackPanel = new StackPanel();
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 3,
			Margin = new Thickness(-5.0, 0.0, -5.0, 0.0)
		};
		List<(CustomizePanel.DockStyle Style, Border Card, Border Badge)> cards = new List<(CustomizePanel.DockStyle, Border, Border)>();
		CustomizePanel.DockStyle[] styles = CustomizePanel.Styles;
		foreach (CustomizePanel.DockStyle st in styles)
		{
			Grid element = CustomizePanel.StyleArt(st, _dock.L.Minimal, 70.0);
			StackPanel element2 = new StackPanel
			{
				Margin = new Thickness(6.0, 8.0, 4.0, 4.0),
				Children = 
				{
					(UIElement)Text(st.Name, 13.5, byte.MaxValue, bold: true),
					(UIElement)Text(st.Tagline, 11.0, 160).Also((TextBlock t) =>
					{
						t.TextWrapping = TextWrapping.Wrap;
					})
				}
			};
			Border border = new Border
			{
				Width = 22.0,
				Height = 22.0,
				CornerRadius = new CornerRadius(11.0),
				Background = new SolidColorBrush(_accent),
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, 6.0, 6.0, 0.0),
				Child = new TextBlock
				{
					Text = "\ue73e",
					FontFamily = Ui.Icons,
					FontSize = 10.0,
					Foreground = Glow.InkOn(_accent),
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			};
			Grid child = new Grid
			{
				Children = 
				{
					(UIElement)new StackPanel
					{
						Children = 
						{
							(UIElement)element,
							(UIElement)element2
						}
					},
					(UIElement)border
				}
			};
			Border border2 = new Border
			{
				Padding = new Thickness(6.0),
				Margin = new Thickness(5.0, 0.0, 5.0, 0.0),
				CornerRadius = new CornerRadius(18.0),
				BorderThickness = new Thickness(1.5),
				Child = child,
				Effect = new DropShadowEffect
				{
					BlurRadius = 20.0,
					ShadowDepth = 0.0,
					Opacity = 0.0,
					Color = _accent
				}
			};
			border2.Press(() =>
			{
				if (!Wearing(st))
				{
					IDockLayout e = E;
					bool? minimal = st.Minimal;
					if (minimal.HasValue)
					{
						bool valueOrDefault = minimal == true;
						e.Minimal = valueOrDefault;
					}
					e.Layout = st.Layout;
					e.Size = st.Size;
					e.IconSize = st.Size;
					e.BarPx = 0.0;
					e.IslandPx = 0.0;
					e.IconPx = 0.0;
					if (st.Bold)
					{
						_s.BoldText = true;
					}
					Apply(rebuild: true);
					Paint();
				}
			}, 1.03, 0.96);
			Access.Name(border2, () => (!Wearing(st)) ? st.Name : (st.Name + ", selected"));
			cards.Add((st, border2, border));
			uniformGrid.Children.Add(border2);
		}
		Paint();
		stackPanel.Children.Add(uniformGrid);
		stackPanel.Children.Add(Text("ACCENT COLOR", 11.0, 150, bold: true).Also((TextBlock t) =>
		{
			t.Margin = new Thickness(2.0, 22.0, 0.0, 10.0);
		}));
		WrapPanel wrapPanel = new WrapPanel();
		List<(string Hex, Border Ring)> rings = new List<(string, Border)>();
		string[] accents = ThemeManager.Accents;
		foreach (string hex in accents)
		{
			Color color = ThemeManager.Hex(hex);
			Border border3 = new Border
			{
				Width = 38.0,
				Height = 38.0,
				CornerRadius = new CornerRadius(19.0),
				BorderThickness = new Thickness(2.5),
				Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
				Child = new Ellipse
				{
					Width = 26.0,
					Height = 26.0,
					Fill = new LinearGradientBrush(Glow.Lighten(color, 0.2), color, 60.0)
				},
				Effect = new DropShadowEffect
				{
					BlurRadius = 16.0,
					ShadowDepth = 0.0,
					Opacity = 0.0,
					Color = color
				}
			};
			border3.Press(() =>
			{
				_s.Accent = hex;
				Apply(rebuild: false);
				PaintRings();
			}, 1.12, 0.9);
			AutomationProperties.SetName(border3, "Accent " + hex);
			rings.Add((hex, border3));
			wrapPanel.Children.Add(border3);
		}
		PaintRings();
		stackPanel.Children.Add(wrapPanel);
		return stackPanel;
		void Paint()
		{
			foreach (var item4 in cards)
			{
				CustomizePanel.DockStyle item = item4.Style;
				Border item2 = item4.Card;
				Border item3 = item4.Badge;
				bool flag = Wearing(item);
				item2.BorderBrush = (flag ? new SolidColorBrush(_accent) : new SolidColorBrush(Color.FromArgb(26, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
				item2.Background = new SolidColorBrush(flag ? Color.FromArgb(34, _accent.R, _accent.G, _accent.B) : Color.FromArgb(10, byte.MaxValue, byte.MaxValue, byte.MaxValue));
				((DropShadowEffect)item2.Effect).Opacity = (flag ? 0.55 : 0.0);
				item3.Visibility = ((!flag) ? Visibility.Hidden : Visibility.Visible);
			}
		}
		void PaintRings()
		{
			foreach (var item5 in rings)
			{
				string item = item5.Hex;
				Border item2 = item5.Ring;
				bool flag = item == _s.Accent;
				item2.BorderBrush = (flag ? Brushes.White : Brushes.Transparent);
				((DropShadowEffect)item2.Effect).Opacity = (flag ? 0.8 : 0.0);
			}
		}
	}

	private bool Wearing(CustomizePanel.DockStyle st)
	{
		IDockLayout l = _dock.L;
		bool? minimal = st.Minimal;
		if (minimal.HasValue)
		{
			bool valueOrDefault = minimal == true;
			if (l.Minimal != valueOrDefault)
			{
				goto IL_00b2;
			}
		}
		if (l.Layout == st.Layout && l.Size == st.Size && l.IconSize == st.Size && (!st.Bold || _s.BoldText) && l.BarPx == 0.0 && l.IslandPx == 0.0)
		{
			return l.IconPx == 0.0;
		}
		goto IL_00b2;
		IL_00b2:
		return false;
	}

	private FrameworkElement WidgetsPage()
	{
		UniformGrid grid = new UniformGrid
		{
			Columns = 2,
			Margin = new Thickness(-5.0, 0.0, -5.0, 0.0)
		};
		Add("\ue9d5", "#2EE6C5", "To-do", "Tasks and reminders", (IDockLayout l) => l.ShowTodo, (IDockLayout l, bool v) =>
		{
			l.ShowTodo = v;
		});
		Add("\ue706", "#FFB547", "Weather", "Now and the week ahead", (IDockLayout l) => l.ShowWeather, (IDockLayout l, bool v) =>
		{
			l.ShowWeather = v;
		});
		Add("\uec4f", "#FF6FA8", "Now playing", "Song and controls", (IDockLayout l) => l.ShowMedia, (IDockLayout l, bool v) =>
		{
			l.ShowMedia = v;
		});
		Add("\ue916", "#FF8A5B", "Focus timer", "Sessions and breaks", (IDockLayout l) => l.ShowFocus, (IDockLayout l, bool v) =>
		{
			l.ShowFocus = v;
		});
		Add("drop", "#4FC3F7", "Water", "A glass at a time", (IDockLayout l) => l.ShowWater, (IDockLayout l, bool v) =>
		{
			l.ShowWater = v;
		});
		Add("\ue701", "#3DD9B3", "Quick toggles", "Wi-Fi, sound and more", (IDockLayout l) => l.ShowToggles, (IDockLayout l, bool v) =>
		{
			l.ShowToggles = v;
		});
		if (SystemState.Battery().HasBattery)
		{
			Add("\ue83f", "#7FD46B", "Battery", "Charge at a glance", (IDockLayout l) => l.ShowBattery, (IDockLayout l, bool v) =>
			{
				l.ShowBattery = v;
			});
		}
		Add("\ue121", "#A8B4FF", "Clock", "Time and calendar", (IDockLayout l) => l.ShowClock, (IDockLayout l, bool v) =>
		{
			l.ShowClock = v;
		});
		return grid;
		void Add(string glyph, string hex, string name, string what, Func<IDockLayout, bool> get, Action<IDockLayout, bool> set)
		{
			grid.Children.Add(Widget(glyph, ThemeManager.Hex(hex), name, what, () => get(_dock.L), (bool v) =>
			{
				set(E, v);
				Apply(rebuild: true);
			}));
		}
	}

	private Border Widget(string glyph, Color color, string name, string what, Func<bool> on, Action<bool> set)
	{
		Border tile = Glow.Tile(glyph, color, 38.0, 16.0);
		tile.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		StackPanel element = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Children = 
			{
				(UIElement)Text(name, 13.5, byte.MaxValue, bold: true),
				(UIElement)Text(what, 11.0, 160)
			}
		};
		Border tick = new Border
		{
			Width = 22.0,
			Height = 22.0,
			CornerRadius = new CornerRadius(11.0),
			BorderThickness = new Thickness(1.5),
			VerticalAlignment = VerticalAlignment.Center,
			Child = new TextBlock
			{
				Text = "\ue73e",
				FontFamily = Ui.Icons,
				FontSize = 10.0,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				Foreground = Glow.InkOn(_accent)
			}
		};
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(tile);
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		Grid.SetColumn(tick, 2);
		grid.Children.Add(tick);
		Border chip = new Border
		{
			CornerRadius = new CornerRadius(16.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(10.0, 9.0, 12.0, 9.0),
			Margin = new Thickness(5.0, 0.0, 5.0, 10.0),
			Child = grid
		};
		chip.Press(() =>
		{
			set(!on());
			Paint();
			Motion.Hop(tile, 5.0);
		}, 1.03, 0.95);
		Access.Name(chip, () => name + ", " + (on() ? "on the taskbar" : "off"));
		Paint();
		return chip;
		void Paint()
		{
			bool flag = on();
			Glow.Light(tile, color, flag);
			chip.Background = new SolidColorBrush(flag ? Color.FromArgb(24, color.R, color.G, color.B) : Color.FromArgb(8, byte.MaxValue, byte.MaxValue, byte.MaxValue));
			chip.BorderBrush = new SolidColorBrush(flag ? Color.FromArgb(110, color.R, color.G, color.B) : Color.FromArgb(22, byte.MaxValue, byte.MaxValue, byte.MaxValue));
			tick.Background = (flag ? new SolidColorBrush(_accent) : Brushes.Transparent);
			tick.BorderBrush = (flag ? new SolidColorBrush(_accent) : new SolidColorBrush(Color.FromArgb(70, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
			tick.Child.Opacity = (flag ? 1 : 0);
		}
	}

	private FrameworkElement HomePage()
	{
		StackPanel stackPanel = new StackPanel
		{
			Children = 
			{
				(UIElement)Choice(WindowsKey(), "Windows key opens Tabby", "Tap it alone for search. Win + any other key works as always.", _s.WinKeyOpensV, (bool v) =>
				{
					_s.WinKeyOpensV = v;
					WinKey.Set(v);
					_s.Save();
				}),
				(UIElement)Choice(Glow.Tile("\ue7e8", ThemeManager.Hex("#7FD46B"), 46.0), "Start with Windows", "Your taskbar is ready the moment you sign in.", _s.StartWithWindows, (bool v) =>
				{
					_s.StartWithWindows = v;
					SystemState.SetStartWithWindows(v);
					_s.Save();
				})
			}
		};
		Border element = Glow.Tile("\ue7be", _accent, 46.0);
		StackPanel element2 = new StackPanel
		{
			Margin = new Thickness(14.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Children = 
			{
				(UIElement)Text("A one-minute tour", 15.0, byte.MaxValue, bold: true, display: true),
				(UIElement)Text("It points at the taskbar itself, and you try each thing once. Four quick steps.", 12.5, 175).Also((TextBlock t) =>
				{
					t.TextWrapping = TextWrapping.Wrap;
				})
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
			Children = { (UIElement)element }
		};
		Grid.SetColumn(element2, 1);
		grid.Children.Add(element2);
		stackPanel.Children.Add(new Border
		{
			Margin = new Thickness(0.0, 14.0, 0.0, 0.0),
			Padding = new Thickness(14.0, 12.0, 14.0, 12.0),
			CornerRadius = new CornerRadius(18.0),
			Child = grid,
			Background = new LinearGradientBrush(Color.FromArgb(40, _accent.R, _accent.G, _accent.B), Color.FromArgb(10, _accent.R, _accent.G, _accent.B), 0.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(70, _accent.R, _accent.G, _accent.B)),
			BorderThickness = new Thickness(1.0)
		});
		return stackPanel;
	}

	private static FrameworkElement Choice(FrameworkElement art, string name, string hint, bool on, Action<bool> changed)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition(),
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			}
		};
		art.VerticalAlignment = VerticalAlignment.Center;
		grid.Children.Add(art);
		StackPanel element = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(14.0, 0.0, 12.0, 0.0),
			Children = 
			{
				(UIElement)Text(name, 14.5, byte.MaxValue, bold: true),
				(UIElement)Text(hint, 12.0, 170).Also((TextBlock t) =>
				{
					t.TextWrapping = TextWrapping.Wrap;
				})
			}
		};
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		ToggleButton toggleButton = Ui.Switch(on, changed);
		toggleButton.VerticalAlignment = VerticalAlignment.Center;
		AutomationProperties.SetName(toggleButton, name);
		Grid.SetColumn(toggleButton, 2);
		grid.Children.Add(toggleButton);
		return grid;
	}

	private FrameworkElement WindowsKey()
	{
		Grid grid = new Grid
		{
			Width = 17.0,
			Height = 17.0
		};
		for (int i = 0; i < 4; i++)
		{
			Border element = new Border
			{
				Width = 8.0,
				Height = 8.0,
				CornerRadius = new CornerRadius(1.0),
				Background = new SolidColorBrush(Glow.Lighten(_accent, 0.35)),
				HorizontalAlignment = ((i % 2 != 0) ? HorizontalAlignment.Right : HorizontalAlignment.Left),
				VerticalAlignment = ((i >= 2) ? VerticalAlignment.Bottom : VerticalAlignment.Top)
			};
			grid.Children.Add(element);
		}
		Border border = new Border
		{
			Width = 46.0,
			Height = 42.0,
			CornerRadius = new CornerRadius(10.0),
			Child = grid,
			VerticalAlignment = VerticalAlignment.Top,
			Background = new LinearGradientBrush(Color.FromRgb(58, 61, 76), Color.FromRgb(36, 38, 49), 90.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0)
		};
		TranslateTransform translateTransform = (TranslateTransform)(border.RenderTransform = new TranslateTransform());
		Grid result = new Grid
		{
			Width = 46.0,
			Height = 46.0,
			Children = 
			{
				(UIElement)new Border
				{
					Height = 42.0,
					CornerRadius = new CornerRadius(10.0),
					VerticalAlignment = VerticalAlignment.Bottom,
					Background = new SolidColorBrush(Color.FromRgb(20, 21, 28)),
					Effect = new DropShadowEffect
					{
						BlurRadius = 14.0,
						ShadowDepth = 0.0,
						Opacity = 0.6,
						Color = _accent
					}
				},
				(UIElement)border
			}
		};
		if (Motion.On)
		{
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
			{
				RepeatBehavior = RepeatBehavior.Forever
			};
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.8))));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(3.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(1.9)), new QuadraticEase()));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.15)), new QuadraticEase()));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.6))));
			Timeline.SetDesiredFrameRate(doubleAnimationUsingKeyFrames, 30);
			translateTransform.BeginAnimation(TranslateTransform.YProperty, doubleAnimationUsingKeyFrames);
		}
		return result;
	}

	private static TextBlock Text(string text, double size, byte alpha, bool bold = false, bool display = false)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = Ui.T(size),
			FontFamily = (display ? Ui.Display : Ui.Body),
			FontWeight = (bold ? Ui.PanelStrong : Ui.PanelRegular),
			Foreground = new SolidColorBrush(Color.FromArgb(alpha, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		};
	}

	private static Border Ghost(string text, Action act)
	{
		Border b = new Border
		{
			CornerRadius = new CornerRadius(21.0),
			Height = 42.0,
			Padding = new Thickness(16.0, 0.0, 16.0, 0.0),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			Background = Brushes.Transparent,
			Child = Text(text, 13.5, 200, bold: true).Also((TextBlock t) =>
			{
				t.VerticalAlignment = VerticalAlignment.Center;
			})
		};
		b.MouseEnter += (object _, MouseEventArgs _) =>
		{
			b.Background = new SolidColorBrush(Color.FromArgb(22, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		};
		b.MouseLeave += (object _, MouseEventArgs _) =>
		{
			b.Background = Brushes.Transparent;
		};
		b.Press(act, 1.03, 0.95, b);
		Access.Name(b, () => text);
		return b;
	}

	private void Apply(bool rebuild)
	{
		_s.Save();
		ThemeManager.Apply(_s);
		if (rebuild)
		{
			DockWindow.RebuildAll();
		}
		else
		{
			DockWindow.RecolorAll();
		}
		Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
		{
			if (!_closing)
			{
				Place();
			}
		}));
	}

	private void Arrive()
	{
		_ = _dock.Display.Bounds;
		Left = -30000.0;
		Top = -30000.0;
		Go(0);
		Show();
		Place();
		Activate();
		Motion.To(_card, UIElement.OpacityProperty, 1.0, 320.0, Motion.Out);
		Motion.To(_rise, TranslateTransform.YProperty, 0.0, 1000.0, Motion.Bouncy);
		Motion.To(_pop, ScaleTransform.ScaleXProperty, 1.0, 1000.0, Motion.Bouncy);
		Motion.To(_pop, ScaleTransform.ScaleYProperty, 1.0, 1000.0, Motion.Bouncy);
	}

	private void Place()
	{
		Win32.Rect bounds = _dock.Display.Bounds;
		Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, bounds.Left + bounds.Width / 2, bounds.Top + bounds.Height / 2, 0, 0, 17u);
		_card.LayoutTransform = Transform.Identity;
		SizeToContent = SizeToContent.WidthAndHeight;
		UpdateLayout();
		double dpiScaleX = VisualTreeHelper.GetDpi(this).DpiScaleX;
		double num = (double)(_dock.BarTopPx - bounds.Top) / dpiScaleX - 70.0;
		double num2 = (double)bounds.Width / dpiScaleX - 40.0;
		double num3 = Math.Min(1.0, Math.Min(num / _card.ActualHeight, num2 / _card.ActualWidth));
		if (num3 < 0.999)
		{
			_card.LayoutTransform = new ScaleTransform(Math.Max(0.75, num3), Math.Max(0.75, num3));
			UpdateLayout();
		}
		int num4 = (int)Math.Ceiling(ActualWidth * dpiScaleX);
		int num5 = (int)Math.Ceiling(ActualHeight * dpiScaleX);
		int x = bounds.Left + (bounds.Width - num4) / 2;
		int y = Math.Max(bounds.Top, _dock.BarTopPx - num5 - (int)Math.Round(4.0 * dpiScaleX));
		Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, x, y, num4, num5, 16u);
	}

	private void Finish(bool? tour)
	{
		if (_closing)
		{
			return;
		}
		_closing = true;
		if (tour == false)
		{
			_s.TourState = "later";
			_s.Save();
		}
		DockWindow dock = _dock;
		Motion.To(_rise, TranslateTransform.YProperty, 50.0, 380.0, Motion.Out);
		Motion.To(_pop, ScaleTransform.ScaleXProperty, 0.94, 380.0, Motion.Out);
		Motion.To(_pop, ScaleTransform.ScaleYProperty, 0.94, 380.0, Motion.Out);
		Motion.To(_card, UIElement.OpacityProperty, 0.0, 300.0, Motion.Out, () =>
		{
			Close();
			if (tour == true)
			{
				Tour.Start(dock);
			}
			else
			{
				dock.HopV();
			}
		});
	}
}
