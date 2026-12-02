using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Tabby.Dock;

public static class DockPresets
{
	public const int MaxName = 40;

	public const string CodePrefix = "tabby-preset:";

	public static PresetText TextOf(DockSettings s)
	{
		return new PresetText(s.BoldText, s.PanelBold, s.IconWeight, s.PanelText, s.HoverLight);
	}

	public static DockPreset Capture(DockWindow dock, string name)
	{
		DockSettings settings = dock.Settings;
		return new DockPreset(name, DockLayout.From(dock.L), Looks.Snapshot(settings), settings.Look, settings.LookEdited, TextOf(settings), DateTime.Now);
	}

	public static bool InUse(DockWindow dock, DockPreset p)
	{
		if (Json(p.Layout) != Json(DockLayout.From(dock.L)))
		{
			return false;
		}
		if (!dock.IsMain)
		{
			return true;
		}
		DockSettings settings = dock.Settings;
		if (p.Colors == null || Json(p.Colors) == Json(Looks.Snapshot(settings)))
		{
			if ((object)p.Text != null)
			{
				return p.Text == TextOf(settings);
			}
			return true;
		}
		return false;
	}

	public static PresetUndo Apply(DockWindow dock, DockPreset p, bool shared)
	{
		DockSettings settings = dock.Settings;
		PresetUndo result = Before(settings);
		int num;
		if (shared)
		{
			PresetText text = p.Text;
			if ((object)text != null)
			{
				num = ((text != TextOf(settings)) ? 1 : 0);
				goto IL_0029;
			}
		}
		num = 0;
		goto IL_0029;
		IL_0029:
		bool textChanged = (byte)num != 0;
		if (shared)
		{
			PutShared(settings, p);
		}
		PutLayout(dock, DockLayout.From(p.Layout));
		Commit(settings, textChanged);
		if (!dock.IsMain)
		{
			DockWindow.SyncScreens();
		}
		return result;
	}

	public static PresetUndo ApplyEverywhere(DockPreset p)
	{
		DockSettings settings = (DockWindow.Current ?? throw new InvalidOperationException("No main dock")).Settings;
		PresetUndo result = Before(settings);
		PresetText text = p.Text;
		bool textChanged = (object)text != null && text != TextOf(settings);
		PutShared(settings, p);
		DockLayout.From(p.Layout).CopyTo(settings);
		foreach (ScreenDock value in settings.Screens.Values)
		{
			if (value.Mode != "Off")
			{
				value.Mode = "Main";
			}
		}
		Commit(settings, textChanged);
		DockWindow.SyncScreens();
		return result;
	}

	public static void Undo(DockSettings s, PresetUndo u)
	{
		PresetText text = u.Main.Text;
		bool textChanged = (object)text != null && text != TextOf(s);
		PutShared(s, u.Main);
		s.Yours = u.Yours;
		DockLayout.From(u.Main.Layout).CopyTo(s);
		s.Screens = u.Screens;
		Commit(s, textChanged);
		DockWindow.SyncScreens();
	}

	public static string Clean(string raw)
	{
		string text = Regex.Replace(new string(raw.Where((char c) => !char.IsControl(c)).ToArray()), "\\s+", " ").Trim();
		if (text.Length <= 40)
		{
			return text;
		}
		return text.Substring(0, 40).TrimEnd();
	}

	public static DockPreset? Find(DockSettings s, string name, DockPreset? except = null)
	{
		return s.Presets.FirstOrDefault((DockPreset p) => (object)p != except && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase));
	}

	public static string UniqueName(DockSettings s, string wanted, DockPreset? except = null)
	{
		if ((object)Find(s, wanted, except) == null)
		{
			return wanted;
		}
		string text = Regex.Replace(wanted, "\\s\\d+$", "");
		if (text.Length > 36)
		{
			text = text.Substring(0, 36).TrimEnd();
		}
		int num = 2;
		string text2;
		while (true)
		{
			text2 = $"{text} {num}";
			if ((object)Find(s, text2, except) == null)
			{
				break;
			}
			num++;
		}
		return text2;
	}

	public static string SuggestName(DockWindow dock)
	{
		DockSettings settings = dock.Settings;
		string text = ((settings.Look.Length > 0) ? settings.Look : "My colors");
		string text2 = ((dock.L.Layout == "Floating") ? "Floating" : "Full width");
		return UniqueName(settings, text + " · " + text2);
	}

	public static DockPreset Save(DockWindow dock, string name, DockPreset? replace = null)
	{
		DockSettings settings = dock.Settings;
		DockPreset dockPreset = Capture(dock, name);
		int num = IndexOf(settings, replace);
		if (num >= 0)
		{
			settings.Presets[num] = dockPreset;
		}
		else
		{
			settings.Presets.Add(dockPreset);
		}
		settings.Save();
		return dockPreset;
	}

	public static DockPreset Rename(DockSettings s, DockPreset p, string name, DockPreset? replace = null)
	{
		int num = IndexOf(s, p);
		if (num < 0)
		{
			return p;
		}
		DockPreset dockPreset = p with
		{
			Name = name
		};
		s.Presets[num] = dockPreset;
		int num2 = IndexOf(s, replace);
		if (num2 >= 0)
		{
			s.Presets.RemoveAt(num2);
		}
		s.Save();
		return dockPreset;
	}

	public static DockPreset Duplicate(DockSettings s, DockPreset p)
	{
		DockPreset dockPreset = p with
		{
			Name = UniqueName(s, Clean(p.Name + " copy")),
			Saved = DateTime.Now
		};
		int num = IndexOf(s, p);
		s.Presets.Insert((num < 0) ? s.Presets.Count : (num + 1), dockPreset);
		s.Save();
		return dockPreset;
	}

	public static (DockPreset Preset, int Index) Delete(DockSettings s, DockPreset p)
	{
		int num = IndexOf(s, p);
		if (num >= 0)
		{
			s.Presets.RemoveAt(num);
		}
		s.Save();
		return (Preset: p, Index: num);
	}

	public static DockPreset Restore(DockSettings s, (DockPreset Preset, int Index) gone)
	{
		DockPreset dockPreset;
		if ((object)Find(s, gone.Preset.Name) == null)
		{
			(dockPreset, _) = gone;
		}
		else
		{
			dockPreset = gone.Preset with
			{
				Name = UniqueName(s, gone.Preset.Name)
			};
		}
		DockPreset dockPreset2 = dockPreset;
		s.Presets.Insert(Math.Clamp(gone.Index, 0, s.Presets.Count), dockPreset2);
		s.Save();
		return dockPreset2;
	}

	public static string Export(DockPreset p)
	{
		return "tabby-preset:" + Convert.ToBase64String(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(p)));
	}

	public static DockPreset? Import(string? text)
	{
		text = text?.Trim();
		if (text == null || !text.StartsWith("tabby-preset:", StringComparison.OrdinalIgnoreCase) || text.Length > 64000)
		{
			return null;
		}
		try
		{
			DockPreset dockPreset = JsonSerializer.Deserialize<DockPreset>(Encoding.UTF8.GetString(Convert.FromBase64String(text.Substring("tabby-preset:".Length))));
			if (dockPreset?.Layout == null)
			{
				return null;
			}
			SavedLook colors = dockPreset.Colors;
			if (colors != null && (!Hex(colors.Accent) || !Hex(colors.CustomColor) || colors.Islands.Values.Any((string v) => !Hex(v))))
			{
				dockPreset = dockPreset with
				{
					Colors = null,
					LookName = ""
				};
			}
			if (dockPreset.LookName.Length > 0 && (object)Looks.Find(dockPreset.LookName) == null)
			{
				dockPreset = dockPreset with
				{
					LookName = ""
				};
			}
			PresetText text2 = dockPreset.Text;
			if ((object)text2 != null)
			{
				dockPreset = dockPreset with
				{
					Text = text2 with
					{
						PanelText = Math.Clamp(text2.PanelText, 0.85, 1.3),
						IconWeight = (text2.IconWeight ?? "Medium"),
						HoverLight = ((text2.HoverLight == "Spotlight") ? "Spotlight" : "Sheen")
					}
				};
			}
			dockPreset.Layout.FloatGap = Math.Clamp(dockPreset.Layout.FloatGap, 0.0, 40.0);
			dockPreset.Layout.BarWidth = ((dockPreset.Layout.BarWidth <= 0.0) ? 100.0 : Math.Clamp(dockPreset.Layout.BarWidth, 40.0, 100.0));
			string text3 = Clean(dockPreset.Name ?? "");
			return dockPreset with
			{
				Name = ((text3.Length > 0) ? text3 : "Shared preset"),
				Saved = DateTime.Now
			};
		}
		catch (Exception)
		{
			return null;
		}
		static bool Hex(string? h)
		{
			if (!string.IsNullOrEmpty(h))
			{
				return Regex.IsMatch(h, "^#[0-9A-Fa-f]{6}$");
			}
			return true;
		}
	}

	private static PresetUndo Before(DockSettings s)
	{
		return new PresetUndo(new DockPreset("", DockLayout.From(s), Looks.Snapshot(s), s.Look, s.LookEdited, TextOf(s)), s.Screens.ToDictionary((KeyValuePair<string, ScreenDock> k) => k.Key, (KeyValuePair<string, ScreenDock> k) => Copy(k.Value)), s.Yours);
	}

	private static void PutShared(DockSettings s, DockPreset p)
	{
		SavedLook colors = p.Colors;
		if (colors != null)
		{
			Looks.Put(s, colors, p.LookName, p.LookEdited);
		}
		PresetText text = p.Text;
		if ((object)text != null)
		{
			s.BoldText = text.BoldText;
			s.PanelBold = text.PanelBold;
			s.IconWeight = text.IconWeight;
			s.PanelText = text.PanelText;
			s.HoverLight = text.HoverLight;
		}
	}

	private static void PutLayout(DockWindow dock, DockLayout layout)
	{
		DockSettings settings = dock.Settings;
		if (dock.IsMain)
		{
			layout.CopyTo(settings);
			return;
		}
		ScreenDock screenDock3;
		if (!settings.Screens.TryGetValue(dock.ScreenId, out ScreenDock value))
		{
			ScreenDock screenDock = (settings.Screens[dock.ScreenId] = new ScreenDock());
			screenDock3 = screenDock;
		}
		else
		{
			screenDock3 = value;
		}
		screenDock3.Mode = "Custom";
		screenDock3.Layout = layout;
	}

	private static void Commit(DockSettings s, bool textChanged)
	{
		s.Save();
		ThemeManager.Apply(s);
		DockWindow.RebuildAll();
		if (textChanged)
		{
			Flyout.ForgetAllBut(Flyout.Open);
		}
	}

	private static int IndexOf(DockSettings s, DockPreset? p)
	{
		if ((object)p != null)
		{
			return s.Presets.FindIndex((DockPreset x) => (object)x == p);
		}
		return -1;
	}

	private static ScreenDock Copy(ScreenDock x)
	{
		return new ScreenDock
		{
			Mode = x.Mode,
			Layout = ((x.Layout == null) ? null : DockLayout.From(x.Layout))
		};
	}

	private static string Json(object o)
	{
		return JsonSerializer.Serialize(o);
	}
}
