using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class WeatherPanel : Flyout
{
	private sealed class RangeBar : Grid
	{
		public RangeBar(double from, double to)
		{
			VerticalAlignment = VerticalAlignment.Center;
			Height = 5.0;
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			Children.Add(new Border
			{
				CornerRadius = new CornerRadius(2.5),
				Background = new SolidColorBrush(Color.FromArgb(30, byte.MaxValue, byte.MaxValue, byte.MaxValue))
			});
			Border bar = new Border
			{
				CornerRadius = new CornerRadius(2.5),
				HorizontalAlignment = HorizontalAlignment.Left,
				Background = new LinearGradientBrush(Color.FromRgb(108, 188, byte.MaxValue), Color.FromRgb(byte.MaxValue, 176, 74), 0.0)
			};
			Children.Add(bar);
			SizeChanged += (object _, SizeChangedEventArgs e) =>
			{
				double width = e.NewSize.Width;
				bar.Margin = new Thickness(Math.Round(width * Math.Clamp(from, 0.0, 1.0)), 0.0, 0.0, 0.0);
				bar.Width = Math.Max(5.0, Math.Round(width * Math.Clamp(to - from, 0.0, 1.0)));
			};
		}
	}

	private readonly StackPanel _root = new StackPanel();

	private bool _picking;

	public WeatherPanel()
		: base(360.0)
	{
		Card.Padding = new Thickness(18.0, 16.0, 18.0, 12.0);
		Card.Child = _root;
		Shown += () =>
		{
			Weather.Changed += Render;
		};
		Gone += () =>
		{
			Weather.Changed -= Render;
		};
	}

	protected override void OnOpening()
	{
		DockSettings dockSettings = DockWindow.Current?.Settings;
		if (dockSettings != null)
		{
			Weather.Start(dockSettings);
		}
		Render();
	}

	private void Render()
	{
		_root.Children.Clear();
		WeatherNow now = Weather.Now;
		if (!Weather.HasPlace || _picking)
		{
			TextBlock textBlock = Ui.Label(Weather.HasPlace ? "Change the place" : "Where's your weather?", 15.0, "Text", bold: true, display: true);
			textBlock.Margin = new Thickness(2.0, 0.0, 0.0, 10.0);
			_root.Children.Add(textBlock);
			_root.Children.Add(new PlacePicker(() =>
			{
				_picking = false;
				Render();
			}));
			if (Weather.HasPlace)
			{
				Border element = PanelParts.Link("Back to the weather", () =>
				{
					_picking = false;
					Render();
				});
				_root.Children.Add(element);
			}
			return;
		}
		if ((object)now == null)
		{
			(Grid Header, Border Badge, TextBlock Status) tuple = PanelParts.Header("\ue753", "Weather");
			var (element2, _, _) = tuple;
			tuple.Status.Text = ((Weather.Problem.Length > 0) ? Weather.Problem : "Loading…");
			_root.Children.Add(element2);
			_root.Children.Add(PanelParts.Link("Try again", () =>
			{
				Weather.Refresh();
			}));
			return;
		}
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		FrameworkElement frameworkElement = WeatherArt.Icon(Weather.Kind(now.Code), now.Day, 64.0);
		frameworkElement.Margin = new Thickness(0.0, 0.0, 12.0, 0.0);
		grid.Children.Add(frameworkElement);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(Ui.Label(Weather.Deg(now.Temp), 34.0, "Text", bold: true, display: true));
		stackPanel.Children.Add(Ui.Label(Weather.Describe(now.Code), 13.0, "TextDim"));
		Grid.SetColumn(stackPanel, 1);
		grid.Children.Add(stackPanel);
		StackPanel facts = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		Border border = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
			Margin = new Thickness(0.0, 0.0, -8.0, 4.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			ToolTip = Ui.Tip("Change the place")
		};
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		TextBlock textBlock2 = Ui.Icon("\ue707", 11.0, "AccentText");
		textBlock2.Margin = new Thickness(0.0, 1.0, 5.0, 0.0);
		stackPanel2.Children.Add(textBlock2);
		TextBlock textBlock3 = Ui.Label(now.Place, 12.5, "Text", bold: true);
		textBlock3.MaxWidth = 130.0;
		stackPanel2.Children.Add(textBlock3);
		border.Child = stackPanel2;
		border.Press(() =>
		{
			_picking = true;
			Render();
		}, 1.03, 0.95, border);
		facts.Children.Add(border);
		WeatherDay weatherDay = now.Days.FirstOrDefault();
		if ((object)weatherDay != null)
		{
			Fact("H " + Weather.Deg(weatherDay.Max) + "  L " + Weather.Deg(weatherDay.Min));
		}
		Fact("Feels like " + Weather.Deg(now.Feels));
		Fact($"Humidity {now.Humidity}% · Wind {Math.Round(now.Wind)} {((now.Units == "F") ? "mph" : "km/h")}");
		Grid.SetColumn(facts, 2);
		grid.Children.Add(facts);
		_root.Children.Add(grid);
		StackPanel stackPanel3 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		foreach (WeatherHour item in now.Hours.Take(12))
		{
			StackPanel stackPanel4 = new StackPanel
			{
				Width = 46.0
			};
			stackPanel4.Children.Add(WidgetParts.Center(Ui.Label((item == now.Hours[0]) ? "Now" : item.Time.ToString("HH", CultureInfo.CurrentCulture), 11.0, "TextFaint")));
			FrameworkElement frameworkElement2 = WeatherArt.Icon(Weather.Kind(item.Code), item.Day, 24.0);
			frameworkElement2.Margin = new Thickness(0.0, 4.0, 0.0, 4.0);
			stackPanel4.Children.Add(frameworkElement2);
			stackPanel4.Children.Add(WidgetParts.Center(Ui.Label(Weather.Deg(item.Temp), 12.5, "Text", bold: true)));
			TextBlock textBlock4 = WidgetParts.Center(Ui.Label((item.Rain >= 20) ? (item.Rain + "%") : " ", 10.5));
			textBlock4.Foreground = new SolidColorBrush(Color.FromRgb(108, 188, byte.MaxValue));
			stackPanel4.Children.Add(textBlock4);
			stackPanel3.Children.Add(stackPanel4);
		}
		ScrollViewer strip = new ScrollViewer
		{
			Content = stackPanel3,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
			VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Margin = new Thickness(-4.0, 0.0, -4.0, 0.0)
		};
		strip.PreviewMouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			strip.ScrollToHorizontalOffset(strip.HorizontalOffset - (double)e.Delta * 0.5);
			e.Handled = true;
		};
		_root.Children.Add(PanelParts.Card(strip));
		double num = ((now.Days.Count > 0) ? now.Days.Min((WeatherDay d) => d.Min) : 0.0);
		double num2 = ((now.Days.Count > 0) ? now.Days.Max((WeatherDay d) => d.Max) : 1.0);
		StackPanel stackPanel5 = new StackPanel
		{
			Margin = new Thickness(6.0, 4.0, 6.0, 4.0)
		};
		foreach (WeatherDay day in now.Days)
		{
			Grid grid2 = new Grid
			{
				Margin = new Thickness(0.0, 4.0, 0.0, 4.0)
			};
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(58.0)
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(34.0)
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(36.0)
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(36.0)
			});
			grid2.ColumnDefinitions.Add(new ColumnDefinition());
			grid2.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(36.0)
			});
			TextBlock textBlock5 = Ui.Label((day.Date.Date == DateTime.Today) ? "Today" : day.Date.ToString("ddd", CultureInfo.CurrentCulture), 12.5, "Text", day.Date.Date == DateTime.Today);
			textBlock5.VerticalAlignment = VerticalAlignment.Center;
			grid2.Children.Add(textBlock5);
			FrameworkElement frameworkElement3 = WeatherArt.Icon(Weather.Kind(day.Code), day: true, 22.0);
			frameworkElement3.HorizontalAlignment = HorizontalAlignment.Left;
			Grid.SetColumn(frameworkElement3, 1);
			grid2.Children.Add(frameworkElement3);
			TextBlock textBlock6 = Ui.Label((day.Rain >= 20) ? (day.Rain + "%") : "", 11.0);
			textBlock6.Foreground = new SolidColorBrush(Color.FromRgb(108, 188, byte.MaxValue));
			textBlock6.VerticalAlignment = VerticalAlignment.Center;
			Grid.SetColumn(textBlock6, 2);
			grid2.Children.Add(textBlock6);
			TextBlock textBlock7 = Ui.Label(Weather.Deg(day.Min), 12.0, "TextDim");
			textBlock7.HorizontalAlignment = HorizontalAlignment.Right;
			textBlock7.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			Grid.SetColumn(textBlock7, 3);
			grid2.Children.Add(textBlock7);
			RangeBar element3 = new RangeBar((day.Min - num) / Math.Max(1.0, num2 - num), (day.Max - num) / Math.Max(1.0, num2 - num));
			Grid.SetColumn(element3, 4);
			grid2.Children.Add(element3);
			TextBlock textBlock8 = Ui.Label(Weather.Deg(day.Max), 12.0, "Text", bold: true);
			textBlock8.HorizontalAlignment = HorizontalAlignment.Right;
			Grid.SetColumn(textBlock8, 5);
			grid2.Children.Add(textBlock8);
			stackPanel5.Children.Add(grid2);
		}
		_root.Children.Add(PanelParts.Card(stackPanel5));
		Grid grid3 = new Grid
		{
			Margin = new Thickness(4.0, 8.0, 0.0, 0.0)
		};
		grid3.ColumnDefinitions.Add(new ColumnDefinition());
		grid3.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TimeSpan timeSpan = DateTime.Now - now.Fetched;
		string text;
		if (timeSpan.TotalMinutes < 1.0)
		{
			text = "just now";
		}
		else
		{
			text = ((timeSpan.TotalMinutes < 60.0) ? $"{(int)timeSpan.TotalMinutes} min ago" : now.Fetched.ToString("t", CultureInfo.CurrentCulture));
		}
		TextBlock textBlock9 = Ui.Label("Updated " + text + " · Open-Meteo" + ((Weather.Problem.Length > 0) ? (" · " + Weather.Problem) : ""), 11.0, "TextFaint");
		textBlock9.VerticalAlignment = VerticalAlignment.Center;
		grid3.Children.Add(textBlock9);
		Border border2 = new Border
		{
			Width = 28.0,
			Height = 28.0,
			CornerRadius = new CornerRadius(8.0),
			Child = Ui.Icon("\ue72c", 11.0, "TextDim"),
			ToolTip = Ui.Tip("Refresh")
		};
		border2.Press(() =>
		{
			Weather.Refresh();
		}, 1.08, 0.88, border2);
		Grid.SetColumn(border2, 1);
		grid3.Children.Add(border2);
		_root.Children.Add(grid3);
		void Fact(string text2)
		{
			TextBlock textBlock10 = Ui.Label(text2, 11.5, "TextFaint");
			textBlock10.HorizontalAlignment = HorizontalAlignment.Right;
			facts.Children.Add(textBlock10);
		}
	}
}
