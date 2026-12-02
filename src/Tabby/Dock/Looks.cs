using System.Collections.Generic;
using System.Linq;

namespace Tabby.Dock;

public static class Looks
{
	public static readonly Look[] List = new Look[8]
	{
		new Look("Samurai", "Black steel, crimson edge", "#140809", "#040203", "#E11D2E", Diagonal: false, "#E5263B", 0.86, Blur: true, Colorful: false, "#FF2A3D", new string[4] { "#E0384F", "#6E0A1A", "#FF5A6E", "#A8102A" }, All("#9E1B2F", ("logo", ""), ("clock", "#E11D2E"))),
		new Look("Arctic", "Glacier glass, polar light", "#13283D", "#07111C", "#9BE7FF", Diagonal: true, "#8FD8FF", 0.62, Blur: true, Colorful: false, "#9BE7FF", new string[4] { "#5FB8E6", "#173F66", "#7FD3F7", "#2B7DB8" }, All("#6FB8E0", ("logo", "#DDF4FF"), ("clock", "#DDF4FF"), ("todo", "#DDF4FF"))),
		new Look("Forest", "Moss, pine and gold", "#14261B", "#06100A", "#E3B341", Diagonal: false, "#E3B341", 0.8, Blur: true, Colorful: false, "#F2C14E", new string[4] { "#3FAF85", "#0F4A36", "#5CCB9C", "#1F7A58" }, All("#4E7A3A", ("logo", "#E3B341"), ("clock", "#E3B341"), ("water", "#2E8B6A"))),
		new Look("Synthwave", "Neon sunset, 1984", "#2A0E4A", "#10041C", "#FF4FD8", Diagonal: true, "#FF4FD8", 0.82, Blur: true, Colorful: true, "#2DE2E6", new string[4] { "#2DE2E6", "#3B1A8F", "#FF7AE6", "#8A2BE2" }, new Dictionary<string, string>
		{
			["logo"] = "#FF4FD8",
			["apps"] = "#7B2FF7",
			["todo"] = "#FF7A3D",
			["water"] = "#2DE2E6",
			["battery"] = "#2DE2E6",
			["tray"] = "#7B2FF7",
			["toggles"] = "#7B2FF7",
			["clock"] = "#FF4FD8"
		}),
		new Look("Mono", "Pure black, pure white", "#0B0B0C", "#000000", "#FFFFFF", Diagonal: false, "#F2F2F2", 0.9, Blur: true, Colorful: false, "#FFFFFF", new string[4] { "#8C8C8C", "#262626", "#B4B4B4", "#4A4A4A" }, new Dictionary<string, string>()),
		new Look("Sakura", "Night blossoms", "#26121F", "#0D060B", "#FFB7D5", Diagonal: true, "#FF8FC0", 0.78, Blur: true, Colorful: false, "#FF8FC0", new string[4] { "#E07AAE", "#6A1F47", "#F59AC6", "#B04880" }, All("#B05C8A", ("logo", "#FF8FC0"), ("clock", "#FF8FC0"))),
		new Look("Dune", "Desert at dusk", "#2C1A10", "#120A05", "#F0A35E", Diagonal: true, "#F0A35E", 0.8, Blur: true, Colorful: false, "#FFB867", new string[4] { "#2FB8B0", "#0B4F59", "#4FD6CC", "#17808A" }, All("#C2673C", ("logo", "#E8C07D"), ("clock", "#E8C07D"), ("water", "#2FA8A2"))),
		new Look("Abyss", "Deep sea under the moon", "#0A1E33", "#020910", "#3FA9F5", Diagonal: false, "#3FA9F5", 0.82, Blur: true, Colorful: false, "#5CE1E6", new string[4] { "#3F8FD8", "#0A2F5A", "#62B2F0", "#1B5E9E" }, All("#1F6FB2", ("logo", "#3FA9F5"), ("clock", "#3FA9F5")))
	};

	public static readonly string[] DefaultWater = new string[4] { "#5A8DF0", "#2447A8", "#5EC8F2", "#2A7FD8" };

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
			string item = tuple.Id;
			string item2 = tuple.Color;
			dictionary[item] = item2;
		}
		return dictionary;
	}

	public static Look? Find(string? name)
	{
		return List.FirstOrDefault((Look l) => l.Name == name);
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
		Look look = Find(name);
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
			SavedLook yours = s.Yours;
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
		s.Look = look;
		s.LookEdited = (look.Length > 0) & edited;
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
