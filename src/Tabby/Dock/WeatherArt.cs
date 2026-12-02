using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Tabby.Dock;

public static class WeatherArt
{
	private static readonly Brush Sun = Frozen(new LinearGradientBrush(Color.FromRgb(byte.MaxValue, 216, 92), Color.FromRgb(byte.MaxValue, 169, 46), 60.0));

	private static readonly Brush Moon = Frozen(new LinearGradientBrush(Color.FromRgb(241, 243, byte.MaxValue), Color.FromRgb(185, 195, 238), 60.0));

	private static readonly Brush Cloud = Frozen(new LinearGradientBrush(Color.FromRgb(250, 251, byte.MaxValue), Color.FromRgb(198, 205, 220), 90.0));

	private static readonly Brush DarkCloud = Frozen(new LinearGradientBrush(Color.FromRgb(183, 190, 206), Color.FromRgb(125, 134, 154), 90.0));

	private static readonly Brush Rain = Frozen(new SolidColorBrush(Color.FromRgb(90, 180, byte.MaxValue)));

	private static readonly Brush Snow = Frozen(new SolidColorBrush(Color.FromRgb(232, 244, byte.MaxValue)));

	private static readonly Brush Bolt = Frozen(new SolidColorBrush(Color.FromRgb(byte.MaxValue, 208, 58)));

	private static readonly Brush Mist = Frozen(new SolidColorBrush(Color.FromRgb(201, 208, 221)));

	private static Brush Frozen(Brush b)
	{
		b.Freeze();
		return b;
	}

	public static FrameworkElement Icon(string kind, bool day, double size)
	{
		Canvas canvas = new Canvas
		{
			Width = 32.0,
			Height = 32.0
		};
		bool flag;
		switch (kind)
		{
		case "partly":
		case "cloudy":
		case "drizzle":
		case "rain":
		case "snow":
		case "storm":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		bool flag2 = flag;
		if (kind == "clear")
		{
			Orb(canvas, day, 16.0, 16.0, 9.0);
		}
		if (kind == "partly")
		{
			Orb(canvas, day, 12.0, 12.0, 7.0);
		}
		if (kind == "fog")
		{
			Orb(canvas, day, 16.0, 12.0, 7.0);
			for (int i = 0; i < 3; i++)
			{
				Add(canvas, new RectangleGeometry(new Rect(4 + i * 2, 18.0 + (double)i * 4.2, 24 - i * 3, 2.6), 1.3, 1.3), Mist);
			}
		}
		if (flag2)
		{
			flag = ((kind == "partly" || kind == "cloudy") ? true : false);
			double num = (flag ? 3 : 0);
			GeometryGroup geometryGroup = new GeometryGroup
			{
				FillRule = FillRule.Nonzero
			};
			geometryGroup.Children.Add(new EllipseGeometry(new Point(11.0, 17.0 + num), 6.0, 6.0));
			geometryGroup.Children.Add(new EllipseGeometry(new Point(18.0, 13.5 + num), 7.5, 7.5));
			geometryGroup.Children.Add(new EllipseGeometry(new Point(24.5, 18.0 + num), 5.0, 5.0));
			geometryGroup.Children.Add(new RectangleGeometry(new Rect(11.0, 15.0 + num, 13.5, 8.0), 0.0, 0.0));
			Add(canvas, geometryGroup, (kind == "storm") ? DarkCloud : Cloud);
		}
		if ((kind == "rain" || kind == "drizzle") ? true : false)
		{
			int num2 = ((kind == "rain") ? 3 : 3);
			for (int j = 0; j < num2; j++)
			{
				double num3 = 11 + j * 6;
				if (kind == "rain")
				{
					Add(canvas, Line(num3 + 1.5, 25.0, num3 - 0.5, 30.0), null, Rain, 2.0);
				}
				else
				{
					Add(canvas, new EllipseGeometry(new Point(num3, 27.5 + (double)(j % 2) * 1.5), 1.3, 1.3), Rain);
				}
			}
		}
		if (kind == "snow")
		{
			for (int k = 0; k < 3; k++)
			{
				Add(canvas, new EllipseGeometry(new Point(11 + k * 6, 27 + k % 2 * 2), 1.8, 1.8), Snow);
			}
		}
		if (kind == "storm")
		{
			Add(canvas, Geometry.Parse("M17.5,21 L13,27.5 L16.5,27.5 L14.5,32 L21,24.5 L17.5,24.5 L19.5,21 Z"), Bolt);
		}
		return new Viewbox
		{
			Width = size,
			Height = size,
			Child = canvas,
			IsHitTestVisible = false
		};
	}

	private static void Orb(Canvas c, bool day, double x, double y, double r)
	{
		if (!day)
		{
			CombinedGeometry g = new CombinedGeometry(GeometryCombineMode.Exclude, new EllipseGeometry(new Point(x, y), r, r), new EllipseGeometry(new Point(x + r * 0.55, y - r * 0.45), r * 0.85, r * 0.85));
			Add(c, g, Moon);
			return;
		}
		Add(c, new EllipseGeometry(new Point(x, y), r * 0.62, r * 0.62), Sun);
		for (int i = 0; i < 8; i++)
		{
			double num = (double)i * Math.PI / 4.0;
			Add(c, Line(x + Math.Cos(num) * r * 0.86, y + Math.Sin(num) * r * 0.86, x + Math.Cos(num) * r * 1.22, y + Math.Sin(num) * r * 1.22), null, Sun, Math.Max(1.4, r * 0.2));
		}
	}

	private static Geometry Line(double x1, double y1, double x2, double y2)
	{
		return new LineGeometry(new Point(x1, y1), new Point(x2, y2));
	}

	private static void Add(Canvas c, Geometry g, Brush? fill, Brush? stroke = null, double thickness = 0.0)
	{
		c.Children.Add(new Path
		{
			Data = g,
			Fill = fill,
			Stroke = stroke,
			StrokeThickness = thickness,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		});
	}
}
