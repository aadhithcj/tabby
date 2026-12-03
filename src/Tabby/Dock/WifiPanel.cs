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

	private static readonly object CacheGate = new object();

	private static WiFiAdapter? _cachedAdapter;

	private static bool _hasCache;

	private static bool? _cachedWifiOn;

	private static bool _cachedConnected;

	private static bool _cachedInternet;

	private static string? _cachedName;

	private static List<WiFiAvailableNetwork> _cachedNetworks = new List<WiFiAvailableNetwork>();

	private static DateTime _lastScanUtc = DateTime.MinValue;

	private bool _updating;

	private bool _busy;

	private WiFiAdapter? _adapter;

	private string? _expanded;

	private bool _hasShown;

	private bool? _shownWifiOn;

	private bool _shownConnected;

	private bool _shownInternet;

	private string? _shownName;

	private string _shownNetworkSig = "";

	private string? _shownExpanded;

	private bool _shownBlocked;

	private bool _shownOptOut;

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
				await Load(on, forceRefit: true);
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
			_ = Load(scan: true, forceRefit: true);
		}, 1.1, 0.9, border);
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		stackPanel.Children.Add(grid);
		stackPanel.Children.Add(Ui.SmoothScroll(new ScrollViewer
		{
			Content = _list,
			MaxHeight = 300.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		}));
		stackPanel.Children.Add(PanelParts.Link("Network & internet settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:network-wifi");
		}));
		Card.Child = stackPanel;
	}

	public static void Warm(bool scanEnabled = true)
	{
		_ = WarmAsync(scanEnabled);
	}

	private static async Task WarmAsync(bool scanEnabled)
	{
		try
		{
			(bool? wifiOn, bool connected, bool? _, string name) = await SystemState.ReadRadiosAsync();
			bool internet = false;
			if (wifiOn == true && connected)
			{
				internet = NetworkInformation.GetInternetConnectionProfile()?.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
			}
			List<WiFiAvailableNetwork> networks = new List<WiFiAvailableNetwork>();
			WiFiAdapter? adapter = _cachedAdapter;
			if (scanEnabled && wifiOn == true)
			{
				try
				{
					if (await WiFiAdapter.RequestAccessAsync() == WiFiAccessStatus.Allowed)
					{
						adapter ??= (await WiFiAdapter.FindAllAdaptersAsync()).FirstOrDefault();
						if ((object)adapter != null)
						{
							networks = SnapshotNetworks(adapter, name);
							if (networks.Count == 0)
							{
								await adapter.ScanAsync();
								networks = SnapshotNetworks(adapter, name);
							}
						}
					}
				}
				catch
				{
				}
			}
			lock (CacheGate)
			{
				_cachedAdapter = adapter;
				_cachedWifiOn = wifiOn;
				_cachedConnected = connected;
				_cachedInternet = internet;
				_cachedName = name;
				_cachedNetworks = networks;
				_hasCache = true;
				_lastScanUtc = DateTime.UtcNow;
			}
		}
		catch
		{
		}
	}

	private static List<WiFiAvailableNetwork> SnapshotNetworks(WiFiAdapter adapter, string? connectedName)
	{
		return (from n in adapter.NetworkReport.AvailableNetworks
			where !string.IsNullOrWhiteSpace(n.Ssid) && n.Ssid != connectedName
			group n by n.Ssid into g
			select g.OrderByDescending((WiFiAvailableNetwork n) => n.SignalBars).First() into n
			orderby n.SignalBars descending, n.Ssid
			select n).Take(8).ToList();
	}

	private static string BuildSignature(List<WiFiAvailableNetwork> networks)
	{
		if (networks.Count == 0)
		{
			return "";
		}
		return string.Join("|", networks.Select((WiFiAvailableNetwork n) => $"{n.Ssid}:{(int)n.SignalBars}:{(int)n.SecuritySettings.NetworkAuthenticationType}"));
	}

	protected override void OnOpening()
	{
		bool hasCache;
		bool? wifiOn;
		bool connected;
		bool internet;
		string? name;
		List<WiFiAvailableNetwork> networks;
		DateTime lastScanUtc;
		WiFiAdapter? adapter;
		lock (CacheGate)
		{
			hasCache = _hasCache;
			wifiOn = _cachedWifiOn;
			connected = _cachedConnected;
			internet = _cachedInternet;
			name = _cachedName;
			networks = new List<WiFiAvailableNetwork>(_cachedNetworks);
			lastScanUtc = _lastScanUtc;
			adapter = _cachedAdapter;
		}
		if ((object)_adapter == null && (object)adapter != null)
		{
			_adapter = adapter;
		}
		if (hasCache)
		{
			bool optOut = wifiOn == true && DockWindow.Current?.Settings is { WifiScan: false };
			ApplyView(wifiOn, connected, internet, name, networks, blocked: false, optOut: optOut, refit: false);
		}
		bool stale = !hasCache || (DateTime.UtcNow - lastScanUtc).TotalSeconds > 12.0;
		_ = Load(scan: stale, forceRefit: !hasCache);
	}

	private async Task Load(bool scan, bool forceRefit = false)
	{
		(bool? item, bool item2, bool? _, string name) = await SystemState.ReadRadiosAsync();
		if (!IsOpen)
		{
			return;
		}
		bool internet = item == true && item2 && NetworkInformation.GetInternetConnectionProfile()?.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
		if (item != true)
		{
			UpdateCache(item, item2, internet, name, new List<WiFiAvailableNetwork>(), updateScanTime: false);
			ApplyView(item, item2, internet, name, new List<WiFiAvailableNetwork>(), blocked: false, optOut: false, refit: true);
			return;
		}
		DockSettings? settings = DockWindow.Current?.Settings;
		if (settings != null && !settings.WifiScan)
		{
			UpdateCache(item, item2, internet, name, new List<WiFiAvailableNetwork>(), updateScanTime: false);
			ApplyView(item, item2, internet, name, new List<WiFiAvailableNetwork>(), blocked: false, optOut: true, refit: true);
			return;
		}
		try
		{
			if ((object)_adapter == null)
			{
				if (await WiFiAdapter.RequestAccessAsync() != WiFiAccessStatus.Allowed)
				{
					if (IsOpen)
					{
						ApplyView(item, item2, internet, name, new List<WiFiAvailableNetwork>(), blocked: true, optOut: false, refit: true);
					}
					return;
				}
				_adapter = (await WiFiAdapter.FindAllAdaptersAsync()).FirstOrDefault();
				if ((object)_adapter == null)
				{
					if (IsOpen)
					{
						ApplyView(item, item2, internet, name, new List<WiFiAvailableNetwork>(), blocked: true, optOut: false, refit: true);
					}
					return;
				}
			}
			List<WiFiAvailableNetwork> networks = SnapshotNetworks(_adapter, name);
			UpdateCache(item, item2, internet, name, networks, updateScanTime: false);
			if (IsOpen)
			{
				ApplyView(item, item2, internet, name, networks, blocked: false, optOut: false, refit: forceRefit || _hasShown);
			}
			if (scan && !_busy)
			{
				_busy = true;
				Spin(on: true);
				await _adapter.ScanAsync();
				if (!IsOpen)
				{
					return;
				}
				List<WiFiAvailableNetwork> fresh = SnapshotNetworks(_adapter, name);
				UpdateCache(item, item2, internet, name, fresh, updateScanTime: true);
				ApplyView(item, item2, internet, name, fresh, blocked: false, optOut: false, refit: true);
			}
		}
		catch (Exception)
		{
			if (IsOpen && _list.Children.Count == 0)
			{
				ApplyView(item, item2, internet, name, new List<WiFiAvailableNetwork>(), blocked: true, optOut: false, refit: true);
			}
		}
		finally
		{
			_busy = false;
			Spin(on: false);
		}
	}

	private void UpdateCache(bool? wifiOn, bool connected, bool internet, string? name, List<WiFiAvailableNetwork> networks, bool updateScanTime)
	{
		lock (CacheGate)
		{
			_cachedAdapter = _adapter ?? _cachedAdapter;
			_cachedWifiOn = wifiOn;
			_cachedConnected = connected;
			_cachedInternet = internet;
			_cachedName = name;
			_cachedNetworks = networks;
			_hasCache = true;
			if (updateScanTime)
			{
				_lastScanUtc = DateTime.UtcNow;
			}
		}
	}

	private void ApplyView(bool? wifiOn, bool connected, bool internet, string? name, List<WiFiAvailableNetwork> networks, bool blocked, bool optOut, bool refit)
	{
		_updating = true;
		_switch.IsChecked = wifiOn == true;
		_switch.IsEnabled = wifiOn.HasValue;
		_updating = false;
		PanelParts.PaintBadge(_badge, wifiOn == true);
		string text;
		if (wifiOn.HasValue)
		{
			if (wifiOn == false)
			{
				text = "Off";
			}
			else
			{
				text = (connected ? ("Connected" + ((name == null) ? "" : (" · " + name))) : "Not connected");
			}
		}
		else
		{
			text = "No Wi-Fi adapter";
		}
		_status.Text = text;
		string sig = BuildSignature(networks);
		if (_hasShown && _shownWifiOn == wifiOn && _shownConnected == connected && _shownInternet == internet && _shownName == name && _shownNetworkSig == sig && _shownExpanded == _expanded && _shownBlocked == blocked && _shownOptOut == optOut)
		{
			return;
		}
		bool currentChanged = !_hasShown || _shownWifiOn != wifiOn || _shownConnected != connected || _shownInternet != internet || _shownName != name;
		_hasShown = true;
		_shownWifiOn = wifiOn;
		_shownConnected = connected;
		_shownInternet = internet;
		_shownName = name;
		_shownNetworkSig = sig;
		_shownExpanded = _expanded;
		_shownBlocked = blocked;
		_shownOptOut = optOut;
		if (currentChanged)
		{
			RenderCurrent(((wifiOn == true) && connected) ? name : null, internet);
		}
		_list.Children.Clear();
		if (wifiOn != true)
		{
			_list.Children.Add(PanelParts.Note((!wifiOn.HasValue) ? "This PC has no Wi-Fi." : "Turn on Wi-Fi to see networks."));
		}
		else if (optOut)
		{
			DockSettings? settings = DockWindow.Current?.Settings;
			_list.Children.Add(PanelParts.Note("Windows asks for location access before apps can list nearby networks."));
			Border allowBtn = Pill("Show nearby networks", () =>
			{
				if (settings != null)
				{
					settings.WifiScan = true;
					settings.Save();
				}
				_ = Load(scan: true, forceRefit: true);
			}, accent: true);
			allowBtn.Margin = new Thickness(10.0, 0.0, 10.0, 8.0);
			allowBtn.HorizontalAlignment = HorizontalAlignment.Left;
			_list.Children.Add(allowBtn);
		}
		else if (blocked)
		{
			_list.Children.Add(PanelParts.Note("Windows didn't let Tabby scan for networks. Allow location access for desktop apps in Privacy settings to see nearby networks."));
		}
		else if (networks.Count == 0)
		{
			_list.Children.Add(PanelParts.Note(_busy ? "Looking for networks…" : "No other networks found."));
		}
		else
		{
			foreach (WiFiAvailableNetwork item in networks)
			{
				_list.Children.Add(NetworkRow(item));
			}
		}
		if (refit)
		{
			Refit();
		}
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

	private void RenderCurrent(string? name, bool internet)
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
			stackPanel.Children.Add(Ui.Label(internet ? "Connected · Internet" : "Connected · No internet", 11.5, "TextFaint"));
			Grid.SetColumn(stackPanel, 1);
			grid.Children.Add(stackPanel);
			Border element = Pill("Disconnect", () =>
			{
				_adapter?.Disconnect();
				_ = Load(scan: false, forceRefit: true);
			});
			Grid.SetColumn(element, 2);
			grid.Children.Add(element);
			_current.Children.Add(PanelParts.Card(grid));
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
				await Load(scan: false, forceRefit: true);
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
					Refit();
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
