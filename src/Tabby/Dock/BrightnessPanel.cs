using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Tabby.Dock;

public sealed class BrightnessPanel : Flyout
{
	private sealed class RowState
	{
		public required string Id { get; init; }

		public required Slider Slider { get; init; }

		public required TextBlock Percent { get; init; }

		public bool Updating { get; set; }

		public bool Dragging { get; set; }
	}

	private readonly TextBlock _status;

	private readonly Border _badge;

	private readonly StackPanel _rows = new StackPanel();

	private readonly Dictionary<string, RowState> _rowMap = new Dictionary<string, RowState>(StringComparer.OrdinalIgnoreCase);

	private bool _subscribed;

	public BrightnessPanel()
		: base(336.0)
	{
		Card.Padding = new Thickness(16.0, 14.0, 16.0, 10.0);
		StackPanel root = new StackPanel();
		var (header, badge, status) = PanelParts.Header("\ue706", "Brightness");
		_badge = badge;
		_status = status;
		root.Children.Add(header);
		root.Children.Add(_rows);
		root.Children.Add(PanelParts.Link("Display settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:display");
		}));
		Card.Child = root;

		Shown += () =>
		{
			if (!_subscribed)
			{
				_subscribed = true;
				Brightness.Changed += OnBrightnessChanged;
			}
		};
		Gone += () =>
		{
			if (_subscribed)
			{
				_subscribed = false;
				Brightness.Changed -= OnBrightnessChanged;
			}
		};
	}

	protected override void OnOpening()
	{
		if (Brightness.HasRead)
		{
			Render(Brightness.Cached());
		}
		else
		{
			_status.Text = "Checking displays…";
			_rows.Children.Clear();
			_rowMap.Clear();
		}
		RefreshAsync();
	}

	private async void RefreshAsync()
	{
		List<Brightness.Monitor> list = await Brightness.ReadAsync();
		if (IsOpen)
		{
			Render(list);
		}
	}

	private void OnBrightnessChanged()
	{
		Dispatcher.BeginInvoke(() =>
		{
			if (!IsOpen)
			{
				return;
			}
			List<Brightness.Monitor> list = Brightness.Cached();
			UpdateStatus(list);
			foreach (Brightness.Monitor m in list)
			{
				if (_rowMap.TryGetValue(m.Id, out RowState? row) && !row.Dragging)
				{
					row.Updating = true;
					row.Slider.Value = m.Level;
					row.Percent.Text = m.Level + "%";
					row.Updating = false;
				}
			}
		});
	}

	private void Render(List<Brightness.Monitor> list)
	{
		UpdateStatus(list);
		if (list.Count > 0 && _rowMap.Count == list.Count && list.All(m => _rowMap.ContainsKey(m.Id)))
		{
			foreach (Brightness.Monitor m in list)
			{
				RowState row = _rowMap[m.Id];
				if (!row.Dragging)
				{
					row.Updating = true;
					row.Slider.Value = m.Level;
					row.Percent.Text = m.Level + "%";
					row.Updating = false;
				}
			}
			return;
		}
		_rows.Children.Clear();
		_rowMap.Clear();
		if (list.Count == 0)
		{
			StackPanel fallback = new StackPanel
			{
				Margin = new Thickness(8.0, 6.0, 8.0, 6.0)
			};
			TextBlock msg = Ui.Label("Your display doesn't expose WMI or DDC/CI brightness controls.", 12.0, "TextDim");
			msg.TextWrapping = TextWrapping.Wrap;
			fallback.Children.Add(msg);
			Border btn = new Border
			{
				CornerRadius = new CornerRadius(9.0),
				Padding = new Thickness(12.0, 6.0, 12.0, 6.0),
				Margin = new Thickness(0.0, 8.0, 0.0, 0.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				Child = Ui.Label("Open Display settings", 12.0, "AccentText", bold: true)
			}.Res(Border.BackgroundProperty, "AccentSoft");
			btn.Press(() =>
			{
				Dismiss();
				SystemState.Open("ms-settings:display");
			}, 1.03, 0.95, btn);
			fallback.Children.Add(btn);
			_rows.Children.Add(PanelParts.Card(fallback));
			Refit();
			return;
		}
		foreach (Brightness.Monitor m in list)
		{
			_rows.Children.Add(BuildMonitorCard(m, list.Count > 1));
		}
		Refit();
	}

	private void UpdateStatus(List<Brightness.Monitor> list)
	{
		if (list.Count == 0)
		{
			PanelParts.PaintBadge(_badge, on: false);
			_status.Text = "Not supported on this screen";
			return;
		}
		PanelParts.PaintBadge(_badge, on: true);
		int avg = (int)Math.Round(list.Average(m => m.Level));
		_status.Text = (list.Count == 1 ? $"{list[0].Name} · {avg}%" : $"{list.Count} displays · {avg}% avg");
	}

	private Border BuildMonitorCard(Brightness.Monitor m, bool multi)
	{
		StackPanel stack = new StackPanel
		{
			Margin = new Thickness(8.0, 6.0, 8.0, 6.0)
		};
		if (multi)
		{
			TextBlock name = Ui.Label(m.Name, 12.0, "TextDim", bold: true);
			name.TextTrimming = TextTrimming.CharacterEllipsis;
			name.Margin = new Thickness(2.0, 0.0, 0.0, 4.0);
			stack.Children.Add(name);
		}
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(44.0) });

		TextBlock pct = Ui.Label(m.Level + "%", 13.0, "Text", bold: true);
		pct.HorizontalAlignment = HorizontalAlignment.Right;
		pct.VerticalAlignment = VerticalAlignment.Center;

		RowState? row = null;
		Slider slider = Ui.Slider(0.0, 100.0, m.Level, (double v) =>
		{
			int val = (int)Math.Round(v);
			pct.Text = val + "%";
			if (row != null && !row.Updating)
			{
				Brightness.Set(m.Id, val);
			}
		});
		slider.VerticalAlignment = VerticalAlignment.Center;

		row = new RowState
		{
			Id = m.Id,
			Slider = slider,
			Percent = pct
		};
		_rowMap[m.Id] = row;

		slider.PreviewMouseLeftButtonDown += (_, _) =>
		{
			row.Dragging = true;
		};
		slider.PreviewMouseLeftButtonUp += (_, _) =>
		{
			row.Dragging = false;
		};
		slider.LostMouseCapture += (_, _) =>
		{
			row.Dragging = false;
		};

		grid.Children.Add(slider);
		Grid.SetColumn(pct, 1);
		grid.Children.Add(pct);
		stack.Children.Add(grid);
		return PanelParts.Card(stack);
	}
}
