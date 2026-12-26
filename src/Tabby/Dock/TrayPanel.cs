using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class TrayPanel : Flyout
{
	private const double TileSize = 44.0;

	private const double IconSize = 16.0;

	private readonly WrapPanel _grid = new WrapPanel
	{
		Width = 240.0
	};

	private readonly TextBlock _count = Ui.Label("", 12.0, "TextFaint");

	private readonly StackPanel _empty = new StackPanel
	{
		Margin = new Thickness(4.0, 8.0, 4.0, 10.0)
	};

	private readonly TextBlock _emptyText = Ui.Label("Nothing in the tray", 13.0, "TextDim");

	private readonly WrapPanel _hiddenGrid = new WrapPanel
	{
		Width = 240.0,
		Opacity = 0.5,
		Visibility = Visibility.Collapsed
	};

	private readonly Border _hiddenRow = new Border
	{
		CornerRadius = new CornerRadius(9.0),
		Padding = new Thickness(8.0, 5.0, 8.0, 5.0),
		Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
		HorizontalAlignment = HorizontalAlignment.Left
	};

	private readonly TextBlock _hiddenText = Ui.Label("", 12.0, "TextDim");

	private readonly TextBlock _hiddenChevron = Ui.Icon("\ue70d", 9.0, "TextDim");

	private bool _showHidden;

	private readonly Dictionary<string, (Border Tile, Image Image)> _tiles = new Dictionary<string, (Border, Image)>();

	private bool _doubleClicked;

	private int _kbIndex = -1;

	private readonly List<string> _visibleKeys = new List<string>();

	private uint _menuPid;

	private long _menuAt;

	private DispatcherTimer? _watch;

	public TrayPanel()
		: base(276.0)
	{
		StackPanel stackPanel = new StackPanel();
		Grid grid = new Grid
		{
			Margin = new Thickness(4.0, 0.0, 4.0, 8.0)
		};
		grid.Children.Add(Ui.Label("Tray", 15.0, "Text", bold: true, display: true));
		_count.HorizontalAlignment = HorizontalAlignment.Right;
		grid.Children.Add(_count);
		stackPanel.Children.Add(grid);
		_empty.Children.Add(_emptyText);
		TextBlock textBlock = Ui.Label("Apps that run in the background show their icons here.", 11.5, "TextFaint");
		textBlock.TextWrapping = TextWrapping.Wrap;
		textBlock.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
		_empty.Children.Add(textBlock);
		stackPanel.Children.Add(_empty);
		stackPanel.Children.Add(_grid);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		_hiddenText.VerticalAlignment = (_hiddenChevron.VerticalAlignment = VerticalAlignment.Center);
		_hiddenChevron.Margin = new Thickness(7.0, 1.0, 0.0, 0.0);
		stackPanel2.Children.Add(Ui.Icon("\ued1a", 12.0, "TextDim"));
		((TextBlock)stackPanel2.Children[0]).Margin = new Thickness(0.0, 0.0, 7.0, 0.0);
		((TextBlock)stackPanel2.Children[0]).VerticalAlignment = VerticalAlignment.Center;
		stackPanel2.Children.Add(_hiddenText);
		stackPanel2.Children.Add(_hiddenChevron);
		_hiddenRow.Child = stackPanel2;
		_hiddenRow.Press(() =>
		{
			_showHidden = !_showHidden;
			Sync();
			if (_showHidden && Motion.On)
			{
				Motion.To(_hiddenGrid, UIElement.OpacityProperty, 0.5, 200.0, Motion.Out, null, 0.0);
			}
		}, 1.02, 0.96, _hiddenRow);
		Access.Name(_hiddenRow, () => _hiddenText.Text + (_showHidden ? ", shown" : ", folded"));
		stackPanel.Children.Add(_hiddenRow);
		stackPanel.Children.Add(_hiddenGrid);
		TextBlock textBlock2 = Ui.Label("Right-click an icon for more · Shift for the app's own menu", 11.0, "TextFaint");
		textBlock2.TextWrapping = TextWrapping.Wrap;
		textBlock2.Margin = new Thickness(4.0, 8.0, 0.0, 0.0);
		stackPanel.Children.Add(textBlock2);
		Card.Child = stackPanel;
		PreviewKeyDown += OnKey;
		TrayHost.Changed += Sync;
		TrayApps.Changed += Sync;
		Gone += () =>
		{
			DockWindow current = DockWindow.Current;
			if (current != null)
			{
				DockWindow dock = Dock;
				if (dock != null && !dock.IsMain)
				{
					TrayHost.SetBounds(current.Placed);
				}
			}
		};
		Closed += (object? _, EventArgs _) =>
		{
			TrayHost.Changed -= Sync;
			TrayApps.Changed -= Sync;
		};
		Dismissed += PanelMenu.Close;
		Sync(force: true);
	}

	public void FocusFirst()
	{
		Sync(force: true);
		if (_visibleKeys.Count > 0)
		{
			SelectKeyIndex(0);
		}
		else
		{
			_kbIndex = -1;
		}
	}

	private void OnKey(object sender, KeyEventArgs e)
	{
		if (PanelMenu.IsOpen || _visibleKeys.Count == 0)
		{
			return;
		}
		int idx = _kbIndex < 0 ? 0 : _kbIndex;
		int step = e.Key switch
		{
			Key.Left => -1,
			Key.Right => 1,
			Key.Up => -5,
			Key.Down => 5,
			_ => 0
		};
		if (step != 0)
		{
			e.Handled = true;
			SelectKeyIndex(Math.Clamp(idx + step, 0, _visibleKeys.Count - 1));
			return;
		}
		if (_kbIndex < 0 || _kbIndex >= _visibleKeys.Count)
		{
			return;
		}
		TrayIcon? icon = Find(_visibleKeys[_kbIndex]);
		if ((object)icon == null)
		{
			return;
		}
		if (e.Key == Key.Return || e.Key == Key.Space)
		{
			e.Handled = true;
			SendHere(icon, TrayHost.Press.Left);
		}
		else if (e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)))
		{
			e.Handled = true;
			if (_tiles.TryGetValue(icon.Key, out var pair))
			{
				ShowMenu(icon, pair.Tile);
			}
		}
	}

	private void SelectKeyIndex(int idx)
	{
		_kbIndex = idx;
		for (int i = 0; i < _visibleKeys.Count; i++)
		{
			if (_tiles.TryGetValue(_visibleKeys[i], out var pair))
			{
				bool active = i == _kbIndex;
				pair.Tile.BorderThickness = new Thickness(active ? 1.5 : 0.0);
				if (active)
				{
					pair.Tile.Res(Border.BorderBrushProperty, "Accent");
					pair.Tile.Res(Border.BackgroundProperty, "AccentSoft");
				}
				else
				{
					pair.Tile.BorderBrush = Brushes.Transparent;
					pair.Tile.Background = Brushes.Transparent;
				}
			}
		}
	}

	protected override void OnOpening()
	{
		_kbIndex = -1;
		Sync(force: true);
		foreach (var value in _tiles.Values)
		{
			ScaleTransform item = Motion.Fx(value.Tile).Scale;
			Motion.To(item, ScaleTransform.ScaleXProperty, 1.0, 560.0, Motion.Bouncy, null, 0.6);
			Motion.To(item, ScaleTransform.ScaleYProperty, 1.0, 560.0, Motion.Bouncy, null, 0.6);
		}
	}

	private void HoldFor(TrayIcon icon)
	{
		Win32.GetWindowThreadProcessId(icon.Window, out _menuPid);
		_menuAt = Environment.TickCount64;
		if (KeepOpen == null)
		{
			KeepOpen = () => _menuPid != 0;
		}
		if (_watch == null)
		{
			_watch = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(120L)
			};
			_watch.Tick += (object? _, EventArgs _) =>
			{
				Watch();
			};
		}
		_watch.Start();
	}

	private void Watch()
	{
		nint foregroundWindow = Win32.GetForegroundWindow();
		nint handle = new WindowInteropHelper(this).Handle;
		Win32.GetWindowThreadProcessId(foregroundWindow, out var pid);
		bool flag = Environment.TickCount64 - _menuAt < 600;
		if (!IsOpen)
		{
			Release();
		}
		else if (foregroundWindow == handle)
		{
			if (!flag)
			{
				Release();
			}
		}
		else if (!((pid == _menuPid) | flag))
		{
			Release();
			Dismiss();
		}
	}

	private void Release()
	{
		_menuPid = 0u;
		_watch?.Stop();
	}

	private static TrayIcon? Find(string key)
	{
		return TrayHost.Icons.FirstOrDefault((TrayIcon i) => i.Key == key);
	}

	private void Sync()
	{
		Sync(force: false);
	}

	private void Sync(bool force)
	{
		if (!force && !IsOpen && _tiles.Count > 0)
		{
			return;
		}
		IReadOnlyList<TrayIcon> icons = TrayHost.Icons;
		List<TrayIcon> list = icons.Where((TrayIcon i) => !TrayApps.OnDock(i) && !TrayApps.Hidden(i)).ToList();
		List<TrayIcon> list2 = icons.Where(TrayApps.Hidden).ToList();
		_visibleKeys.Clear();
		foreach (TrayIcon i in list)
		{
			_visibleKeys.Add(i.Key);
		}
		if (_showHidden)
		{
			foreach (TrayIcon i in list2)
			{
				_visibleKeys.Add(i.Key);
			}
		}
		if (_kbIndex >= _visibleKeys.Count)
		{
			_kbIndex = _visibleKeys.Count - 1;
		}
		int num = Enumerable.Count(icons, TrayApps.OnDock);
		HashSet<string> keep = (from i in list.Concat(list2)
			select i.Key).ToHashSet();
		foreach (string item in _tiles.Keys.Where((string k) => !keep.Contains(k)).ToList())
		{
			var (tile, _) = _tiles[item];
			_tiles.Remove(item);
			tile.IsHitTestVisible = false;
			Motion.Scale(tile, 0.5, 200.0, Motion.Out);
			Motion.Fade(tile, 0.0, 180.0, () =>
			{
				(tile.Parent as Panel)?.Children.Remove(tile);
			});
		}
		Place(list, _grid);
		Place(list2, _hiddenGrid);
		_grid.Visibility = ((list.Count == 0) ? Visibility.Collapsed : Visibility.Visible);
		_empty.Visibility = ((list.Count != 0) ? Visibility.Collapsed : Visibility.Visible);
		TextBlock emptyText = _emptyText;
		string text;
		if (icons.Count != 0)
		{
			text = ((num > 0 && list2.Count == 0) ? "All on the dock" : "Nothing else in the tray");
		}
		else
		{
			text = "Nothing in the tray";
		}
		emptyText.Text = text;
		TextBlock count = _count;
		string? text2;
		if (list.Count != 0)
		{
			text2 = ((list.Count == 1) ? "1 app" : $"{list.Count} apps");
		}
		else
		{
			text2 = "";
		}
		count.Text = text2 + ((num > 0) ? (((list.Count > 0) ? " · " : "") + $"{num} on the dock") : "");
		_hiddenRow.Visibility = ((list2.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
		_hiddenText.Text = ((list2.Count == 1) ? "1 hidden" : $"{list2.Count} hidden");
		_hiddenChevron.Text = (_showHidden ? "\ue70e" : "\ue70d");
		_hiddenGrid.Visibility = ((!_showHidden || list2.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
	}

	private void Place(List<TrayIcon> icons, WrapPanel panel)
	{
		int num = 0;
		foreach (TrayIcon icon in icons)
		{
			if (!_tiles.TryGetValue(icon.Key, out (Border, Image) value))
			{
				value = (_tiles[icon.Key] = Make(icon.Key));
				panel.Children.Insert(Math.Min(num, panel.Children.Count), value.Item1);
				if (IsOpen)
				{
					ScaleTransform item = Motion.Fx(value.Item1).Scale;
					Motion.To(item, ScaleTransform.ScaleXProperty, 1.0, 560.0, Motion.Bouncy, null, 0.4);
					Motion.To(item, ScaleTransform.ScaleYProperty, 1.0, 560.0, Motion.Bouncy, null, 0.4);
				}
			}
			else if (value.Item1.Parent != panel || panel.Children.IndexOf(value.Item1) != num)
			{
				(value.Item1.Parent as Panel)?.Children.Remove(value.Item1);
				panel.Children.Insert(Math.Min(num, panel.Children.Count), value.Item1);
			}
			if (value.Item2.Source != icon.Image)
			{
				value.Item2.Source = icon.Image;
			}
			if (value.Item1.Tag as string != icon.Tip)
			{
				value.Item1.Tag = icon.Tip;
				value.Item1.ToolTip = TrayApps.Tip(icon);
			}
			num++;
		}
	}

	private (Border Tile, Image Image) Make(string key)
	{
		Image image = new Image
		{
			Width = 16.0,
			Height = 16.0,
			IsHitTestVisible = false
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		Border tile = new Border
		{
			Width = 44.0,
			Height = 44.0,
			Margin = new Thickness(2.0),
			CornerRadius = new CornerRadius(12.0),
			Child = image
		};
		ToolTipService.SetInitialShowDelay(tile, 500);
		tile.Press(() =>
		{
			if (_doubleClicked)
			{
				_doubleClicked = false;
			}
			else
			{
				TrayIcon trayIcon = Find(key);
				if ((object)trayIcon != null)
				{
					SendHere(trayIcon, TrayHost.Press.Left);
				}
			}
		}, 1.08, 0.88, tile, () =>
		{
			TrayIcon trayIcon = Find(key);
			if ((object)trayIcon != null)
			{
				if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
				{
					AppMenu(trayIcon);
				}
				else
				{
					ShowMenu(trayIcon, tile);
				}
			}
		});
		tile.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ClickCount == 2)
			{
				TrayIcon trayIcon = Find(key);
				if ((object)trayIcon != null)
				{
					_doubleClicked = true;
					SendHere(trayIcon, TrayHost.Press.Double);
				}
			}
		};
		tile.MouseEnter += (object _, MouseEventArgs _) =>
		{
			TrayIcon trayIcon = Find(key);
			if ((object)trayIcon != null)
			{
				SendHere(trayIcon, TrayHost.Press.Hover);
			}
		};
		return (Tile: tile, Image: image);
	}

	private void AppMenu(TrayIcon icon)
	{
		HoldFor(icon);
		SendHere(icon, TrayHost.Press.Right);
	}

	private void ShowMenu(TrayIcon icon, Border tile)
	{
		TrayApps.Owner owner = TrayApps.Of(icon);
		string name = owner.Name;
		_ = owner.Exe;
		int pid = owner.Pid;
		int pid2 = pid;
		string text = name;
		string text2 = icon.Tip.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).FirstOrDefault();
		PanelMenu.Show(tile, new _003C_003Ez__ReadOnlyArray<PanelMenu.Entry>(new PanelMenu.Entry[3]
		{
			new PanelMenu.Entry("\ue8a7", "Open", () =>
			{
				SendHere(icon, TrayHost.Press.Left);
			}),
			new PanelMenu.Entry("\ue712", text + "'s menu", () =>
			{
				AppMenu(icon);
			}, "Shift"),
			owner.Shell ? null : new PanelMenu.Entry("\ue711", "End task", () =>
			{
				TrayApps.End(pid2);
			}, null, "Press again to end " + text, Danger: true)
		}), PanelMenu.Header(icon.Image, text, (text2 != null && text2 != text) ? text2 : null), null, above: true);
	}

	private void SendHere(TrayIcon icon, TrayHost.Press press)
	{
		if (press == TrayHost.Press.Left || press == TrayHost.Press.Double)
		{
			Dismiss(instant: true, handBack: false);
		}
		TrayApps.Send(icon, press, Dock);
	}
}
