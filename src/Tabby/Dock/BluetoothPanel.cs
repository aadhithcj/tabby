using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class BluetoothPanel : Flyout
{
	private readonly ToggleButton _switch;

	private readonly Border _badge;

	private readonly TextBlock _status;

	private readonly StackPanel _list = new StackPanel();

	private readonly HashSet<string> _busy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private bool? _shownRadio;

	private List<BluetoothBattery.DeviceItem> _shownDevices = new List<BluetoothBattery.DeviceItem>();

	private bool _hasShown;

	private bool _updating;

	public BluetoothPanel()
		: base(356.0)
	{
		Card.Padding = new Thickness(12.0, 14.0, 12.0, 8.0);
		StackPanel stackPanel = new StackPanel();
		_switch = Ui.Switch(on: false, async (bool on) =>
		{
			if (!_updating)
			{
				await QuickActions.SetRadio("bluetooth", on);
				await Load();
			}
		});
		AutomationProperties.SetName(_switch, "Bluetooth");
		Grid element;
		(element, _badge, _status) = PanelParts.Header("\ue702", "Bluetooth", _switch);
		stackPanel.Children.Add(element);
		TextBlock textBlock = Ui.Label("DEVICES", 11.0, "TextFaint", bold: true);
		textBlock.Margin = new Thickness(6.0, 4.0, 0.0, 6.0);
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(Ui.SmoothScroll(new ScrollViewer
		{
			Content = _list,
			MaxHeight = 310.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		}));
		stackPanel.Children.Add(PanelParts.Link("Bluetooth settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:bluetooth");
		}));
		Card.Child = stackPanel;
	}

	protected override void OnOpening()
	{
		if (BluetoothBattery.TryGetCached(out var cached, out var radio))
		{
			Apply(radio, cached, refit: false);
		}
		if (!BluetoothBattery.IsCacheFresh())
		{
			_ = Load();
		}
	}

	private async Task Load()
	{
		var (on, devices) = await BluetoothBattery.RefreshAsync();
		if (!IsOpen)
		{
			return;
		}
		Apply(on, devices, refit: true);
	}

	private void Apply(bool? on, List<BluetoothBattery.DeviceItem> devices, bool refit)
	{
		_updating = true;
		_switch.IsChecked = on == true;
		_switch.IsEnabled = on.HasValue;
		_updating = false;
		PanelParts.PaintBadge(_badge, on == true);
		if (_hasShown && _shownRadio == on && SameDevices(_shownDevices, devices) && _busy.Count == 0)
		{
			return;
		}
		_hasShown = true;
		_shownRadio = on;
		_shownDevices = new List<BluetoothBattery.DeviceItem>(devices);
		_list.Children.Clear();
		if (!on.HasValue)
		{
			_status.Text = "Not available";
			_list.Children.Add(PanelParts.Note("This PC has no Bluetooth."));
			if (refit) Refit();
			return;
		}
		int num = devices.Count(d => d.Connected);
		_status.Text = ((on == false) ? "Off" : (num switch
		{
			1 => "Connected to " + devices.First(d => d.Connected).Name,
			0 => "On · nothing connected",
			_ => $"{num} devices connected",
		}));
		if (devices.Count == 0)
		{
			_list.Children.Add(PanelParts.Note("No paired devices yet."));
			if (refit) Refit();
			return;
		}
		foreach (BluetoothBattery.DeviceItem item in devices)
		{
			_list.Children.Add(DeviceRow(item, on == true));
		}
		if (refit) Refit();
	}

	private static bool SameDevices(List<BluetoothBattery.DeviceItem> a, List<BluetoothBattery.DeviceItem> b)
	{
		if (a.Count != b.Count)
		{
			return false;
		}
		for (int i = 0; i < a.Count; i++)
		{
			if (a[i].Id != b[i].Id || a[i].Name != b[i].Name || a[i].Connected != b[i].Connected || a[i].BatteryPercent != b[i].BatteryPercent)
			{
				return false;
			}
		}
		return true;
	}

	private FrameworkElement DeviceRow(BluetoothBattery.DeviceItem item, bool radioOn)
	{
		bool connected = item.Connected && radioOn;
		bool busy = _busy.Contains(item.Id);

		Grid grid = new Grid
		{
			Margin = new Thickness(8.0, 7.0, 8.0, 7.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(28.0) });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock icon = Ui.Icon(GlyphFor(item.Name), 15.0, connected ? "AccentText" : "TextDim");
		icon.HorizontalAlignment = HorizontalAlignment.Left;
		icon.VerticalAlignment = VerticalAlignment.Center;
		grid.Children.Add(icon);

		StackPanel info = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(2.0, 0.0, 8.0, 0.0)
		};
		TextBlock nameLabel = Ui.Label(item.Name, 12.5, "Text", bold: connected);
		nameLabel.TextTrimming = TextTrimming.CharacterEllipsis;
		info.Children.Add(nameLabel);

		StackPanel subRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(0.0, 1.0, 0.0, 0.0)
		};
		string subText = busy
			? (connected ? "Disconnecting…" : "Connecting…")
			: (connected ? "Connected" : "Paired");
		TextBlock subLabel = Ui.Label(subText, 11.5, connected ? "AccentText" : "TextFaint");
		subRow.Children.Add(subLabel);

		if (connected && item.BatteryPercent.HasValue)
		{
			int pct = item.BatteryPercent.Value;
			string hex = ((pct <= 20) ? "#FF6B6B" : ((pct <= 50) ? "#FACC15" : "#4ADE80"));
			SolidColorBrush batBrush = new SolidColorBrush(ThemeManager.Hex(hex));
			batBrush.Freeze();

			TextBlock dot = Ui.Label(" · ", 11.5, "TextFaint");
			subRow.Children.Add(dot);

			TextBlock batIcon = new TextBlock
			{
				Text = "\ue83f",
				FontFamily = Ui.Icons,
				FontSize = 11.0,
				Foreground = batBrush,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(1.0, 0.0, 3.0, 0.0)
			};
			subRow.Children.Add(batIcon);

			TextBlock batText = Ui.Label(pct + "%", 11.5, "TextDim", bold: true);
			batText.Foreground = batBrush;
			subRow.Children.Add(batText);
		}
		info.Children.Add(subRow);
		Grid.SetColumn(info, 1);
		grid.Children.Add(info);

		Border action = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(9.0, 4.0, 9.0, 4.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = Ui.Label(busy ? "…" : (connected ? "Disconnect" : "Connect"), 11.0, connected ? "TextDim" : "AccentText", bold: true),
			IsEnabled = radioOn && !busy
		};
		if (connected)
		{
			action.Res(Border.BackgroundProperty, "Row").Res(Border.BorderBrushProperty, "IslandEdge");
		}
		else
		{
			action.Res(Border.BackgroundProperty, "AccentSoft").Res(Border.BorderBrushProperty, "Accent");
		}
		action.Press(async () =>
		{
			if (!_busy.Add(item.Id))
			{
				return;
			}
			_hasShown = false;
			Apply(radioOn, _shownDevices, refit: false);
			bool ok = connected
				? await BluetoothBattery.TryDisconnectAsync(item)
				: await BluetoothBattery.TryConnectAsync(item);
			_busy.Remove(item.Id);
			_hasShown = false;
			if (!ok)
			{
				Dismiss();
				SystemState.Open("ms-settings:bluetooth");
				return;
			}
			if (IsOpen)
			{
				await Load();
			}
		}, 1.03, 0.95, action);
		Grid.SetColumn(action, 2);
		grid.Children.Add(action);

		Border card = new Border
		{
			CornerRadius = new CornerRadius(11.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
			Child = grid
		};
		if (connected)
		{
			card.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		}
		else
		{
			card.Background = Brushes.Transparent;
			card.BorderBrush = Brushes.Transparent;
		}
		return card;
	}

	private static string GlyphFor(string name)
	{
		string text = name.ToLowerInvariant();
		if (text.Contains("bud") || text.Contains("pod") || text.Contains("head") || text.Contains("ear") || text.Contains("wh-") || text.Contains("wf-") || text.Contains("soundcore") || text.Contains("space one") || text.Contains("anc"))
		{
			return "\ue7f6";
		}
		if (text.Contains("keyboard") || text.Contains("keys"))
		{
			return "\ue765";
		}
		if (text.Contains("mouse") || text.Contains("mx "))
		{
			return "\ue962";
		}
		if (text.Contains("phone") || text.Contains("iphone") || text.Contains("galaxy") || text.Contains("pixel"))
		{
			return "\ue8ea";
		}
		if (text.Contains("speaker") || text.Contains("soundbar") || text.Contains("jbl"))
		{
			return "\ue7f5";
		}
		if (text.Contains("controller") || text.Contains("xbox") || text.Contains("dualsense"))
		{
			return "\ue7fc";
		}
		return "\ue772";
	}
}
