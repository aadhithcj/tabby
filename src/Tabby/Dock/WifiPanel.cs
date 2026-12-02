using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Windows.Devices.WiFi;
using Windows.Networking.Connectivity;
using Windows.Security.Credentials;

namespace Tabby.Dock;

public sealed class WifiPanel : Flyout
{
	private readonly ToggleButton _switch;

	private readonly Border _badge;

	private readonly TextBlock _status;

	private readonly StackPanel _current = new StackPanel();

	private readonly StackPanel _list = new StackPanel();

	private readonly TextBlock _scanGlyph;

	private readonly RotateTransform _spin = new RotateTransform();

	private bool _updating;

	private bool _busy;

	private WiFiAdapter? _adapter;

	private string? _expanded;

	public WifiPanel()
		: base(344.0)
	{
		Card.Padding = new Thickness(12.0, 14.0, 12.0, 8.0);
		StackPanel stackPanel = new StackPanel();
		_switch = Ui.Switch(on: false, async (bool on) =>
		{
			if (!_updating)
			{
				await QuickActions.SetRadio("wifi", on);
				await Load(on);
			}
		});
		AutomationProperties.SetName(_switch, "Wi-Fi");
		Grid element;
		(element, _badge, _status) = PanelParts.Header("\ue701", "Wi-Fi", _switch);
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(_current);
		Grid grid = new Grid
		{
			Margin = new Thickness(6.0, 8.0, 4.0, 6.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock element2 = Ui.Label("NEARBY", 11.0, "TextFaint", bold: true);
		grid.Children.Add(element2);
		_scanGlyph = Ui.Icon("\ue72c", 11.0, "TextFaint");
		_scanGlyph.RenderTransform = _spin;
		_scanGlyph.RenderTransformOrigin = new Point(0.5, 0.5);
		Border border = new Border
		{
			Width = 26.0,
			Height = 22.0,
			CornerRadius = new CornerRadius(7.0),
			Child = _scanGlyph,
			ToolTip = Ui.Tip("Scan again")
		};
		border.Press(() =>
		{
			Load(scan: true);
		}, 1.1, 0.9, border);
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		stackPanel.Children.Add(grid);
		stackPanel.Children.Add(new ScrollViewer
		{
			Content = _list,
			MaxHeight = 300.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		});
		stackPanel.Children.Add(PanelParts.Link("Network & internet settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:network-wifi");
		}));
		Card.Child = stackPanel;
	}

	protected override void OnOpening()
	{
		Load(scan: true);
	}

	private async Task Load(bool scan)
	{
		(bool?, bool, bool?, string) tuple = await SystemState.ReadRadiosAsync();
		bool? item = tuple.Item1;
		bool item2 = tuple.Item2;
		string name = tuple.Item4;
		_updating = true;
		_switch.IsChecked = item == true;
		_switch.IsEnabled = item.HasValue;
		_updating = false;
		PanelParts.PaintBadge(_badge, item == true);
		TextBlock status = _status;
		string text;
		if (item.HasValue)
		{
			if (item == false)
			{
				text = "Off";
			}
			else
			{
				text = (item2 ? ("Connected" + ((name == null) ? "" : (" · " + name))) : "Not connected");
			}
		}
		else
		{
			text = "No Wi-Fi adapter";
		}
		status.Text = text;
		RenderCurrent(((item == true) & item2) ? name : null);
		if (item != true)
		{
			_list.Children.Clear();
			_list.Children.Add(PanelParts.Note((!item.HasValue) ? "This PC has no Wi-Fi." : "Turn on Wi-Fi to see networks."));
			return;
		}
		DockSettings settings = DockWindow.Current?.Settings;
		if (settings != null && !settings.WifiScan)
		{
			_list.Children.Clear();
			_list.Children.Add(PanelParts.Note("Windows asks for location access before apps can list nearby networks."));
			_list.Children.Add(Pill("Show nearby networks", () =>
			{
				settings.WifiScan = true;
				settings.Save();
				Load(scan: true);
			}, accent: true));
			UIElementCollection children = _list.Children;
			((FrameworkElement)children[children.Count - 1]).Margin = new Thickness(10.0, 0.0, 10.0, 8.0);
			UIElementCollection children2 = _list.Children;
			((FrameworkElement)children2[children2.Count - 1]).HorizontalAlignment = HorizontalAlignment.Left;
			return;
		}
		try
		{
			if ((object)_adapter == null)
			{
				if (await WiFiAdapter.RequestAccessAsync() != WiFiAccessStatus.Allowed)
				{
					ShowBlocked();
					return;
				}
				_adapter = (await WiFiAdapter.FindAllAdaptersAsync()).FirstOrDefault();
				if ((object)_adapter == null)
				{
					ShowBlocked();
					return;
				}
			}
			RenderNetworks(name);
			if (scan && !_busy)
			{
				_busy = true;
				Spin(on: true);
				await _adapter.ScanAsync();
				RenderNetworks(name);
			}
		}
		catch (Exception)
		{
			if (_list.Children.Count == 0)
			{
				ShowBlocked();
			}
		}
		finally
		{
			_busy = false;
			Spin(on: false);
		}
	}

	private void ShowBlocked()
	{
		_list.Children.Clear();
		_list.Children.Add(PanelParts.Note("Windows didn't let Tabby scan for networks. Allow location access for desktop apps in Privacy settings to see nearby networks."));
	}

	private void Spin(bool on)
	{
		if (on)
		{
			_spin.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(0.0, 360.0, TimeSpan.FromMilliseconds(900L))
			{
				RepeatBehavior = RepeatBehavior.Forever
			});
		}
		else
		{
			_spin.BeginAnimation(RotateTransform.AngleProperty, null);
		}
	}

	private void RenderCurrent(string? name)
	{
		_current.Children.Clear();
		if (name != null)
		{
			Grid grid = new Grid
			{
				Margin = new Thickness(8.0, 6.0, 6.0, 6.0)
			};
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(30.0)
			});
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			TextBlock textBlock = Ui.Icon("\ue701", 16.0, "AccentText");
			textBlock.HorizontalAlignment = HorizontalAlignment.Left;
			grid.Children.Add(textBlock);
			StackPanel stackPanel = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			stackPanel.Children.Add(Ui.Label(name, 13.5, "Text", bold: true));
			NetworkConnectivityLevel? networkConnectivityLevel = NetworkInformation.GetInternetConnectionProfile()?.GetNetworkConnectivityLevel();
			stackPanel.Children.Add(Ui.Label((networkConnectivityLevel == NetworkConnectivityLevel.InternetAccess) ? "Connected · Internet" : "Connected · No internet", 11.5, "TextFaint"));
			Grid.SetColumn(stackPanel, 1);
			grid.Children.Add(stackPanel);
			Border element = Pill("Disconnect", () =>
			{
				_adapter?.Disconnect();
				Load(scan: false);
			});
			Grid.SetColumn(element, 2);
			grid.Children.Add(element);
			_current.Children.Add(PanelParts.Card(grid));
		}
	}

	private void RenderNetworks(string? connectedName)
	{
		if ((object)_adapter == null)
		{
			return;
		}
		List<WiFiAvailableNetwork> list = (from n in _adapter.NetworkReport.AvailableNetworks
			where !string.IsNullOrWhiteSpace(n.Ssid) && n.Ssid != connectedName
			group n by n.Ssid into g
			select g.OrderByDescending((WiFiAvailableNetwork n) => n.SignalBars).First() into n
			orderby n.SignalBars descending, n.Ssid
			select n).Take(8).ToList();
		_list.Children.Clear();
		if (list.Count == 0)
		{
			_list.Children.Add(PanelParts.Note(_busy ? "Looking for networks…" : "No other networks found."));
			return;
		}
		foreach (WiFiAvailableNetwork item in list)
		{
			_list.Children.Add(NetworkRow(item));
		}
	}

	private FrameworkElement NetworkRow(WiFiAvailableNetwork n)
	{
		NetworkAuthenticationType networkAuthenticationType = n.SecuritySettings.NetworkAuthenticationType;
		bool flag = ((networkAuthenticationType == NetworkAuthenticationType.None || networkAuthenticationType == NetworkAuthenticationType.Open80211) ? true : false);
		bool flag2 = !flag;
		StackPanel host = new StackPanel();
		Grid grid = new Grid
		{
			Margin = new Thickness(10.0, 8.0, 10.0, 8.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(30.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock textBlock = Ui.Icon(PanelParts.Bars(n.SignalBars), 15.0, "TextDim");
		textBlock.HorizontalAlignment = HorizontalAlignment.Left;
		grid.Children.Add(textBlock);
		TextBlock element = Ui.Label(n.Ssid);
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		TextBlock status = Ui.Label(flag2 ? "" : "Open", 11.5, "TextFaint");
		if (flag2)
		{
			status.Gray();
			status.FontFamily = Ui.Icons;
			status.Text = "\ue72e";
			status.FontSize = 11.0;
		}
		Grid.SetColumn(status, 2);
		grid.Children.Add(status);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Child = grid
		};
		border.Press(() =>
		{
			Connect(n, host, status, null);
		}, 1.0, 0.98, border);
		host.Children.Add(border);
		if (_expanded == n.Ssid)
		{
			host.Children.Add(PasswordBox(n, host, status));
		}
		return host;
	}

	private async void Connect(WiFiAvailableNetwork n, StackPanel host, TextBlock status, string? password)
	{
		if ((object)_adapter == null)
		{
			return;
		}
		TextOptions.SetTextRenderingMode(status, TextRenderingMode.Auto);
		status.FontWeight = Ui.Regular;
		status.FontFamily = Ui.Body;
		status.FontSize = Ui.T(11.5);
		status.Text = "Connecting…";
		try
		{
			WiFiConnectionResult wiFiConnectionResult = ((password != null) ? (await _adapter.ConnectAsync(n, WiFiReconnectionKind.Automatic, new PasswordCredential
			{
				Password = password
			})) : (await _adapter.ConnectAsync(n, WiFiReconnectionKind.Automatic)));
			WiFiConnectionResult wiFiConnectionResult2 = wiFiConnectionResult;
			if (wiFiConnectionResult2.ConnectionStatus == WiFiConnectionStatus.Success)
			{
				_expanded = null;
				await Load(scan: false);
				return;
			}
			WiFiConnectionStatus connectionStatus = wiFiConnectionResult2.ConnectionStatus;
			bool flag = ((connectionStatus == WiFiConnectionStatus.UnspecifiedFailure || connectionStatus == WiFiConnectionStatus.InvalidCredential) ? true : false);
			bool flag2 = flag;
			if (flag2)
			{
				NetworkAuthenticationType networkAuthenticationType = n.SecuritySettings.NetworkAuthenticationType;
				bool flag3 = ((networkAuthenticationType == NetworkAuthenticationType.None || networkAuthenticationType == NetworkAuthenticationType.Open80211) ? true : false);
				flag2 = !flag3;
			}
			if (flag2)
			{
				status.Text = ((password == null) ? "" : "Wrong password");
				_expanded = n.Ssid;
				if (host.Children.Count == 1)
				{
					host.Children.Add(PasswordBox(n, host, status));
				}
			}
			else
			{
				status.Text = "Couldn't connect";
			}
		}
		catch (Exception)
		{
			status.Text = "Couldn't connect";
		}
	}

	private FrameworkElement PasswordBox(WiFiAvailableNetwork n, StackPanel host, TextBlock status)
	{
		PasswordBox box = new PasswordBox
		{
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			FontSize = Ui.T(13.0),
			VerticalAlignment = VerticalAlignment.Center,
			CaretBrush = Brushes.White
		};
		box.SetResourceReference(Control.ForegroundProperty, "Text");
		TextBlock hint = Ui.Label("Password", 13.0, "TextFaint");
		hint.IsHitTestVisible = false;
		box.PasswordChanged += (object _, RoutedEventArgs _) =>
		{
			hint.Visibility = ((box.Password.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		};
		Grid grid = new Grid();
		grid.Children.Add(hint);
		grid.Children.Add(box);
		Border element = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(12.0, 0.0, 8.0, 0.0),
			Height = 36.0,
			BorderThickness = new Thickness(1.0),
			Child = grid
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "Accent");
		Grid grid2 = new Grid
		{
			Margin = new Thickness(10.0, 0.0, 10.0, 8.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition(),
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			},
			Children = { (UIElement)element }
		};
		box.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				Go();
				e.Handled = true;
			}
		};
		Border border = Pill("Connect", Go, accent: true);
		border.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		Grid.SetColumn(border, 1);
		grid2.Children.Add(border);
		Motion.To(grid2, UIElement.OpacityProperty, 1.0, 180.0, Motion.Out, null, 0.0);
		Dispatcher.BeginInvoke(DispatcherPriority.Input, (Func<bool>)(() => box.Focus()));
		return grid2;
		void Go()
		{
			if (box.Password.Length > 0)
			{
				Connect(n, host, status, box.Password);
			}
		}
	}

	private static Border Pill(string text, Action click, bool accent = false)
	{
		TextBlock textBlock = Ui.Label(text, 12.0, accent ? "Text" : "TextDim", accent);
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		Border border = new Border
		{
			Height = 32.0,
			CornerRadius = new CornerRadius(9.0),
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			Child = textBlock,
			BorderThickness = new Thickness(1.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		if (accent)
		{
			border.Res(Border.BackgroundProperty, "Accent");
		}
		else
		{
			border.Res(Border.BorderBrushProperty, "IslandEdge");
		}
		return border.Press(click, 1.04, 0.94, accent ? null : border);
	}
}
