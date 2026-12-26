using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;

namespace Tabby.Dock;

public static class Ui
{
	public readonly struct ScaleScope(double scale) : IDisposable
	{
		private readonly double _previous = _scopeScale;

		public void Dispose()
		{
			_scopeScale = _previous;
		}
	}

	private sealed class ChipRow : Panel
	{
		protected override Size MeasureOverride(Size available)
		{
			double num = 0.0;
			double num2 = 0.0;
			double num3 = 0.0;
			foreach (UIElement internalChild in InternalChildren)
			{
				internalChild.Measure(new Size(double.PositiveInfinity, available.Height));
				num += internalChild.DesiredSize.Width;
				num2 = Math.Max(num2, internalChild.DesiredSize.Width);
				num3 = Math.Max(num3, internalChild.DesiredSize.Height);
			}
			double num4 = num2 * (double)InternalChildren.Count;
			return new Size((num4 <= available.Width) ? num4 : num, num3);
		}

		protected override Size ArrangeOverride(Size final)
		{
			int count = InternalChildren.Count;
			if (count == 0)
			{
				return final;
			}
			double num = 0.0;
			double num2 = 0.0;
			foreach (UIElement internalChild in InternalChildren)
			{
				num += internalChild.DesiredSize.Width;
				num2 = Math.Max(num2, internalChild.DesiredSize.Width);
			}
			bool flag = num2 * (double)count <= final.Width;
			double num3 = (final.Width - num) / (double)count;
			double num4 = ((num > 0.0) ? (final.Width / num) : 1.0);
			double num5 = 0.0;
			foreach (UIElement internalChild2 in InternalChildren)
			{
				double num6;
				if (flag)
				{
					num6 = final.Width / (double)count;
				}
				else
				{
					num6 = ((num3 >= 0.0) ? (internalChild2.DesiredSize.Width + num3) : (internalChild2.DesiredSize.Width * num4));
				}
				internalChild2.Arrange(new Rect(num5, 0.0, num6, final.Height));
				num5 += num6;
			}
			return final;
		}
	}

	public static readonly FontFamily Icons = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

	public static readonly FontFamily Display = new FontFamily("Segoe UI Variable Display, Segoe UI");

	public static readonly FontFamily Body = new FontFamily("Segoe UI Variable Text, Segoe UI");

	private static double _mainScale = 1.0;

	[ThreadStatic]
	private static double _scopeScale;

	public static string HoverLight = "Sheen";

	public static Color AccentColor
	{
		get
		{
			object obj = Application.Current.Resources["AccentColor"];
			if (obj is Color)
			{
				return (Color)obj;
			}
			return Colors.MediumPurple;
		}
	}

	public static double Scale
	{
		get
		{
			if (!(_scopeScale > 0.0))
			{
				return _mainScale;
			}
			return _scopeScale;
		}
		set
		{
			_mainScale = value;
		}
	}

	public static bool BoldText { get; set; } = true;

	public static FontWeight Regular
	{
		get
		{
			if (!BoldText)
			{
				return FontWeights.Normal;
			}
			return FontWeights.SemiBold;
		}
	}

	public static FontWeight Strong
	{
		get
		{
			if (!BoldText)
			{
				return FontWeights.SemiBold;
			}
			return FontWeights.Bold;
		}
	}

	public static bool PanelBold { get; set; }

	public static FontWeight PanelRegular
	{
		get
		{
			if (!PanelBold)
			{
				return FontWeights.Normal;
			}
			return FontWeights.SemiBold;
		}
	}

	public static FontWeight PanelStrong
	{
		get
		{
			if (!PanelBold)
			{
				return FontWeights.SemiBold;
			}
			return FontWeights.Bold;
		}
	}

	public static string IconWeight { get; set; } = "Medium";

	public static double GlyphGrow => IconWeight switch
	{
		"Thin" => -0.045, 
		"Regular" => 0.0, 
		"Medium" => 0.036, 
		"Heavy" => 0.1, 
		_ => 0.072, 
	};

	public static double PanelText { get; set; } = 1.0;

	public static Color ColorOf(string key)
	{
		if (!(Application.Current.Resources[key] is SolidColorBrush solidColorBrush))
		{
			return Colors.Gray;
		}
		return solidColorBrush.Color;
	}

	public static double Px(double dip, double scale)
	{
		return Math.Max(1.0, Math.Round(dip * scale)) / scale;
	}

	public static double Px(double dip)
	{
		return Px(dip, Scale);
	}

	public static ScaleScope UseScale(double scale)
	{
		return new ScaleScope(scale);
	}

	public static void SmoothText(DependencyObject root, bool clearType)
	{
		TextOptions.SetTextFormattingMode(root, TextFormattingMode.Ideal);
		RenderOptions.SetClearTypeHint(root, clearType ? ClearTypeHint.Enabled : ClearTypeHint.Auto);
	}

	public static double Stroke(double thickness)
	{
		return Math.Max(1.0, Math.Round(thickness * IconWeight switch
		{
			"Thin" => 0.8, 
			"Regular" => 1.0, 
			"Medium" => 1.15, 
			"Heavy" => 1.5, 
			_ => 1.3, 
		} * 2.0) / 2.0);
	}

	public static T Gray<T>(this T glyph) where T : TextBlock
	{
		TextOptions.SetTextRenderingMode(glyph, TextRenderingMode.Grayscale);
		string iconWeight = IconWeight;
		bool flag = ((iconWeight == "Bold" || iconWeight == "Heavy") ? true : false);
		glyph.FontWeight = (flag ? FontWeights.Bold : FontWeights.Normal);
		return glyph;
	}

	public static T Bold<T>(this T glyph) where T : TextBlock
	{
		glyph.FontWeight = FontWeights.Bold;
		return glyph;
	}

	public static T Res<T>(this T e, DependencyProperty property, string key) where T : FrameworkElement
	{
		e.SetResourceReference(property, key);
		return e;
	}

	public static TextBlock Icon(string glyph, double size, string brush = "Text")
	{
		return new TextBlock
		{
			Text = glyph,
			FontFamily = Icons,
			FontSize = Px(size),
			IsHitTestVisible = false,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		}.Gray().Res(TextBlock.ForegroundProperty, brush);
	}

	public static Glyph Glyph(string glyph, double size, string brush = "Text")
	{
		return new Glyph
		{
			Text = glyph,
			Size = Px(size)
		}.Res(Tabby.Dock.Glyph.FillProperty, brush);
	}

	public static double T(double size)
	{
		return Math.Round(size * PanelText * 2.0) / 2.0;
	}

	public static TextBlock Label(string text, double size = 13.0, string brush = "Text", bool bold = false, bool display = false)
	{
		TextBlock textBlock = DockLabel(text, T(size), brush, bold, display);
		textBlock.FontWeight = (bold ? PanelStrong : PanelRegular);
		return textBlock;
	}

	public static TextBlock DockLabel(string text, double size, string brush = "Text", bool bold = false, bool display = false)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = size,
			FontFamily = (display ? Display : Body),
			FontWeight = (bold ? Strong : Regular),
			TextTrimming = TextTrimming.CharacterEllipsis,
			VerticalAlignment = VerticalAlignment.Center
		}.Res(TextBlock.ForegroundProperty, brush);
	}

	public static StackPanel Tip(string title, string? status = null, string? hint = null)
	{
		StackPanel stackPanel = new StackPanel();
		stackPanel.Children.Add(new TextBlock
		{
			Text = title,
			FontSize = T(12.5),
			FontWeight = PanelStrong,
			FontFamily = Body
		}.Res(TextBlock.ForegroundProperty, "Text"));
		if (status != null)
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = status,
				FontSize = T(12.0),
				FontWeight = PanelRegular,
				FontFamily = Body,
				Margin = new Thickness(0.0, 1.0, 0.0, 0.0)
			}.Res(TextBlock.ForegroundProperty, "TextDim"));
		}
		if (hint != null)
		{
			stackPanel.Children.Add(new TextBlock
			{
				Text = hint,
				FontSize = T(11.0),
				FontWeight = PanelRegular,
				FontFamily = Body,
				Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
			}.Res(TextBlock.ForegroundProperty, "TextFaint"));
		}
		return stackPanel;
	}

	public static Border Island(double radius)
	{
		return new Border
		{
			CornerRadius = new CornerRadius(radius),
			BorderThickness = new Thickness(1.0),
			SnapsToDevicePixels = true
		}.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
	}

	public static Border Divider(bool vertical = false)
	{
		return new Border
		{
			Width = (vertical ? 1.0 : double.NaN),
			Height = (vertical ? double.NaN : 1.0),
			Margin = (vertical ? new Thickness(6.0, 8.0, 6.0, 8.0) : new Thickness(0.0, 10.0, 0.0, 10.0))
		}.Res(Border.BackgroundProperty, "Divider");
	}

	public static DropShadowEffect Shadow(double blur = 30.0, double depth = 10.0, double opacity = 0.5)
	{
		return new DropShadowEffect
		{
			BlurRadius = blur,
			ShadowDepth = depth,
			Direction = 270.0,
			Opacity = opacity,
			Color = Colors.Black,
			RenderingBias = RenderingBias.Performance
		};
	}

	public static T Press<T>(this T e, Action click, double hover = 1.0, double press = 0.94, Border? wash = null, Action? right = null, bool onDown = false) where T : FrameworkElement
	{
		SolidColorBrush tint = new SolidColorBrush(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		if (wash != null)
		{
			wash.Background = tint;
		}
		e.Cursor = Cursors.Hand;
		if (e is Panel { Background: null } panel)
		{
			panel.Background = Brushes.Transparent;
		}
		if (e is Border { Background: null } border)
		{
			border.Background = Brushes.Transparent;
		}
		bool down = false;
		e.MouseEnter += (object _, MouseEventArgs _) =>
		{
			if (hover != 1.0)
			{
				Motion.Scale(e, hover);
			}
			if (wash != null && wash.Background != tint)
			{
				wash.Background = tint;
			}
			Motion.Color(tint, Color.FromArgb(20, byte.MaxValue, byte.MaxValue, byte.MaxValue), 120.0);
		};
		e.MouseLeave += (object _, MouseEventArgs _) =>
		{
			down = false;
			Motion.Scale(e, 1.0);
			if (wash != null && wash.Background != tint)
			{
				wash.Background = tint;
			}
			Motion.Color(tint, Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 200.0);
		};
		e.MouseLeftButtonDown += (object _, MouseButtonEventArgs a) =>
		{
			down = true;
			a.Handled = true;
			tint.BeginAnimation(SolidColorBrush.ColorProperty, null);
			tint.Color = Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue);
			if (wash != null && Motion.On && wash.ActualWidth > 4.0 && wash.ActualHeight > 4.0)
			{
				Point pt = a.GetPosition(wash);
				Point rel = new Point(Math.Clamp(pt.X / wash.ActualWidth, 0.0, 1.0), Math.Clamp(pt.Y / wash.ActualHeight, 0.0, 1.0));
				RadialGradientBrush spot = new RadialGradientBrush
				{
					GradientOrigin = rel,
					Center = rel,
					RadiusX = 0.72,
					RadiusY = 0.72,
					GradientStops =
					{
						new GradientStop(Color.FromArgb(62, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0),
						new GradientStop(Color.FromArgb(26, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.45),
						new GradientStop(Color.FromArgb(10, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0)
					}
				};
				wash.Background = spot;
			}
			Motion.Scale(e, press, 110.0, Motion.Out);
			if (onDown)
			{
				click();
			}
		};
		e.MouseLeftButtonUp += (object _, MouseButtonEventArgs a) =>
		{
			if (down)
			{
				down = false;
				if (wash != null && wash.Background != tint)
				{
					wash.Background = tint;
				}
				Motion.Scale(e, e.IsMouseOver ? hover : 1.0, 520.0, Motion.Bouncy);
				Motion.Color(tint, Color.FromArgb((byte)(e.IsMouseOver ? 20 : 0), byte.MaxValue, byte.MaxValue, byte.MaxValue), 180.0);
				a.Handled = true;
				if (!onDown && e.IsMouseOver)
				{
					click();
				}
			}
		};
		if (right != null)
		{
			e.MouseRightButtonUp += (object _, MouseButtonEventArgs a) =>
			{
				a.Handled = true;
				right();
			};
		}
		Access.Button(e, click);
		return e;
	}

	public static void Spotlight(FrameworkElement host, Border surface, Thickness? edge = null)
	{
		RadialGradientBrush glow = new RadialGradientBrush
		{
			MappingMode = BrushMappingMode.Absolute
		};
		glow.GradientStops.Add(new GradientStop(Color.FromArgb(44, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0));
		glow.GradientStops.Add(new GradientStop(Color.FromArgb(16, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.5));
		glow.GradientStops.Add(new GradientStop(Color.FromArgb(5, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0));
		RadialGradientBrush rim = new RadialGradientBrush
		{
			MappingMode = BrushMappingMode.Absolute
		};
		rim.GradientStops.Add(new GradientStop(Color.FromArgb(170, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0));
		rim.GradientStops.Add(new GradientStop(Color.FromArgb(46, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.55));
		rim.GradientStops.Add(new GradientStop(Color.FromArgb(10, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0));
		GradientStop sheenTop = new GradientStop(Color.FromArgb(30, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0);
		LinearGradientBrush sheen = new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(0.0, 1.0)
		};
		sheen.GradientStops.Add(sheenTop);
		sheen.GradientStops.Add(new GradientStop(Color.FromArgb(10, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.55));
		sheen.GradientStops.Add(new GradientStop(Color.FromArgb(4, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0));
		LinearGradientBrush hairline = new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(0.0, 1.0)
		};
		hairline.GradientStops.Add(new GradientStop(Color.FromArgb(120, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0));
		hairline.GradientStops.Add(new GradientStop(Color.FromArgb(28, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.35));
		hairline.GradientStops.Add(new GradientStop(Color.FromArgb(10, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0));
		surface.BorderThickness = edge ?? new Thickness(1.0);
		surface.Opacity = 0.0;
		bool spot = false;
		host.MouseEnter += (object _, MouseEventArgs e) =>
		{
			spot = HoverLight == "Spotlight";
			if (spot)
			{
				double num = Radius();
				RadialGradientBrush radialGradientBrush = glow;
				double radiusX = (glow.RadiusY = num);
				radialGradientBrush.RadiusX = radiusX;
				RadialGradientBrush radialGradientBrush2 = rim;
				radiusX = (rim.RadiusY = num * 1.25);
				radialGradientBrush2.RadiusX = radiusX;
				Aim(e);
				surface.Background = glow;
				surface.BorderBrush = rim;
			}
			else
			{
				surface.Background = sheen;
				surface.BorderBrush = hairline;
			}
			Motion.Fade(surface, 1.0, spot ? 140 : 180);
		};
		host.MouseMove += (object _, MouseEventArgs e) =>
		{
			if (spot)
			{
				Aim(e);
			}
		};
		host.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Fade(surface, 0.0, 260.0);
		};
		host.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs _) =>
		{
			if (spot)
			{
				double num = Radius();
				Motion.To(glow, RadialGradientBrush.RadiusXProperty, num, 520.0, Motion.Spring, null, num * 0.45);
				Motion.To(glow, RadialGradientBrush.RadiusYProperty, num, 520.0, Motion.Spring, null, num * 0.45);
			}
			else if (Motion.On)
			{
				sheenTop.BeginAnimation(GradientStop.ColorProperty, new ColorAnimation(Color.FromArgb(64, byte.MaxValue, byte.MaxValue, byte.MaxValue), Color.FromArgb(30, byte.MaxValue, byte.MaxValue, byte.MaxValue), TimeSpan.FromMilliseconds(420L))
				{
					EasingFunction = new QuadraticEase
					{
						EasingMode = EasingMode.EaseOut
					},
					FillBehavior = FillBehavior.Stop
				});
			}
		};
		void Aim(MouseEventArgs e)
		{
			Point position = e.GetPosition(surface);
			RadialGradientBrush radialGradientBrush = glow;
			RadialGradientBrush radialGradientBrush2 = glow;
			RadialGradientBrush radialGradientBrush3 = rim;
			Point point = (rim.GradientOrigin = position);
			Point point3 = (radialGradientBrush3.Center = point);
			Point center = (radialGradientBrush2.GradientOrigin = point3);
			radialGradientBrush.Center = center;
		}
		double Radius()
		{
			return Math.Max(22.0, Math.Max(surface.ActualWidth, surface.ActualHeight) * 0.7);
		}
	}

	public static Border Row(string glyph, string title, Action? click, string? subtitle = null, UIElement? trailing = null, string iconBrush = "TextDim")
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(10.0, 7.0, 10.0, 7.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(30.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock textBlock = Icon(glyph, 15.0, iconBrush);
		textBlock.HorizontalAlignment = HorizontalAlignment.Left;
		grid.Children.Add(textBlock);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(Label(title));
		if (subtitle != null)
		{
			stackPanel.Children.Add(Label(subtitle, 11.5, "TextFaint"));
		}
		Grid.SetColumn(stackPanel, 1);
		grid.Children.Add(stackPanel);
		if (trailing != null)
		{
			Grid.SetColumn(trailing, 2);
			grid.Children.Add(trailing);
		}
		Border border = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Child = grid
		};
		if (click != null)
		{
			border.Press(click, 1.0, 0.98, border);
		}
		return border;
	}

	public static ToggleButton Switch(bool on, Action<bool> changed)
	{
		ToggleButton toggleButton = new ToggleButton();
		toggleButton.IsChecked = on;
		toggleButton.VerticalAlignment = VerticalAlignment.Center;
		toggleButton.SetResourceReference(FrameworkElement.StyleProperty, "Switch");
		toggleButton.Checked += (object _, RoutedEventArgs _) =>
		{
			changed(obj: true);
		};
		toggleButton.Unchecked += (object _, RoutedEventArgs _) =>
		{
			changed(obj: false);
		};
		return toggleButton;
	}

	public static Slider Slider(double min, double max, double value, Action<double> changed)
	{
		Slider slider = new Slider();
		slider.Minimum = min;
		slider.Maximum = max;
		slider.Value = value;
		slider.VerticalAlignment = VerticalAlignment.Center;
		slider.SetResourceReference(FrameworkElement.StyleProperty, "Slider");
		slider.ValueChanged += (object _, RoutedPropertyChangedEventArgs<double> e) =>
		{
			changed(e.NewValue);
		};
		return slider;
	}

	public static Border Segmented(string[] options, string current, Action<string> pick)
	{
		ChipRow chipRow = new ChipRow();
		Border border = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(3.0),
			Child = chipRow
		}.Res(Border.BackgroundProperty, "Field");
		List<Border> chips = new List<Border>();
		string[] array = options;
		foreach (string option in array)
		{
			double num = ((options.Length > 5) ? 3 : ((options.Length > 2) ? 5 : 10));
			Border chip = new Border
			{
				CornerRadius = new CornerRadius(8.0),
				Padding = new Thickness(num, 6.0, num, 6.0),
				Child = Label(option, 12.5)
			};
			((TextBlock)chip.Child).HorizontalAlignment = HorizontalAlignment.Center;
			Paint();
			chip.Press(() =>
			{
				current = option;
				foreach (Border item in chips)
				{
					item.Background = Brushes.Transparent;
				}
				chip.Res(Border.BackgroundProperty, "AccentSoft");
				pick(option);
			}, 1.0, 0.96);
			Access.Name(chip, () => (!(option == current)) ? option : (option + ", selected"));
			chips.Add(chip);
			chipRow.Children.Add(chip);
			void Paint()
			{
				if (option == current)
				{
					chip.Res(Border.BackgroundProperty, "AccentSoft");
				}
				else
				{
					chip.Background = Brushes.Transparent;
				}
			}
		}
		border.Tag = (Action<string>)((string text) =>
		{
			current = text;
			for (int j = 0; j < chips.Count; j++)
			{
				if (options[j] == text)
				{
					chips[j].Res(Border.BackgroundProperty, "AccentSoft");
				}
				else
				{
					chips[j].Background = Brushes.Transparent;
				}
			}
		});
		return border;
	}

	public static void Select(Border segmented, string option)
	{
		(segmented.Tag as Action<string>)?.Invoke(option);
	}

	public static ScrollViewer SmoothScroll(ScrollViewer viewer)
	{
		double target = viewer.VerticalOffset;
		double current = target;
		bool active = false;
		TimeSpan lastTime = TimeSpan.Zero;

		void Step(object? _, EventArgs e)
		{
			TimeSpan rt = ((RenderingEventArgs)e).RenderingTime;
			double dt = (lastTime == TimeSpan.Zero ? 0.016 : Math.Clamp((rt - lastTime).TotalSeconds, 0.001, 0.05));
			lastTime = rt;
			target = Math.Clamp(target, 0.0, viewer.ScrollableHeight);
			double diff = target - current;
			if (Math.Abs(diff) <= 0.4)
			{
				current = target;
				viewer.ScrollToVerticalOffset(current);
				active = false;
				lastTime = TimeSpan.Zero;
				CompositionTarget.Rendering -= Step;
				return;
			}
			current += diff * Math.Min(1.0, dt * 14.0);
			viewer.ScrollToVerticalOffset(current);
		}

		viewer.PreviewMouseWheel += (_, e) =>
		{
			if (viewer.ScrollableHeight <= 0.5)
			{
				return;
			}
			e.Handled = true;
			if (!active)
			{
				current = viewer.VerticalOffset;
				target = current;
			}
			target = Math.Clamp(target - (double)e.Delta * 0.45, 0.0, viewer.ScrollableHeight);
			if (!Motion.On)
			{
				viewer.ScrollToVerticalOffset(target);
				return;
			}
			if (!active)
			{
				active = true;
				lastTime = TimeSpan.Zero;
				CompositionTarget.Rendering += Step;
			}
		};
		viewer.Unloaded += (_, _) =>
		{
			if (active)
			{
				active = false;
				CompositionTarget.Rendering -= Step;
			}
		};
		return viewer;
	}

	public static TextBlock Section(string text)
	{
		return new TextBlock
		{
			Text = text,
			FontSize = T(11.5),
			FontFamily = Body,
			FontWeight = PanelStrong,
			Margin = new Thickness(4.0, 14.0, 0.0, 8.0),
			Tag = "section"
		}.Res(TextBlock.ForegroundProperty, "TextFaint");
	}

	public static Geometry Arc(double size, double stroke, double fraction)
	{
		fraction = Math.Clamp(fraction, 0.0, 0.9999);
		double num = (size - stroke) / 2.0;
		double num2 = size / 2.0;
		double num3 = fraction * 2.0 * Math.PI;
		Point startPoint = new Point(num2, num2 - num);
		Point point = new Point(num2 + num * Math.Sin(num3), num2 - num * Math.Cos(num3));
		PathGeometry pathGeometry = new PathGeometry(new _003C_003Ez__ReadOnlySingleElementList<PathFigure>(new PathFigure
		{
			StartPoint = startPoint,
			IsClosed = false,
			Segments = { (PathSegment)new ArcSegment(point, new Size(num, num), 0.0, fraction > 0.5, SweepDirection.Clockwise, isStroked: true) }
		}));
		pathGeometry.Freeze();
		return pathGeometry;
	}
}
