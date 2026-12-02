using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class CalendarPanel : Flyout
{
	private readonly TextBlock _weekday;

	private readonly TextBlock _bigDate;

	private readonly TextBlock _monthLabel;

	private readonly UniformGrid _days = new UniformGrid
	{
		Columns = 7,
		Rows = 6
	};

	private DateTime _month;

	public CalendarPanel()
		: base(318.0)
	{
		Card.Padding = new Thickness(18.0, 16.0, 18.0, 14.0);
		StackPanel stackPanel = new StackPanel();
		_weekday = Ui.Label("", 13.0, "AccentText", bold: true);
		_bigDate = Ui.Label("", 26.0, "Text", bold: true, display: true);
		_bigDate.Margin = new Thickness(0.0, -2.0, 0.0, 12.0);
		stackPanel.Children.Add(_weekday);
		stackPanel.Children.Add(_bigDate);
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		_monthLabel = Ui.Label("", 13.5, "Text", bold: true);
		_monthLabel.Margin = new Thickness(4.0, 0.0, 0.0, 0.0);
		grid.Children.Add(_monthLabel);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(Arrow("\ue70e", -1));
		stackPanel2.Children.Add(Arrow("\ue70d", 1));
		Grid.SetColumn(stackPanel2, 1);
		grid.Children.Add(stackPanel2);
		stackPanel.Children.Add(grid);
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 7,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		};
		DateTimeFormatInfo dateTimeFormat = CultureInfo.CurrentCulture.DateTimeFormat;
		for (int i = 0; i < 7; i++)
		{
			DayOfWeek dayOfWeek = (DayOfWeek)((int)(dateTimeFormat.FirstDayOfWeek + i) % 7);
			TextBlock textBlock = Ui.Label(dateTimeFormat.GetShortestDayName(dayOfWeek), 11.0, "TextFaint", bold: true);
			textBlock.HorizontalAlignment = HorizontalAlignment.Center;
			uniformGrid.Children.Add(textBlock);
		}
		stackPanel.Children.Add(uniformGrid);
		Motion.Fx(_days);
		stackPanel.Children.Add(_days);
		Card.Child = stackPanel;
		Card.MouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			Shift((e.Delta <= 0) ? 1 : (-1));
		};
	}

	private Border Arrow(string glyph, int delta)
	{
		Border border = new Border
		{
			Width = 30.0,
			Height = 30.0,
			CornerRadius = new CornerRadius(9.0),
			Child = Ui.Icon(glyph, 11.0, "TextDim")
		};
		AutomationProperties.SetName(border, (delta < 0) ? "Previous month" : "Next month");
		return border.Press(() =>
		{
			Shift(delta);
		}, 1.08, 0.9, border);
	}

	protected override void OnOpening()
	{
		DateTime now = DateTime.Now;
		_weekday.Text = now.ToString("dddd", CultureInfo.CurrentCulture);
		_bigDate.Text = now.ToString("d MMMM", CultureInfo.CurrentCulture);
		_month = new DateTime(now.Year, now.Month, 1);
		Render();
	}

	private void Shift(int delta)
	{
		_month = _month.AddMonths(delta);
		Render();
		Motion.To(Motion.Fx(_days).Move, TranslateTransform.YProperty, 0.0, 460.0, Motion.Spring, null, delta * 14);
		Motion.To(_days, UIElement.OpacityProperty, 1.0, 180.0, Motion.Out, null, 0.2);
	}

	private void Render()
	{
		_monthLabel.Text = _month.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
		_days.Children.Clear();
		int num = (_month.DayOfWeek - CultureInfo.CurrentCulture.DateTimeFormat.FirstDayOfWeek + 7) % 7;
		DateTime dateTime = _month.AddDays(-num);
		for (int i = 0; i < 42; i++)
		{
			DateTime dateTime2 = dateTime.AddDays(i);
			bool flag = dateTime2 == DateTime.Today;
			bool flag2 = dateTime2.Month == _month.Month;
			string text = dateTime2.Day.ToString(CultureInfo.CurrentCulture);
			string brush;
			if (flag)
			{
				brush = "Text";
			}
			else
			{
				brush = (flag2 ? "Text" : "TextFaint");
			}
			TextBlock textBlock = Ui.Label(text, 12.5, brush, flag);
			textBlock.HorizontalAlignment = HorizontalAlignment.Center;
			if (flag)
			{
				textBlock.Foreground = Brushes.White;
			}
			Border border = new Border
			{
				Height = 34.0,
				Margin = new Thickness(1.5),
				CornerRadius = new CornerRadius(10.0),
				Child = textBlock
			};
			if (flag)
			{
				border.Res(Border.BackgroundProperty, "Accent");
			}
			else
			{
				border.Press(() =>
				{
				}, 1.06, 0.94, border);
			}
			_days.Children.Add(border);
		}
	}
}
