using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tabby.Dock;

public static class ThemeManager
{
	public static readonly ThemePreset[] Presets = new ThemePreset[9]
	{
		new ThemePreset("Graphite", "#1B1C22", "#0E0F13", "#3FD0C9", Diagonal: false),
		new ThemePreset("Midnight", "#121B36", "#080D1C", "#5AA9FF", Diagonal: false),
		new ThemePreset("Aurora", "#2C1F60", "#0D3A44", "#43E3C5", Diagonal: true),
		new ThemePreset("Ember", "#3C1D16", "#160D12", "#FF9F5A", Diagonal: true),
		new ThemePreset("Forest", "#152A20", "#0A1410", "#7EE0A1", Diagonal: false),
		new ThemePreset("Obsidian", "#060607", "#000000", "#B8B8C8", Diagonal: false),
		new ThemePreset("Blossom", "#B04A86", "#5C2248", "#FFA8D6", Diagonal: true),
		new ThemePreset("Amethyst", "#7650C8", "#33206E", "#CDB6FF", Diagonal: true),
		new ThemePreset("Sky", "#3A86C8", "#1A4272", "#A6DCFF", Diagonal: false)
	};

	public static readonly string[] Accents = new string[8] { "#8B7CFF", "#5AA9FF", "#3FD0C9", "#4ADE80", "#FACC15", "#FB923C", "#F472B6", "#E5E7EB" };

	public static readonly string[] IslandColors = new string[8] { "", "#8B7CFF", "#5AA9FF", "#3FD0C9", "#4ADE80", "#FACC15", "#FB923C", "#F472B6" };

	public const string DefaultCustom = "#2B3350";

	public static readonly string[] CustomSwatches = new string[10] { "#000000", "#1E1F24", "#3A3D46", "#2B3350", "#1B2F5E", "#3B1F5C", "#5A1E36", "#1E4A3A", "#0F4C5C", "#5C3A1E" };

	private static readonly Dictionary<string, string> Applied = new Dictionary<string, string>();

	public static ThemePreset Current { get; private set; } = Presets[0];

	public static Look? ActiveLook { get; private set; }

	public static Color LogoSpark { get; private set; } = Logo.Red;

	public static string[] Water { get; private set; } = Looks.DefaultWater;

	public static bool Minimal => MinimalFor(null);

	public static ThemePreset GlassFor(string theme, string customColor)
	{
		ThemePreset themePreset;
		if (!(theme == "Custom"))
		{
			themePreset = Presets.FirstOrDefault((ThemePreset p) => p.Name == theme);
			if ((object)themePreset == null)
			{
				themePreset = Looks.Find(theme)?.Glass;
				if ((object)themePreset == null)
				{
					return Presets[0];
				}
			}
		}
		else
		{
			themePreset = Custom(customColor);
		}
		return themePreset;
	}

	public static ThemePreset Custom(string hex)
	{
		Color c = TryHex(hex) ?? Hex("#2B3350");
		return new ThemePreset("Custom", ToHex(c), ToHex(Darken(c, 0.4)), ToHex(Lighten(c, 0.45)), Diagonal: false);
	}

	public static Color? TryHex(string? hex)
	{
		if (string.IsNullOrWhiteSpace(hex))
		{
			return null;
		}
		string text = hex.Trim();
		if (!text.StartsWith('#'))
		{
			text = "#" + text;
		}
		if (text.Length != 7)
		{
			return null;
		}
		try
		{
			return Hex(text);
		}
		catch (FormatException)
		{
			return null;
		}
	}

	public static string ToHex(Color c)
	{
		return $"#{c.R:X2}{c.G:X2}{c.B:X2}";
	}

	public static Color Darken(Color c, double amount)
	{
		return Color.FromArgb(c.A, (byte)((double)(int)c.R * (1.0 - amount)), (byte)((double)(int)c.G * (1.0 - amount)), (byte)((double)(int)c.B * (1.0 - amount)));
	}

	public static double Luma(Color c)
	{
		return (0.2126 * (double)(int)c.R + 0.7152 * (double)(int)c.G + 0.0722 * (double)(int)c.B) / 255.0;
	}

	public static Color Hex(string hex)
	{
		return (Color)ColorConverter.ConvertFromString(hex);
	}

	public static Color WithAlpha(Color c, double a)
	{
		return Color.FromArgb((byte)Math.Round(Math.Clamp(a, 0.0, 1.0) * 255.0), c.R, c.G, c.B);
	}

	public static Color Lighten(Color c, double amount)
	{
		return Color.FromArgb(c.A, (byte)((double)(int)c.R + (double)(255 - c.R) * amount), (byte)((double)(int)c.G + (double)(255 - c.G) * amount), (byte)((double)(int)c.B + (double)(255 - c.B) * amount));
	}

	public static void Apply(DockSettings s)
	{
		ActiveLook = Looks.Find(s.Look);
		Current = GlassFor(s.Theme, s.CustomColor);
		Look activeLook = ActiveLook;
		LogoSpark = (((object)activeLook != null) ? Hex(activeLook.Spark) : Logo.Red);
		Water = ActiveLook?.Water ?? Looks.DefaultWater;
		Color top = Hex(Current.Top);
		Color bottom = Hex(Current.Bottom);
		Color second = Hex(Current.Second);
		Color accent = Hex(s.Accent);
		double tint = (s.Blur ? (0.05 + Math.Clamp(s.Tint, 0.0, 1.0) * 0.83) : Math.Clamp(s.Tint, 0.0, 1.0));
		string text = Current.Name + Current.Top;
		string accent2 = s.Accent;
		Color panelTop = top;
		Color panelBottom = bottom;
		if (Luma(top) > 0.16)
		{
			double amount = 1.0 - 0.16 / Luma(top);
			panelTop = Darken(top, amount);
			panelBottom = Darken(bottom, amount);
		}
		Put("AccentColor", accent2, () => accent);
		Put("Accent", accent2, () => Solid(accent));
		Put("AccentSoft", accent2, () => Solid(WithAlpha(accent, 0.2)));
		Put("AccentText", accent2, () => Solid(Lighten(accent, 0.35)));
		Put("Logo", accent2 + text, () => Frozen(new LinearGradientBrush(accent, second, new Point(0.0, 0.0), new Point(1.0, 1.0))));
		Put("Bar", $"{text}{tint:F3}{s.Blur}", () => Gradient(WithAlpha(top, tint), WithAlpha(bottom, Math.Min(1.0, tint + 0.06)), Current.Diagonal));
		Put("Flyout", text, () => Gradient(WithAlpha(Lighten(panelTop, 0.04), 0.965), WithAlpha(panelBottom, 0.975), Current.Diagonal));
		Put("Preview", text, () => Gradient(WithAlpha(Lighten(panelTop, 0.03), 0.78), WithAlpha(panelBottom, 0.86), Current.Diagonal));
		Put("Island", "", () => Solid(Color.FromArgb(17, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
		Put("IslandHover", "", () => Solid(Color.FromArgb(28, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
		Put("Row", "", () => Solid(Color.FromArgb(16, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
		Put("Field", "", () => Solid(Color.FromArgb(14, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
		Put("Divider", "", () => Solid(Color.FromArgb(20, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
		Put("Seam", "", () => Frozen(new LinearGradientBrush(new GradientStopCollection
		{
			new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0),
			new GradientStop(Color.FromArgb(120, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.5),
			new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0)
		}, new Point(0.0, 0.0), new Point(0.0, 1.0))));
		Put("IslandEdge", "", () => Frozen(new LinearGradientBrush(Color.FromArgb(44, byte.MaxValue, byte.MaxValue, byte.MaxValue), Color.FromArgb(10, byte.MaxValue, byte.MaxValue, byte.MaxValue), 90.0)));
		Put("FlyoutEdge", "", () => Frozen(new LinearGradientBrush(Color.FromArgb(40, byte.MaxValue, byte.MaxValue, byte.MaxValue), Color.FromArgb(12, byte.MaxValue, byte.MaxValue, byte.MaxValue), 90.0)));
		Put("BarEdge", "", () => Solid(Color.FromArgb(26, byte.MaxValue, byte.MaxValue, byte.MaxValue)));
		Put("IslandEdgeHover", accent2, () => Frozen(new LinearGradientBrush(WithAlpha(Lighten(accent, 0.25), 0.55), Color.FromArgb(18, byte.MaxValue, byte.MaxValue, byte.MaxValue), 90.0)));
		Put("Text", "", () => Solid(Hex("#F4F4F8")));
		Put("TextDim", "", () => Solid(Hex("#A4A5B2")));
		Put("TextFaint", "", () => Solid(Hex("#6E6F7C")));
		Put("Danger", "", () => Solid(Hex("#FF6B6B")));
		Motion.On = s.Animations;
		Ui.HoverLight = s.HoverLight;
		Ui.BoldText = s.BoldText;
		Ui.IconWeight = s.IconWeight;
		Ui.PanelText = Math.Clamp(s.PanelText, 0.85, 1.3);
		Ui.PanelBold = s.PanelBold;
		Put("UiWeight", s.BoldText.ToString(), () => Ui.Regular);
		Put("PanelWeight", s.PanelBold.ToString(), () => Ui.PanelRegular);
	}

	private static void Put(string key, string signature, Func<object> make)
	{
		if (!Applied.TryGetValue(key, out string value) || !(value == signature))
		{
			Applied[key] = signature;
			Application.Current.Resources[key] = make();
		}
	}

	public static bool MinimalFor(DependencyObject? e)
	{
		return DockWindow.Of(e)?.L.Minimal ?? false;
	}

	public static void PaintIsland(Border island, string id)
	{
		DockSettings dockSettings = DockWindow.Current?.Settings;
		string value;
		if (MinimalFor(island))
		{
			island.Background = Brushes.Transparent;
			island.BorderBrush = Brushes.Transparent;
		}
		else if (dockSettings != null && dockSettings.IslandTints.TryGetValue(id, out value) && value.Length > 0)
		{
			Color c = Hex(value);
			island.Background = Frozen(new LinearGradientBrush(WithAlpha(c, 0.3), WithAlpha(c, 0.16), 90.0));
			island.BorderBrush = Frozen(new LinearGradientBrush(WithAlpha(Lighten(c, 0.35), 0.55), WithAlpha(c, 0.14), 90.0));
		}
		else
		{
			island.Res(Border.BackgroundProperty, "Island");
			island.Res(Border.BorderBrushProperty, "IslandEdge");
		}
	}

	private static Brush Solid(Color c)
	{
		return Frozen(new SolidColorBrush(c));
	}

	private static Brush Gradient(Color a, Color b, bool diagonal)
	{
		return Frozen(diagonal ? new LinearGradientBrush(a, b, new Point(0.0, 0.0), new Point(1.0, 1.0)) : new LinearGradientBrush(a, b, 90.0));
	}

	private static Brush Frozen(Brush b)
	{
		b.Freeze();
		return b;
	}
}
