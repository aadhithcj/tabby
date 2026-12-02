using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tabby.Dock;

public static class Tour
{
	private sealed record Step(string[] Targets, string Glyph, string Color, string Title, string Text, Func<string> Try, Func<bool> Did);

	private static readonly Step[] Steps = new Step[4]
	{
		new Step(new string[1] { "logo" }, "\ue721", "#8B7CFF", "Your Start, reimagined", "Apps, files, settings, open windows and quick answers, all from one search.", () => OpenSearch, () => Flyout.Open is LauncherPanel),
		new Step(new string[1] { "apps" }, "\ue7c4", "#5EC8F2", "Peek at your windows", "Every open app lives here. Scroll on one to flip through its windows, or pin one on top.", () => "Rest the mouse on an open app", () => PreviewWindow.Showing),
		new Step(new string[6] { "todo", "weather", "media", "focus", "water", "clock" }, "\ueca5", "#FFB547", "Widgets, one click away", "Tasks, weather, music, focus and more, right on your taskbar.", () => "Click a widget, then click anywhere else to close it", () =>
		{
			Flyout open = Flyout.Open;
			return open != null && !(open is LauncherPanel) && !(open is CustomizePanel) && open.GetType().Name != "MenuFlyout";
		}),
		new Step(new string[2] { "gear", "apps" }, "\ue771", "#3DD9B3", "Make it yours", "Styles, colors, widgets and every setting. Its search finds any of them as you type.", () => "Right-click an empty spot on the taskbar, then Customize dock", () => Flyout.Open is CustomizePanel)
	};

	private static DockWindow? _dock;

	private static Window? _ring;

	private static Window? _card;

	private static Border? _ringShape;

	private static ContentControl Body = new ContentControl();

	private static DispatcherTimer? _poll;

	private static int _step;

	private static bool _did;

	private static bool _hidden;

	private static Win32.Rect _lastTarget;

	private static string OpenSearch
	{
		get
		{
			DockWindow? dock = _dock;
			if (dock == null || !dock.Settings.WinKeyOpensV)
			{
				return "Click the glowing logo, type a few letters, then Esc";
			}
			return "Press the Windows key (or click the glowing logo), type a few letters, then Esc";
		}
	}

	public static bool Running => _dock != null;

	public static void Start(DockWindow? dock = null)
	{
		if (dock == null)
		{
			dock = DockWindow.Current;
		}
		if (dock != null)
		{
			End(null);
			_dock = dock;
			_ring = MakeWindow(clickThrough: true);
			_ringShape = new Border
			{
				CornerRadius = new CornerRadius(18.0),
				BorderThickness = new Thickness(2.5),
				Margin = new Thickness(10.0),
				RenderTransformOrigin = new Point(0.5, 0.5),
				RenderTransform = new ScaleTransform(1.0, 1.0),
				Effect = new DropShadowEffect
				{
					BlurRadius = 18.0,
					ShadowDepth = 0.0,
					Opacity = 0.9
				}
			};
			_ringShape.Res(Border.BorderBrushProperty, "Accent");
			if (Application.Current.Resources["AccentColor"] is Color color)
			{
				((DropShadowEffect)_ringShape.Effect).Color = color;
			}
			_ring.Content = _ringShape;
			Pulse(_ringShape);
			_card = MakeWindow(clickThrough: false);
			_card.SizeToContent = SizeToContent.WidthAndHeight;
			Body = new ContentControl();
			_card.Content = new Grid
			{
				Margin = new Thickness(16.0, 12.0, 16.0, 22.0),
				Children = { (UIElement)Body }
			};
			Go(0);
			_poll = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(150L)
			};
			_poll.Tick += (object? _, EventArgs _) =>
			{
				Tick();
			};
			_poll.Start();
		}
	}

	private static void End(string? state)
	{
		_poll?.Stop();
		_poll = null;
		_ring?.Close();
		_card?.Close();
		_ring = (_card = null);
		if (state != null)
		{
			DockWindow dock = _dock;
			if (dock != null)
			{
				dock.Settings.TourState = state;
				dock.Settings.Save();
			}
		}
		if (state == "done")
		{
			_dock?.HopV();
		}
		_dock = null;
	}

	private static Window MakeWindow(bool clickThrough)
	{
		Window w = new Window
		{
			WindowStyle = WindowStyle.None,
			AllowsTransparency = true,
			Background = Brushes.Transparent,
			ResizeMode = ResizeMode.NoResize,
			ShowInTaskbar = false,
			Topmost = true,
			ShowActivated = false,
			Width = 10.0,
			Height = 10.0,
			Left = -30000.0,
			Top = -30000.0,
			FontFamily = Ui.Body,
			UseLayoutRounding = true,
			Title = "Tabby tour"
		};
		w.SourceInitialized += (object? _, EventArgs _) =>
		{
			Win32.AddExStyle(new WindowInteropHelper(w).Handle, 0x8000080L | (long)(clickThrough ? 32 : 0), 0L);
		};
		Ui.SmoothText(w, clearType: false);
		w.Show();
		return w;
	}

	private static void Go(int step)
	{
		if (step >= Steps.Length)
		{
			End("done");
			return;
		}
		_step = step;
		_did = false;
		_lastTarget = default;
		Body.Content = Card(Steps[step]);
		Place(force: true);
		if (_card != null && Motion.On)
		{
			Motion.To((_card.Content as UIElement) ?? Body, UIElement.OpacityProperty, 1.0, 260.0, Motion.Out, null, 0.0);
			Motion.To(Motion.Fx(Body).Move, TranslateTransform.YProperty, 0.0, 520.0, Motion.Spring, null, 14.0);
		}
	}

	private static void Tick()
	{
		if (_dock != null && _ring != null && _card != null)
		{
			if (Steps[_step].Did())
			{
				_did = true;
			}
			bool flag = Flyout.Open != null || PreviewWindow.Showing || WhatsNewWindow.IsOpen;
			if (flag != _hidden)
			{
				_hidden = flag;
				Motion.Fade(_ring, (!flag) ? 1 : 0);
				Motion.Fade(_card, (!flag) ? 1 : 0);
				_card.IsHitTestVisible = !flag;
			}
			if (!flag && _did)
			{
				Go(_step + 1);
			}
			else if (!flag)
			{
				Place(force: false);
			}
		}
	}

	private static void Place(bool force)
	{
		if (_dock == null || _ring == null || _card == null)
		{
			return;
		}
		Win32.Rect? rect = Target(Steps[_step]);
		if (!rect.HasValue)
		{
			_ring.Visibility = Visibility.Hidden;
			return;
		}
		Win32.Rect value = rect.Value;
		if (force || !value.Equals(_lastTarget))
		{
			_lastTarget = value;
			_ring.Visibility = Visibility.Visible;
			double num = Math.Max(0.5, VisualTreeHelper.GetDpi(_dock).DpiScaleX);
			int num2 = (int)Math.Round(16.0 * num);
			Win32.SetWindowPos(new WindowInteropHelper(_ring).Handle, Win32.HwndTopmost, value.Left - num2, value.Top - num2, value.Right - value.Left + 2 * num2, value.Bottom - value.Top + 2 * num2, 80u);
			_card.UpdateLayout();
			int num3 = (int)Math.Ceiling(_card.ActualWidth * num);
			int num4 = (int)Math.Ceiling(_card.ActualHeight * num);
			Win32.Rect bounds = _dock.Display.Bounds;
			int x = Math.Clamp((value.Left + value.Right) / 2 - num3 / 2, bounds.Left + 8, Math.Max(bounds.Left + 8, bounds.Right - num3 - 8));
			int y = Math.Max(bounds.Top + 8, value.Top - num2 - num4 + (int)Math.Round(10.0 * num));
			Win32.SetWindowPos(new WindowInteropHelper(_card).Handle, Win32.HwndTopmost, x, y, num3, num4, 80u);
		}
	}

	private static Win32.Rect? Target(Step s)
	{
		if (_dock == null)
		{
			return null;
		}
		string[] targets = s.Targets;
		foreach (string id in targets)
		{
			FrameworkElement frameworkElement = _dock.IslandFor(id);
			if (frameworkElement != null && frameworkElement.IsVisible && frameworkElement.ActualWidth > 0.0)
			{
				try
				{
					Point point = frameworkElement.PointToScreen(new Point(0.0, 0.0));
					Point point2 = frameworkElement.PointToScreen(new Point(frameworkElement.ActualWidth, frameworkElement.ActualHeight));
					return new Win32.Rect
					{
						Left = (int)point.X,
						Top = (int)point.Y,
						Right = (int)point2.X,
						Bottom = (int)point2.Y
					};
				}
				catch (InvalidOperationException)
				{
				}
			}
		}
		return null;
	}

	private static FrameworkElement Card(Step s)
	{
		StackPanel stackPanel = new StackPanel
		{
			Width = 330.0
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
		Border border = Glow.Tile(s.Glyph, ThemeManager.Hex(s.Color), 40.0, 17.0);
		border.Margin = new Thickness(0.0, 0.0, 13.0, 0.0);
		border.VerticalAlignment = VerticalAlignment.Top;
		grid.Children.Add(border);
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel2.Children.Add(Ui.Label(s.Title, 15.0, "Text", bold: true, display: true));
		TextBlock textBlock = Ui.Label(s.Text, 12.0, "TextDim");
		textBlock.TextWrapping = TextWrapping.Wrap;
		textBlock.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
		stackPanel2.Children.Add(textBlock);
		Grid.SetColumn(stackPanel2, 1);
		grid.Children.Add(stackPanel2);
		TextBlock textBlock2 = Ui.Label($"{_step + 1} of {Steps.Length}", 11.0, "TextFaint");
		textBlock2.VerticalAlignment = VerticalAlignment.Top;
		textBlock2.Margin = new Thickness(10.0, 3.0, 0.0, 0.0);
		Grid.SetColumn(textBlock2, 2);
		grid.Children.Add(textBlock2);
		stackPanel.Children.Add(grid);
		Ellipse ellipse = new Ellipse
		{
			Width = 8.0,
			Height = 8.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(2.0, 0.0, 10.0, 0.0)
		}.Res(Shape.FillProperty, "Accent");
		Breathe(ellipse);
		TextBlock textBlock3 = Ui.Label(s.Try(), 12.5, "Text", bold: true);
		textBlock3.TextWrapping = TextWrapping.Wrap;
		DockPanel child = new DockPanel
		{
			Children = 
			{
				(UIElement)ellipse,
				(UIElement)textBlock3
			}
		};
		stackPanel.Children.Add(new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0),
			Child = child
		}.Res(Border.BackgroundProperty, "Field"));
		Grid grid2 = new Grid
		{
			Margin = new Thickness(0.0, 12.0, 0.0, 0.0)
		};
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		Border border2 = Quiet("Skip tour", () =>
		{
			End("skipped");
		});
		border2.ToolTip = Ui.Tip("Skip tour", null, "Customize → Behavior can start it again");
		grid2.Children.Add(border2);
		Border border3 = Quiet("Later", () =>
		{
			End("later");
		});
		border3.ToolTip = Ui.Tip("Later", null, "It comes back the next time Tabby starts");
		Grid.SetColumn(border3, 1);
		grid2.Children.Add(border3);
		bool flag = _step == Steps.Length - 1;
		TextBlock nextText = Ui.Label(flag ? "Finish" : "Next", 13.0, "Text", bold: true);
		nextText.Foreground = Brushes.Black;
		Border border4 = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(18.0, 7.0, 18.0, 7.0),
			Child = nextText
		}.Res(Border.BackgroundProperty, "Accent");
		border4.Press(() =>
		{
			Go(_step + 1);
		}, 1.04);
		Access.Name(border4, () => nextText.Text);
		Grid.SetColumn(border4, 3);
		grid2.Children.Add(border4);
		stackPanel.Children.Add(grid2);
		Border element = new Border
		{
			CornerRadius = new CornerRadius(16.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(16.0, 14.0, 14.0, 14.0),
			Child = stackPanel
		}.Res(Border.BackgroundProperty, "Flyout").Res(Border.BorderBrushProperty, "FlyoutEdge");
		Border element2 = new Border
		{
			CornerRadius = new CornerRadius(16.0),
			Effect = Ui.Shadow(22.0, 6.0, 0.45),
			IsHitTestVisible = false
		}.Res(Border.BackgroundProperty, "Flyout");
		Grid grid3 = new Grid
		{
			Children = 
			{
				(UIElement)element2,
				(UIElement)element
			}
		};
		TextElement.SetFontFamily(grid3, Ui.Body);
		grid3.SetResourceReference(TextElement.FontWeightProperty, "PanelWeight");
		return grid3;
	}

	private static Border Quiet(string text, Action act)
	{
		Border border = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(8.0, 6.0, 8.0, 6.0),
			Margin = new Thickness(0.0, 0.0, 2.0, 0.0),
			Child = Ui.Label(text, 12.0, "TextDim"),
			Background = Brushes.Transparent
		};
		border.Press(act, 1.04, 0.94, border);
		Access.Name(border, () => text);
		return border;
	}

	private static void Pulse(Border ring)
	{
		if (Motion.On)
		{
			ScaleTransform scaleTransform = (ScaleTransform)ring.RenderTransform;
			DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 1.06, TimeSpan.FromSeconds(0.9))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = new SineEase
				{
					EasingMode = EasingMode.EaseInOut
				}
			};
			Timeline.SetDesiredFrameRate(doubleAnimation, 30);
			scaleTransform.BeginAnimation(ScaleTransform.ScaleXProperty, doubleAnimation);
			scaleTransform.BeginAnimation(ScaleTransform.ScaleYProperty, doubleAnimation);
			DoubleAnimation doubleAnimation2 = new DoubleAnimation(1.0, 0.55, TimeSpan.FromSeconds(0.9))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever
			};
			Timeline.SetDesiredFrameRate(doubleAnimation2, 30);
			ring.BeginAnimation(UIElement.OpacityProperty, doubleAnimation2);
		}
	}

	private static void Breathe(UIElement dot)
	{
		if (Motion.On)
		{
			DoubleAnimation doubleAnimation = new DoubleAnimation(1.0, 0.3, TimeSpan.FromSeconds(0.8))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever
			};
			Timeline.SetDesiredFrameRate(doubleAnimation, 30);
			dot.BeginAnimation(UIElement.OpacityProperty, doubleAnimation);
		}
	}
}
