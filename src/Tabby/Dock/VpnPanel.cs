using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class VpnPanel : Flyout
{
	private readonly Border _badge;

	private readonly TextBlock _status;

	private readonly StackPanel _list = new StackPanel();

	private readonly HashSet<string> _busy = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	public VpnPanel()
		: base(336.0)
	{
		Card.Padding = new Thickness(12.0, 14.0, 12.0, 8.0);
		StackPanel root = new StackPanel();
		Grid header;
		(header, _badge, _status) = PanelParts.Header("\ue705", "VPN");
		root.Children.Add(header);
		TextBlock sec = Ui.Label("PROFILES", 11.0, "TextFaint", bold: true);
		sec.Margin = new Thickness(6.0, 2.0, 0.0, 6.0);
		root.Children.Add(sec);
		root.Children.Add(Ui.SmoothScroll(new ScrollViewer
		{
			Content = _list,
			MaxHeight = 280.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		}));
		root.Children.Add(PanelParts.Link("VPN settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:network-vpn");
		}));
		Card.Child = root;
	}

	protected override void OnOpening()
	{
		_status.Text = "Checking connections…";
		_ = Load();
	}

	private async Task Load()
	{
		List<SystemState.VpnInfo> list = await SystemState.ReadVpnsAsync();
		if (!IsOpen)
		{
			return;
		}
		_list.Children.Clear();
		int connCount = list.Count(v => v.Connected);
		PanelParts.PaintBadge(_badge, connCount > 0);
		_status.Text = (connCount > 0
			? $"Connected to {list.First(v => v.Connected).Name}"
			: (list.Count == 0 ? "No VPN profiles configured" : "Disconnected"));
		if (list.Count == 0)
		{
			_list.Children.Add(PanelParts.Note("No Windows VPN profiles found. Add one in VPN settings."));
			Refit();
			return;
		}
		foreach (SystemState.VpnInfo v in list)
		{
			SystemState.VpnInfo item = v;
			bool busy = _busy.Contains(item.Name);

			Grid grid = new Grid
			{
				Margin = new Thickness(8.0, 7.0, 8.0, 7.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26.0) });
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			TextBlock icon = Ui.Icon("\ue705", 14.0, item.Connected ? "AccentText" : "TextDim");
			icon.VerticalAlignment = VerticalAlignment.Center;
			icon.HorizontalAlignment = HorizontalAlignment.Left;
			grid.Children.Add(icon);

			StackPanel stack = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(2.0, 0.0, 8.0, 0.0)
			};
			TextBlock nameLbl = Ui.Label(item.Name, 12.5, "Text", bold: item.Connected);
			nameLbl.TextTrimming = TextTrimming.CharacterEllipsis;
			stack.Children.Add(nameLbl);
			stack.Children.Add(Ui.Label(busy ? (item.Connected ? "Disconnecting…" : "Connecting…") : (item.Connected ? "Connected" : "Ready"), 11.5, item.Connected ? "AccentText" : "TextFaint"));
			Grid.SetColumn(stack, 1);
			grid.Children.Add(stack);

			Border btn = new Border
			{
				CornerRadius = new CornerRadius(8.0),
				BorderThickness = new Thickness(1.0),
				Padding = new Thickness(9.0, 4.0, 9.0, 4.0),
				VerticalAlignment = VerticalAlignment.Center,
				Child = Ui.Label(busy ? "…" : (item.Connected ? "Disconnect" : "Connect"), 11.0, item.Connected ? "TextDim" : "AccentText", bold: true),
				IsEnabled = !busy
			};
			if (item.Connected)
			{
				btn.Res(Border.BackgroundProperty, "Row").Res(Border.BorderBrushProperty, "IslandEdge");
			}
			else
			{
				btn.Res(Border.BackgroundProperty, "AccentSoft").Res(Border.BorderBrushProperty, "Accent");
			}
			btn.Press(async () =>
			{
				if (!_busy.Add(item.Name))
				{
					return;
				}
				await Load();
				bool ok = item.CanRasDial && await SystemState.ToggleVpnAsync(item.Name, !item.Connected);
				_busy.Remove(item.Name);
				if (!ok)
				{
					Dismiss();
					SystemState.Open("ms-settings:network-vpn");
					return;
				}
				if (IsOpen)
				{
					await Load();
				}
			}, 1.03, 0.95, btn);
			Grid.SetColumn(btn, 2);
			grid.Children.Add(btn);

			Border card = new Border
			{
				CornerRadius = new CornerRadius(11.0),
				BorderThickness = new Thickness(1.0),
				Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
				Child = grid
			};
			if (item.Connected)
			{
				card.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "Accent");
			}
			else
			{
				card.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
			}
			_list.Children.Add(card);
		}
		Refit();
	}
}
