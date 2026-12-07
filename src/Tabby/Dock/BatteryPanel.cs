using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public sealed class BatteryPanel : Flyout
{
	private readonly Path _arc;

	private readonly TextBlock _percent;

	private readonly TextBlock _status;

	private readonly TextBlock _time;

	private Border _modes = new Border();

	private readonly Border _saverRow;

	private readonly TextBlock _saverIcon;

	private readonly TextBlock _saverSub;

	private readonly ToggleButton _saverSwitch;

	private bool _syncingSaver;

	private readonly StackPanel _root = new StackPanel();

	private readonly DispatcherTimer _tick = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(10L)
	};

	private const double Ring = 92.0;

	public BatteryPanel()
		: base(320.0)
	{
		Card.Padding = new Thickness(16.0, 16.0, 16.0, 8.0);
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition()
			}
		};
		Grid grid2 = new Grid
		{
			Width = 92.0,
			Height = 92.0
		};
		grid2.Children.Add(new Ellipse
		{
			StrokeThickness = 6.0,
			Stroke = new SolidColorBrush(Color.FromArgb(28, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		});
		_arc = new Path
		{
			StrokeThickness = 6.0,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		};
		grid2.Children.Add(_arc);
		_percent = Ui.Label("", 24.0, "Text", bold: true, display: true);
		_percent.HorizontalAlignment = HorizontalAlignment.Center;
		grid2.Children.Add(_percent);
		grid.Children.Add(grid2);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(18.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(Ui.Label("Battery", 15.0, "Text", bold: true, display: true));
		_status = Ui.Label("", 12.5, "TextDim");
		_status.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
		stackPanel.Children.Add(_status);
		_time = Ui.Label("", 12.0, "TextFaint");
		stackPanel.Children.Add(_time);
		Grid.SetColumn(stackPanel, 1);
		grid.Children.Add(stackPanel);
		_root.Children.Add(grid);
		TextBlock textBlock = Ui.Label("POWER MODE", 11.0, "TextFaint", bold: true);
		textBlock.Margin = new Thickness(2.0, 18.0, 0.0, 8.0);
		_root.Children.Add(textBlock);
		_root.Children.Add(_modes);

		_saverIcon = Ui.Icon("\uebc0", 15.0, "TextDim");
		_saverIcon.HorizontalAlignment = HorizontalAlignment.Left;
		_saverSub = Ui.Label("Extend battery life", 11.5, "TextFaint");
		_saverSwitch = Ui.Switch(on: false, OnBatterySaverToggled);
		AutomationProperties.SetName(_saverSwitch, "Energy saver");

		Grid saverGrid = new Grid();
		saverGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(28.0)
		});
		saverGrid.ColumnDefinitions.Add(new ColumnDefinition());
		saverGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		saverGrid.Children.Add(_saverIcon);
		StackPanel saverText = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		saverText.Children.Add(Ui.Label("Energy saver", 13.0, "Text"));
		saverText.Children.Add(_saverSub);
		Grid.SetColumn(saverText, 1);
		saverGrid.Children.Add(saverText);
		Grid.SetColumn(_saverSwitch, 2);
		saverGrid.Children.Add(_saverSwitch);

		_saverRow = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(12.0, 9.0, 10.0, 9.0),
			Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
			Child = saverGrid
		}.Res(Border.BackgroundProperty, "Field");
		_root.Children.Add(_saverRow);

		_root.Children.Add(PanelParts.Link("Power & battery settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:batterysaver");
		}));
		Card.Child = _root;
		_tick.Tick += (object? _, EventArgs _) =>
		{
			Update();
		};
		Shown += () =>
		{
			_tick.Start();
			SystemState.BatterySaverChanged += OnBatterySaverChanged;
			SystemEvents.PowerModeChanged += OnPowerModeChanged;
		};
		Dismissed += () =>
		{
			_tick.Stop();
			SystemState.BatterySaverChanged -= OnBatterySaverChanged;
			SystemEvents.PowerModeChanged -= OnPowerModeChanged;
		};
	}

	private void OnBatterySaverToggled(bool on)
	{
		if (_syncingSaver)
		{
			return;
		}
		SystemState.SetBatterySaver(on);
		Update();
	}

	private void OnBatterySaverChanged()
	{
		Dispatcher.BeginInvoke(new Action(Update));
	}

	private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
	{
		Dispatcher.BeginInvoke(new Action(Update));
	}

	protected override void OnOpening()
	{
		Update();
		int index = _root.Children.IndexOf(_modes);
		string current = PowerMode.Current();
		Border border = Ui.Segmented(new string[3] { "Silent", "Balanced", "Turbo" }, current, PowerMode.Set);
		_root.Children.RemoveAt(index);
		_root.Children.Insert(index, border);
		_modes = border;
	}

	private void Update()
	{
		var (flag, num, flag2) = SystemState.Battery();
		bool saverOn = flag && SystemState.IsBatterySaverOn();
		bool canToggleSaver = flag;
		_syncingSaver = true;
		_saverSwitch.IsChecked = saverOn;
		_saverSwitch.IsEnabled = canToggleSaver;
		_saverSwitch.Opacity = (canToggleSaver ? 1.0 : 0.45);
		_syncingSaver = false;
		_saverRow.Visibility = (flag ? Visibility.Visible : Visibility.Collapsed);
		_saverSub.Text = (saverOn ? "Reducing power use" : (flag2 ? "Plugged in · can be turned on" : "Extend battery life"));
		if (saverOn)
		{
			_saverIcon.Foreground = new SolidColorBrush(ThemeManager.Hex("#4ADE80"));
		}
		else
		{
			_saverIcon.Res(TextBlock.ForegroundProperty, "TextDim");
		}
		if (!flag)
		{
			_status.Text = "No battery";
			return;
		}
		string hex;
		if (saverOn)
		{
			hex = "#FACC15";
		}
		else if (flag2 || num > 50)
		{
			hex = "#4ADE80";
		}
		else
		{
			hex = ((num > 20) ? "#FACC15" : "#FF6B6B");
		}
		Color color = ThemeManager.Hex(hex);
		_arc.Stroke = new SolidColorBrush(color);
		_arc.Data = Ui.Arc(92.0, 6.0, (double)num / 100.0);
		_percent.Text = num + "%";
		int num2 = SystemState.BatterySecondsLeft();
		TextBlock status = _status;
		string text;
		if (flag2)
		{
			text = ((num >= 100) ? "Fully charged" : "Charging");
		}
		else
		{
			text = (saverOn ? "Energy saver" : "On battery");
		}
		status.Text = text;
		TextBlock time = _time;
		string text2;
		if (flag2)
		{
			text2 = "Plugged in";
		}
		else
		{
			text2 = ((num2 > 0) ? (Duration(num2) + " left") : "Estimating time left…");
		}
		time.Text = text2;
	}

	private static string Duration(int seconds)
	{
		TimeSpan timeSpan = TimeSpan.FromSeconds(seconds);
		if (timeSpan.TotalHours >= 1.0)
		{
			return $"{(int)timeSpan.TotalHours} h {timeSpan.Minutes} min";
		}
		return $"{timeSpan.Minutes} min";
	}
}
