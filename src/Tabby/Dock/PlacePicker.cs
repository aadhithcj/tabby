using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class PlacePicker : StackPanel
{
	private readonly TextBox _box;

	private readonly StackPanel _results = new StackPanel();

	private readonly DispatcherTimer _wait = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(350L)
	};

	private readonly Action _picked;

	private int _ticket;

	public PlacePicker(Action picked)
	{
		_picked = picked;
		Border field = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Height = 40.0,
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			BorderThickness = new Thickness(1.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(24.0)
				},
				new ColumnDefinition()
			}
		};
		TextBlock textBlock = Ui.Icon("\ue721", 12.0, "TextDim");
		textBlock.HorizontalAlignment = HorizontalAlignment.Left;
		grid.Children.Add(textBlock);
		TextBlock hint = Ui.Label("Search a city", 13.5, "TextFaint");
		hint.IsHitTestVisible = false;
		Grid.SetColumn(hint, 1);
		grid.Children.Add(hint);
		_box = new TextBox
		{
			VerticalAlignment = VerticalAlignment.Center,
			MaxLength = 80
		};
		_box.SetResourceReference(FrameworkElement.StyleProperty, "Search");
		_box.FontSize = Ui.T(13.5);
		Grid.SetColumn(_box, 1);
		grid.Children.Add(_box);
		field.Child = grid;
		_box.GotKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			field.Res(Border.BorderBrushProperty, "Accent");
		};
		_box.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			field.Res(Border.BorderBrushProperty, "IslandEdge");
		};
		_box.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			hint.Visibility = ((_box.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
			_wait.Stop();
			_wait.Start();
		};
		_box.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				Border border2 = _results.Children.OfType<Border>().FirstOrDefault();
				if (border2 != null && border2.Tag is WeatherPlace p)
				{
					Pick(p);
				}
			}
		};
		_wait.Tick += (object? _, EventArgs _) =>
		{
			_wait.Stop();
			Find();
		};
		Children.Add(field);
		_results.Margin = new Thickness(-4.0, 6.0, -4.0, 0.0);
		Children.Add(_results);
		Border border = Ui.Row("\ue81d", "Use my location", Locate, "From Windows location");
		border.Margin = new Thickness(-4.0, 0.0, -4.0, 0.0);
		Children.Add(border);
		Loaded += (object _, RoutedEventArgs _) =>
		{
			Dispatcher.BeginInvoke(DispatcherPriority.Input, (Func<bool>)(() => _box.Focus()));
		};
	}

	private async Task Find()
	{
		int ticket = ++_ticket;
		string text = _box.Text;
		List<WeatherPlace> list = await Weather.Search(text);
		if (ticket != _ticket)
		{
			return;
		}
		_results.Children.Clear();
		if (list.Count == 0 && text.Trim().Length >= 2)
		{
			_results.Children.Add(PanelParts.Note("No place by that name"));
			return;
		}
		foreach (WeatherPlace p in list)
		{
			Border border = Ui.Row("\ue707", p.Name, () =>
			{
				Pick(p);
			}, (p.Detail.Length > 0) ? p.Detail : null);
			border.Tag = p;
			_results.Children.Add(border);
		}
	}

	private async void Locate()
	{
		_results.Children.Clear();
		_results.Children.Add(PanelParts.Note("Finding where you are…"));
		WeatherPlace weatherPlace = await Weather.Locate();
		_results.Children.Clear();
		if ((object)weatherPlace == null)
		{
			_results.Children.Add(PanelParts.Note("Location is off in Windows settings. Search your city instead."));
		}
		else
		{
			Pick(weatherPlace);
		}
	}

	private void Pick(WeatherPlace p)
	{
		Weather.SetPlace(p);
		_box.Text = "";
		_results.Children.Clear();
		_picked();
	}
}
