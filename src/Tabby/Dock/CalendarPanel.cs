using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;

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

	private readonly StackPanel _notifList = new StackPanel();

	private readonly TextBlock _notifTitle;

	private readonly Border _clearNotifs;

	private DateTime _month;

	private DateTime _renderedMonth;

	private DateTime _renderedDay;

	private Notifications.AccessState? _shownState;

	private List<Notifications.Item> _shownItems = new List<Notifications.Item>();

	private bool _listening;

	public CalendarPanel()
		: base(336.0)
	{
		Card.Padding = new Thickness(18.0, 14.0, 18.0, 14.0);
		StackPanel stackPanel = new StackPanel();

		Grid notifHeader = new Grid
		{
			Margin = new Thickness(2.0, 0.0, 0.0, 6.0)
		};
		notifHeader.ColumnDefinitions.Add(new ColumnDefinition());
		notifHeader.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		_notifTitle = Ui.Label("NOTIFICATIONS", 11.0, "TextFaint", bold: true);
		_notifTitle.VerticalAlignment = VerticalAlignment.Center;
		notifHeader.Children.Add(_notifTitle);
		_clearNotifs = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
			Child = Ui.Label("Clear all", 11.0, "TextDim", bold: true),
			Visibility = Visibility.Collapsed
		}.Res(Border.BackgroundProperty, "Field");
		_clearNotifs.Press(() =>
		{
			Notifications.ClearAll();
			RefreshNotifications();
		}, 1.04, 0.94, _clearNotifs);
		Grid.SetColumn(_clearNotifs, 1);
		notifHeader.Children.Add(_clearNotifs);
		stackPanel.Children.Add(notifHeader);

		ScrollViewer notifScroll = Ui.SmoothScroll(new ScrollViewer
		{
			Content = _notifList,
			MaxHeight = 190.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		});
		stackPanel.Children.Add(notifScroll);

		Border divider = Ui.Divider();
		divider.Margin = new Thickness(0.0, 10.0, 0.0, 10.0);
		stackPanel.Children.Add(divider);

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
		_days.MouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			Shift((e.Delta <= 0) ? 1 : (-1));
			e.Handled = true;
		};
		Shown += () =>
		{
			ListenNotifications(on: true);
		};
		Dismissed += () =>
		{
			ListenNotifications(on: false);
		};
	}

	private void ListenNotifications(bool on)
	{
		try
		{
			if (on && !_listening)
			{
				UserNotificationListener.Current.NotificationChanged += OnNotificationChanged;
				_listening = true;
			}
			else if (!on && _listening)
			{
				UserNotificationListener.Current.NotificationChanged -= OnNotificationChanged;
				_listening = false;
			}
		}
		catch (Exception)
		{
		}
	}

	private void OnNotificationChanged(UserNotificationListener sender, UserNotificationChangedEventArgs args)
	{
		Dispatcher.BeginInvoke(new Action(RefreshNotifications));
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
		if (_renderedMonth != _month || _renderedDay != DateTime.Today)
		{
			Render();
		}
		if (Notifications.TryGetCached(out var cachedState, out var cachedItems))
		{
			ApplyNotifications(cachedState, cachedItems);
		}
		if (!Notifications.IsCacheFresh())
		{
			RefreshNotifications();
		}
	}

	private async void RefreshNotifications()
	{
		var (state, items) = await Notifications.ReadAsync();
		if (!IsOpen)
		{
			return;
		}
		ApplyNotifications(state, items);
	}

	private void ApplyNotifications(Notifications.AccessState state, List<Notifications.Item> items)
	{
		if (_shownState == state && _shownItems.Count == items.Count && SameItems(_shownItems, items))
		{
			return;
		}
		_shownState = state;
		_shownItems = new List<Notifications.Item>(items);
		_notifList.Children.Clear();
		if (state != Notifications.AccessState.Allowed)
		{
			_notifTitle.Text = "NOTIFICATIONS";
			_clearNotifs.Visibility = Visibility.Collapsed;
			StackPanel prompt = new StackPanel
			{
				Margin = new Thickness(8.0, 6.0, 8.0, 6.0)
			};
			TextBlock msg = Ui.Label(state == Notifications.AccessState.Denied
				? "Notification access is turned off in Windows Privacy settings."
				: "Windows notification access isn't enabled for Tabby.", 12.0, "TextDim");
			msg.TextWrapping = TextWrapping.Wrap;
			prompt.Children.Add(msg);
			Border btn = new Border
			{
				CornerRadius = new CornerRadius(8.0),
				Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				Child = Ui.Label("Notification settings", 11.5, "AccentText", bold: true)
			}.Res(Border.BackgroundProperty, "AccentSoft");
			btn.Press(() =>
			{
				Dismiss();
				SystemState.Open("ms-settings:privacy-notifications");
			}, 1.03, 0.95, btn);
			prompt.Children.Add(btn);
			_notifList.Children.Add(PanelParts.Card(prompt));
			return;
		}
		_notifTitle.Text = (items.Count == 0 ? "NOTIFICATIONS" : $"NOTIFICATIONS · {items.Count}");
		_clearNotifs.Visibility = (items.Count > 0 ? Visibility.Visible : Visibility.Collapsed);
		if (items.Count == 0)
		{
			Border empty = PanelParts.Card(new TextBlock
			{
				Text = "All caught up — no notifications",
				FontSize = Ui.T(12.0),
				FontFamily = Ui.Body,
				Margin = new Thickness(8.0, 6.0, 8.0, 6.0)
			}.Res(TextBlock.ForegroundProperty, "TextFaint"));
			_notifList.Children.Add(empty);
			return;
		}
		foreach (Notifications.Item item in items)
		{
			_notifList.Children.Add(NotificationCard(item));
		}
	}

	private Border NotificationCard(Notifications.Item item)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(8.0, 6.0, 4.0, 6.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		StackPanel stack = new StackPanel();
		Grid meta = new Grid();
		meta.ColumnDefinitions.Add(new ColumnDefinition());
		meta.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock app = Ui.Label(item.App, 11.0, "AccentText", bold: true);
		app.TextTrimming = TextTrimming.CharacterEllipsis;
		meta.Children.Add(app);
		TextBlock time = Ui.Label(FormatNotifTime(item.Time), 10.5, "TextFaint");
		time.Margin = new Thickness(8.0, 0.0, 4.0, 0.0);
		Grid.SetColumn(time, 1);
		meta.Children.Add(time);
		stack.Children.Add(meta);
		TextBlock title = Ui.Label(item.Title, 12.5, "Text", bold: true);
		title.TextWrapping = TextWrapping.Wrap;
		title.TextTrimming = TextTrimming.CharacterEllipsis;
		title.MaxHeight = 36.0;
		stack.Children.Add(title);
		if (!string.IsNullOrWhiteSpace(item.Body))
		{
			TextBlock body = Ui.Label(item.Body, 11.5, "TextDim");
			body.TextWrapping = TextWrapping.Wrap;
			body.TextTrimming = TextTrimming.CharacterEllipsis;
			body.MaxHeight = 36.0;
			stack.Children.Add(body);
		}
		grid.Children.Add(stack);

		Border dismiss = new Border
		{
			Width = 22.0,
			Height = 22.0,
			CornerRadius = new CornerRadius(11.0),
			VerticalAlignment = VerticalAlignment.Top,
			Child = Ui.Icon("\ue711", 9.0, "TextFaint"),
			ToolTip = Ui.Tip("Dismiss")
		};
		uint id = item.Id;
		dismiss.Press(() =>
		{
			Notifications.Remove(id);
			RefreshNotifications();
		}, 1.08, 0.9, dismiss);
		Grid.SetColumn(dismiss, 1);
		grid.Children.Add(dismiss);

		Border card = PanelParts.Card(grid);
		card.Cursor = Cursors.Hand;
		card.MouseLeftButtonUp += (_, e) =>
		{
			if (!e.Handled)
			{
				e.Handled = true;
				Notifications.OpenApp(item);
				Notifications.Remove(id);
				Dismiss();
			}
		};
		return card;
	}

	private static bool SameItems(List<Notifications.Item> a, List<Notifications.Item> b)
	{
		for (int i = 0; i < a.Count; i++)
		{
			if (a[i].Id != b[i].Id || a[i].Title != b[i].Title || a[i].Body != b[i].Body)
			{
				return false;
			}
		}
		return true;
	}

	private static string FormatNotifTime(DateTime t)
	{
		TimeSpan age = DateTime.Now - t;
		if (age.TotalMinutes < 1.0)
		{
			return "now";
		}
		if (age.TotalMinutes < 60.0)
		{
			return $"{(int)age.TotalMinutes}m";
		}
		if (t.Date == DateTime.Today)
		{
			return t.ToString("h:mm tt", CultureInfo.InvariantCulture);
		}
		return t.ToString("MMM d", CultureInfo.InvariantCulture);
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
		_renderedMonth = _month;
		_renderedDay = DateTime.Today;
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
			string brush = (flag ? "Text" : (flag2 ? "Text" : "TextFaint"));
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
