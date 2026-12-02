using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class ClipboardPanel : Flyout
{
	private readonly Border _badge;

	private readonly TextBlock _status;

	private readonly TextBox _search;

	private readonly TextBlock _hint;

	private readonly StackPanel _list = new StackPanel();

	private readonly Border _clearBtn;

	public ClipboardPanel()
		: base(364.0)
	{
		Card.Padding = new Thickness(12.0, 14.0, 12.0, 10.0);
		StackPanel root = new StackPanel();
		_clearBtn = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
			Child = Ui.Label("Clear", 11.5, "TextDim", bold: true),
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = Ui.Tip("Clear unpinned items")
		}.Res(Border.BackgroundProperty, "Field");
		_clearBtn.Press(() =>
		{
			ClipboardHistory.Clear(keepPinned: true);
		}, 1.04, 0.94, _clearBtn);
		Grid header;
		(header, _badge, _status) = PanelParts.Header("\ue77f", "Clipboard", _clearBtn);
		PanelParts.PaintBadge(_badge, on: true);
		root.Children.Add(header);

		Border searchBox = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Height = 34.0,
			Padding = new Thickness(10.0, 0.0, 10.0, 0.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(2.0, 0.0, 2.0, 8.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		Grid searchGrid = new Grid();
		searchGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(22.0)
		});
		searchGrid.ColumnDefinitions.Add(new ColumnDefinition());
		TextBlock sIcon = Ui.Icon("\ue721", 12.5, "TextDim");
		sIcon.HorizontalAlignment = HorizontalAlignment.Left;
		searchGrid.Children.Add(sIcon);
		_hint = Ui.Label("Search clipboard…", 12.5, "TextFaint");
		_hint.IsHitTestVisible = false;
		Grid.SetColumn(_hint, 1);
		searchGrid.Children.Add(_hint);
		_search = new TextBox
		{
			VerticalAlignment = VerticalAlignment.Center,
			FontSize = Ui.T(12.5)
		};
		_search.SetResourceReference(FrameworkElement.StyleProperty, "Search");
		_search.TextChanged += (_, _) =>
		{
			_hint.Visibility = (string.IsNullOrEmpty(_search.Text) ? Visibility.Visible : Visibility.Collapsed);
			Render();
		};
		Grid.SetColumn(_search, 1);
		searchGrid.Children.Add(_search);
		searchBox.Child = searchGrid;
		root.Children.Add(searchBox);

		root.Children.Add(new ScrollViewer
		{
			Content = _list,
			MaxHeight = 360.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		});
		Card.Child = root;
		Shown += () =>
		{
			ClipboardHistory.Changed += OnChanged;
			Dispatcher.BeginInvoke(() =>
			{
				_search.Focus();
				Keyboard.Focus(_search);
			});
		};
		Gone += () =>
		{
			ClipboardHistory.Changed -= OnChanged;
			if (_search.Text.Length > 0)
			{
				_search.Text = "";
			}
		};
	}

	protected override void OnOpening()
	{
		Render();
	}

	private void OnChanged()
	{
		if (IsOpen)
		{
			Render();
		}
	}

	private void Render()
	{
		List<ClipboardHistory.Entry> all = ClipboardHistory.All();
		string q = _search.Text.Trim();
		List<ClipboardHistory.Entry> shown = (string.IsNullOrEmpty(q)
			? all
			: all.Where(e => e.Text != null && e.Text.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList());
		_status.Text = all.Count switch
		{
			0 => "Nothing copied yet",
			1 => "1 saved item",
			_ => $"{all.Count} saved items"
		};
		_clearBtn.Visibility = (all.Any(e => !e.Pinned) ? Visibility.Visible : Visibility.Collapsed);
		_list.Children.Clear();
		if (shown.Count == 0)
		{
			_list.Children.Add(PanelParts.Note(string.IsNullOrEmpty(q)
				? "Copy text or screenshots anywhere and they'll appear here. Click any item to copy it back."
				: "No clipboard items match that."));
			return;
		}
		foreach (ClipboardHistory.Entry entry in shown)
		{
			_list.Children.Add(BuildItem(entry));
		}
	}

	private Border BuildItem(ClipboardHistory.Entry entry)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(10.0, 8.0, 6.0, 8.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});

		StackPanel left = new StackPanel
		{
			IsHitTestVisible = false
		};
		if (entry.Image != null)
		{
			Border thumbWrap = new Border
			{
				CornerRadius = new CornerRadius(8.0),
				ClipToBounds = true,
				MaxHeight = 84.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0),
				Child = new Image
				{
					Source = entry.Image,
					Stretch = Stretch.Uniform,
					MaxHeight = 84.0,
					MaxWidth = 240.0
				}
			};
			left.Children.Add(thumbWrap);
			left.Children.Add(Ui.Label($"Image · {entry.ImageWidth}×{entry.ImageHeight} · {FormatTime(entry.CopiedAt)}", 11.0, "TextFaint"));
		}
		else
		{
			string preview = (entry.Text ?? "").Replace("\r\n", " ").Replace('\n', ' ').Trim();
			TextBlock text = Ui.Label(preview, 12.5, "Text");
			text.TextWrapping = TextWrapping.Wrap;
			text.TextTrimming = TextTrimming.CharacterEllipsis;
			text.MaxHeight = 52.0;
			left.Children.Add(text);
			int len = entry.Text?.Length ?? 0;
			left.Children.Add(Ui.Label($"{FormatTime(entry.CopiedAt)} · {len:N0} chars", 11.0, "TextFaint"));
		}
		grid.Children.Add(left);

		StackPanel actions = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0)
		};
		Border pinBtn = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(8.0),
			Child = Ui.Icon(entry.Pinned ? "\ue840" : "\ue718", 11.0, entry.Pinned ? "AccentText" : "TextFaint"),
			ToolTip = Ui.Tip(entry.Pinned ? "Unpin" : "Pin")
		};
		pinBtn.Press(() =>
		{
			ClipboardHistory.TogglePin(entry.Id);
		}, 1.08, 0.9, pinBtn);
		actions.Children.Add(pinBtn);

		Border delBtn = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(8.0),
			Child = Ui.Icon("\ue711", 10.0, "TextFaint"),
			ToolTip = Ui.Tip("Remove")
		};
		delBtn.Press(() =>
		{
			ClipboardHistory.Delete(entry.Id);
		}, 1.08, 0.9, delBtn);
		actions.Children.Add(delBtn);

		Grid.SetColumn(actions, 1);
		grid.Children.Add(actions);

		Border card = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(2.0, 2.0, 2.0, 2.0),
			Child = grid
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, entry.Pinned ? "Accent" : "IslandEdge");
		card.Press(() =>
		{
			if (!pinBtn.IsMouseOver && !delBtn.IsMouseOver)
			{
				ClipboardHistory.Select(entry.Id);
				Dismiss();
			}
		}, 1.01, 0.98, card);
		return card;
	}

	private static string FormatTime(DateTime t)
	{
		TimeSpan age = DateTime.Now - t;
		if (age.TotalMinutes < 1.0)
		{
			return "Just now";
		}
		if (age.TotalMinutes < 60.0)
		{
			return $"{(int)age.TotalMinutes}m ago";
		}
		if (t.Date == DateTime.Today)
		{
			return t.ToString("h:mm tt", CultureInfo.InvariantCulture);
		}
		return t.ToString("MMM d, h:mm tt", CultureInfo.InvariantCulture);
	}
}
