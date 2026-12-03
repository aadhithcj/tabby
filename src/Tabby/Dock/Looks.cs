using System.Collections.Generic;
using System.Linq;

namespace Tabby.Dock;

public static class Looks
{
	public static readonly Look[] List = new Look[8]
	{
		new Look("Vesper", "Dusk silhouette, coral glow", "#1C0D14", "#080408", "#FF7A59", Diagonal: true, "#FF7A59", 0.84, Blur: true, Colorful: false, "#FF8C66", new string[4] { "#FF7A59", "#6E1D2A", "#FFA07A", "#9E2A3B" }, All("#8C3240", ("logo", "#FF7A59"), ("clock", "#FF7A59"))),
		new Look("Fjord", "Nordic cliffs, glacier mist", "#0D2430", "#051018", "#2EE6C5", Diagonal: true, "#2EE6C5", 0.68, Blur: true, Colorful: false, "#5CEEE0", new string[4] { "#2EE6C5", "#0E4A5C", "#78F5DE", "#1C7A8C" }, All("#246E7D", ("logo", "#2EE6C5"), ("clock", "#B8FBF0"), ("todo", "#B8FBF0"))),
		new Look("Canopy", "Emerald ridges, fern haze", "#0E241C", "#05100C", "#34D399", Diagonal: false, "#34D399", 0.8, Blur: true, Colorful: false, "#6EE7B7", new string[4] { "#34D399", "#0C4A34", "#6EE7B7", "#197A56" }, All("#2E6B52", ("logo", "#34D399"), ("clock", "#34D399"), ("water", "#2BA882"))),
		new Look("Mirage", "Prism arc, electric night", "#170F38", "#070414", "#4CC3FF", Diagonal: true, "#4CC3FF", 0.82, Blur: true, Colorful: true, "#4CC3FF", new string[4] { "#4CC3FF", "#3A1F8A", "#9B7BFF", "#1978C8" }, new Dictionary<string, string>
		{
			["logo"] = "#4CC3FF",
			["apps"] = "#7C8CFF",
			["todo"] = "#F472B6",
			["water"] = "#2EE6C5",
			["battery"] = "#34D399",
			["tray"] = "#7C8CFF",
			["toggles"] = "#4CC3FF",
			["clock"] = "#F472B6"
		}),
		new Look("Slate", "Monochrome studio ink", "#101216", "#040506", "#E2E8F0", Diagonal: false, "#E2E8F0", 0.88, Blur: true, Colorful: false, "#F8FAFC", new string[4] { "#94A3B8", "#1E293B", "#CBD5E1", "#475569" }, new Dictionary<string, string>()),
		new Look("Camellia", "Lantern dusk, rose haze", "#2A1220", "#0E050B", "#F472B6", Diagonal: true, "#F472B6", 0.78, Blur: true, Colorful: false, "#FF9ECA", new string[4] { "#F472B6", "#6A1E46", "#F9A8D4", "#A83B73" }, All("#9E4B78", ("logo", "#F472B6"), ("clock", "#F9A8D4"))),
		new Look("Canyon", "Redrock arches, starlight", "#2B1810", "#100805", "#FBBF24", Diagonal: true, "#FBBF24", 0.8, Blur: true, Colorful: false, "#FCD34D", new string[4] { "#F59E0B", "#6B2D14", "#FCD34D", "#A84A24" }, All("#A85B32", ("logo", "#FBBF24"), ("clock", "#FDE68A"), ("water", "#2FA8A2"))),
		new Look("Trench", "Deep Pacific bioluminescence", "#071B2E", "#020810", "#38BDF8", Diagonal: false, "#38BDF8", 0.84, Blur: true, Colorful: false, "#7DD3FC", new string[4] { "#38BDF8", "#0A365C", "#7DD3FC", "#155E94" }, All("#1A5A8C", ("logo", "#38BDF8"), ("clock", "#7DD3FC")))
	};

	public static readonly string[] DefaultWater = new string[4] { "#38BDF8", "#0F4C81", "#6EE7B7", "#0EA5E9" };

	private static Dictionary<string, string> All(string color, params (string Id, string Color)[] except)
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>();
		string[] array = new string[9] { "logo", "apps", "todo", "water", "battery", "tray", "toggles", "stats", "clock" };
		foreach (string key in array)
		{
			dictionary[key] = color;
		}
		for (int i = 0; i < except.Length; i++)
		{
			(string Id, string Color) tuple = except[i];
			dictionary[tuple.Id] = tuple.Color;
		}
		return dictionary;
	}

	public static string MapLegacyName(string? name)
	{
		return name switch
		{
			"Samurai" => "Vesper",
			"Arctic" => "Fjord",
			"Forest" => "Canopy",
			"Synthwave" => "Mirage",
			"Mono" => "Slate",
			"Sakura" => "Camellia",
			"Dune" => "Canyon",
			"Abyss" => "Trench",
			_ => name ?? "",
		};
	}

	public static Look? Find(string? name)
	{
		string mapped = MapLegacyName(name);
		return List.FirstOrDefault((Look l) => l.Name == mapped);
	}

	public static void Apply(DockSettings s, Look look)
	{
		if (s.Look.Length == 0 || s.LookEdited)
		{
			s.Yours = Snapshot(s);
		}
		s.Look = look.Name;
		s.LookEdited = false;
		s.Theme = look.Name;
		s.Accent = look.Accent;
		s.Tint = look.Tint;
		s.Blur = look.Blur;
		s.ColorfulToggles = look.Colorful;
		s.IslandTints = new Dictionary<string, string>(look.Islands);
		s.TodoWallpaper = "";
	}

	public static bool ApplyByName(DockSettings s, string name)
	{
		if (((name != null && name.Length == 0) || name == "Yours") ? true : false)
		{
			if (s.Look.Length == 0)
			{
				return false;
			}
			Restore(s);
			return true;
		}
		Look? look = Find(name);
		if ((object)look == null || (s.Look == look.Name && !s.LookEdited))
		{
			return false;
		}
		Apply(s, look);
		return true;
	}

	public static void Restore(DockSettings s)
	{
		if (s.Look.Length > 0)
		{
			SavedLook? yours = s.Yours;
			if (yours != null)
			{
				s.Theme = yours.Theme;
				s.CustomColor = yours.CustomColor;
				s.Accent = yours.Accent;
				s.Tint = yours.Tint;
				s.Blur = yours.Blur;
				s.ColorfulToggles = yours.Colorful;
				s.IslandTints = new Dictionary<string, string>(yours.Islands);
			}
		}
		s.Look = "";
		s.LookEdited = false;
	}

	public static void Put(DockSettings s, SavedLook y, string look, bool edited)
	{
		if (s.Look.Length == 0 && look.Length > 0)
		{
			s.Yours = Snapshot(s);
		}
		s.Theme = y.Theme;
		s.CustomColor = y.CustomColor;
		s.Accent = y.Accent;
		s.Tint = y.Tint;
		s.Blur = y.Blur;
		s.ColorfulToggles = y.Colorful;
		s.IslandTints = new Dictionary<string, string>(y.Islands);
		s.Look = MapLegacyName(look);
		s.LookEdited = edited;
	}

	public static SavedLook Snapshot(DockSettings s)
	{
		return new SavedLook
		{
			Theme = s.Theme,
			CustomColor = s.CustomColor,
			Accent = s.Accent,
			Tint = s.Tint,
			Blur = s.Blur,
			Colorful = s.ColorfulToggles,
			Islands = new Dictionary<string, string>(s.IslandTints)
		};
	}
}
