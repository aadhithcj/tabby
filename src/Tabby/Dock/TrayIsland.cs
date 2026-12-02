using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class TrayIsland : IslandButton, IDisposable
{
	private readonly Metrics _m;

	private readonly Glyph _chevron;

	private readonly StackPanel _row = new StackPanel
	{
		Orientation = Orientation.Horizontal,
		HorizontalAlignment = HorizontalAlignment.Center,
		VerticalAlignment = VerticalAlignment.Center
	};

	private readonly StackPanel _pins = new StackPanel
	{
		Orientation = Orientation.Horizontal,
		VerticalAlignment = VerticalAlignment.Center
	};

	private readonly Dictionary<string, (Border Cell, Image Image)> _cells = new Dictionary<string, (Border, Image)>();

	private bool _doubleClicked;

	protected override MenuEntry? SettingsEntry => IslandButton.WindowsPage("\ue713", "Tray icon settings", "ms-settings:taskbar");

	public TrayIsland(Metrics m)
		: base(m)
	{
		_m = m;
		_chevron = Ui.Glyph("\ue70e", Math.Round(m.Icon * 0.56), "TextDim");
		_chevron.VerticalAlignment = VerticalAlignment.Center;
		Motion.Fx(_chevron);
		_row.Children.Add(_pins);
		_row.Children.Add(_chevron);
		Body.Children.Add(_row);
		ToolTipService.SetInitialShowDelay(this, 700);
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.To(Motion.Fx(_chevron).Move, TranslateTransform.YProperty, -2.0, 420.0, Motion.Spring);
			_chevron.Res(Glyph.FillProperty, "Text");
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.To(Motion.Fx(_chevron).Move, TranslateTransform.YProperty, 0.0, 420.0, Motion.Spring);
			_chevron.Res(Glyph.FillProperty, "TextDim");
		};
		TrayHost.Changed += Update;
		TrayApps.Changed += Update;
		Update();
	}

	private void Update()
	{
		int count = TrayHost.Icons.Count;
		ToolTip = Ui.Tip("Tray", count switch
		{
			1 => "1 app in the background", 
			0 => "No background apps", 
			_ => $"{count} apps in the background", 
		});
		Pins();
	}

	private void Pins()
	{
		List<TrayIcon> icons = TrayApps.DockIcons();
		foreach (string item2 in _cells.Keys.Where((string k) => icons.All((TrayIcon i) => i.Key != k)).ToList())
		{
			_pins.Children.Remove(_cells[item2].Cell);
			_cells.Remove(item2);
		}
		for (int num = 0; num < icons.Count; num++)
		{
			TrayIcon trayIcon = icons[num];
			if (!_cells.TryGetValue(trayIcon.Key, out (Border, Image) value))
			{
				value = (_cells[trayIcon.Key] = Cell(trayIcon.Key));
				if (IsLoaded && Motion.On)
				{
					ScaleTransform item = Motion.Fx(value.Item1).Scale;
					Motion.To(item, ScaleTransform.ScaleXProperty, 1.0, 560.0, Motion.Bouncy, null, 0.3);
					Motion.To(item, ScaleTransform.ScaleYProperty, 1.0, 560.0, Motion.Bouncy, null, 0.3);
				}
			}
			if (_pins.Children.IndexOf(value.Item1) != num)
			{
				_pins.Children.Remove(value.Item1);
				_pins.Children.Insert(Math.Min(num, _pins.Children.Count), value.Item1);
			}
			if (value.Item2.Source != trayIcon.Image)
			{
				value.Item2.Source = trayIcon.Image;
			}
			if (value.Item1.Tag as string != trayIcon.Tip)
			{
				value.Item1.Tag = trayIcon.Tip;
				value.Item1.ToolTip = TrayApps.Tip(trayIcon);
			}
		}
		bool flag = icons.Count > 0;
		Width = (flag ? double.NaN : Math.Round(_m.Island * 0.8));
		_row.Margin = (flag ? new Thickness(Math.Round(_m.Island * 0.12), 0.0, Math.Round(_m.Island * 0.22), 0.0) : new Thickness(0.0));
		_chevron.Margin = (flag ? new Thickness(Math.Round(_m.Island * 0.06), 0.0, 0.0, 0.0) : new Thickness(0.0));
	}

	private (Border Cell, Image Image) Cell(string key)
	{
		double num = Math.Round(_m.Island * 0.78);
		double num2 = Math.Max(16.0, Math.Round(_m.Icon * 0.7));
		Image image = new Image
		{
			Width = num2,
			Height = num2,
			IsHitTestVisible = false,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		Border cell = new Border
		{
			Width = num,
			Height = num,
			CornerRadius = new CornerRadius(Math.Max(4.0, _m.Radius - 3.0)),
			Child = image,
			VerticalAlignment = VerticalAlignment.Center
		};
		ToolTipService.SetInitialShowDelay(cell, 500);
		cell.Press(() =>
		{
			if (_doubleClicked)
			{
				_doubleClicked = false;
			}
			else
			{
				TrayIcon trayIcon = Icon();
				if ((object)trayIcon != null)
				{
					TrayApps.Send(trayIcon, TrayHost.Press.Left, DockWindow.Of(this));
				}
			}
		}, 1.1, 0.86, cell, () =>
		{
			TrayIcon trayIcon = Icon();
			if ((object)trayIcon != null)
			{
				Menu(trayIcon, cell);
			}
		});
		cell.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ClickCount == 2)
			{
				TrayIcon trayIcon = Icon();
				if ((object)trayIcon != null)
				{
					_doubleClicked = true;
					TrayApps.Send(trayIcon, TrayHost.Press.Double, DockWindow.Of(this));
				}
			}
		};
		cell.MouseEnter += (object _, MouseEventArgs _) =>
		{
			TrayIcon trayIcon = Icon();
			if ((object)trayIcon != null)
			{
				TrayApps.Send(trayIcon, TrayHost.Press.Hover, DockWindow.Of(this));
			}
		};
		Access.Name(cell, () =>
		{
			TrayIcon trayIcon = Icon();
			return ((object)trayIcon == null) ? "Tray app" : TrayApps.Of(trayIcon).Name;
		});
		return (Cell: cell, Image: image);
		TrayIcon? Icon()
		{
			return TrayHost.Icons.FirstOrDefault((TrayIcon i) => i.Key == key);
		}
	}

	private void Menu(TrayIcon icon, Border cell)
	{
		TrayApps.Owner owner = TrayApps.Of(icon);
		DockWindow dock = DockWindow.Of(this);
		MenuEntry[] array = new MenuEntry[5]
		{
			new MenuEntry("\ue8a7", "Open", () =>
			{
				TrayApps.Send(icon, TrayHost.Press.Left, dock);
			}),
			new MenuEntry("\ue712", owner.Name + "'s menu", () =>
			{
				Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
				{
					TrayApps.Send(icon, TrayHost.Press.Right, dock);
				}));
			}),
			null,
			null,
			null
		};
		string exe = owner.Exe;
		array[2] = ((exe != null) ? new MenuEntry("\ue838", "Show in folder", () =>
		{
			SystemState.ShowInFolder(exe);
		}) : null);
		array[4] = new MenuEntry("\ue77a", "Back into the tray", () =>
		{
			TrayApps.SetOnDock(icon, on: false);
		});
		MenuFlyout.Show(cell, new _003C_003Ez__ReadOnlyArray<MenuEntry>(array), owner.Name, icon.Image, MenuFlyout.MouseX(cell));
	}

	protected override void OnClick()
	{
		Flyout.Toggle("tray", this, () => new TrayPanel());
	}

	public void Dispose()
	{
		TrayHost.Changed -= Update;
		TrayApps.Changed -= Update;
	}
}
