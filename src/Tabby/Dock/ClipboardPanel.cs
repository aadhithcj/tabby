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

	private readonly TextBlock _filterLabel;

	private readonly List<(Border Card, ClipboardHistory.Entry Entry)> _cards = new List<(Border, ClipboardHistory.Entry)>();

	private int _filterMode; // 0 = All, 1 = Pictures, 2 = Texts

	private int _selected;

	public ClipboardPanel()
		: base(364.0)
	{
		Card.Padding = new Thickness(12.0, 14.0, 12.0, 10.0);
		StackPanel root = new StackPanel();
		StackPanel headerRight = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		StackPanel ocrLabelRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock ocrIcon = Ui.Icon("\ue8a7", 11.5, "AccentText");
		ocrIcon.Margin = new Thickness(0.0, 0.0, 5.0, 0.0);
		ocrLabelRow.Children.Add(ocrIcon);
		ocrLabelRow.Children.Add(Ui.Label("Select text", 11.5, "Text", bold: true));
		Border ocrBtn = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(9.0, 5.0, 9.0, 5.0),
			BorderThickness = new Thickness(1.0),
			Child = ocrLabelRow,
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = Ui.Tip("Select text from screen (Ctrl+Alt+O)")
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		ocrBtn.Press(() =>
		{
			OcrOverlay.CaptureFromScreen();
		}, 1.04, 0.94, ocrBtn);
		headerRight.Children.Add(ocrBtn);

		_clearBtn = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			Child = Ui.Label("Clear", 11.5, "TextDim", bold: true),
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = Ui.Tip("Clear unpinned items")
		}.Res(Border.BackgroundProperty, "Field");
		_clearBtn.Press(() =>
		{
			ClipboardHistory.Clear(keepPinned: true);
		}, 1.04, 0.94, _clearBtn);
		_filterLabel = Ui.Label("All", 11.0, "TextDim", bold: true);
		Border filterBtn = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(9.0, 5.0, 9.0, 5.0),
			Margin = new Thickness(6.0, 0.0, 0.0, 0.0),
			Child = _filterLabel,
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = Ui.Tip("Cycle filter (Ctrl+Tab)")
		}.Res(Border.BackgroundProperty, "Field");
		filterBtn.Press(CycleFilter, 1.04, 0.94, filterBtn);
		headerRight.Children.Add(filterBtn);
		headerRight.Children.Add(_clearBtn);
		Grid header;
		(header, _badge, _status) = PanelParts.Header("\ue77f", "Clipboard", headerRight);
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

		root.Children.Add(Ui.SmoothScroll(new ScrollViewer
		{
			Content = _list,
			MaxHeight = 360.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		}));
		Card.Child = root;
		PreviewKeyDown += OnKey;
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

	private void CycleFilter()
	{
		_filterMode = (_filterMode + 1) % 3;
		_filterLabel.Text = _filterMode switch
		{
			1 => "Pictures",
			2 => "Texts",
			_ => "All"
		};
		_selected = 0;
		Render();
	}

	private void OnKey(object sender, KeyEventArgs e)
	{
		bool ctrl = Keyboard.Modifiers.HasFlag(ModifierKeys.Control);
		if (ctrl && e.Key == Key.Tab)
		{
			e.Handled = true;
			CycleFilter();
			return;
		}
		if (e.Key == Key.Down || e.Key == Key.Up)
		{
			if (_cards.Count > 0)
			{
				e.Handled = true;
				SelectIndex(Math.Clamp(_selected + (e.Key == Key.Down ? 1 : -1), 0, _cards.Count - 1));
			}
			return;
		}
		if (_selected < 0 || _selected >= _cards.Count)
		{
			return;
		}
		ClipboardHistory.Entry entry = _cards[_selected].Entry;
		if (e.Key == Key.Return)
		{
			e.Handled = true;
			ActivateEntry(entry, copyOnly: ctrl);
		}
		else if (ctrl && e.Key == Key.P)
		{
			e.Handled = true;
			ClipboardHistory.TogglePin(entry.Id);
		}
		else if (e.Key == Key.Delete && (string.IsNullOrEmpty(_search.Text) || ctrl))
		{
			e.Handled = true;
			ClipboardHistory.Delete(entry.Id);
		}
	}

	private void SelectIndex(int idx)
	{
		_selected = idx;
		for (int i = 0; i < _cards.Count; i++)
		{
			var (c, entry) = _cards[i];
			c.Res(Border.BorderBrushProperty, i == _selected ? "Accent" : (entry.Pinned ? "Accent" : "IslandEdge"));
			c.Res(Border.BackgroundProperty, i == _selected ? "AccentSoft" : "Field");
		}
		if (idx >= 0 && idx < _cards.Count)
		{
			_cards[idx].Card.BringIntoView();
		}
	}

	private void ActivateEntry(ClipboardHistory.Entry entry, bool copyOnly)
	{
		nint target = PreviousWindow;
		if (copyOnly)
		{
			ClipboardHistory.Select(entry.Id);
			Dismiss();
		}
		else
		{
			ClipboardHistory.SmartPaste(entry.Id, target);
			Dismiss(instant: true, handBack: false);
		}
	}

	private void Render()
	{
		List<ClipboardHistory.Entry> all = ClipboardHistory.All();
		string q = _search.Text.Trim();
		IEnumerable<ClipboardHistory.Entry> filtered = all;
		if (_filterMode == 1)
		{
			filtered = filtered.Where(e => e.IsImage);
		}
		else if (_filterMode == 2)
		{
			filtered = filtered.Where(e => !e.IsImage);
		}
		List<ClipboardHistory.Entry> shown = (string.IsNullOrEmpty(q)
			? filtered.ToList()
			: filtered.Where(e => e.Text != null && e.Text.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList());
		_status.Text = all.Count switch
		{
			0 => "Nothing copied yet",
			1 => "1 saved item",
			_ => $"{all.Count} saved items"
		};
		_clearBtn.Visibility = (all.Any(e => !e.Pinned) ? Visibility.Visible : Visibility.Collapsed);
		_list.Children.Clear();
		_cards.Clear();
		if (shown.Count == 0)
		{
			_selected = -1;
			_list.Children.Add(PanelParts.Note(string.IsNullOrEmpty(q)
				? "Copy text or screenshots anywhere and they'll appear here. Click or press Enter to paste."
				: "No clipboard items match that."));
			return;
		}
		foreach (ClipboardHistory.Entry entry in shown)
		{
			Border card = BuildItem(entry);
			_cards.Add((card, entry));
			_list.Children.Add(card);
		}
		SelectIndex(Math.Clamp(_selected, 0, _cards.Count - 1));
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

		StackPanel left = new StackPanel();
		Border? copyTextBtn = null;
		if (entry.Image != null)
		{
			Border thumbWrap = new Border
			{
				CornerRadius = new CornerRadius(8.0),
				ClipToBounds = true,
				MaxHeight = 84.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				Margin = new Thickness(0.0, 0.0, 0.0, 4.0),
				IsHitTestVisible = false,
				Child = new Image
				{
					Source = entry.Image,
					Stretch = Stretch.Uniform,
					MaxHeight = 84.0,
					MaxWidth = 240.0
				}
			};
			left.Children.Add(thumbWrap);
			TextBlock meta = Ui.Label($"Image · {entry.ImageWidth}×{entry.ImageHeight} · {FormatTime(entry.CopiedAt)}", 11.0, "TextFaint");
			meta.IsHitTestVisible = false;
			left.Children.Add(meta);

			TextBlock btnIcon = Ui.Icon("\ue8a7", 11.0, "AccentText");
			btnIcon.Margin = new Thickness(0.0, 0.0, 5.0, 0.0);
			TextBlock btnLabel = Ui.Label("Copy text", 11.0, "TextDim", bold: true);
			StackPanel btnRow = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center
			};
			btnRow.Children.Add(btnIcon);
			btnRow.Children.Add(btnLabel);
			copyTextBtn = new Border
			{
				CornerRadius = new CornerRadius(7.0),
				Padding = new Thickness(8.0, 3.5, 8.0, 3.5),
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				BorderThickness = new Thickness(1.0),
				Child = btnRow,
				ToolTip = Ui.Tip("Extract and copy text from this image")
			}.Res(Border.BackgroundProperty, "Card").Res(Border.BorderBrushProperty, "IslandEdge");
			var storedImage = entry.Image;
			copyTextBtn.Press(async () =>
			{
				btnLabel.Text = "Reading…";
				string found = await ScreenOcr.RecognizeAsync(storedImage);
				if (string.IsNullOrWhiteSpace(found))
				{
					btnIcon.Text = "\ue783";
					btnLabel.Text = "No text";
					_status.Text = "No text found in image";
					return;
				}
				try
				{
					Clipboard.SetText(found);
				}
				catch (Exception ex)
				{
					App.Log(ex);
				}
				btnIcon.Text = "\ue73e";
				btnLabel.Text = "Copied";
				_status.Text = "Copied text from image";
			}, 1.04, 0.94, copyTextBtn);
			left.Children.Add(copyTextBtn);
		}
		else
		{
			left.IsHitTestVisible = false;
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
			if (!pinBtn.IsMouseOver && !delBtn.IsMouseOver && (copyTextBtn == null || !copyTextBtn.IsMouseOver))
			{
				ActivateEntry(entry, copyOnly: Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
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
