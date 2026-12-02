using System;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace Tabby.Dock;

public static class Scenes
{
	public const double W = 400.0;

	public const double H = 300.0;

	public static string[] Names => Looks.List.Select((Look l) => l.Name).ToArray();

	public static FrameworkElement Fill(string name)
	{
		return new Viewbox
		{
			Stretch = Stretch.UniformToFill,
			Child = Draw(name),
			IsHitTestVisible = false,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			CacheMode = new BitmapCache(Math.Max(1.0, Ui.Scale))
		};
	}

	public static Canvas Draw(string name)
	{
		Canvas canvas = new Canvas
		{
			Width = 400.0,
			Height = 300.0,
			ClipToBounds = true,
			IsHitTestVisible = false
		};
		switch (name)
		{
		case "Samurai":
			Samurai(canvas);
			break;
		case "Arctic":
			Arctic(canvas);
			break;
		case "Forest":
			Forest(canvas);
			break;
		case "Synthwave":
			Synthwave(canvas);
			break;
		case "Mono":
			Mono(canvas);
			break;
		case "Sakura":
			Sakura(canvas);
			break;
		case "Dune":
			Dune(canvas);
			break;
		case "Abyss":
			Abyss(canvas);
			break;
		default:
			Add(canvas, Box(0.0, 0.0, 400.0, 300.0, Brushes.Black));
			break;
		}
		return canvas;
	}

	private static void Samurai(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#2A060C", 0.0), ("#14030A", 0.55), ("#050203", 1.0))));
		Add(c, Disc(262.0, 128.0, 170.0, Glow("#E11D2E", 0.38)));
		Add(c, Disc(262.0, 128.0, 74.0, Radial("#FF5A50", "#D0102A")));
		(double, double, double, double)[] array = new (double, double, double, double)[4]
		{
			(168.0, 149.0, 190.0, 9.0),
			(214.0, 165.0, 150.0, 6.0),
			(150.0, 137.0, 96.0, 5.0),
			(300.0, 111.0, 84.0, 4.0)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (value, value2, width, num) = array[i];
			Add(c, new Rectangle
			{
				Width = width,
				Height = num,
				RadiusX = num / 2.0,
				RadiusY = num / 2.0,
				Fill = H2(("#0B0205", 0.0, 0.0), ("#0B0205", 0.25, 0.9), ("#0B0205", 0.7, 0.9), ("#0B0205", 1.0, 0.0)),
				Effect = new BlurEffect
				{
					Radius = 1.6
				}
			}, value, value2);
		}
		Add(c, Shape("M0,210 L40,188 L70,196 L110,160 L138,176 L170,150 L196,170 L230,158 L262,182 L300,165 L338,186 L372,172 L400,182 L400,300 L0,300 Z", Solid("#2B070D")));
		Add(c, Box(0.0, 196.0, 400.0, 44.0, V(("#E11D2E", 0.0, 0.0), ("#E11D2E", 0.5, 0.12), ("#E11D2E", 1.0, 0.0))));
		Add(c, Shape("M0,236 L30,222 L62,230 L98,200 L118,214 L150,190 L176,212 L214,226 L250,214 L286,232 L320,218 L360,236 L400,226 L400,300 L0,300 Z", Solid("#0C0204")));
		Add(c, Shape(Pine(112.0, 216.0, 46.0, 30.0), Solid("#0C0204")));
		Embers(c, 7, 22, "#FF3B4E", 40.0, 230.0);
	}

	private static void Arctic(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#030B16", 0.0), ("#0A2238", 0.6), ("#1A4A6B", 1.0))));
		Stars(c, 11, 70, 175.0, "#FFFFFF");
		Brush fill = H2(("#2DE2A6", 0.0, 0.0), ("#2DE2A6", 0.25, 0.55), ("#3FA9F5", 0.6, 0.5), ("#9B7CFF", 0.85, 0.3), ("#9B7CFF", 1.0, 0.0));
		Path path = Shape("M-20,122 C60,62 120,142 200,92 C270,47 330,112 420,72 L420,44 C330,84 270,19 200,64 C120,114 60,34 -20,94 Z", fill);
		path.Effect = new BlurEffect
		{
			Radius = 9.0
		};
		Add(c, path);
		Path path2 = Shape("M-20,150 C70,110 140,160 220,124 C290,94 340,140 420,112 L420,100 C340,126 290,82 220,110 C140,146 70,98 -20,138 Z", fill);
		path2.Effect = new BlurEffect
		{
			Radius = 6.0
		};
		path2.Opacity = 0.55;
		Add(c, path2);
		Add(c, Shape("M0,215 L38,196 L72,206 L118,158 L150,186 L182,170 L224,128 L262,176 L298,160 L340,188 L372,176 L400,186 L400,300 L0,300 Z", Solid("#1C3D5C")));
		Add(c, Shape("M118,158 L104,172 L112,170 L118,177 L126,168 L134,174 Z", Solid("#E8F6FF", 0.85)));
		Add(c, Shape("M224,128 L205,151 L215,147 L224,156 L232,147 L245,153 Z", Solid("#E8F6FF", 0.9)));
		Add(c, Shape("M0,246 L48,226 L96,238 L150,214 L198,232 L250,220 L304,240 L352,226 L400,238 L400,300 L0,300 Z", V(("#E3F5FF", 0.0), ("#8DBFDF", 0.5), ("#3F6F92", 1.0))));
	}

	private static void Forest(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#0A1810", 0.0), ("#1C3420", 0.5), ("#5E5424", 0.72), ("#1E2E18", 1.0))));
		Add(c, Disc(250.0, 188.0, 130.0, Glow("#F2C14E", 0.5)));
		Add(c, Disc(250.0, 186.0, 24.0, Solid("#FFE08A", 0.95)));
		Random random = new Random(4);
		Trees(c, random, 212.0, 34.0, 56.0, 18.0, "#2D4A2E", 0.9);
		Add(c, Box(0.0, 200.0, 400.0, 34.0, V(("#F2C14E", 0.0, 0.0), ("#F2C14E", 0.5, 0.13), ("#F2C14E", 1.0, 0.0))));
		Trees(c, random, 246.0, 58.0, 92.0, 26.0, "#152A18", 1.0);
		Add(c, Box(0.0, 244.0, 400.0, 56.0, Solid("#0B160D")));
		double[] array = new double[4] { -6.0, 34.0, 366.0, 402.0 };
		foreach (double x in array)
		{
			Add(c, Shape(Pine(x, 304.0, 150.0 + random.NextDouble() * 30.0, 64.0), Solid("#050B06")));
		}
		for (int j = 0; j < 20; j++)
		{
			double cx = random.NextDouble() * 400.0;
			double cy = 150.0 + random.NextDouble() * 130.0;
			double num = 0.9 + random.NextDouble() * 1.1;
			Add(c, Disc(cx, cy, num * 4.0, Glow("#F2C14E", 0.35)));
			Add(c, Disc(cx, cy, num, Solid("#FFE08A")));
		}
	}

	private static void Synthwave(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 190.0, V(("#0D0221", 0.0), ("#2B0A4F", 0.45), ("#7A1E8C", 0.75), ("#FF4FD8", 1.0))));
		Stars(c, 3, 46, 120.0, "#FFFFFF");
		Geometry geometry = new EllipseGeometry(new Point(200.0, 140.0), 80.0, 80.0);
		(double, double)[] array = new (double, double)[5]
		{
			(132.0, 3.0),
			(144.0, 4.0),
			(156.0, 5.0),
			(168.0, 6.5),
			(181.0, 8.0)
		};
		for (int i = 0; i < array.Length; i++)
		{
			(double, double) tuple = array[i];
			double item = tuple.Item1;
			double item2 = tuple.Item2;
			geometry = Geometry.Combine(geometry, new RectangleGeometry(new Rect(100.0, item, 200.0, item2)), GeometryCombineMode.Exclude, null);
		}
		geometry = Geometry.Combine(geometry, new RectangleGeometry(new Rect(0.0, 0.0, 400.0, 190.0)), GeometryCombineMode.Intersect, null);
		Add(c, Disc(200.0, 140.0, 150.0, Glow("#FF4FD8", 0.35)));
		Add(c, new Path
		{
			Data = geometry,
			Fill = V(("#FFE45E", 0.0), ("#FF9A3D", 0.45), ("#FF4FD8", 1.0))
		});
		SolidColorBrush fill = Solid("#1A0533");
		SolidColorBrush stroke = Solid("#FF4FD8", 0.7);
		Add(c, new Path
		{
			Data = Geometry.Parse("M0,190 L28,172 L58,182 L96,152 L128,176 L150,168 L172,190 Z"),
			Fill = fill,
			Stroke = stroke,
			StrokeThickness = 1.0
		});
		Add(c, new Path
		{
			Data = Geometry.Parse("M228,190 L252,170 L276,180 L306,150 L338,174 L366,162 L400,178 L400,190 Z"),
			Fill = fill,
			Stroke = stroke,
			StrokeThickness = 1.0
		});
		Add(c, Box(0.0, 190.0, 400.0, 110.0, V(("#14041F", 0.0), ("#050109", 1.0))));
		SolidColorBrush stroke2 = Solid("#FF4FD8", 0.6);
		for (int j = 1; j <= 10; j++)
		{
			double num = 190.0 + 110.0 * Math.Pow((double)j / 10.0, 1.9);
			Add(c, new Line
			{
				X1 = 0.0,
				X2 = 400.0,
				Y1 = num,
				Y2 = num,
				Stroke = stroke2,
				StrokeThickness = 0.6 + (double)j * 0.08
			});
		}
		for (int k = -9; k <= 9; k++)
		{
			Add(c, new Line
			{
				X1 = 200 + k * 6,
				Y1 = 190.0,
				X2 = 200 + k * 62,
				Y2 = 300.0,
				Stroke = stroke2,
				StrokeThickness = 0.9
			});
		}
		Add(c, Box(0.0, 186.0, 400.0, 8.0, V(("#FF4FD8", 0.0, 0.0), ("#FF8FE8", 0.5, 0.9), ("#FF4FD8", 1.0, 0.0))));
	}

	private static void Mono(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#0E0E0E", 0.0), ("#000000", 1.0))));
		Stars(c, 17, 90, 210.0, "#FFFFFF");
		Ellipse e = new Ellipse
		{
			Width = 270.0,
			Height = 58.0,
			Stroke = Solid("#FFFFFF", 0.32),
			StrokeThickness = 1.0,
			RenderTransform = new RotateTransform(-12.0, 135.0, 29.0)
		};
		Add(c, e, 135.0, 89.0);
		Add(c, Disc(270.0, 118.0, 70.0, new RadialGradientBrush
		{
			GradientOrigin = new Point(0.34, 0.28),
			Center = new Point(0.4, 0.36),
			RadiusX = 0.75,
			RadiusY = 0.75,
			GradientStops = 
			{
				new GradientStop(Hex("#FFFFFF"), 0.0),
				new GradientStop(Hex("#9A9A9A"), 0.5),
				new GradientStop(Hex("#141414"), 1.0)
			}
		}));
		Path e2 = new Path
		{
			Data = Geometry.Parse("M0,29 A135,29 0 0 0 270,29"),
			Stroke = Solid("#FFFFFF", 0.55),
			StrokeThickness = 1.2,
			RenderTransform = new RotateTransform(-12.0, 135.0, 29.0)
		};
		Add(c, e2, 135.0, 89.0);
		Add(c, new Line
		{
			X1 = 0.0,
			X2 = 400.0,
			Y1 = 222.0,
			Y2 = 222.0,
			Stroke = Solid("#FFFFFF", 0.45),
			StrokeThickness = 0.8
		});
		for (int i = 0; i < 9; i++)
		{
			double num = 230.0 + (double)(i * i) * 0.95 + (double)(i * 4);
			double num2 = 64 - i * 6;
			Add(c, new Line
			{
				X1 = 270.0 - num2,
				X2 = 270.0 + num2,
				Y1 = num,
				Y2 = num,
				Stroke = Solid("#FFFFFF", 0.42 - (double)i * 0.04),
				StrokeThickness = 1.4
			});
		}
	}

	private static void Sakura(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#12060F", 0.0), ("#2C1028", 0.6), ("#4A1A3C", 1.0))));
		Stars(c, 5, 30, 160.0, "#FFE3EF");
		Add(c, Disc(290.0, 92.0, 120.0, Glow("#FF8FC0", 0.28)));
		Add(c, Disc(290.0, 92.0, 40.0, Radial("#FFF6FA", "#FFD3E6")));
		Add(c, Shape("M0,240 C80,215 160,230 230,218 C300,206 350,226 400,214 L400,300 L0,300 Z", Solid("#1A0815")));
		Add(c, Shape("M0,268 C90,252 170,262 250,256 C320,250 360,262 400,256 L400,300 L0,300 Z", Solid("#0D040A")));
		SolidColorBrush fill = Solid("#0E040B");
		Add(c, Shape("M-10,70 C60,80 110,60 160,96 C190,118 230,120 262,112 L263,116 C228,127 186,125 155,104 C108,73 60,93 -10,85 Z", fill));
		Add(c, Shape("M120,78 C130,56 146,44 168,38 L169,41 C148,48 135,61 125,81 Z", fill));
		Add(c, Shape("M200,114 C214,132 226,146 246,152 L245,155 C224,149 210,136 196,117 Z", fill));
		Add(c, Shape("M60,80 C70,96 82,104 98,108 L97,111 C80,107 68,99 57,82 Z", fill));
		(double, double, double)[] array = new (double, double, double)[13]
		{
			(40.0, 80.0, 7.0),
			(72.0, 75.0, 8.0),
			(98.0, 109.0, 6.5),
			(112.0, 70.0, 7.5),
			(150.0, 50.0, 6.0),
			(168.0, 38.0, 7.5),
			(182.0, 106.0, 8.0),
			(214.0, 120.0, 6.5),
			(240.0, 150.0, 7.0),
			(252.0, 112.0, 8.0),
			(136.0, 84.0, 5.0),
			(198.0, 98.0, 4.5),
			(24.0, 74.0, 5.0)
		};
		for (int i = 0; i < array.Length; i++)
		{
			var (x, y, r) = array[i];
			Blossom(c, x, y, r);
		}
		Random random = new Random(9);
		for (int j = 0; j < 18; j++)
		{
			Ellipse e = new Ellipse
			{
				Width = 5.0,
				Height = 3.0,
				Fill = Solid("#FFB7D5", 0.55 + random.NextDouble() * 0.35),
				RenderTransform = new RotateTransform(random.Next(0, 180), 2.5, 1.5)
			};
			Add(c, e, 30.0 + random.NextDouble() * 360.0, 120.0 + random.NextDouble() * 160.0);
		}
	}

	private static void Dune(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 210.0, V(("#1E0F2A", 0.0), ("#5A2A44", 0.45), ("#D9774B", 0.82), ("#F0A35E", 1.0))));
		Stars(c, 21, 24, 90.0, "#FFE7C7");
		Add(c, Disc(130.0, 176.0, 110.0, Glow("#FFB867", 0.45)));
		Add(c, Disc(130.0, 176.0, 32.0, Solid("#FFE2B0", 0.96)));
		Dunes(c, "M0,200 C70,180 130,196 190,186 C260,174 320,192 400,178", "#B9643A", "#F0A35E");
		Dunes(c, "M0,236 C60,210 140,206 210,228 C260,244 320,214 400,222", "#8A4426", "#E8A066");
		Dunes(c, "M0,270 C80,248 150,252 220,272 C280,288 340,262 400,266", "#4E2213", "#B9643A");
	}

	private static void Abyss(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 180.0, V(("#01050D", 0.0), ("#081B33", 0.6), ("#0E2E52", 1.0))));
		Stars(c, 13, 50, 150.0, "#DDEBFF");
		Add(c, Disc(282.0, 70.0, 90.0, Glow("#8FD0FF", 0.3)));
		Add(c, Disc(282.0, 70.0, 24.0, Radial("#FFFFFF", "#CFE6FF")));
		Add(c, Box(0.0, 178.0, 400.0, 122.0, V(("#0B2A4C", 0.0), ("#020910", 1.0))));
		Random random = new Random(2);
		for (int i = 0; i < 26; i++)
		{
			double value = 182.0 + (double)i * 4.3;
			double num = 8.0 + random.NextDouble() * (18.0 + (double)i * 1.6);
			Add(c, new Rectangle
			{
				Width = num,
				Height = 1.4,
				RadiusX = 0.7,
				RadiusY = 0.7,
				Fill = Solid("#CFE6FF", 0.55 - (double)i * 0.017)
			}, 282.0 - num / 2.0 + (random.NextDouble() - 0.5) * 10.0, value);
		}
		WaveLayer(c, 214.0, 5.0, 70.0, 0.0, "#0A2746", "#3FA9F5", 0.85);
		WaveLayer(c, 246.0, 7.0, 90.0, 1.3, "#061A30", "#3FA9F5", 0.95);
		WaveLayer(c, 276.0, 8.0, 110.0, 2.1, "#030E1C", "#2A7FD8", 1.0);
	}

	private static void Blossom(Canvas c, double x, double y, double r)
	{
		for (int i = 0; i < 5; i++)
		{
			double num = (double)i * Math.PI * 2.0 / 5.0 - Math.PI / 2.0;
			Add(c, Disc(x + Math.Cos(num) * r * 0.55, y + Math.Sin(num) * r * 0.55, r * 0.55, Radial("#FFE3EF", "#FF9CC9")));
		}
		Add(c, Disc(x, y, r * 0.24, Solid("#FF4F9A")));
	}

	private static void Dunes(Canvas c, string crest, string fill, string light)
	{
		Add(c, Shape(crest + " L400,300 L0,300 Z", Solid(fill)));
		Add(c, new Path
		{
			Data = Geometry.Parse(crest),
			Stroke = Solid(light, 0.55),
			StrokeThickness = 1.4
		});
	}

	private static void WaveLayer(Canvas c, double y, double amp, double period, double phase, string fill, string crest, double alpha)
	{
		string text = Wave(y, amp, period, phase);
		Add(c, Shape(text + " L400,300 L0,300 Z", Solid(fill, alpha)));
		Add(c, new Path
		{
			Data = Geometry.Parse(text),
			Stroke = Solid(crest, 0.35),
			StrokeThickness = 1.1
		});
	}

	private static string Wave(double y, double amp, double period, double phase)
	{
		StringBuilder stringBuilder = new StringBuilder();
		for (double num = 0.0; num <= 400.1; num += 4.0)
		{
			double v = y + Math.Sin(num / period * Math.PI * 2.0 + phase) * amp + Math.Sin(num / (period * 0.37) + phase * 2.0) * amp * 0.25;
			stringBuilder.Append((num == 0.0) ? "M" : " L").Append(F(num)).Append(',')
				.Append(F(v));
		}
		return stringBuilder.ToString();
	}

	private static void Trees(Canvas c, Random rnd, double baseY, double minH, double maxH, double step, string color, double alpha)
	{
		SolidColorBrush fill = Solid(color, alpha);
		for (double num = -10.0; num < 420.0; num += step * (0.7 + rnd.NextDouble() * 0.6))
		{
			double num2 = minH + rnd.NextDouble() * (maxH - minH);
			Add(c, Shape(Pine(num, baseY + rnd.NextDouble() * 6.0, num2, num2 * 0.42), fill));
		}
		Add(c, Box(0.0, baseY + 2.0, 400.0, 300.0 - baseY, fill));
	}

	private static string Pine(double x, double b, double h, double w)
	{
		return $"M{F(x - w * 0.5)},{F(b - h * 0.12)} L{F(x - w * 0.2)},{F(b - h * 0.42)} L{F(x - w * 0.36)},{F(b - h * 0.42)} L{F(x - w * 0.12)},{F(b - h * 0.7)} L{F(x - w * 0.24)},{F(b - h * 0.7)} L{F(x)},{F(b - h)} L{F(x + w * 0.24)},{F(b - h * 0.7)} L{F(x + w * 0.12)},{F(b - h * 0.7)} L{F(x + w * 0.36)},{F(b - h * 0.42)} L{F(x + w * 0.2)},{F(b - h * 0.42)} L{F(x + w * 0.5)},{F(b - h * 0.12)} L{F(x + w * 0.05)},{F(b - h * 0.12)} L{F(x + w * 0.05)},{F(b)} L{F(x - w * 0.05)},{F(b)} L{F(x - w * 0.05)},{F(b - h * 0.12)} Z";
	}

	private static void Stars(Canvas c, int seed, int count, double maxY, string hex)
	{
		Random random = new Random(seed);
		for (int i = 0; i < count; i++)
		{
			double r = ((random.NextDouble() < 0.12) ? 1.1 : (0.45 + random.NextDouble() * 0.45));
			Add(c, Disc(random.NextDouble() * 400.0, random.NextDouble() * maxY, r, Solid(hex, 0.25 + random.NextDouble() * 0.6)));
		}
	}

	private static void Embers(Canvas c, int seed, int count, string hex, double minY, double maxY)
	{
		Random random = new Random(seed);
		for (int i = 0; i < count; i++)
		{
			double cx = random.NextDouble() * 400.0;
			double cy = minY + random.NextDouble() * (maxY - minY);
			double num = 0.7 + random.NextDouble() * 1.2;
			Add(c, Disc(cx, cy, num * 3.5, Glow(hex, 0.3)));
			Add(c, Disc(cx, cy, num, Solid(hex, 0.9)));
		}
	}

	private static string F(double v)
	{
		return v.ToString("0.##", CultureInfo.InvariantCulture);
	}

	private static Color Hex(string hex)
	{
		return ThemeManager.Hex(hex);
	}

	private static T Add<T>(Canvas c, T e, double? x = null, double? y = null) where T : UIElement
	{
		if (x.HasValue)
		{
			double valueOrDefault = x.GetValueOrDefault();
			Canvas.SetLeft(e, valueOrDefault);
		}
		if (y.HasValue)
		{
			double valueOrDefault2 = y.GetValueOrDefault();
			Canvas.SetTop(e, valueOrDefault2);
		}
		c.Children.Add(e);
		return e;
	}

	private static Rectangle Box(double x, double y, double w, double h, Brush fill)
	{
		Rectangle rectangle = new Rectangle
		{
			Width = w,
			Height = h,
			Fill = fill
		};
		Canvas.SetLeft(rectangle, x);
		Canvas.SetTop(rectangle, y);
		return rectangle;
	}

	private static Ellipse Disc(double cx, double cy, double r, Brush fill)
	{
		Ellipse ellipse = new Ellipse
		{
			Width = r * 2.0,
			Height = r * 2.0,
			Fill = fill
		};
		Canvas.SetLeft(ellipse, cx - r);
		Canvas.SetTop(ellipse, cy - r);
		return ellipse;
	}

	private static Path Shape(string data, Brush fill)
	{
		return new Path
		{
			Data = Geometry.Parse(data),
			Fill = fill
		};
	}

	private static SolidColorBrush Solid(string hex, double alpha = 1.0)
	{
		SolidColorBrush solidColorBrush = new SolidColorBrush(ThemeManager.WithAlpha(Hex(hex), alpha));
		solidColorBrush.Freeze();
		return solidColorBrush;
	}

	private static Brush V(params (string Hex, double Offset)[] stops)
	{
		return V(stops.Select(((string Hex, double Offset) s) => (Hex: s.Hex, Offset: s.Offset, 1.0)).ToArray());
	}

	private static Brush V(params (string Hex, double Offset, double Alpha)[] stops)
	{
		return Stops(new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(0.0, 1.0)
		}, stops);
	}

	private static Brush H2(params (string Hex, double Offset, double Alpha)[] stops)
	{
		return Stops(new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(1.0, 0.0)
		}, stops);
	}

	private static Brush Stops(GradientBrush b, (string Hex, double Offset, double Alpha)[] stops)
	{
		for (int i = 0; i < stops.Length; i++)
		{
			var (hex, offset, a) = stops[i];
			b.GradientStops.Add(new GradientStop(ThemeManager.WithAlpha(Hex(hex), a), offset));
		}
		b.Freeze();
		return b;
	}

	private static Brush Radial(string inner, string outer)
	{
		RadialGradientBrush radialGradientBrush = new RadialGradientBrush(Hex(inner), Hex(outer));
		radialGradientBrush.GradientOrigin = new Point(0.4, 0.35);
		radialGradientBrush.Freeze();
		return radialGradientBrush;
	}

	private static Brush Glow(string hex, double alpha)
	{
		Color c = Hex(hex);
		RadialGradientBrush radialGradientBrush = new RadialGradientBrush();
		radialGradientBrush.GradientStops.Add(new GradientStop(ThemeManager.WithAlpha(c, alpha), 0.0));
		radialGradientBrush.GradientStops.Add(new GradientStop(ThemeManager.WithAlpha(c, alpha * 0.4), 0.45));
		radialGradientBrush.GradientStops.Add(new GradientStop(ThemeManager.WithAlpha(c, 0.0), 1.0));
		radialGradientBrush.Freeze();
		return radialGradientBrush;
	}
}
