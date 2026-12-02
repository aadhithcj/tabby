using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace Tabby.Dock;

public sealed class BluetoothPanel : Flyout
{
	private readonly ToggleButton _switch;

	private readonly Border _badge;

	private readonly TextBlock _status;

	private readonly StackPanel _list = new StackPanel();

	private bool _updating;

	public BluetoothPanel()
		: base(344.0)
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
		stackPanel.Children.Add(new ScrollViewer
		{
			Content = _list,
			MaxHeight = 300.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		});
		stackPanel.Children.Add(PanelParts.Link("Add a device", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:bluetooth");
		}));
		Card.Child = stackPanel;
	}

	protected override void OnOpening()
	{
		Load();
	}

	private async Task Load()
	{
		bool? on = (await SystemState.ReadRadiosAsync()).Item3;
		_updating = true;
		_switch.IsChecked = on == true;
		_switch.IsEnabled = on.HasValue;
		_updating = false;
		PanelParts.PaintBadge(_badge, on == true);
		_list.Children.Clear();
		if (!on.HasValue)
		{
			_status.Text = "Not available";
			_list.Children.Add(PanelParts.Note("This PC has no Bluetooth."));
			return;
		}
		List<(string Name, bool Connected)> devices = new List<(string, bool)>();
		try
		{
			string[] props = new string[1] { "System.Devices.Aep.IsConnected" };
			string[] array = new string[2]
			{
				BluetoothDevice.GetDeviceSelectorFromPairingState(pairingState: true),
				BluetoothLEDevice.GetDeviceSelectorFromPairingState(pairingState: true)
			};
			for (int i = 0; i < array.Length; i++)
			{
				foreach (DeviceInformation d in await DeviceInformation.FindAllAsync(array[i], props, DeviceInformationKind.AssociationEndpoint))
				{
					if (!string.IsNullOrWhiteSpace(d.Name) && !devices.Any(((string Name, bool Connected) x) => x.Name == d.Name))
					{
						bool item = d.Properties.TryGetValue("System.Devices.Aep.IsConnected", out var value) && value is bool && (bool)value;
						devices.Add((d.Name, item));
					}
				}
			}
		}
		catch (Exception)
		{
		}
		int num = Enumerable.Count(devices, ((string Name, bool Connected) tuple2) => tuple2.Connected);
		_status.Text = ((on == false) ? "Off" : (num switch
		{
			1 => "Connected to " + devices.First(((string Name, bool Connected) tuple2) => tuple2.Connected).Name, 
			0 => "On · nothing connected", 
			_ => $"{num} devices connected", 
		}));
		if (devices.Count == 0)
		{
			_list.Children.Add(PanelParts.Note("No paired devices yet."));
			return;
		}
		foreach (var (name, flag) in from tuple2 in devices
			orderby tuple2.Connected descending, tuple2.Name
			select tuple2)
		{
			_list.Children.Add(DeviceRow(name, flag && on == true));
		}
	}

	private static FrameworkElement DeviceRow(string name, bool connected)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(10.0, 8.0, 10.0, 8.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(30.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		TextBlock textBlock = Ui.Icon(GlyphFor(name), 15.0, connected ? "AccentText" : "TextDim");
		textBlock.HorizontalAlignment = HorizontalAlignment.Left;
		grid.Children.Add(textBlock);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(Ui.Label(name));
		stackPanel.Children.Add(Ui.Label(connected ? "Connected" : "Paired", 11.5, connected ? "AccentText" : "TextFaint"));
		Grid.SetColumn(stackPanel, 1);
		grid.Children.Add(stackPanel);
		return new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Child = grid
		};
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
