using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Tabby.Dock;

public static class Glow
{
	public static Color Accent
	{
		get
		{
			object obj = Application.Current.Resources["AccentColor"];
			if (obj is Color)
			{
				return (Color)obj;
			}
			return Color.FromRgb(139, 124, byte.MaxValue);
		}
	}

	public static Border Tile(string glyph, Color color, double size = 44.0, double glyphSize = 18.0)
	{
		FrameworkElement child = ((glyph == "drop") ? ((FrameworkElement)new Path
		{
			Data = Geometry.Parse("M6,0 C6,0 0,7.2 0,10.6 C0,14 2.7,16 6,16 C9.3,16 12,14 12,10.6 C12,7.2 6,0 6,0 Z"),
			Stretch = Stretch.Uniform,
			Height = glyphSize,
			Fill = Brushes.White
		}) : ((FrameworkElement)new TextBlock
		{
			Text = glyph,
			FontFamily = Ui.Icons,
			FontSize = glyphSize,
			Foreground = Brushes.White,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		}));
		return new Border
		{
			Width = size,
			Height = size,
			CornerRadius = new CornerRadius(size * 0.32),
			Child = child,
			Background = new LinearGradientBrush(Lighten(color, 0.15), Mix(color, Colors.Black, 0.35), 55.0),
			Effect = new DropShadowEffect
			{
				BlurRadius = 16.0,
				ShadowDepth = 0.0,
				Opacity = 0.55,
				Color = color
			},
			RenderTransformOrigin = new Point(0.5, 0.5)
		};
	}

	public static void Light(Border tile, Color color, bool on)
	{
		Color color2 = (on ? color : Color.FromRgb(90, 93, 107));
		tile.Background = new LinearGradientBrush(Lighten(color2, 0.15), Mix(color2, Colors.Black, 0.35), 55.0);
		if (tile.Effect is DropShadowEffect dropShadowEffect)
		{
			dropShadowEffect.Color = color2;
			dropShadowEffect.Opacity = (on ? 0.6 : 0.0);
		}
		tile.Opacity = (on ? 1.0 : 0.75);
	}

	public static Canvas Sky(double width, double height, Color accent)
	{
		Canvas canvas = new Canvas
		{
			Height = height,
			ClipToBounds = true
		};
		canvas.Background = new LinearGradientBrush(Mix(accent, Colors.Black, 0.55), Mix(accent, Color.FromRgb(16, 16, 24), 0.85), 70.0);
		Color[] array = new Color[4]
		{
			accent,
			Shift(accent, 55.0),
			Shift(accent, -60.0),
			Color.FromRgb(94, 200, 242)
		};
		Random random = new Random(7);
		for (int i = 0; i < 4; i++)
		{
			double num = (double)(210 + i * 30) * Math.Max(1.0, width / 560.0);
			Ellipse ellipse = new Ellipse
			{
				Width = num,
				Height = num * 0.8,
				IsHitTestVisible = false,
				Fill = new RadialGradientBrush(Color.FromArgb(150, array[i].R, array[i].G, array[i].B), Color.FromArgb(0, array[i].R, array[i].G, array[i].B))
			};
			TranslateTransform translateTransform = (TranslateTransform)(ellipse.RenderTransform = new TranslateTransform(-80.0 + (double)i * width / 4.0, -60 + i % 2 * 40));
			canvas.Children.Add(ellipse);
			Loop(translateTransform, TranslateTransform.XProperty, translateTransform.X + 60.0 - (double)(i * 25), 7.0 + (double)i * 1.7);
			Loop(translateTransform, TranslateTransform.YProperty, translateTransform.Y + 30.0, 5.5 + (double)i * 1.3);
		}
		for (int j = 0; j < 11; j++)
		{
			TextBlock textBlock = Ui.Icon("\ue735", 6.0 + random.NextDouble() * 9.0);
			textBlock.Foreground = Brushes.White;
			textBlock.Opacity = 0.0;
			bool flag = j % 3 != 0;
			Canvas.SetLeft(textBlock, flag ? (width * 0.62 + random.NextDouble() * (width * 0.38 - 60.0)) : (140.0 + random.NextDouble() * (width * 0.5 - 140.0)));
			Canvas.SetTop(textBlock, flag ? (14.0 + random.NextDouble() * (height * 0.45)) : (10.0 + random.NextDouble() * 22.0));
			canvas.Children.Add(textBlock);
			if (!Motion.On)
			{
				textBlock.Opacity = 0.5;
				continue;
			}
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
			{
				RepeatBehavior = RepeatBehavior.Forever,
				BeginTime = TimeSpan.FromSeconds(random.NextDouble() * 3.0)
			};
			double num2 = 2.4 + random.NextDouble() * 2.6;
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.9, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(num2 * 0.3)), new SineEase()));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(num2 * 0.65)), new SineEase()));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(num2))));
			Timeline.SetDesiredFrameRate(doubleAnimationUsingKeyFrames, 30);
			textBlock.BeginAnimation(UIElement.OpacityProperty, doubleAnimationUsingKeyFrames);
		}
		return canvas;
	}

	public static void Loop(IAnimatable t, DependencyProperty p, double to, double seconds)
	{
		if (Motion.On)
		{
			DoubleAnimation doubleAnimation = new DoubleAnimation(to, TimeSpan.FromSeconds(seconds))
			{
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = new SineEase
				{
					EasingMode = EasingMode.EaseInOut
				}
			};
			Timeline.SetDesiredFrameRate(doubleAnimation, 30);
			t.BeginAnimation(p, doubleAnimation);
		}
	}

	public static Brush InkOn(Color c)
	{
		if (!(0.299 * (double)(int)c.R + 0.587 * (double)(int)c.G + 0.114 * (double)(int)c.B > 150.0))
		{
			return Brushes.White;
		}
		return new SolidColorBrush(Color.FromRgb(17, 19, 26));
	}

	public static Color Mix(Color a, Color b, double t)
	{
		return Color.FromRgb((byte)((double)(int)a.R + (double)(b.R - a.R) * t), (byte)((double)(int)a.G + (double)(b.G - a.G) * t), (byte)((double)(int)a.B + (double)(b.B - a.B) * t));
	}

	public static Color Lighten(Color c, double t)
	{
		return Mix(c, Colors.White, t);
	}

	public static Color Shift(Color c, double degrees)
	{
		double num = (double)(int)c.R / 255.0;
		double num2 = (double)(int)c.G / 255.0;
		double num3 = (double)(int)c.B / 255.0;
		double num4 = Math.Max(num, Math.Max(num2, num3));
		double num5 = Math.Min(num, Math.Min(num2, num3));
		double num6 = num4 - num5;
		double num7;
		if (num6 == 0.0)
		{
			num7 = 0.0;
		}
		else if (num4 == num)
		{
			num7 = (num2 - num3) / num6 % 6.0;
		}
		else
		{
			num7 = ((num4 == num2) ? ((num3 - num) / num6 + 2.0) : ((num - num2) / num6 + 4.0));
		}
		num7 = ((num7 * 60.0 + degrees) % 360.0 + 360.0) % 360.0;
		double num8 = ((num4 == 0.0) ? 0.0 : (num6 / num4));
		double num9 = num4 * num8;
		double num10 = num9 * (1.0 - Math.Abs(num7 / 60.0 % 2.0 - 1.0));
		double num11 = num4 - num9;
		var (num12, num13, num14) = ((num7 < 60.0) ? (num9, num10, 0.0) : ((num7 < 120.0) ? (num10, num9, 0.0) : ((num7 < 180.0) ? (0.0, num9, num10) : ((num7 < 240.0) ? (0.0, num10, num9) : ((!(num7 < 300.0)) ? (num9, 0.0, num10) : (num10, 0.0, num9))))));
		return Color.FromRgb((byte)((num12 + num11) * 255.0), (byte)((num13 + num11) * 255.0), (byte)((num14 + num11) * 255.0));
	}
}
