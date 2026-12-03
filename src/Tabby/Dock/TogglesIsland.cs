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
	public static readonly ToggleDef[] All = new ToggleDef[11]
	{
		new ToggleDef("wifi", "Wi-Fi", "\ue701", "#4DA3FF", "ms-settings:network-wifi", IsAction: false),
		new ToggleDef("ethernet", "Ethernet", "\ue839", "#38BDF8", "ms-settings:network-ethernet", IsAction: false),
		new ToggleDef("bluetooth", "Bluetooth", "\ue702", "#6E8BFF", "ms-settings:bluetooth", IsAction: false),
		new ToggleDef("volume", "Volume", "\ue767", "#3FD0C9", "ms-settings:sound", IsAction: false),
		new ToggleDef("brightness", "Brightness", "\ue706", "#FBBF24", "ms-settings:display", IsAction: false),
		new ToggleDef("clipboard", "Clipboard", "\ue77f", "#F59E0B", null, IsAction: false),
		new ToggleDef("dark", "Dark mode", "\ue708", "#A78BFA", "ms-settings:colors", IsAction: false),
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
		CornerRadius = new CornerRadius(m.Radius);
		BorderThickness = new Thickness(1.0);
		double left = Math.Max(1.0, (m.Island - m.Ring) / 2.0 + 1.0 - m.Gap / 2.0);
		Padding = new Thickness(left, 0.0, left, 0.0);
		Child = _panel;
		foreach (string toggle in _s.Toggles)
		{
			AddRing(toggle, -1, animate: false);
		}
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
		_audio = Audio.Listen(() =>
		{
			Dispatcher.BeginInvoke(new Action(RefreshVolume));
		});
		Audio.DefaultDeviceChanged += OnAudioDeviceChanged;
		RefreshAll();
		MouseRightButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			ShowMenu(null);
		};
	}

	private RingButton? AddRing(string id, int index, bool animate)
	{
		ToggleDef def = All.FirstOrDefault((ToggleDef d) => d.Id == id);
		if ((object)def == null || _rings.ContainsKey(id))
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
				Activate(def, ring);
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
		if ((id2 == "wifi" || id2 == "bluetooth") ? true : false)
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
			if (_rings.TryGetValue(item3, out RingButton value))
			{
				list3.Add(value);
				continue;
			}
			RingButton ringButton = AddRing(item3, -1, animate: false);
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
					Motion.To(Motion.Fx(ringButton3).Move, TranslateTransform.XProperty, 0.0, 520.0, Motion.Spring, null, value2 - x);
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
		RingButton holding = _holding;
		if (holding != null && !_holdFired)
		{
			holding.HideHold();
		}
		_holding = null;
	}

	private async void HoldComplete()
	{
		_hold.Stop();
		RingButton holding = _holding;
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

	private void ShowMenu(ToggleDef? def)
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
		string text = def?.Id;
		bool flag = ((text == "wifi" || text == "bluetooth") ? true : false);
		if (flag && _rings.TryGetValue(def.Id, out RingButton radio))
		{
			list.Add(new MenuEntry("\ue7e8", radio.On ? ("Turn " + def.Name + " off") : ("Turn " + def.Name + " on"), () =>
			{
				SwitchRadio(radio, !radio.On);
			}));
		}
		if (def?.Id == "ethernet")
		{
			list.Add(new MenuEntry("\ue839", "Ethernet settings", () =>
			{
				SystemState.Open("ms-settings:network-ethernet");
			}));
		}
		if (def?.Id == "brightness")
		{
			list.Add(new MenuEntry("\ue706", "Display settings", () =>
			{
				SystemState.Open("ms-settings:display");
			}));
		}
		if (def?.Id == "clipboard")
		{
			list.Add(new MenuEntry("\ue74d", "Clear clipboard history", () =>
			{
				ClipboardHistory.Clear(keepPinned: true);
			}));
		}
		if (list.Count > 0)
		{
			list.Add(null);
		}
		list.Add(new MenuEntry("\ue771", "Customize toggles", OpenEditor));
		DockWindow.AddCustomize(list, this);
		MenuFlyout.Show(((object)def != null && _rings.TryGetValue(def.Id, out RingButton value)) ? ((FrameworkElement)value) : ((FrameworkElement)this), list, null, null, MenuFlyout.MouseX(this));
	}

	public void OpenEditor()
	{
		Flyout.Toggle("toggles", this, () =>
		{
			TogglesEditor togglesEditor = new TogglesEditor(_s, Sync);
			togglesEditor.Shown += () =>
			{
				Highlight(on: true);
			};
			togglesEditor.Dismissed += () =>
			{
				Highlight(on: false);
			};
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

	private void Activate(ToggleDef def, RingButton ring)
	{
		switch (def.Id)
		{
		case "wifi":
			Flyout.Toggle("wifi", ring, () => new WifiPanel());
			break;
		case "ethernet":
			Flyout.Toggle("ethernet", ring, () => new EthernetPanel());
			break;
		case "bluetooth":
			Flyout.Toggle("bluetooth", ring, () => new BluetoothPanel());
			break;
		case "volume":
			Flyout.Toggle("volume", ring, () => new VolumePanel());
			break;
		case "brightness":
			if (Brightness.HasRead && Brightness.Cached().Count == 0)
			{
				ring.Pulse();
				SystemState.Open("ms-settings:display");
			}
			else
			{
				Flyout.Toggle("brightness", ring, () => new BrightnessPanel());
			}
			break;
		case "clipboard":
			Flyout.Toggle("clipboard", ring, () => new ClipboardPanel());
			break;
		case "dark":
		{
			bool flag = !SystemState.IsDarkMode();
			ring.SetOn(flag, pulse: true);
			SystemState.SetDarkMode(flag);
			break;
		}
		default:
			ring.Pulse();
			QuickActions.Run(def.Id);
			break;
		}
	}

	private void RefreshAll()
	{
		RefreshRadios();
		RefreshVolume();
		RefreshBrightness(query: true);
		RefreshClipboard();
		if (_rings.TryGetValue("dark", out RingButton value))
		{
			bool flag = SystemState.IsDarkMode();
			value.SetOn(flag);
			value.ToolTip = Ui.Tip("Dark mode", flag ? "On · click to switch to light" : "Off · click to switch to dark");
		}
		foreach (RingButton item in _rings.Values.Where((RingButton r) => r.Def.IsAction))
		{
			item.SetAction();
			RingButton ringButton = item;
			string name = item.Def.Name;
			ringButton.ToolTip = Ui.Tip(name, item.Def.Id switch
			{
				"lock" => "Lock this PC", 
				"snip" => "Snip a part of the screen", 
				"files" => "Open File Explorer", 
				_ => "Open Windows Settings", 
			});
		}
	}

	private async void RefreshRadios()
	{
		bool wantRadios = _rings.ContainsKey("wifi") || _rings.ContainsKey("bluetooth");
		bool wantEthernet = _rings.ContainsKey("ethernet");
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
		var (flag, flag2, flag3, text) = tuple;
		if (_rings.TryGetValue("wifi", out RingButton value))
		{
			if (!_switching.Contains("wifi"))
			{
				if (flag == true && !flag2)
				{
					value.SetStandby(on: true);
				}
				else
				{
					value.SetOn(flag == true);
				}
			}
			string text2;
			if (flag.HasValue)
			{
				if (flag == true)
				{
					if (flag2)
					{
						text2 = ((text == null) ? "Connected" : ("Connected to " + text));
					}
					else
					{
						text2 = "On · not connected";
					}
				}
				else
				{
					text2 = "Off";
				}
			}
			else
			{
				text2 = "No Wi-Fi adapter";
			}
			string? hint;
			if (flag.HasValue)
			{
				hint = ((flag == true) ? "Click for networks · hold to turn off" : "Click for networks · hold to turn on");
			}
			else
			{
				hint = null;
			}
			value.ToolTip = Ui.Tip("Wi-Fi", text2, hint);
			value.SetGlyph((flag == true && flag2) ? "\ue701" : "\ueb5e");
		}
		if (eth != null && _rings.TryGetValue("ethernet", out RingButton ethRing))
		{
			ethRing.SetOn(eth.Connected);
			ethRing.SetGlyph(eth.Connected ? "\ue839" : "\ueb55");
			string ethStatus = (eth.Connected ? (string.IsNullOrEmpty(eth.SpeedText) ? "Connected" : ("Connected · " + eth.SpeedText)) : (eth.HasAdapter ? "Not connected" : "No adapter"));
			string? ethHint = (string.IsNullOrWhiteSpace(eth.Description) ? "Click for details" : (eth.Description + "\nClick for details"));
			ethRing.ToolTip = Ui.Tip("Ethernet", ethStatus, ethHint);
		}
		if (_rings.TryGetValue("bluetooth", out RingButton value2))
		{
			if (!_switching.Contains("bluetooth"))
			{
				value2.SetOn(flag3 == true);
			}
			RingButton ringButton2 = value2;
			string text3;
			if (flag3.HasValue)
			{
				text3 = ((flag3 == true) ? "On" : "Off");
			}
			else
			{
				text3 = "Not available";
			}
			RingButton ringButton3 = ringButton2;
			string status2 = text3;
			string? hint2;
			if (flag3.HasValue)
			{
				hint2 = ((flag3 == true) ? "Click for devices · hold to turn off" : "Click for devices · hold to turn on");
			}
			else
			{
				hint2 = null;
			}
			ringButton3.ToolTip = Ui.Tip("Bluetooth", status2, hint2);
		}
	}

	private void RefreshVolume()
	{
		if (!_disposed && _rings.TryGetValue("volume", out RingButton value))
		{
			var (num, flag, status) = Audio.Read();
			value.SetLevel(flag ? 0.0 : ((double)num / 100.0), flag);
			RingButton ringButton = value;
			string glyph;
			if (flag)
			{
				glyph = "\ue74f";
			}
			else if (num != 0)
			{
				if (num < 34)
				{
					glyph = "\ue993";
				}
				else
				{
					glyph = ((num < 67) ? "\ue994" : "\ue995");
				}
			}
			else
			{
				glyph = "\ue992";
			}
			ringButton.SetGlyph(glyph);
			value.ToolTip = Ui.Tip(flag ? "Muted" : $"Volume {num}%", status, "Scroll to change · click for more");
		}
	}

	private async void RefreshBrightness(bool query)
	{
		if (!_disposed && _rings.TryGetValue("brightness", out RingButton ring))
		{
			if (query || !Brightness.HasRead)
			{
				await Brightness.ReadAsync();
				if (_disposed || !_rings.TryGetValue("brightness", out ring))
				{
					return;
				}
			}
			List<Brightness.Monitor> list = Brightness.Cached();
			if (list.Count == 0)
			{
				ring.SetStandby(on: true);
				ring.ToolTip = Ui.Tip("Brightness", "External control unavailable", "Click to open Display settings");
				return;
			}
			int avg = (int)Math.Round(list.Average(m => m.Level));
			ring.SetLevel(avg / 100.0, muted: false);
			string status = (list.Count == 1 ? list[0].Name : $"{list.Count} displays");
			ring.ToolTip = Ui.Tip($"Brightness {avg}%", status, "Scroll to change · click for sliders");
		}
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
		if (!_disposed && _rings.TryGetValue("clipboard", out RingButton ring))
		{
			int count = ClipboardHistory.Count;
			ring.SetAction();
			ring.ToolTip = Ui.Tip("Clipboard", count switch
			{
				0 => "Nothing copied yet",
				1 => "1 saved item",
				_ => $"{count} saved items"
			}, "Click to view history");
		}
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

	public void Dispose()
	{
		_disposed = true;
		_hold.Stop();
		Flyout.Forget("toggles");
		SystemState.RadiosChanged -= OnRadios;
		ClipboardHistory.Changed -= OnClipboard;
		Brightness.Changed -= OnBrightness;
		NetworkChange.NetworkAddressChanged -= OnNetwork;
		NetworkChange.NetworkAvailabilityChanged -= OnNetwork;
		SystemEvents.UserPreferenceChanged -= OnPreference;
		SystemEvents.DisplaySettingsChanged -= OnDisplaySettings;
		Audio.DefaultDeviceChanged -= OnAudioDeviceChanged;
		_audio.Dispose();
	}
}
