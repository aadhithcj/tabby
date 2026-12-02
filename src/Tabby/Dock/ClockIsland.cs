using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class ClockIsland : IslandButton, IDisposable
{
	private readonly TextBlock _time;

	private readonly TextBlock _date;

	private readonly DispatcherTimer _tick = new DispatcherTimer();

	private string _shown = "";

	protected override MenuEntry? SettingsEntry => IslandButton.WindowsPage("\ue787", "Date and time settings", "ms-settings:dateandtime");

	public ClockIsland(Metrics m)
		: base(m)
	{
		double num = Math.Round(m.Island * 0.34);
		IslandButton.FillWash(Wash, m);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center,
			IsHitTestVisible = false,
			Margin = new Thickness(num, 0.0, num, 0.0)
		};
		_time = Ui.DockLabel("", m.Font + 2.5, "Text", bold: true, display: true);
		_time.HorizontalAlignment = HorizontalAlignment.Center;
		_date = Ui.DockLabel("", m.Font - 2.5, "TextDim");
		_date.HorizontalAlignment = HorizontalAlignment.Center;
		_date.Margin = new Thickness(0.0, -1.0, 0.0, 0.0);
		Motion.Fx(_time, 0.5, 1.0);
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			_date.Res(TextBlock.ForegroundProperty, "Text");
			Motion.Scale(_time, 1.06, 460.0, Motion.Spring);
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			_date.Res(TextBlock.ForegroundProperty, "TextDim");
			Motion.Scale(_time, 1.0, 460.0, Motion.Spring);
		};
		stackPanel.Children.Add(_time);
		stackPanel.Children.Add(_date);
		Body.Children.Add(stackPanel);
		_tick.Tick += (object? _, EventArgs _) =>
		{
			Update();
		};
		Update();
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			_date.Res(TextBlock.ForegroundProperty, "AccentText");
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			_date.Res(TextBlock.ForegroundProperty, "TextDim");
		};
	}

	protected override void OnClick()
	{
		Flyout.Toggle("calendar", this, () => new CalendarPanel());
	}

	private void Update()
	{
		DateTime now = DateTime.Now;
		string text = now.ToString("h:mm tt", CultureInfo.InvariantCulture);
		_time.Text = text;
		_date.Text = now.ToString("ddd, d MMM", CultureInfo.CurrentCulture);
		if (_shown.Length > 0 && text != _shown && IsLoaded)
		{
			DockWindow.Of(this)?.Guard?.CheckPicture(this);
		}
		_shown = text;
		_tick.Interval = TimeSpan.FromMilliseconds(60000 - now.Second * 1000 - now.Millisecond + 30);
		_tick.Start();
	}

	public void Dispose()
	{
		_tick.Stop();
	}
}
