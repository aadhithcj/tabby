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
		switch (Looks.MapLegacyName(name))
		{
		case "Vesper":
			Vesper(canvas);
			break;
		case "Fjord":
			Fjord(canvas);
			break;
		case "Canopy":
			Canopy(canvas);
			break;
		case "Mirage":
			Mirage(canvas);
			break;
		case "Slate":
			Slate(canvas);
			break;
		case "Camellia":
			Camellia(canvas);
			break;
		case "Canyon":
			Canyon(canvas);
			break;
		case "Trench":
			Trench(canvas);
			break;
		default:
			Add(canvas, Box(0.0, 0.0, 400.0, 300.0, Brushes.Black));
			break;
		}
		return canvas;
	}

	private static void Vesper(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#140814", 0.0), ("#421626", 0.45), ("#A33438", 0.78), ("#2A0C16", 1.0))));
		Stars(c, 19, 34, 120.0, "#FFE4D6");
		Add(c, Disc(140.0, 174.0, 145.0, Glow("#FF7A59", 0.45)));
		Add(c, Disc(140.0, 174.0, 46.0, Radial("#FFD6A5", "#FF6B4A")));
		Add(c, Box(0.0, 174.0, 400.0, 32.0, V(("#FF7A59", 0.0, 0.0), ("#FFA07A", 0.5, 0.18), ("#FF7A59", 1.0, 0.0))));
		Add(c, Shape("M0,210 C55,184 110,196 170,174 C225,154 275,188 335,168 C365,158 385,168 400,164 L400,300 L0,300 Z", Solid("#38111B")));
		Add(c, Shape("M0,238 C70,218 135,234 205,216 C270,200 330,224 400,208 L400,300 L0,300 Z", Solid("#1E0910")));
		Add(c, Shape("M0,264 C80,250 170,260 250,248 C320,238 365,254 400,248 L400,300 L0,300 Z", Solid("#0B0407")));
	}

	private static void Fjord(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#040E17", 0.0), ("#0C2838", 0.52), ("#1A4B5C", 0.78), ("#061822", 1.0))));
		Stars(c, 11, 52, 140.0, "#DFFCF6");
		Brush ribbon = H2(("#2EE6C5", 0.0, 0.0), ("#2EE6C5", 0.3, 0.48), ("#4CC3FF", 0.7, 0.42), ("#7C8CFF", 1.0, 0.0));
		Path veil = Shape("M-20,96 C80,48 160,124 260,72 C320,42 365,86 420,56 L420,86 C365,116 320,74 260,104 C160,152 80,82 -20,126 Z", ribbon);
		veil.Effect = new BlurEffect { Radius = 10.0 };
		Add(c, veil);
		Add(c, Shape("M0,192 L58,136 L112,172 L152,196 L0,224 Z", Solid("#0B202C")));
		Add(c, Shape("M400,182 L338,124 L276,166 L228,196 L400,224 Z", Solid("#091C26")));
		Add(c, Box(0.0, 194.0, 400.0, 106.0, V(("#12394A", 0.0), ("#041017", 1.0))));
		for (int i = 0; i < 16; i++)
		{
			double y = 200.0 + i * 5.8;
			double w = 44.0 + i * 7.5;
			Add(c, new Rectangle
			{
				Width = w,
				Height = 1.6,
				RadiusX = 0.8,
				RadiusY = 0.8,
				Fill = Solid("#78F5DE", Math.Max(0.08, 0.42 - i * 0.02))
			}, 200.0 - w / 2.0, y);
		}
		Add(c, Shape("M0,256 C90,236 160,252 240,242 C310,234 360,248 400,240 L400,300 L0,300 Z", Solid("#030B10")));
	}

	private static void Canopy(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#05110C", 0.0), ("#0E2C20", 0.55), ("#194834", 0.85), ("#081811", 1.0))));
		Add(c, Disc(290.0, 84.0, 150.0, Glow("#34D399", 0.34)));
		Add(c, Disc(290.0, 84.0, 26.0, Solid("#A7F3D0", 0.9)));
		Path beam = Shape("M270,84 L120,260 L195,260 Z", V(("#6EE7B7", 0.0, 0.22), ("#34D399", 1.0, 0.0)));
		Add(c, beam);
		Random rnd = new Random(12);
		Trees(c, rnd, 206.0, 34.0, 58.0, 17.0, "#1D4A36", 0.88);
		Add(c, Box(0.0, 196.0, 400.0, 28.0, V(("#6EE7B7", 0.0, 0.0), ("#6EE7B7", 0.5, 0.14), ("#6EE7B7", 1.0, 0.0))));
		Trees(c, rnd, 242.0, 52.0, 88.0, 24.0, "#0F2B1F", 0.96);
		Add(c, Box(0.0, 240.0, 400.0, 60.0, Solid("#06130D")));
		for (int i = 0; i < 18; i++)
		{
			double cx = rnd.NextDouble() * 400.0;
			double cy = 120.0 + rnd.NextDouble() * 140.0;
			double r = 0.8 + rnd.NextDouble() * 1.1;
			Add(c, Disc(cx, cy, r * 4.2, Glow("#6EE7B7", 0.38)));
			Add(c, Disc(cx, cy, r, Solid("#D1FAE5")));
		}
	}

	private static void Mirage(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#070414", 0.0), ("#15103A", 0.55), ("#261958", 1.0))));
		Stars(c, 7, 54, 170.0, "#E0F2FE");
		Add(c, Disc(200.0, 148.0, 155.0, Glow("#4CC3FF", 0.34)));
		Add(c, Disc(200.0, 148.0, 56.0, V(("#7DD3FC", 0.0), ("#4CC3FF", 0.45), ("#8B7CFF", 1.0))));
		Ellipse orbit = new Ellipse
		{
			Width = 260.0,
			Height = 62.0,
			Stroke = H2(("#4CC3FF", 0.0, 0.1), ("#4CC3FF", 0.35, 0.85), ("#F472B6", 0.7, 0.85), ("#F472B6", 1.0, 0.1)),
			StrokeThickness = 2.0,
			RenderTransform = new RotateTransform(-14.0, 130.0, 31.0)
		};
		Add(c, orbit, 70.0, 118.0);
		Add(c, Shape("M0,230 L72,188 L138,216 L204,174 L274,214 L336,184 L400,218 L400,300 L0,300 Z", Solid("#0F0A26")));
		Add(c, new Path
		{
			Data = Geometry.Parse("M0,230 L72,188 L138,216 L204,174 L274,214 L336,184 L400,218"),
			Stroke = Solid("#4CC3FF", 0.48),
			StrokeThickness = 1.2
		});
		Add(c, Shape("M0,264 L90,242 L180,258 L280,238 L400,258 L400,300 L0,300 Z", Solid("#070412")));
	}

	private static void Slate(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#14171D", 0.0), ("#08090C", 1.0))));
		Stars(c, 23, 60, 210.0, "#F8FAFC");
		for (int i = 0; i < 4; i++)
		{
			double size = 90.0 + i * 44.0;
			Ellipse ring = new Ellipse
			{
				Width = size,
				Height = size,
				Stroke = Solid("#E2E8F0", 0.22 - i * 0.04),
				StrokeThickness = 1.0
			};
			Add(c, ring, 260.0 - size / 2.0, 118.0 - size / 2.0);
		}
		Add(c, Disc(260.0, 118.0, 32.0, Radial("#FFFFFF", "#475569")));
		Add(c, Shape("M0,232 L110,192 L220,224 L310,186 L400,214 L400,300 L0,300 Z", Solid("#0C0E12")));
		Add(c, new Path
		{
			Data = Geometry.Parse("M0,232 L110,192 L220,224 L310,186 L400,214"),
			Stroke = Solid("#CBD5E1", 0.42),
			StrokeThickness = 1.1
		});
	}

	private static void Camellia(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#160812", 0.0), ("#38142B", 0.55), ("#5E2044", 1.0))));
		Stars(c, 5, 34, 165.0, "#FDE8F2");
		Add(c, Disc(110.0, 96.0, 96.0, Glow("#F472B6", 0.34)));
		Add(c, Disc(110.0, 96.0, 28.0, Radial("#FFF1F7", "#F9A8D4")));
		(double X, double Y, double W, double H)[] lanterns =
		{
			(236.0, 108.0, 22.0, 30.0),
			(292.0, 134.0, 16.0, 22.0),
			(344.0, 92.0, 18.0, 24.0)
		};
		foreach (var (lx, ly, lw, lh) in lanterns)
		{
			Add(c, Disc(lx + lw / 2.0, ly + lh / 2.0, lw * 2.1, Glow("#FBBF24", 0.3)));
			Add(c, new Rectangle
			{
				Width = lw,
				Height = lh,
				RadiusX = 7.0,
				RadiusY = 7.0,
				Fill = Radial("#FEF3C7", "#F59E0B")
			}, lx, ly);
		}
		Add(c, Shape("M0,232 C85,212 165,228 245,214 C315,202 360,222 400,212 L400,300 L0,300 Z", Solid("#1D0A16")));
		Add(c, Shape("M0,264 C95,248 180,260 270,252 C330,246 370,258 400,252 L400,300 L0,300 Z", Solid("#0D040A")));
	}

	private static void Canyon(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 220.0, V(("#120A1E", 0.0), ("#421E34", 0.45), ("#B34C32", 0.8), ("#E58742", 1.0))));
		Stars(c, 29, 32, 105.0, "#FDE68A");
		Add(c, Disc(270.0, 164.0, 118.0, Glow("#FBBF24", 0.44)));
		Add(c, Disc(270.0, 164.0, 30.0, Solid("#FEF3C7", 0.96)));
		Dunes(c, "M0,198 C65,178 135,194 205,184 C270,174 335,192 400,176", "#9A4A28", "#FBBF24");
		Add(c, Shape("M34,240 L62,158 L128,158 L156,240 L122,240 C118,198 72,198 68,240 Z", Solid("#5B2616")));
		Dunes(c, "M0,242 C75,222 150,236 225,224 C300,214 350,234 400,226", "#4A1E11", "#D97742");
		Dunes(c, "M0,274 C90,258 180,268 270,256 C335,248 370,262 400,258", "#220D08", "#9A4A28");
	}

	private static void Trench(Canvas c)
	{
		Add(c, Box(0.0, 0.0, 400.0, 300.0, V(("#020810", 0.0), ("#071E36", 0.55), ("#0D365C", 1.0))));
		for (int i = 0; i < 3; i++)
		{
			double x = 90.0 + i * 95.0;
			Add(c, Shape($"M{F(x)},0 L{F(x - 48)},260 L{F(x + 28)},260 Z", V(("#38BDF8", 0.0, 0.16), ("#38BDF8", 1.0, 0.0))));
		}
		Random rnd = new Random(31);
		for (int j = 0; j < 26; j++)
		{
			double cx = rnd.NextDouble() * 400.0;
			double cy = 30.0 + rnd.NextDouble() * 220.0;
			double r = 0.7 + rnd.NextDouble() * 1.1;
			Add(c, Disc(cx, cy, r * 4.5, Glow("#38BDF8", 0.32)));
			Add(c, Disc(cx, cy, r, Solid("#BAE6FD")));
		}
		WaveLayer(c, 224.0, 6.0, 82.0, 0.4, "#06192C", "#38BDF8", 0.85);
		WaveLayer(c, 256.0, 7.0, 102.0, 1.8, "#030E1C", "#38BDF8", 0.96);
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
			Canvas.SetLeft(e, x.Value);
		}
		if (y.HasValue)
		{
			Canvas.SetTop(e, y.Value);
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
