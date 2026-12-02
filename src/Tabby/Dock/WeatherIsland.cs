using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Tabby.Dock;

public sealed class WeatherIsland : IslandButton, IDisposable
{
	private readonly Border _icon;

	private readonly TextBlock _temp;

	private readonly TextBlock _place;

	private readonly double _size;

	public WeatherIsland(DockSettings s, Metrics m)
		: base(m)
	{
		IslandButton.FillWash(Wash, m);
		_size = Math.Round(m.Island * 0.62);
		double num = Math.Round(m.Island * 0.22);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(num - 2.0, 0.0, num + 2.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		};
		_icon = new Border
		{
			Width = _size,
			Height = _size,
			VerticalAlignment = VerticalAlignment.Center
		};
		Motion.Fx(_icon);
		stackPanel.Children.Add(_icon);
		StackPanel stackPanel2 = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(Math.Round(m.Island * 0.14), 0.0, 0.0, 1.0)
		};
		_temp = Ui.DockLabel("", m.Font + 1.5, "Text", bold: true, display: true);
		_place = Ui.DockLabel("", m.Font - 3.0, "TextDim");
		_place.MaxWidth = 90.0;
		stackPanel2.Children.Add(_temp);
		if (!DockWindow.Compacting)
		{
			stackPanel2.Children.Add(_place);
		}
		stackPanel.Children.Add(stackPanel2);
		Body.Children.Add(stackPanel);
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(_icon, 1.1, 460.0, Motion.Bouncy);
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(_icon, 1.0, 460.0, Motion.Spring);
		};
		ToolTipService.SetInitialShowDelay(this, 700);
		Weather.Changed += Update;
		Weather.Start(s);
		Update();
	}

	private void Update()
	{
		WeatherNow now = Weather.Now;
		if ((object)now == null)
		{
			_icon.Child = WeatherArt.Icon("partly", day: true, _size);
			_icon.Opacity = 0.6;
			_temp.Text = "Weather";
			TextBlock place = _place;
			string text;
			if (Weather.HasPlace)
			{
				text = ((Weather.Problem.Length > 0) ? Weather.Problem : "Loading…");
			}
			else
			{
				text = "Set your city";
			}
			place.Text = text;
			ToolTip = Ui.Tip("Weather", Weather.HasPlace ? Weather.Problem : "Click to choose your city");
			return;
		}
		_icon.Opacity = 1.0;
		_icon.Child = WeatherArt.Icon(Weather.Kind(now.Code), now.Day, _size);
		_temp.Text = Weather.Deg(now.Temp);
		_place.Text = Weather.Describe(now.Code);
		WeatherDay weatherDay = now.Days.FirstOrDefault();
		ToolTip = Ui.Tip(Weather.Deg(now.Temp) + " · " + Weather.Describe(now.Code), ((object)weatherDay == null) ? now.Place : $"{now.Place} · High {Weather.Deg(weatherDay.Max)}, low {Weather.Deg(weatherDay.Min)}", "Click for the next hours and days");
	}

	protected override void OnClick()
	{
		Flyout.Toggle("weather", this, () => new WeatherPanel());
	}

	public void Dispose()
	{
		Weather.Changed -= Update;
	}
}
