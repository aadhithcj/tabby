using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Tabby.Dock;

public sealed class WhatsNewWindow : Window
{
	private static WhatsNewWindow? _open;

	private readonly double _w;

	private readonly bool _twoColumns;

	private readonly ReleaseNotes.Release _release;

	private readonly DockWindow _dock;

	private readonly Border _card;

	private readonly ScaleTransform _pop = new ScaleTransform(0.9, 0.9);

	private readonly TranslateTransform _rise = new TranslateTransform(0.0, 60.0);

	private readonly List<FrameworkElement> _stagger = new List<FrameworkElement>();

	private readonly Color _accent;

	private nint _hwnd;

	private bool _closing;

	public static bool IsOpen => _open != null;

	public static bool Open(string? version = null, DockWindow? dock = null)
	{
		ReleaseNotes.Release release = ReleaseNotes.For(version ?? ReleaseNotes.Current) ?? ReleaseNotes.All.FirstOrDefault();
		if (dock == null)
		{
			dock = DockWindow.Current;
		}
		if ((object)release == null || dock == null)
		{
			return false;
		}
		_open?.Close();
		_open = new WhatsNewWindow(release, dock);
		_open.Arrive();
		return true;
	}

	private WhatsNewWindow(ReleaseNotes.Release release, DockWindow dock)
	{
		_release = release;
		_dock = dock;
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		SizeToContent = SizeToContent.WidthAndHeight;
		FontFamily = Ui.Body;
		UseLayoutRounding = true;
		Title = "What's new in Tabby Taskbar";
		_accent = Glow.Accent;
		Win32.Rect bounds = dock.Display.Bounds;
		double num = Math.Max(0.5, dock.Display.Scale);
		double num2 = Math.Max(1.0, Ui.PanelText);
		double num3 = (double)(dock.BarTopPx - bounds.Top) / num - 40.0;
		double num4 = (double)bounds.Width / num;
		_twoColumns = 190.0 + (double)(release.Highlights.Length * 86) * num2 + ((release.Fixes.Length != 0) ? (60.0 + (double)(release.Fixes.Length * 26) * num2) : 0.0) + 86.0 > num3 && num4 >= 900.0 && release.Highlights.Length > 2;
		_w = Math.Round(Math.Min(num4 - 80.0, (double)(_twoColumns ? 860 : 540) * num2));
		StackPanel stackPanel = new StackPanel
		{
			Children = { (UIElement)Hero() }
		};
		Panel panel = (_twoColumns ? ((Panel)new UniformGrid
		{
			Columns = 2,
			Margin = new Thickness(18.0, 14.0, 18.0, 0.0)
		}) : ((Panel)new StackPanel
		{
			Margin = new Thickness(18.0, 14.0, 18.0, 0.0)
		}));
		ReleaseNotes.Highlight[] highlights = release.Highlights;
		foreach (ReleaseNotes.Highlight f in highlights)
		{
			panel.Children.Add(Feature(f));
		}
		stackPanel.Children.Add(panel);
		if (release.Fixes.Length != 0)
		{
			stackPanel.Children.Add(Fixes());
		}
		stackPanel.Children.Add(Footer());
		_card = new Border
		{
			Width = _w,
			CornerRadius = new CornerRadius(26.0),
			BorderThickness = new Thickness(1.0),
			Child = stackPanel,
			ClipToBounds = false,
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
		Grid content = new Grid
		{
			Margin = new Thickness(40.0, 30.0, 40.0, 50.0),
			Children = { (UIElement)_card }
		};
		Content = content;
		Ui.SmoothText(this, clearType: false);
		PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Escape)
			{
				e.Handled = true;
				Leave();
			}
		};
		SourceInitialized += (object? _, EventArgs _) =>
		{
			_hwnd = new WindowInteropHelper(this).Handle;
			Win32.AddExStyle(_hwnd, 128L, 0L);
		};
	}

	private FrameworkElement Hero()
	{
		Canvas element = Glow.Sky(_w, 178.0, _accent);
		TextBlock child = new TextBlock
		{
			Text = "VERSION " + _release.Version,
			FontSize = Ui.T(10.5),
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			FontFamily = Ui.Body
		};
		Border element2 = new Border
		{
			Child = child,
			Padding = new Thickness(10.0, 4.0, 10.0, 4.0),
			CornerRadius = new CornerRadius(20.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			Background = new SolidColorBrush(Color.FromArgb(46, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0)
		};
		TextBlock element3 = new TextBlock
		{
			Text = "What's new",
			FontFamily = Ui.Display,
			FontSize = Ui.T(34.0),
			FontWeight = FontWeights.Bold,
			Foreground = Brushes.White,
			Margin = new Thickness(0.0, 10.0, 0.0, 2.0)
		};
		TextBlock element4 = new TextBlock
		{
			Text = _release.Tagline,
			FontFamily = Ui.Body,
			FontWeight = Ui.PanelRegular,
			FontSize = Ui.T(14.0),
			Foreground = new SolidColorBrush(Color.FromArgb(225, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			TextWrapping = TextWrapping.Wrap,
			MaxWidth = _w - 70.0
		};
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(26.0, 24.0, 26.0, 0.0),
			Children = 
			{
				(UIElement)element2,
				(UIElement)element3,
				(UIElement)element4
			}
		};
		_stagger.Add(stackPanel);
		Border border = new Border
		{
			Width = 30.0,
			Height = 30.0,
			CornerRadius = new CornerRadius(15.0),
			Background = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(0.0, 14.0, 14.0, 0.0)
		};
		TextBlock textBlock = Ui.Icon("\ue711", 11.0);
		textBlock.Foreground = Brushes.White;
		border.Child = textBlock;
		border.Press(Leave, 1.12, 0.88, border);
		Access.Name(border, () => "Close");
		return new Border
		{
			CornerRadius = new CornerRadius(25.0, 25.0, 0.0, 0.0),
			ClipToBounds = true,
			Child = new Grid
			{
				Height = 178.0,
				Children = 
				{
					(UIElement)element,
					(UIElement)stackPanel,
					(UIElement)border
				}
			}
		}.Also((Border b) =>
		{
			b.Clip = new RectangleGeometry(new Rect(0.0, 0.0, _w - 2.0, 178.0), 25.0, 25.0);
		});
	}

	private FrameworkElement Feature(ReleaseNotes.Highlight f)
	{
		Color color = ThemeManager.Hex(f.Color);
		Border tile = Glow.Tile(f.Glyph, color);
		tile.VerticalAlignment = VerticalAlignment.Top;
		TextBlock element = new TextBlock
		{
			Text = f.Title,
			FontFamily = Ui.Display,
			FontSize = Ui.T(15.5),
			FontWeight = Ui.PanelStrong,
			Foreground = Brushes.White
		};
		TextBlock element2 = new TextBlock
		{
			Text = f.Text,
			FontFamily = Ui.Body,
			FontWeight = Ui.PanelRegular,
			FontSize = Ui.T(13.0),
			Foreground = new SolidColorBrush(Color.FromArgb(180, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
		};
		StackPanel element3 = new StackPanel
		{
			Margin = new Thickness(14.0, 2.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Top,
			Children = 
			{
				(UIElement)element,
				(UIElement)element2
			}
		};
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.Children.Add(tile);
		Grid.SetColumn(element3, 1);
		grid.Children.Add(element3);
		SolidColorBrush wash = new SolidColorBrush(Color.FromArgb(0, color.R, color.G, color.B));
		Border border = new Border
		{
			Padding = new Thickness(10.0, 9.0, 12.0, 9.0),
			CornerRadius = new CornerRadius(16.0),
			Background = wash,
			Child = grid,
			Margin = new Thickness(0.0, 0.0, _twoColumns ? 6 : 0, 2.0)
		};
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
		_stagger.Add(border);
		return border;
	}

	private FrameworkElement Fixes()
	{
		StackPanel stackPanel = new StackPanel();
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		stackPanel2.Children.Add(new TextBlock
		{
			Text = "ALSO FIXED",
			FontFamily = Ui.Body,
			FontSize = Ui.T(10.5),
			FontWeight = FontWeights.Bold,
			Foreground = new SolidColorBrush(Color.FromArgb(150, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		});
		stackPanel2.Children.Add(new Border
		{
			Margin = new Thickness(8.0, 0.0, 0.0, 0.0),
			Padding = new Thickness(6.0, 1.0, 6.0, 1.0),
			CornerRadius = new CornerRadius(6.0),
			VerticalAlignment = VerticalAlignment.Center,
			Background = new SolidColorBrush(Color.FromArgb(36, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			Child = new TextBlock
			{
				Text = "TL;DR",
				FontSize = Ui.T(9.5),
				FontWeight = FontWeights.Bold,
				FontFamily = Ui.Body,
				Foreground = new SolidColorBrush(Color.FromArgb(170, byte.MaxValue, byte.MaxValue, byte.MaxValue))
			}
		});
		stackPanel.Children.Add(stackPanel2);
		Panel panel = (_twoColumns ? ((Panel)new UniformGrid
		{
			Columns = 2
		}) : ((Panel)new StackPanel()));
		string[] fixes = _release.Fixes;
		foreach (string text in fixes)
		{
			Border element = new Border
			{
				Width = 18.0,
				Height = 18.0,
				CornerRadius = new CornerRadius(9.0),
				VerticalAlignment = VerticalAlignment.Top,
				Margin = new Thickness(0.0, 1.0, 10.0, 0.0),
				Background = new SolidColorBrush(Color.FromArgb(60, _accent.R, _accent.G, _accent.B)),
				Child = new TextBlock
				{
					Text = "\ue73e",
					FontFamily = Ui.Icons,
					FontSize = 9.0,
					Foreground = new SolidColorBrush(Glow.Lighten(_accent, 0.45)),
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center
				}
			};
			DockPanel dockPanel = new DockPanel
			{
				Margin = new Thickness(0.0, 0.0, 12.0, 6.0)
			};
			dockPanel.Children.Add(element);
			dockPanel.Children.Add(new TextBlock
			{
				Text = text,
				FontFamily = Ui.Body,
				FontWeight = Ui.PanelRegular,
				FontSize = Ui.T(13.0),
				Foreground = new SolidColorBrush(Color.FromArgb(190, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
				TextWrapping = TextWrapping.Wrap
			});
			panel.Children.Add(dockPanel);
		}
		stackPanel.Children.Add(panel);
		Border border = new Border
		{
			Margin = new Thickness(26.0, 14.0, 26.0, 0.0),
			Padding = new Thickness(16.0, 13.0, 16.0, 8.0),
			CornerRadius = new CornerRadius(16.0),
			Child = stackPanel,
			Background = new SolidColorBrush(Color.FromArgb(12, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(20, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0)
		};
		_stagger.Add(border);
		return border;
	}

	private FrameworkElement Footer()
	{
		TextBlock element = new TextBlock
		{
			Text = "See it again anytime in Customize → Updates",
			FontFamily = Ui.Body,
			FontWeight = Ui.PanelRegular,
			FontSize = Ui.T(11.5),
			VerticalAlignment = VerticalAlignment.Center,
			Foreground = new SolidColorBrush(Color.FromArgb(110, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			TextTrimming = TextTrimming.CharacterEllipsis
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		Brush foreground = Glow.InkOn(_accent);
		stackPanel.Children.Add(new TextBlock
		{
			Text = "Let's go",
			FontFamily = Ui.Body,
			FontSize = Ui.T(13.5),
			FontWeight = Ui.PanelStrong,
			Foreground = foreground,
			VerticalAlignment = VerticalAlignment.Center
		});
		TextBlock arrow = new TextBlock
		{
			Text = "\ue72a",
			FontFamily = Ui.Icons,
			FontSize = 11.0,
			Foreground = foreground,
			Margin = new Thickness(8.0, 1.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(arrow);
		Border border = new Border
		{
			Height = 40.0,
			Padding = new Thickness(22.0, 0.0, 20.0, 0.0),
			CornerRadius = new CornerRadius(20.0),
			Child = stackPanel,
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
		border.Press(Leave, 1.05);
		border.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.To(Motion.Fx(arrow).Move, TranslateTransform.XProperty, 4.0, 360.0, Motion.Bouncy);
		};
		border.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.To(Motion.Fx(arrow).Move, TranslateTransform.XProperty, 0.0, 360.0, Motion.Spring);
		};
		Access.Name(border, () => "Let's go");
		Grid grid = new Grid
		{
			Margin = new Thickness(26.0, 14.0, 22.0, 22.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(element);
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		_stagger.Add(grid);
		return grid;
	}

	private void Arrive()
	{
		Win32.Rect bounds = _dock.Display.Bounds;
		double num = Math.Max(0.5, (double)Win32.GetDpiForSystem() / 96.0);
		Left = ((double)bounds.Left + (double)bounds.Width / 2.0) / num;
		Top = (double)(bounds.Bottom + 3000) / num;
		foreach (FrameworkElement item2 in _stagger)
		{
			item2.Opacity = ((!Motion.On) ? 1 : 0);
		}
		Show();
		Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, bounds.Left + bounds.Width / 2, bounds.Bottom + 3000, 0, 0, 17u);
		SizeToContent = SizeToContent.WidthAndHeight;
		UpdateLayout();
		double dpiScaleX = VisualTreeHelper.GetDpi(this).DpiScaleX;
		double num2 = (double)(_dock.BarTopPx - bounds.Top) / dpiScaleX - 30.0;
		double num3 = (double)bounds.Width / dpiScaleX - 40.0;
		double num4 = Math.Min(1.0, Math.Min(num2 / _card.ActualHeight, num3 / _card.ActualWidth));
		if (num4 < 0.999)
		{
			_card.LayoutTransform = new ScaleTransform(Math.Max(0.7, num4), Math.Max(0.7, num4));
			SizeToContent = SizeToContent.WidthAndHeight;
			UpdateLayout();
		}
		int num5 = (int)Math.Ceiling(ActualWidth * dpiScaleX);
		int num6 = (int)Math.Ceiling(ActualHeight * dpiScaleX);
		int x = bounds.Left + (bounds.Width - num5) / 2;
		int y = Math.Max(bounds.Top, _dock.BarTopPx - num6 + (int)Math.Round(36.0 * dpiScaleX));
		Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, x, y, num5, num6, 0u);
		Activate();
		Motion.To(_card, UIElement.OpacityProperty, 1.0, 300.0, Motion.Out);
		Motion.To(_rise, TranslateTransform.YProperty, 0.0, 1000.0, Motion.Bouncy);
		Motion.To(_pop, ScaleTransform.ScaleXProperty, 1.0, 1000.0, Motion.Bouncy);
		Motion.To(_pop, ScaleTransform.ScaleYProperty, 1.0, 1000.0, Motion.Bouncy);
		if (Motion.On)
		{
			for (int i = 0; i < _stagger.Count; i++)
			{
				FrameworkElement frameworkElement = _stagger[i];
				TranslateTransform item = Motion.Fx(frameworkElement).Move;
				TimeSpan value = TimeSpan.FromMilliseconds(180 + i * 85);
				frameworkElement.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(320L))
				{
					BeginTime = value,
					EasingFunction = Motion.Out
				});
				item.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18.0, 0.0, TimeSpan.FromMilliseconds(700L))
				{
					BeginTime = value,
					EasingFunction = Motion.Spring
				});
			}
		}
	}

	private void Leave()
	{
		if (!_closing)
		{
			_closing = true;
			if (_open == this)
			{
				_open = null;
			}
			Motion.To(_rise, TranslateTransform.YProperty, 50.0, 380.0, Motion.Out);
			Motion.To(_pop, ScaleTransform.ScaleXProperty, 0.94, 380.0, Motion.Out);
			Motion.To(_pop, ScaleTransform.ScaleYProperty, 0.94, 380.0, Motion.Out);
			Motion.To(_card, UIElement.OpacityProperty, 0.0, 300.0, Motion.Out, Close);
		}
	}

	protected override void OnClosed(EventArgs e)
	{
		if (_open == this)
		{
			_open = null;
		}
		base.OnClosed(e);
	}
}
