using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Tabby.Dock;

public sealed class FocusPanel : Flyout
{
	private readonly Path _arc;

	private readonly TextBlock _time;

	private readonly TextBlock _phase;

	private readonly TextBlock _today;

	private readonly StackPanel _task = new StackPanel();

	private readonly StackPanel _buttons = new StackPanel
	{
		Orientation = Orientation.Horizontal,
		HorizontalAlignment = HorizontalAlignment.Center
	};

	private readonly StackPanel _lengths = new StackPanel();

	private const double RingSize = 176.0;

	private const double RingStroke = 7.0;

	public FocusPanel()
		: base(330.0)
	{
		Card.Padding = new Thickness(18.0, 16.0, 18.0, 16.0);
		StackPanel stackPanel = new StackPanel();
		Grid grid = new Grid
		{
			Margin = new Thickness(2.0, 0.0, 0.0, 6.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(Ui.Label("Focus", 15.0, "Text", bold: true, display: true));
		_today = Ui.Label("", 12.0, "TextFaint");
		_today.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(_today, 1);
		grid.Children.Add(_today);
		stackPanel.Children.Add(grid);
		Grid grid2 = new Grid
		{
			Width = 176.0,
			Height = 176.0,
			Margin = new Thickness(0.0, 6.0, 0.0, 12.0),
			HorizontalAlignment = HorizontalAlignment.Center
		};
		grid2.Children.Add(new Ellipse
		{
			StrokeThickness = 7.0
		}.Res(Shape.StrokeProperty, "Field"));
		_arc = new Path
		{
			StrokeThickness = 7.0,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		};
		grid2.Children.Add(_arc);
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		_time = WidgetParts.Center(Ui.Label("", 40.0, "Text", bold: true, display: true));
		_phase = WidgetParts.Center(Ui.Label("", 12.5, "TextDim"));
		stackPanel2.Children.Add(_time);
		stackPanel2.Children.Add(_phase);
		grid2.Children.Add(stackPanel2);
		stackPanel.Children.Add(grid2);
		_task.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
		stackPanel.Children.Add(_task);
		stackPanel.Children.Add(_buttons);
		_lengths.Margin = new Thickness(0.0, 14.0, 0.0, 0.0);
		stackPanel.Children.Add(_lengths);
		Card.Child = stackPanel;
		Shown += () =>
		{
			FocusTimer.Changed += Render;
			FocusTimer.Tick += Tick;
		};
		Gone += () =>
		{
			FocusTimer.Changed -= Render;
			FocusTimer.Tick -= Tick;
		};
	}

	protected override void OnOpening()
	{
		Render();
	}

	private void Tick()
	{
		_time.Text = FocusTimer.Format(FocusTimer.Left);
		_arc.Data = (FocusTimer.Active ? Ui.Arc(176.0, 7.0, Math.Max(0.003, FocusTimer.Progress)) : null);
	}

	private void Render()
	{
		bool active = FocusTimer.Active;
		bool flag = FocusTimer.Phase == "break";
		int doneToday = FocusTimer.DoneToday;
		_today.Text = doneToday switch
		{
			1 => "1 done today", 
			0 => "", 
			_ => $"{doneToday} done today", 
		};
		_arc.Stroke = new SolidColorBrush(flag ? ThemeManager.Hex("#4ADE80") : Ui.AccentColor);
		TextBlock phase = _phase;
		string text;
		if (active)
		{
			if (FocusTimer.Paused)
			{
				text = "Paused";
			}
			else
			{
				text = (flag ? "Break" : "Focusing");
			}
		}
		else
		{
			text = $"{FocusTimer.Minutes} min focus";
		}
		phase.Text = text;
		Tick();
		_task.Children.Clear();
		if (FocusTimer.Task.Length > 0)
		{
			DockPanel dockPanel = new DockPanel
			{
				HorizontalAlignment = HorizontalAlignment.Center
			};
			Border border = new Border
			{
				Width = 22.0,
				Height = 22.0,
				CornerRadius = new CornerRadius(11.0),
				Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
				Child = Ui.Icon("\ue711", 8.0, "TextDim"),
				ToolTip = Ui.Tip("No task")
			};
			border.Press(() =>
			{
				FocusTimer.SetTask("");
			}, 1.1, 0.88, border);
			DockPanel.SetDock(border, System.Windows.Controls.Dock.Right);
			dockPanel.Children.Add(border);
			TextBlock textBlock = Ui.Label(FocusTimer.Task, 13.0, "Text", bold: true);
			textBlock.MaxWidth = 250.0;
			dockPanel.Children.Add(textBlock);
			_task.Children.Add(dockPanel);
		}
		else if (!flag)
		{
			List<TodoItem> list = Todos.Open.Take(3).ToList();
			if (list.Count > 0)
			{
				_task.Children.Add(WidgetParts.Center(Ui.Label("Focus on a task", 11.5, "TextFaint", bold: true)));
				WrapPanel wrapPanel = new WrapPanel
				{
					HorizontalAlignment = HorizontalAlignment.Center,
					Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
				};
				foreach (TodoItem item in list)
				{
					TextBlock textBlock2 = Ui.Label(item.Text, 12.0);
					textBlock2.MaxWidth = 130.0;
					Border border2 = new Border
					{
						CornerRadius = new CornerRadius(9.0),
						Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
						Margin = new Thickness(3.0),
						Child = textBlock2,
						BorderThickness = new Thickness(1.0)
					}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
					string text2 = item.Text;
					border2.Press(() =>
					{
						if (FocusTimer.Active)
						{
							FocusTimer.SetTask(text2);
						}
						else
						{
							FocusTimer.Start(text2);
						}
					}, 1.04);
					wrapPanel.Children.Add(border2);
				}
				_task.Children.Add(wrapPanel);
			}
		}
		_buttons.Children.Clear();
		if (!active)
		{
			Add(WidgetParts.Round("\ue768", 56.0, () =>
			{
				FocusTimer.Start();
			}, "Start", primary: true));
		}
		else
		{
			Add(WidgetParts.Round("\ue71a", 40.0, FocusTimer.Stop, "Stop"));
			Add(FocusTimer.Paused ? WidgetParts.Round("\ue768", 56.0, FocusTimer.Resume, "Resume", primary: true) : WidgetParts.Round("\ue769", 56.0, FocusTimer.Pause, "Pause", primary: true));
			Add(flag ? WidgetParts.Round("\ue893", 40.0, () =>
			{
				FocusTimer.Start();
			}, "Skip the break") : WidgetParts.Round("\ue72c", 40.0, () =>
			{
				FocusTimer.Start(FocusTimer.Task);
			}, "Start over"));
		}
		_lengths.Children.Clear();
		DockSettings s = DockWindow.Current?.Settings;
		if (s != null)
		{
			_lengths.Children.Add(Length("Focus", new string[4] { "15", "25", "45", "60" }, s.FocusMinutes.ToString(CultureInfo.InvariantCulture), (int v) =>
			{
				s.FocusMinutes = v;
			}));
			_lengths.Children.Add(Length("Break", new string[3] { "5", "10", "15" }, s.BreakMinutes.ToString(CultureInfo.InvariantCulture), (int v) =>
			{
				s.BreakMinutes = v;
			}));
			_lengths.ToolTip = (active ? Ui.Tip("Lengths", "Change them when no session is running") : null);
			_lengths.IsEnabled = !active;
			_lengths.Opacity = (active ? 0.45 : 1.0);
		}
		void Add(Border b)
		{
			if (_buttons.Children.Count > 0)
			{
				b.Margin = new Thickness(12.0, 0.0, 0.0, 0.0);
			}
			b.VerticalAlignment = VerticalAlignment.Center;
			_buttons.Children.Add(b);
		}
	}

	private Grid Length(string name, string[] options, string current, Action<int> set)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(2.0, 3.0, 0.0, 3.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition(),
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			}
		};
		TextBlock textBlock = Ui.Label(name);
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		grid.Children.Add(textBlock);
		Border element = Ui.Segmented(options.Select((string o) => o + "m").ToArray(), current + "m", (string v) =>
		{
			set(int.Parse(v.TrimEnd('m'), CultureInfo.InvariantCulture));
			DockWindow.Current?.Settings.Save();
			_phase.Text = (FocusTimer.Active ? _phase.Text : $"{FocusTimer.Minutes} min focus");
			Tick();
		});
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		return grid;
	}
}
