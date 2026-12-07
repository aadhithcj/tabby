using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public sealed class BatteryIsland : IslandButton, IDisposable
{
	private readonly Path _arc;

	private readonly TextBlock _percent;

	private readonly Glyph _bolt;

	private readonly double _ring;

	private readonly DispatcherTimer _tick = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(30L)
	};

	protected override MenuEntry? SettingsEntry => IslandButton.WindowsPage("\ue83f", "Battery settings", "ms-settings:batterysaver");

	public BatteryIsland(Metrics m)
		: base(m)
	{
		_ring = m.Island - 12.0;
		Width = m.Island + 4.0;
		Grid grid = new Grid
		{
			Width = _ring,
			Height = _ring,
			IsHitTestVisible = false
		};
		grid.Children.Add(new Ellipse
		{
			StrokeThickness = Ui.Stroke(2.6),
			Stroke = new SolidColorBrush(Color.FromArgb(30, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		});
		_arc = new Path
		{
			StrokeThickness = Ui.Stroke(2.6),
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		};
		grid.Children.Add(_arc);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_bolt = Ui.Glyph("\ue945", m.Font - 3.5);
		_percent = Ui.DockLabel("", m.Font - 3.0, "Text", bold: true, display: true);
		_percent.HorizontalAlignment = HorizontalAlignment.Center;
		stackPanel.Children.Add(_bolt);
		stackPanel.Children.Add(_percent);
		grid.Children.Add(stackPanel);
		Body.Children.Add(grid);
		_tick.Tick += (object? _, EventArgs _) =>
		{
			Update();
		};
		_tick.Start();
		SystemState.BatterySaverChanged += OnBatterySaverChanged;
		SystemEvents.PowerModeChanged += OnPowerModeChanged;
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

	protected override void OnClick()
	{
		Flyout.Toggle("battery", this, () => new BatteryPanel());
	}

	private void Update()
	{
		var (flag, num, flag2) = SystemState.Battery();
		if (flag)
		{
			bool saverOn = SystemState.IsBatterySaverOn();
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
			_arc.Data = Ui.Arc(_ring, Ui.Stroke(2.6), (double)num / 100.0);
			_percent.Text = num.ToString(CultureInfo.CurrentCulture);
			if (flag2)
			{
				_bolt.Text = "\ue945";
				_bolt.Visibility = Visibility.Visible;
				_bolt.Fill = new SolidColorBrush(color);
			}
			else if (saverOn)
			{
				_bolt.Text = "\uebc0";
				_bolt.Visibility = Visibility.Visible;
				_bolt.Fill = new SolidColorBrush(color);
			}
			else
			{
				_bolt.Visibility = Visibility.Collapsed;
			}
			ToolTip = Ui.Tip($"Battery {num}%", flag2 ? (saverOn ? "Charging · Energy saver on" : "Charging") : (saverOn ? "On battery · Energy saver on" : "On battery"), "Click for details");
		}
	}

	public void Dispose()
	{
		_tick.Stop();
		SystemState.BatterySaverChanged -= OnBatterySaverChanged;
		SystemEvents.PowerModeChanged -= OnPowerModeChanged;
	}
}
