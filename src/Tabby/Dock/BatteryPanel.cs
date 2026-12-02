using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class BatteryPanel : Flyout
{
	private readonly Path _arc;

	private readonly TextBlock _percent;

	private readonly TextBlock _status;

	private readonly TextBlock _time;

	private Border _modes = new Border();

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
		};
		Dismissed += () =>
		{
			_tick.Stop();
		};
	}

	protected override void OnOpening()
	{
		Update();
		int index = _root.Children.IndexOf(_modes);
		string current = PowerMode.Current();
		Border border = Ui.Segmented(new string[3] { "Efficiency", "Balanced", "Performance" }, current, PowerMode.Set);
		_root.Children.RemoveAt(index);
		_root.Children.Insert(index, border);
		_modes = border;
	}

	private void Update()
	{
		var (flag, num, flag2) = SystemState.Battery();
		if (!flag)
		{
			_status.Text = "No battery";
			return;
		}
		string hex;
		if (flag2 || num > 50)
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
			text = "On battery";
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
