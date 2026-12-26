using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Threading;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class DockSettings : IDockLayout
{
	private static readonly string Folder = DataFolder.Path;

	private static readonly string FilePath = Path.Combine(Folder, "settings.json");

	private static readonly string BackupPath = FilePath + ".bak";

	private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
	{
		WriteIndented = true
	};

	private static readonly object WriteLock = new object();

	private static DispatcherTimer? _autoSave;

	private static bool _keepAside;

	private string? _saved;

	private DateTime _diskTime;

	public int Version { get; set; }

	public string Theme { get; set; } = "Basalt";

	public string CustomColor { get; set; } = "#22304A";

	public string Accent { get; set; } = "#2EE6C5";

	public double Tint { get; set; } = 0.72;

	public bool Blur { get; set; } = true;

	public string Layout { get; set; } = "Floating";

	public string AppAlign { get; set; } = "Left";

	public string Size { get; set; } = "M";

	public string IconSize { get; set; } = "M";

	public double IconPx { get; set; }

	public double FontPx { get; set; }

	public double BarPx { get; set; }

	public double IslandPx { get; set; }

	public double FloatGap { get; set; } = 8.0;

	public double BarWidth { get; set; } = 100.0;

	public bool Minimal { get; set; }

	public double PanelText { get; set; } = 1.0;

	public bool Animations { get; set; } = true;

	public string MotionStyle { get; set; } = "Springy";

	public string MotionSpeed { get; set; } = "Normal";

	public string HoverLight { get; set; } = "Sheen";

	public bool BoldText { get; set; } = true;

	public bool PanelBold { get; set; }

	public string IconWeight { get; set; } = "Medium";

	public Dictionary<string, string> IslandTints { get; set; } = new Dictionary<string, string>();

	public string Look { get; set; } = "";

	public bool LookEdited { get; set; }

	public SavedLook? Yours { get; set; }

	public string TodoWallpaper { get; set; } = "";

	public bool TodoWallAdaptive { get; set; }

	public bool WinKeyOpensV { get; set; } = true;

	public bool ShowTodo { get; set; } = true;

	public string TodoSize { get; set; } = "M";

	public bool TodoShowNext { get; set; } = true;

	public bool ShowWater { get; set; } = true;

	public bool ShowBattery { get; set; } = true;

	public bool ShowTray { get; set; } = true;

	public bool ShowToggles { get; set; } = true;

	public bool ShowGear { get; set; } = true;

	public bool ColorfulToggles { get; set; }

	public bool ShowClock { get; set; } = true;

	public bool ShowFocus { get; set; }

	public bool ShowMedia { get; set; }

	public bool ShowWeather { get; set; }

	public bool ShowStats { get; set; }

	public bool StatsShowProcesses { get; set; }

	public List<string> WidgetOrder { get; set; } = new List<string>();

	public List<string> Toggles { get; set; }

	public List<string> TogglesMore { get; set; }

	public List<PinnedApp> Pinned { get; set; }

	public Dictionary<string, List<string>> AppFiles { get; set; }

	public Dictionary<string, string> AppIds { get; set; }

	public bool RecentFilesOpen { get; set; }

	public bool JumpPinsImported { get; set; }

	public bool WifiScan { get; set; }

	public List<string> LauncherPins { get; set; }

	public Dictionary<string, AppUsage> Usage { get; set; }

	public int WaterGoal { get; set; }

	public int WaterCount { get; set; }

	public string WaterDay { get; set; }

	public int WaterReminderMinutes { get; set; }

	public DateTime LastDrink { get; set; }

	public int FocusMinutes { get; set; }

	public int BreakMinutes { get; set; }

	public string FocusPhase { get; set; }

	public DateTime? FocusEnds { get; set; }

	public double FocusPausedLeft { get; set; }

	public double FocusLength { get; set; }

	public string FocusTask { get; set; }

	public int FocusDoneToday { get; set; }

	public string FocusDay { get; set; }

	public bool MediaOnlyWhilePlaying { get; set; }

	public string WeatherPlace { get; set; }

	public double? WeatherLat { get; set; }

	public double? WeatherLon { get; set; }

	public string WeatherUnits { get; set; }

	public Dictionary<string, ScreenDock> Screens { get; set; }

	public string AppsOn { get; set; }

	public bool OffScreenTaskbar { get; set; }

	public List<DockPreset> Presets { get; set; }

	public bool HideWindowsTaskbar { get; set; }

	public bool StartWithWindows { get; set; }

	public bool GpuPanels { get; set; }


	public bool SearchFiles { get; set; }

	public bool SearchEverywhere { get; set; }

	public Dictionary<string, AppUsage> FileUsage { get; set; }

	public uint? TaskbarRestoreState { get; set; }

	public bool FirstRun { get; set; }

	public bool TaskbarPinsImported { get; set; }

	public string CustomizeTab { get; set; }

	public string UpdateDismissed { get; set; }

	public string WhatsNewSeen { get; set; }

	public string TourState { get; set; }

	public List<string> CustomizeMore { get; set; }

	public List<string> TrayOnDock { get; set; }

	public List<string> TrayHidden { get; set; }

	public bool PowerRulesEnabled { get; set; } = true;

	public List<PowerRule> PowerRules { get; set; }

	[JsonExtensionData]
	public Dictionary<string, JsonElement>? Unknown { get; set; }

	public static void BackupAsync()
	{
		if (!_needsBackup)
		{
			return;
		}
		_needsBackup = false;
		ThreadPool.QueueUserWorkItem(_ =>
		{
			try
			{
				File.Copy(FilePath, BackupPath, overwrite: true);
			}
			catch (Exception)
			{
			}
		});
	}

	public static bool Exists => File.Exists(FilePath);

	public static bool Unreadable => _keepAside;

	private static bool _needsBackup;

	public static DockSettings Load()
	{
		DockSettings dockSettings = Read(FilePath, out var whole);
		if ((dockSettings != null) & whole)
		{
			_needsBackup = true;
		}
		else if (dockSettings == null && File.Exists(BackupPath))
		{
			dockSettings = Read(BackupPath, out var _);
			if (dockSettings != null && File.Exists(FilePath))
			{
				_keepAside = true;
			}
		}
		if (dockSettings == null && File.Exists(FilePath))
		{
			_keepAside = true;
		}
		if (dockSettings == null)
		{
			dockSettings = new DockSettings();
		}
		if (dockSettings.Version < 2)
		{
			dockSettings.Layout = "Floating";
			dockSettings.Size = "M";
			dockSettings.Version = 2;
		}
		if (dockSettings.Version < 3)
		{
			dockSettings.AppsOn = "All";
			dockSettings.Version = 3;
		}
		if (dockSettings.Version < 4)
		{
			if (!dockSettings.Toggles.Contains("ethernet"))
			{
				int wifiIndex = dockSettings.Toggles.IndexOf("wifi");
				dockSettings.Toggles.Insert((wifiIndex >= 0) ? (wifiIndex + 1) : 0, "ethernet");
			}
			if (!dockSettings.Toggles.Contains("clipboard"))
			{
				dockSettings.Toggles.Add("clipboard");
			}
			dockSettings.ShowStats = true;
			dockSettings.Version = 4;
		}
		if (dockSettings.Version < 5)
		{
			if (!dockSettings.Toggles.Contains("brightness"))
			{
				int volIndex = dockSettings.Toggles.IndexOf("volume");
				dockSettings.Toggles.Insert((volIndex >= 0) ? (volIndex + 1) : 0, "brightness");
			}
			if (dockSettings.PowerRules == null || dockSettings.PowerRules.Count == 0)
			{
				dockSettings.PowerRules = Dock.PowerRules.Defaults();
			}
			dockSettings.PowerRulesEnabled = true;
			dockSettings.Version = 5;
			dockSettings.Save();
		}
		dockSettings.PowerRules ??= new List<PowerRule>();
		if (dockSettings.Version < 6)
		{
			dockSettings.TogglesMore ??= new List<string>();
			if (dockSettings.TogglesMore.Count == 0)
			{
				foreach (string moreId in new[] { "dnd", "nightlight", "vpn", "hotspot", "project", "gamemode", "dark", "lock", "snip" })
				{
					if (!dockSettings.Toggles.Contains(moreId))
					{
						dockSettings.TogglesMore.Add(moreId);
					}
				}
			}
			dockSettings.Version = 6;
			dockSettings.Save();
		}
		if (dockSettings.Version < 7)
		{
			dockSettings.StatsShowProcesses = false;
			dockSettings.Version = 7;
			dockSettings.Save();
		}
		if (dockSettings.Version < 8)
		{
			dockSettings.Version = 8;
		}
		if (dockSettings.Version < 9)
		{
			dockSettings.WidgetOrder.Remove("live");
			dockSettings.ShowStats = false;
			dockSettings.TogglesMore ??= new List<string>();
			if (!dockSettings.Toggles.Contains("stats") && !dockSettings.TogglesMore.Contains("stats"))
			{
				dockSettings.TogglesMore.Insert(0, "stats");
			}
			dockSettings.Version = 9;
			dockSettings.Save();
		}
		if (dockSettings.Version < 10)
		{
			dockSettings.Theme = ThemeManager.MapLegacyGlass(dockSettings.Theme);
			if (dockSettings.Look.Length > 0)
			{
				dockSettings.Look = Looks.MapLegacyName(dockSettings.Look);
			}
			if (string.Equals(dockSettings.Accent, "#8B7CFF", StringComparison.OrdinalIgnoreCase))
			{
				dockSettings.Accent = "#2EE6C5";
			}
			if (string.Equals(dockSettings.CustomColor, "#2B3350", StringComparison.OrdinalIgnoreCase))
			{
				dockSettings.CustomColor = "#22304A";
			}
			dockSettings.Version = 10;
			dockSettings.Save();
		}
		if (dockSettings.Version < 11)
		{
			dockSettings.TogglesMore ??= new List<string>();
			if (!dockSettings.Toggles.Contains("batterysaver") && !dockSettings.TogglesMore.Contains("batterysaver"))
			{
				dockSettings.TogglesMore.Insert(0, "batterysaver");
			}
			dockSettings.Version = 11;
			dockSettings.Save();
		}
		dockSettings.TogglesMore ??= new List<string>();
		dockSettings.TogglesMore = dockSettings.TogglesMore.Where(id => !dockSettings.Toggles.Contains(id)).Distinct().ToList();
		dockSettings.Usage = new Dictionary<string, AppUsage>(dockSettings.Usage, StringComparer.OrdinalIgnoreCase);
		dockSettings.FileUsage = new Dictionary<string, AppUsage>(dockSettings.FileUsage ?? new Dictionary<string, AppUsage>(), StringComparer.OrdinalIgnoreCase);
		return dockSettings;
	}

	public void RecordLaunch(string target)
	{
		if (!Usage.TryGetValue(target, out AppUsage value))
		{
			value = (Usage[target] = new AppUsage());
		}
		value.Count++;
		value.Last = DateTime.Now;
		Save();
	}

	public void RecordFile(string path)
	{
		if (!FileUsage.TryGetValue(path, out AppUsage value))
		{
			value = (FileUsage[path] = new AppUsage());
		}
		value.Count++;
		value.Last = DateTime.Now;
		if (FileUsage.Count > 200)
		{
			foreach (string item in (from x in FileUsage.OrderBy((KeyValuePair<string, AppUsage> x) => x.Value.Last).Take(FileUsage.Count - 160)
				select x.Key).ToList())
			{
				FileUsage.Remove(item);
			}
		}
		Save();
	}

	public void Touch(string target, bool opened)
	{
		if (!Usage.TryGetValue(target, out AppUsage value))
		{
			value = (Usage[target] = new AppUsage());
		}
		if (opened && (DateTime.Now - value.Last).TotalSeconds > 30.0)
		{
			value.Count++;
		}
		value.Last = DateTime.Now;
		if (Usage.Count <= 300)
		{
			return;
		}
		foreach (string item in (from x in Usage.OrderBy((KeyValuePair<string, AppUsage> x) => x.Value.Last).Take(Usage.Count - 250)
			select x.Key).ToList())
		{
			Usage.Remove(item);
		}
	}

	private static DockSettings? Read(string path, out bool whole)
	{
		whole = false;
		string text = null;
		for (int i = 0; i < 50; i++)
		{
			if (text != null)
			{
				break;
			}
			try
			{
				if (!File.Exists(path))
				{
					return null;
				}
				text = File.ReadAllText(path);
			}
			catch (IOException)
			{
				Thread.Sleep(100);
			}
			catch (UnauthorizedAccessException)
			{
				Thread.Sleep(100);
			}
			catch (Exception)
			{
				return null;
			}
		}
		if (string.IsNullOrWhiteSpace(text))
		{
			return null;
		}
		try
		{
			DockSettings dockSettings = JsonSerializer.Deserialize<DockSettings>(text, Json);
			if (dockSettings != null)
			{
				whole = true;
				dockSettings._saved = text;
				try
				{
					dockSettings._diskTime = File.GetLastWriteTimeUtc(path);
				}
				catch (Exception)
				{
				}
				return dockSettings;
			}
		}
		catch (Exception)
		{
		}
		try
		{
			if (!(JsonNode.Parse(text) is JsonObject jsonObject))
			{
				return null;
			}
			DockSettings dockSettings2 = new DockSettings();
			Dictionary<string, PropertyInfo> dictionary = (from p in typeof(DockSettings).GetProperties(BindingFlags.Instance | BindingFlags.Public)
				where p.CanWrite && p.Name != "Unknown"
				select p).ToDictionary((PropertyInfo p) => p.Name);
			foreach (var (key, jsonNode2) in jsonObject)
			{
				if (jsonNode2 == null)
				{
					continue;
				}
				if (!dictionary.TryGetValue(key, out var value))
				{
					DockSettings dockSettings3 = dockSettings2;
					(dockSettings3.Unknown ?? (dockSettings3.Unknown = new Dictionary<string, JsonElement>()))[key] = JsonSerializer.SerializeToElement(jsonNode2);
					continue;
				}
				try
				{
					object obj = jsonNode2.Deserialize(value.PropertyType, Json);
					if (obj != null)
					{
						value.SetValue(dockSettings2, obj);
					}
				}
				catch (Exception)
				{
				}
			}
			try
			{
				File.Copy(path, path + ".broken", overwrite: true);
			}
			catch (Exception)
			{
			}
			return dockSettings2;
		}
		catch (Exception)
		{
			return null;
		}
	}

	public void Save()
	{
		Write(ToJson());
	}

	public string ToJson()
	{
		return JsonSerializer.Serialize(this, Json);
	}

	internal static bool MigrateScreenKeys(DockSettings s, IReadOnlyList<Win32.Display> displays)
	{
		bool result = false;
		foreach (string key in s.Screens.Keys.Where((string k) => k.StartsWith("\\\\.\\", StringComparison.Ordinal)).ToList())
		{
			Win32.Display display = displays.FirstOrDefault((Win32.Display d) => d.Device == key && d.Id != key);
			if ((object)display != null && !s.Screens.ContainsKey(display.Id))
			{
				s.Screens[display.Id] = s.Screens[key];
				s.Screens.Remove(key);
				result = true;
			}
		}
		return result;
	}

	public void SaveIfChanged()
	{
		try
		{
			string text = JsonSerializer.Serialize(this, Json);
			if (text != _saved || WrittenByOther())
			{
				Write(text);
			}
		}
		catch (Exception)
		{
		}
	}

	private void Write(string json)
	{
		lock (WriteLock)
		{
			try
			{
				Directory.CreateDirectory(Folder);
				if (_keepAside)
				{
					try
					{
						File.Copy(FilePath, FilePath + $".unread-{DateTime.Now:yyyyMMdd-HHmmss}", overwrite: true);
						_keepAside = false;
					}
					catch (FileNotFoundException)
					{
						_keepAside = false;
					}
					catch (Exception)
					{
						return;
					}
				}
				string text = FilePath + ".tmp";
				File.WriteAllText(text, json);
				File.Move(text, FilePath, overwrite: true);
				_saved = json;
				try
				{
					_diskTime = File.GetLastWriteTimeUtc(FilePath);
				}
				catch (Exception)
				{
				}
			}
			catch (Exception)
			{
			}
		}
	}

	private bool WrittenByOther()
	{
		if (_diskTime == default(DateTime))
		{
			return false;
		}
		try
		{
			return File.Exists(FilePath) && File.GetLastWriteTimeUtc(FilePath) != _diskTime;
		}
		catch (Exception)
		{
			return false;
		}
	}

	public void StartAutoSave()
	{
		_autoSave?.Stop();
		_autoSave = new DispatcherTimer(DispatcherPriority.Background)
		{
			Interval = TimeSpan.FromSeconds(2L)
		};
		_autoSave.Tick += (object? _, EventArgs _) =>
		{
			SaveIfChanged();
		};
		_autoSave.Start();
	}

	public void StopAutoSave()
	{
		try
		{
			_autoSave?.Stop();
		}
		catch (Exception)
		{
		}
		_autoSave = null;
		SaveIfChanged();
	}

	public DockSettings()
	{
		int num = 8;
		List<string> list = new List<string>(num);
		CollectionsMarshal.SetCount(list, num);
		Span<string> span = CollectionsMarshal.AsSpan(list);
		span[0] = "wifi";
		span[1] = "ethernet";
		span[2] = "bluetooth";
		span[3] = "volume";
		span[4] = "brightness";
		span[5] = "clipboard";
		span[6] = "dark";
		span[7] = "lock";
		Version = 11;
		Toggles = list;
		TogglesMore = new List<string> { "batterysaver", "stats", "dnd", "nightlight", "vpn", "hotspot", "project", "gamemode", "snip" };
		PowerRulesEnabled = true;
		PowerRules = Dock.PowerRules.Defaults();
		Pinned = new List<PinnedApp>();
		AppFiles = new Dictionary<string, List<string>>();
		AppIds = new Dictionary<string, string>();
		RecentFilesOpen = true;
		LauncherPins = new List<string>();
		Usage = new Dictionary<string, AppUsage>(StringComparer.OrdinalIgnoreCase);
		WaterGoal = 8;
		WaterDay = "";
		WaterReminderMinutes = 45;
		LastDrink = DateTime.Now;
		FocusMinutes = 25;
		BreakMinutes = 5;
		FocusPhase = "";
		FocusTask = "";
		FocusDay = "";
		WeatherPlace = "";
		WeatherUnits = "C";
		Screens = new Dictionary<string, ScreenDock>();
		AppsOn = "All";
		OffScreenTaskbar = true;
		Presets = new List<DockPreset>();
		GpuPanels = true;
		SearchFiles = true;
		FileUsage = new Dictionary<string, AppUsage>(StringComparer.OrdinalIgnoreCase);
		FirstRun = true;
		CustomizeTab = "Look";
		UpdateDismissed = "";
		WhatsNewSeen = "";
		TourState = "";
		CustomizeMore = new List<string>();
		TrayOnDock = new List<string>();
		TrayHidden = new List<string>();
	}
}
