using System;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Tabby.Dock;

public sealed class EthernetPanel : Flyout
{
	private readonly Border _badge;

	private readonly TextBlock _status;

	private readonly StackPanel _details = new StackPanel();

	public EthernetPanel()
		: base(336.0)
	{
		Card.Padding = new Thickness(12.0, 14.0, 12.0, 8.0);
		StackPanel stackPanel = new StackPanel();
		Grid header;
		(header, _badge, _status) = PanelParts.Header("\ue839", "Ethernet");
		stackPanel.Children.Add(header);
		stackPanel.Children.Add(_details);
		stackPanel.Children.Add(PanelParts.Link("Ethernet settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:network-ethernet");
		}));
		stackPanel.Children.Add(PanelParts.Link("Network & internet settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:network");
		}));
		Card.Child = stackPanel;
		Shown += () =>
		{
			NetworkChange.NetworkAddressChanged += OnNetworkChanged;
			NetworkChange.NetworkAvailabilityChanged += OnNetworkChanged;
		};
		Gone += () =>
		{
			NetworkChange.NetworkAddressChanged -= OnNetworkChanged;
			NetworkChange.NetworkAvailabilityChanged -= OnNetworkChanged;
		};
	}

	protected override void OnOpening()
	{
		Refresh();
	}

	private void OnNetworkChanged(object? sender, EventArgs e)
	{
		Dispatcher.BeginInvoke(new Action(Refresh));
	}

	private async void Refresh()
	{
		SystemState.EthernetInfo info = await Task.Run(SystemState.ReadEthernet);
		if (!IsOpen)
		{
			return;
		}
		PanelParts.PaintBadge(_badge, info.Connected);
		if (_badge.Child is TextBlock glyph)
		{
			glyph.Text = ((!info.HasAdapter || info.Connected) ? "\ue839" : "\ueb55");
		}
		_details.Children.Clear();
		if (!info.HasAdapter)
		{
			_status.Text = "No adapter";
			_details.Children.Add(PanelParts.Note("No physical Ethernet adapter was found on this PC."));
			return;
		}
		if (!info.Connected)
		{
			_status.Text = "Not connected";
			if (!string.IsNullOrWhiteSpace(info.Description))
			{
				_details.Children.Add(PanelParts.Card(InfoRow("Adapter", info.Description)));
			}
			_details.Children.Add(PanelParts.Note("Plug in an Ethernet cable to connect."));
			return;
		}
		string speed = info.SpeedText;
		_status.Text = (string.IsNullOrEmpty(speed) ? "Connected" : ("Connected · " + speed));
		StackPanel rows = new StackPanel
		{
			Margin = new Thickness(8.0, 4.0, 8.0, 4.0)
		};
		if (!string.IsNullOrWhiteSpace(info.AdapterName))
		{
			rows.Children.Add(InfoRow("Connection", info.AdapterName));
		}
		if (!string.IsNullOrWhiteSpace(info.Description))
		{
			rows.Children.Add(InfoRow("Adapter", info.Description));
		}
		if (!string.IsNullOrEmpty(speed))
		{
			rows.Children.Add(InfoRow("Link speed", speed));
		}
		if (!string.IsNullOrWhiteSpace(info.Ipv4))
		{
			rows.Children.Add(InfoRow("IPv4 address", info.Ipv4));
		}
		if (!string.IsNullOrWhiteSpace(info.Gateway))
		{
			rows.Children.Add(InfoRow("Gateway", info.Gateway));
		}
		if (!string.IsNullOrWhiteSpace(info.Mac))
		{
			rows.Children.Add(InfoRow("MAC address", info.Mac));
		}
		_details.Children.Add(PanelParts.Card(rows));
	}

	private static Grid InfoRow(string label, string value)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(4.0, 5.0, 4.0, 5.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		TextBlock left = Ui.Label(label, 12.0, "TextFaint");
		left.Margin = new Thickness(0.0, 0.0, 14.0, 0.0);
		left.VerticalAlignment = VerticalAlignment.Center;
		TextBlock right = Ui.Label(value, 12.5, "Text");
		right.HorizontalAlignment = HorizontalAlignment.Right;
		right.TextTrimming = TextTrimming.CharacterEllipsis;
		right.ToolTip = value;
		Grid.SetColumn(right, 1);
		grid.Children.Add(left);
		grid.Children.Add(right);
		return grid;
	}
}
