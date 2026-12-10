using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public sealed class TogglesIsland : Border, IDisposable
{
	public static readonly ToggleDef[] All = new ToggleDef[22]
	{
		new ToggleDef("wifi", "Wi-Fi", "\ue701", "#4DA3FF", "ms-settings:network-wifi", IsAction: false),
		new ToggleDef("ethernet", "Ethernet", "\ue839", "#38BDF8", "ms-settings:network-ethernet", IsAction: false),
		new ToggleDef("bluetooth", "Bluetooth", "\ue702", "#6E8BFF", "ms-settings:bluetooth", IsAction: false),
		new ToggleDef("volume", "Volume", "\ue767", "#3FD0C9", "ms-settings:sound", IsAction: false),
		new ToggleDef("brightness", "Brightness", "\ue706", "#FBBF24", "ms-settings:display", IsAction: false),
		new ToggleDef("batterysaver", "Energy saver", "\uebc0", "#4ADE80", "ms-settings:batterysaver", IsAction: false),
		new ToggleDef("clipboard", "Clipboard", "\ue77f", "#F59E0B", null, IsAction: false),
		new ToggleDef("stats", "Stats", "\ue9d9", "#4ADE80", null, IsAction: true),
		new ToggleDef("airplane", "Airplane mode", "\ue709", "#F59E0B", "ms-settings:network-airplanemode", IsAction: false),
		new ToggleDef("vpn", "VPN", "\ue705", "#38BDF8", "ms-settings:network-vpn", IsAction: false),
		new ToggleDef("hotspot", "Mobile hotspot", "\ue88a", "#34D399", "ms-settings:network-mobilehotspot", IsAction: false),
		new ToggleDef("dnd", "Do not disturb", "\ue708", "#A78BFA", "ms-settings:quiethours", IsAction: false),
		new ToggleDef("nightlight", "Night light", "\ue793", "#FB923C", "ms-settings:nightlight", IsAction: true),
		new ToggleDef("project", "Project", "\uec6c", "#60A5FA", "ms-settings:display", IsAction: true),
		new ToggleDef("rotation", "Rotation lock", "\ue7ad", "#94A3B8", "ms-settings:display", IsAction: true),
		new ToggleDef("hdr", "HDR", "\ue9a1", "#F472B6", "ms-settings:display-advancedgraphics", IsAction: true),
		new ToggleDef("gamemode", "Game mode", "\ue7fc", "#4ADE80", "ms-settings:gaming-gamemode", IsAction: false),
		new ToggleDef("dark", "Dark mode", "\ue790", "#A78BFA", "ms-settings:colors", IsAction: false),
		new ToggleDef("lock", "Lock screen", "\ue72e", "#D4D6E0", null, IsAction: true),
		new ToggleDef("snip", "Screenshot", "\ue722", "#F472B6", null, IsAction: true),
		new ToggleDef("files", "File Explorer", "\ue8b7", "#FACC15", null, IsAction: true),
		new ToggleDef("settings", "Settings", "\ue713", "#9AA0AE", "ms-settings:", IsAction: true)
	};

	private readonly DockSettings _s;

	private readonly Metrics _m;

	private readonly StackPanel _panel = new StackPanel
	{
		Orientation = Orientation.Horizontal,
		VerticalAlignment = VerticalAlignment.Center
	};

	private readonly Dictionary<string, RingButton> _rings = new Dictionary<string, RingButton>();

	private readonly Dictionary<string, (bool On, bool Standby, string Glyph, string Status, object? Tip)> _states = new Dictionary<string, (bool, bool, string, string, object?)>(StringComparer.OrdinalIgnoreCase);

	private readonly Border _moreBtn;

	private IDisposable _audio;

	private readonly DropShadowEffect _focusGlow = new DropShadowEffect
	{
		BlurRadius = 18.0,
		ShadowDepth = 0.0,
		Opacity = 0.0
	};

	private readonly DispatcherTimer _hold = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(500L)
	};

	private RingButton? _holding;

	private bool _holdFired;

	private bool _disposed;

	private readonly double _reach = IslandButton.Reach;

	private readonly double _reachUp = IslandButton.ReachUp;

	private bool _reading;

	private bool _readAgain;

	private readonly HashSet<string> _switching = new HashSet<string>();

	public event Action? StateChanged;

	private Rectangle Apron()
	{
		return new Rectangle
		{
			Fill = Brushes.Transparent,
			Margin = new Thickness(0.0, 0.0 - Math.Max(0.0, _reachUp), 0.0, 0.0 - Math.Max(0.0, _reach) - 1.0)
		};
	}

	public TogglesIsland(DockSettings s, Metrics m)
	{
		_s = s;
		_m = m;
		_s.TogglesMore ??= new List<string>();
		CornerRadius = new CornerRadius(m.Radius);
		BorderThickness = new Thickness(1.0);
		double left = Math.Max(1.0, (m.Island - m.Ring) / 2.0 + 1.0 - m.Gap / 2.0);
		Padding = new Thickness(left, 0.0, left, 0.0);
		Child = _panel;

		_moreBtn = BuildMoreButton();
		foreach (string toggle in _s.Toggles)
		{
			AddRing(toggle, -1, animate: false);
		}
		SyncMoreButton();

		_hold.Tick += (object? _, EventArgs _) =>
		{
			HoldComplete();
		};
		SystemState.RadiosChanged += OnRadios;
		ClipboardHistory.Changed += OnClipboard;
		Brightness.Changed += OnBrightness;
		NetworkChange.NetworkAddressChanged += OnNetwork;
		NetworkChange.NetworkAvailabilityChanged += OnNetwork;
		SystemEvents.UserPreferenceChanged += OnPreference;
		SystemEvents.DisplaySettingsChanged += OnDisplaySettings;
		SystemEvents.PowerModeChanged += OnPowerMode;
		SystemState.BatterySaverChanged += OnBatterySaver;
		_audio = Audio.Listen(() =>
		{
			Dispatcher.BeginInvoke(new Action(RefreshVolume));
		});
		Audio.DefaultDeviceChanged += OnAudioDeviceChanged;
		Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() => RefreshAllCore(initial: true)));
		MouseRightButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			ShowMenu(null);
		};
	}

	private Border BuildMoreButton()
	{
		TextBlock chevron = Ui.Icon("\ue70e", Math.Max(9.5, Math.Round(_m.Ring * 0.36)), "TextDim");
		chevron.HorizontalAlignment = HorizontalAlignment.Center;
		chevron.VerticalAlignment = VerticalAlignment.Center;
		Border pill = new Border
		{
			Width = Math.Round(_m.Ring * 0.72),
			Height = _m.Ring,
			CornerRadius = new CornerRadius(Math.Round(_m.Ring * 0.36)),
			VerticalAlignment = VerticalAlignment.Center,
			Child = chevron
		}.Res(Border.BackgroundProperty, "Row");

		Grid hit = new Grid
		{
			Width = Math.Round(_m.Ring * 0.78 + _m.Gap * 0.6),
			Height = _m.Island - 2.0,
			Background = Brushes.Transparent,
			ToolTip = Ui.Tip("More toggles", "Overflow controls & quick settings")
		};
		if (_reach > 0.0)
		{
			hit.Children.Add(Apron());
		}
		hit.Children.Add(pill);

		Border wrapper = new Border
		{
			VerticalAlignment = VerticalAlignment.Center,
			Child = hit,
			Margin = new Thickness(Math.Max(1.0, Math.Round(_m.Gap * 0.25)), 0.0, 0.0, 0.0)
		};
		wrapper.Press(() =>
		{
			Flyout.Toggle("toggles_more", wrapper, () => new TogglesOverflowPanel(_s, this));
		}, 1.06, 0.92, pill, () =>
		{
			ShowMenu(null);
		});
		ToolTipService.SetInitialShowDelay(hit, 550);
		return wrapper;
	}

	private void SyncMoreButton()
	{
		bool wantMore = (_s.TogglesMore ?? new List<string>()).Any(id => All.Any(d => d.Id == id));
		_panel.Children.Remove(_moreBtn);
		if (wantMore)
		{
			_panel.Children.Add(_moreBtn);
		}
	}

	private RingButton? AddRing(string id, int index, bool animate)
	{
		ToggleDef? def = All.FirstOrDefault((ToggleDef d) => d.Id == id);
		if (def == null || _rings.ContainsKey(id))
		{
			return null;
		}
		RingButton ring = new RingButton(def, _m.Ring, Hue(def), _m.Ring + _m.Gap, _m.Island - 2.0);
		if (_reach > 0.0)
		{
			ring.Children.Insert(0, Apron());
		}
		ring.Press(() =>
		{
			if (_holdFired)
			{
				_holdFired = false;
			}
			else
			{
				ActivateToggle(def, ring, ring);
			}
		}, 1.08, 0.9, null, () =>
		{
			ShowMenu(def);
		});
		ToolTipService.SetInitialShowDelay(ring, 650);
		if (def.Id == "volume")
		{
			ring.MouseWheel += (object _, MouseWheelEventArgs e) =>
			{
				Audio.SetVolume(Audio.Read().Volume + Math.Sign(e.Delta) * 2);
				e.Handled = true;
			};
		}
		if (def.Id == "brightness")
		{
			ring.MouseWheel += (object _, MouseWheelEventArgs e) =>
			{
				Brightness.AdjustAll(Math.Sign(e.Delta) * 5);
				e.Handled = true;
			};
		}
		string id2 = def.Id;
		if (id2 == "wifi" || id2 == "bluetooth")
		{
			ring.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs _) =>
			{
				StartHold(ring);
			};
			ring.PreviewMouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
			{
				CancelHold();
			};
			ring.MouseLeave += (object _, MouseEventArgs _) =>
			{
				CancelHold();
			};
		}
		_rings[def.Id] = ring;
		if (index < 0 || index > _panel.Children.Count)
		{
			_panel.Children.Add(ring);
		}
		else
		{
			_panel.Children.Insert(index, ring);
		}
		if (animate)
		{
			ring.Enter();
		}
		return ring;
	}

	public void Sync()
	{
		List<string> list = _s.Toggles.Where((string id) => All.Any((ToggleDef d) => d.Id == id)).ToList();
		Dictionary<string, double> dictionary = _rings.ToDictionary((KeyValuePair<string, RingButton> r) => r.Key, (KeyValuePair<string, RingButton> r) => r.Value.TranslatePoint(default, _panel).X);
		foreach (string item2 in _rings.Keys.Except(list).ToList())
		{
			RingButton ring = _rings[item2];
			_rings.Remove(item2);
			ring.Leave(() =>
			{
				_panel.Children.Remove(ring);
			});
		}
		List<(RingButton, int)> list2 = (from r in _panel.Children.OfType<RingButton>()
			where r.Leaving
			select (Ring: r, Index: _panel.Children.IndexOf(r))).ToList();
		List<UIElement> list3 = new List<UIElement>();
		List<RingButton> list4 = new List<RingButton>();
		foreach (string item3 in list)
		{
			if (_rings.TryGetValue(item3, out RingButton? value))
			{
				list3.Add(value);
				continue;
			}
			RingButton? ringButton = AddRing(item3, -1, animate: false);
			if (ringButton != null)
			{
				_panel.Children.Remove(ringButton);
				list3.Add(ringButton);
				list4.Add(ringButton);
			}
		}
		foreach (var (item, val) in list2)
		{
			list3.Insert(Math.Min(val, list3.Count), item);
		}
		_panel.Children.Clear();
		foreach (UIElement item4 in list3)
		{
			_panel.Children.Add(item4);
		}
		SyncMoreButton();
		foreach (RingButton item5 in list4)
		{
			item5.Enter();
		}
		_panel.UpdateLayout();
		foreach (var (key, ringButton3) in _rings)
		{
			if (dictionary.TryGetValue(key, out var value2) && !list4.Contains(ringButton3))
			{
				double x = ringButton3.TranslatePoint(default, _panel).X;
				if (!(Math.Abs(x - value2) < 0.5))
				{
					Motion.To(Motion.Fx(ringButton3).Move, TranslateTransform.XProperty, 0.0, 280.0, Motion.Out, null, value2 - x);
				}
			}
		}
		RefreshAll();
	}

	private Color Hue(ToggleDef def)
	{
		if (!_s.ColorfulToggles)
		{
			return (Color)Application.Current.Resources["AccentColor"];
		}
		return ThemeManager.Hex(def.Hue);
	}

	public void Recolor()
	{
		foreach (RingButton value in _rings.Values)
		{
			value.SetHue(Hue(value.Def));
		}
		RefreshAll();
	}

	private void StartHold(RingButton ring)
	{
		_holdFired = false;
		_holding = ring;
		_hold.Stop();
		_hold.Start();
		ring.ShowHold(500);
	}

	private void CancelHold()
	{
		_hold.Stop();
		RingButton? holding = _holding;
		if (holding != null && !_holdFired)
		{
			holding.HideHold();
		}
		_holding = null;
	}

	private async void HoldComplete()
	{
		_hold.Stop();
		RingButton? holding = _holding;
		if (holding != null)
		{
			_holdFired = true;
			_holding = null;
			holding.HideHold(done: true);
			await SwitchRadio(holding, !holding.On);
		}
	}

	private async Task SwitchRadio(RingButton ring, bool on)
	{
		string id = ring.Def.Id;
		if (_switching.Add(id))
		{
			ring.SetOn(on, pulse: true);
			ring.Pulse();
			try
			{
				await QuickActions.SetRadio(id, on);
			}
			finally
			{
				_switching.Remove(id);
			}
			if (!_disposed)
			{
				RefreshRadios();
			}
		}
	}

	internal void ShowMenuFor(ToggleDef def, FrameworkElement anchor)
	{
		ShowMenu(def, anchor);
	}

	private void ShowMenu(ToggleDef? def, FrameworkElement? customAnchor = null)
	{
		List<MenuEntry> list = new List<MenuEntry>();
		if (def?.Id == "volume")
		{
			bool muted = Audio.Read().Muted;
			list.Add(new MenuEntry(muted ? "\ue767" : "\ue74f", muted ? "Unmute" : "Mute", () =>
			{
				Audio.SetMute(!muted);
			}));
		}
		string? text = def?.Id;
		if ((text == "wifi" || text == "bluetooth") && _rings.TryGetValue(def!.Id, out RingButton? radio))
		{
			list.Add(new MenuEntry("\ue7e8", radio.On ? ("Turn " + def.Name + " off") : ("Turn " + def.Name + " on"), () =>
			{
				_ = SwitchRadio(radio, !radio.On);
			}));
		}
		if (def?.Id == "project")
		{
			list.Add(new MenuEntry("\uec6c", "PC screen only", () => SystemState.Project("/internal")));
			list.Add(new MenuEntry("\uec6c", "Duplicate", () => SystemState.Project("/clone")));
			list.Add(new MenuEntry("\uec6c", "Extend", () => SystemState.Project("/extend")));
			list.Add(new MenuEntry("\uec6c", "Second screen only", () => SystemState.Project("/external")));
		}
		if (def?.SettingsUri != null)
		{
			string uri = def.SettingsUri;
			list.Add(new MenuEntry(def.Glyph, def.Name + " settings", () => SystemState.Open(uri)));
		}
		if (def?.Id == "clipboard")
		{
			list.Add(new MenuEntry("\ue74d", "Clear clipboard history", () =>
			{
				ClipboardHistory.Clear(keepPinned: true);
			}));
		}
		if (def?.Id == "stats")
		{
			list.Add(new MenuEntry("\ue9d9", "Task Manager", () => SystemState.Open("taskmgr.exe")));
		}
		if (list.Count > 0)
		{
			list.Add(null!);
		}
		list.Add(new MenuEntry("\ue771", "Customize toggles", OpenEditor));
		DockWindow.AddCustomize(list, this);
		FrameworkElement anchor = customAnchor ?? ((def != null && _rings.TryGetValue(def.Id, out RingButton? value)) ? value : (FrameworkElement)this);
		MenuFlyout.Show(anchor, list, null, null, MenuFlyout.MouseX(this));
	}

	public void OpenEditor()
	{
		Flyout.Toggle("toggles", this, () =>
		{
			TogglesEditor togglesEditor = new TogglesEditor(_s, Sync);
			togglesEditor.Shown += () => Highlight(on: true);
			togglesEditor.Dismissed += () => Highlight(on: false);
			return togglesEditor;
		});
	}

	private void Highlight(bool on)
	{
		if (on)
		{
			this.Res(Border.BorderBrushProperty, "Accent");
		}
		else
		{
			ThemeManager.PaintIsland(this, "toggles");
		}
		_focusGlow.Color = (Color)Application.Current.Resources["AccentColor"];
		if (on)
		{
			Effect = _focusGlow;
		}
		Motion.To(_focusGlow, DropShadowEffect.OpacityProperty, on ? 0.75 : 0.0, 260.0, null, on ? null : ((Action)(() =>
		{
			if (_focusGlow.Opacity < 0.01)
			{
				Effect = null;
			}
		})));
	}

	internal void ActivateFromOverflow(ToggleDef def, FrameworkElement tileAnchor)
	{
		ActivateToggle(def, tileAnchor, null);
	}

	private async void ActivateToggle(ToggleDef def, FrameworkElement anchor, RingButton? ring)
	{
		switch (def.Id)
		{
		case "wifi":
			Flyout.Toggle("wifi", anchor, () => new WifiPanel());
			break;
		case "ethernet":
			Flyout.Toggle("ethernet", anchor, () => new EthernetPanel());
			break;
		case "bluetooth":
			Flyout.Toggle("bluetooth", anchor, () => new BluetoothPanel());
			break;
		case "volume":
			Flyout.Toggle("volume", anchor, () => new VolumePanel());
			break;
		case "brightness":
			if (Brightness.HasRead && Brightness.Cached().Count == 0)
			{
				ring?.Pulse();
				SystemState.Open("ms-settings:display");
			}
			else
			{
				Flyout.Toggle("brightness", anchor, () => new BrightnessPanel());
			}
			break;
		case "clipboard":
			Flyout.Toggle("clipboard", anchor, () => new ClipboardPanel());
			break;
		case "stats":
			Flyout.Toggle("stats", anchor, () => new StatsPanel());
			break;
		case "vpn":
			Flyout.Toggle("vpn", anchor, () => new VpnPanel());
			break;
		case "airplane":
		{
			bool next = !SystemState.IsAirplaneMode();
			ring?.SetOn(next, pulse: true);
			ring?.Pulse();
			bool ok = await SystemState.SetAirplaneModeAsync(next);
			if (!ok)
			{
				SystemState.Open("ms-settings:network-airplanemode");
			}
			RefreshRadios();
			break;
		}
		case "hotspot":
		{
			var (avail, isOn) = await SystemState.ReadHotspotAsync();
			bool ok = avail && await SystemState.SetHotspotAsync(!isOn);
			if (!ok)
			{
				SystemState.Open("ms-settings:network-mobilehotspot");
			}
			RefreshSystemStates();
			break;
		}
		case "dnd":
		{
			bool next = !SystemState.IsDndOn();
			ring?.SetOn(next, pulse: true);
			ring?.Pulse();
			if (!SystemState.SetDnd(next))
			{
				SystemState.Open("ms-settings:quiethours");
			}
			RefreshSystemStates();
			break;
		}
		case "gamemode":
		{
			bool next = !SystemState.IsGameModeOn();
			ring?.SetOn(next, pulse: true);
			ring?.Pulse();
			if (!SystemState.SetGameMode(next))
			{
				SystemState.Open("ms-settings:gaming-gamemode");
			}
			RefreshSystemStates();
			break;
		}
		case "batterysaver":
		{
			bool next = !SystemState.IsBatterySaverOn();
			ring?.SetOn(next, pulse: true);
			ring?.Pulse();
			SystemState.SetBatterySaver(next);
			RefreshSystemStates();
			break;
		}
		case "dark":
		{
			bool next = !SystemState.IsDarkMode();
			ring?.SetOn(next, pulse: true);
			SystemState.SetDarkMode(next);
			RefreshSystemStates();
			break;
		}
		default:
			ring?.Pulse();
			QuickActions.Run(def.Id);
			break;
		}
	}

	internal (bool On, bool Standby, string Glyph, string Status, object? Tip) DescribeToggle(string id)
	{
		if (_states.TryGetValue(id, out var st))
		{
			return st;
		}
		ToggleDef? def = All.FirstOrDefault(d => d.Id == id);
		string name = def?.Name ?? id;
		return (false, false, def?.Glyph ?? "", def?.SettingsUri != null ? "Settings" : "Ready", Ui.Tip(name));
	}

	private bool WantsToggle(string id)
	{
		return _rings.ContainsKey(id) || (_s.TogglesMore?.Contains(id) ?? false);
	}

	private void RefreshAll()
	{
		RefreshAllCore(initial: false);
	}

	private void RefreshAllCore(bool initial)
	{
		RefreshRadios();
		if (initial)
		{
			RefreshVolumeAsync();
		}
		else
		{
			RefreshVolume();
		}
		RefreshBrightness(query: true);
		RefreshClipboard();
		RefreshSystemStates();
		foreach (RingButton item in _rings.Values.Where((RingButton r) => r.Def.IsAction))
		{
			item.SetAction();
			string? hint = item.Def.Id switch
			{
				"lock" => "Lock this PC",
				"snip" => "Snip a part of the screen",
				"files" => "Open File Explorer",
				"project" => "Choose display projection mode",
				"nightlight" => SystemState.IsNightLightOn() ? "On · click for Night light settings" : "Off · click for Night light settings",
				"rotation" => SystemState.IsRotationLocked() ? "Locked · click for Display settings" : "Unlocked · click for Display settings",
				"hdr" => "Open HDR & display settings",
				"stats" => "Open performance stats",
				_ => "Open Windows Settings",
			};
			item.ToolTip = Ui.Tip(item.Def.Name, hint);
		}
	}

	private async void RefreshSystemStates()
	{
		bool dark = SystemState.IsDarkMode();
		SetState("dark", dark, false, "\ue790", dark ? "On" : "Off", Ui.Tip("Dark mode", dark ? "On · click to switch to light" : "Off · click to switch to dark"));

		bool dnd = SystemState.IsDndOn();
		SetState("dnd", dnd, false, "\ue708", dnd ? "On" : "Off", Ui.Tip("Do not disturb", dnd ? "Notifications muted · click to turn off" : "Click to mute notifications"));

		bool gameMode = SystemState.IsGameModeOn();
		SetState("gamemode", gameMode, false, "\ue7fc", gameMode ? "On" : "Off", Ui.Tip("Game mode", gameMode ? "On" : "Off"));

		var (hasBat, batPct, charging) = SystemState.Battery();
		bool bsOn = SystemState.IsBatterySaverOn();
		bool bsStandby = !hasBat;
		string bsStatus = (!hasBat ? "No battery" : (bsOn ? "On" : (charging ? "Plugged in" : "Off")));
		string bsHint = (bsOn ? "Click to turn off" : "Click to turn on");
		SetState("batterysaver", bsOn, bsStandby, "\uebc0", bsStatus, Ui.Tip("Energy saver", hasBat ? (bsOn ? $"On · {batPct}%" : $"Off · {batPct}%") : "No battery", bsHint));

		bool nightLight = SystemState.IsNightLightOn();
		SetState("nightlight", nightLight, !nightLight, "\ue793", nightLight ? "On" : "Off", Ui.Tip("Night light", nightLight ? "On · click for settings" : "Off · click for settings"));

		bool rotLock = SystemState.IsRotationLocked();
		SetState("rotation", rotLock, !rotLock, "\ue7ad", rotLock ? "Locked" : "Unlocked", Ui.Tip("Rotation lock", rotLock ? "Locked" : "Unlocked"));

		SetState("project", false, false, "\uec6c", "Display", Ui.Tip("Project", "Click to project · right-click for modes"));
		SetState("hdr", false, false, "\ue9a1", "Settings", Ui.Tip("HDR", "Open HDR settings"));
		SetState("lock", false, false, "\ue72e", "Action", Ui.Tip("Lock screen", "Lock this PC"));
		SetState("snip", false, false, "\ue722", "Action", Ui.Tip("Screenshot", "Snip a part of the screen"));
		SetState("files", false, false, "\ue8b7", "Open", Ui.Tip("File Explorer", "Open File Explorer"));
		SetState("settings", false, false, "\ue713", "Open", Ui.Tip("Settings", "Open Windows Settings"));
		SetState("stats", false, false, "\ue9d9", "Performance", Ui.Tip("Stats", "CPU, GPU, RAM, disk & battery", "Click to open"));

		if (WantsToggle("hotspot"))
		{
			var (avail, on) = await SystemState.ReadHotspotAsync();
			if (_disposed) return;
			SetState("hotspot", on, !avail, "\ue88a", avail ? (on ? "On" : "Off") : "Unavailable", Ui.Tip("Mobile hotspot", avail ? (on ? "Sharing internet" : "Off · click to turn on") : "Open Mobile hotspot settings"));
		}

		if (WantsToggle("vpn"))
		{
			List<SystemState.VpnInfo> vpns = await SystemState.ReadVpnsAsync();
			if (_disposed) return;
			int conn = vpns.Count(v => v.Connected);
			string st = (conn > 0 ? vpns.First(v => v.Connected).Name : (vpns.Count > 0 ? $"{vpns.Count} ready" : "No profiles"));
			SetState("vpn", conn > 0, conn == 0, "\ue705", st, Ui.Tip("VPN", conn > 0 ? $"Connected to {st}" : st, "Click to manage VPNs"));
		}
		StateChanged?.Invoke();
	}

	private void SetState(string id, bool on, bool standby, string glyph, string status, object? tip)
	{
		_states[id] = (on, standby, glyph, status, tip);
		if (_rings.TryGetValue(id, out RingButton? ring))
		{
			ring.SetGlyph(glyph);
			if (ring.Def.IsAction)
			{
				ring.SetAction();
			}
			else if (standby && !on)
			{
				ring.SetStandby(on: true);
			}
			else
			{
				ring.SetOn(on);
			}
			ring.ToolTip = tip;
		}
	}

	private async void RefreshRadios()
	{
		bool wantRadios = WantsToggle("wifi") || WantsToggle("bluetooth") || WantsToggle("airplane");
		bool wantEthernet = WantsToggle("ethernet");
		if (!wantRadios && !wantEthernet)
		{
			return;
		}
		if (_reading)
		{
			_readAgain = true;
			return;
		}
		_reading = true;
		(bool?, bool, bool?, string?) tuple = default;
		SystemState.EthernetInfo? eth = null;
		try
		{
			Task<(bool?, bool, bool?, string?)> radioTask = (wantRadios ? SystemState.ReadRadiosAsync() : Task.FromResult<(bool?, bool, bool?, string?)>((null, false, null, null)));
			Task<SystemState.EthernetInfo?> ethTask = (wantEthernet ? Task.Run(() => (SystemState.EthernetInfo?)SystemState.ReadEthernet()) : Task.FromResult<SystemState.EthernetInfo?>(null));
			await Task.WhenAll(radioTask, ethTask);
			tuple = radioTask.Result;
			eth = ethTask.Result;
		}
		finally
		{
			_reading = false;
		}
		if (_disposed)
		{
			return;
		}
		if (_readAgain)
		{
			_readAgain = false;
			Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(RefreshRadios));
		}
		var (wifiOn, wifiConn, btOn, ssid) = tuple;

		string wifiGlyph = ((wifiOn == true && wifiConn) ? "\ue701" : "\ueb5e");
		string wifiStatus = (!wifiOn.HasValue ? "No adapter" : (wifiOn == true ? (wifiConn ? (ssid ?? "Connected") : "Not connected") : "Off"));
		object wifiTip = Ui.Tip("Wi-Fi", wifiOn.HasValue ? (wifiOn == true ? (wifiConn ? (ssid == null ? "Connected" : "Connected to " + ssid) : "On · not connected") : "Off") : "No Wi-Fi adapter",
			wifiOn.HasValue ? (wifiOn == true ? "Click for networks · hold to turn off" : "Click for networks · hold to turn on") : null);
		_states["wifi"] = (wifiOn == true && wifiConn, wifiOn == true && !wifiConn, wifiGlyph, wifiStatus, wifiTip);
		if (_rings.TryGetValue("wifi", out RingButton? wifiRing))
		{
			if (!_switching.Contains("wifi"))
			{
				if (wifiOn == true && !wifiConn)
				{
					wifiRing.SetStandby(on: true);
				}
				else
				{
					wifiRing.SetOn(wifiOn == true);
				}
			}
			wifiRing.SetGlyph(wifiGlyph);
			wifiRing.ToolTip = wifiTip;
		}

		if (eth != null)
		{
			string ethGlyph = (eth.Connected ? "\ue839" : "\ueb55");
			string ethStatus = (eth.Connected ? (string.IsNullOrEmpty(eth.SpeedText) ? "Connected" : eth.SpeedText) : (eth.HasAdapter ? "Not connected" : "No adapter"));
			string? ethHint = (string.IsNullOrWhiteSpace(eth.Description) ? "Click for details" : (eth.Description + "\nClick for details"));
			object ethTip = Ui.Tip("Ethernet", eth.Connected ? (string.IsNullOrEmpty(eth.SpeedText) ? "Connected" : "Connected · " + eth.SpeedText) : ethStatus, ethHint);
			_states["ethernet"] = (eth.Connected, false, ethGlyph, ethStatus, ethTip);
			if (_rings.TryGetValue("ethernet", out RingButton? ethRing))
			{
				ethRing.SetOn(eth.Connected);
				ethRing.SetGlyph(ethGlyph);
				ethRing.ToolTip = ethTip;
			}
		}

		string btStatus = (!btOn.HasValue ? "Unavailable" : (btOn == true ? "On" : "Off"));
		object btTip = Ui.Tip("Bluetooth", btOn.HasValue ? btStatus : "Not available",
			btOn.HasValue ? (btOn == true ? "Click for devices · hold to turn off" : "Click for devices · hold to turn on") : null);
		_states["bluetooth"] = (btOn == true, false, "\ue702", btStatus, btTip);
		if (_rings.TryGetValue("bluetooth", out RingButton? btRing))
		{
			if (!_switching.Contains("bluetooth"))
			{
				btRing.SetOn(btOn == true);
			}
			btRing.ToolTip = btTip;
		}

		bool air = SystemState.IsAirplaneMode() || (wifiOn == false && btOn == false);
		SetState("airplane", air, false, "\ue709", air ? "On" : "Off", Ui.Tip("Airplane mode", air ? "On · all radios off" : "Off · click to turn radios off"));
		StateChanged?.Invoke();
	}

	private async void RefreshVolumeAsync()
	{
		var (num, muted, dev) = await Task.Run(() => Audio.Read());
		if (!_disposed)
		{
			ApplyVolume(num, muted, dev);
		}
	}

	private void RefreshVolume()
	{
		if (_disposed)
		{
			return;
		}
		var (num, muted, dev) = Audio.Read();
		ApplyVolume(num, muted, dev);
	}

	private void ApplyVolume(int num, bool muted, string dev)
	{
		if (_disposed)
		{
			return;
		}
		string glyph = (muted ? "\ue74f" : (num == 0 ? "\ue992" : (num < 34 ? "\ue993" : (num < 67 ? "\ue994" : "\ue995"))));
		object tip = Ui.Tip(muted ? "Muted" : $"Volume {num}%", dev, "Scroll to change · click for more");
		_states["volume"] = (!muted && num > 0, muted, glyph, muted ? "Muted" : $"{num}%", tip);
		if (_rings.TryGetValue("volume", out RingButton? value))
		{
			value.SetLevel(muted ? 0.0 : ((double)num / 100.0), muted);
			value.SetGlyph(glyph);
			value.ToolTip = tip;
		}
		StateChanged?.Invoke();
	}

	private async void RefreshBrightness(bool query)
	{
		if (_disposed || !WantsToggle("brightness"))
		{
			return;
		}
		if (query || !Brightness.HasRead)
		{
			await Brightness.ReadAsync();
			if (_disposed)
			{
				return;
			}
		}
		List<Brightness.Monitor> list = Brightness.Cached();
		if (list.Count == 0)
		{
			object fTip = Ui.Tip("Brightness", "External control unavailable", "Click to open Display settings");
			_states["brightness"] = (false, true, "\ue706", "Settings", fTip);
			if (_rings.TryGetValue("brightness", out RingButton? fr))
			{
				fr.SetStandby(on: true);
				fr.ToolTip = fTip;
			}
			StateChanged?.Invoke();
			return;
		}
		int avg = (int)Math.Round(list.Average(m => m.Level));
		string status = (list.Count == 1 ? list[0].Name : $"{list.Count} displays");
		object tip = Ui.Tip($"Brightness {avg}%", status, "Scroll to change · click for sliders");
		_states["brightness"] = (true, false, "\ue706", $"{avg}%", tip);
		if (_rings.TryGetValue("brightness", out RingButton? ring))
		{
			ring.SetLevel(avg / 100.0, muted: false);
			ring.ToolTip = tip;
		}
		StateChanged?.Invoke();
	}

	private void OnAudioDeviceChanged()
	{
		Dispatcher.BeginInvoke(() =>
		{
			if (_disposed)
			{
				return;
			}
			_audio?.Dispose();
			_audio = Audio.Listen(() =>
			{
				Dispatcher.BeginInvoke(new Action(RefreshVolume));
			});
			RefreshVolume();
		});
	}

	private void OnBrightness()
	{
		Dispatcher.BeginInvoke(() => RefreshBrightness(query: false));
	}

	private void OnDisplaySettings(object? sender, EventArgs e)
	{
		Dispatcher.BeginInvoke(() => RefreshBrightness(query: true));
	}

	private void RefreshClipboard()
	{
		if (_disposed)
		{
			return;
		}
		int count = ClipboardHistory.Count;
		string st = (count == 0 ? "Empty" : $"{count} saved");
		object tip = Ui.Tip("Clipboard", count switch
		{
			0 => "Nothing copied yet",
			1 => "1 saved item",
			_ => $"{count} saved items"
		}, "Click to view history");
		_states["clipboard"] = (false, false, "\ue77f", st, tip);
		if (_rings.TryGetValue("clipboard", out RingButton? ring))
		{
			ring.SetAction();
			ring.ToolTip = tip;
		}
		StateChanged?.Invoke();
	}

	private void OnClipboard()
	{
		Dispatcher.BeginInvoke(new Action(RefreshClipboard));
	}

	private void OnRadios()
	{
		Dispatcher.BeginInvoke(new Action(RefreshRadios));
	}

	private void OnNetwork(object? sender, EventArgs e)
	{
		Dispatcher.BeginInvoke(new Action(RefreshRadios));
	}

	private void OnPreference(object? sender, UserPreferenceChangedEventArgs e)
	{
		Dispatcher.BeginInvoke(new Action(RefreshAll));
	}

	private void OnPowerMode(object? sender, PowerModeChangedEventArgs e)
	{
		Dispatcher.BeginInvoke(new Action(RefreshSystemStates));
	}

	private void OnBatterySaver()
	{
		Dispatcher.BeginInvoke(new Action(RefreshSystemStates));
	}

	public void Dispose()
	{
		_disposed = true;
		_hold.Stop();
		Flyout.Forget("toggles");
		Flyout.Forget("toggles_more");
		SystemState.RadiosChanged -= OnRadios;
		ClipboardHistory.Changed -= OnClipboard;
		Brightness.Changed -= OnBrightness;
		NetworkChange.NetworkAddressChanged -= OnNetwork;
		NetworkChange.NetworkAvailabilityChanged -= OnNetwork;
		SystemEvents.UserPreferenceChanged -= OnPreference;
		SystemEvents.DisplaySettingsChanged -= OnDisplaySettings;
		SystemEvents.PowerModeChanged -= OnPowerMode;
		SystemState.BatterySaverChanged -= OnBatterySaver;
		Audio.DefaultDeviceChanged -= OnAudioDeviceChanged;
		_audio?.Dispose();
	}
}
