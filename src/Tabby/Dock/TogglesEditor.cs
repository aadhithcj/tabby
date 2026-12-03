using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class TogglesEditor : Flyout
{
	private sealed record RowInfo(string Id, ToggleDef Def, Border Row, ToggleButton Switch, Border MoveChip, TextBlock MoveLabel, TextBlock State, TextBlock Grip);

	private readonly DockSettings _s;

	private readonly Action _changed;

	private readonly StackPanel _rows = new StackPanel();

	private readonly List<RowInfo> _info = new List<RowInfo>();

	private readonly TextBlock _dockHeader;

	private readonly TextBlock _moreHeader;

	private readonly TextBlock _hiddenHeader;

	private RowInfo? _drag;

	private double _grab;

	public TogglesEditor(DockSettings s, Action changed)
		: base(372.0)
	{
		_s = s;
		_changed = changed;
		_s.TogglesMore ??= new List<string>();
		Card.Padding = new Thickness(10.0, 14.0, 10.0, 10.0);
		StackPanel root = new StackPanel();
		TextBlock title = Ui.Label("Quick toggles", 15.0, "Text", bold: true, display: true);
		title.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		root.Children.Add(title);
		TextBlock sub = Ui.Label("Drag between sections or click Dock / More to organize", 11.5, "TextFaint");
		sub.Margin = new Thickness(10.0, 2.0, 0.0, 10.0);
		root.Children.Add(sub);

		_dockHeader = Header("ON THE DOCK");
		_moreHeader = Header("MORE TOGGLES (DROP-UP)");
		_hiddenHeader = Header("HIDDEN");

		foreach (ToggleDef def in TogglesIsland.All)
		{
			_info.Add(BuildRow(def));
		}
		LayoutList(animate: false);

		root.Children.Add(Ui.SmoothScroll(new ScrollViewer
		{
			MaxHeight = 450.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = _rows
		}));
		Card.Child = root;
	}

	private static TextBlock Header(string text)
	{
		TextBlock tb = Ui.Label(text, 10.5, "TextFaint", bold: true);
		tb.Margin = new Thickness(8.0, 8.0, 0.0, 4.0);
		return tb;
	}

	private RowInfo BuildRow(ToggleDef def)
	{
		Color color = ThemeManager.Hex(def.Hue);
		TextBlock grip = new TextBlock
		{
			Text = "\ue76f",
			FontFamily = Ui.Icons,
			FontSize = 12.0,
			VerticalAlignment = VerticalAlignment.Center,
			Width = 22.0,
			TextAlignment = TextAlignment.Center,
			Cursor = Cursors.SizeNS,
			Background = Brushes.Transparent,
			Padding = new Thickness(0.0, 10.0, 0.0, 10.0)
		}.Gray().Res(TextBlock.ForegroundProperty, "TextFaint");

		Border badge = new Border
		{
			Width = 32.0,
			Height = 32.0,
			CornerRadius = new CornerRadius(16.0),
			Background = new SolidColorBrush(ThemeManager.WithAlpha(color, 0.18)),
			BorderBrush = new SolidColorBrush(ThemeManager.WithAlpha(color, 0.5)),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0)
		};
		badge.Child = new TextBlock
		{
			Text = def.Glyph,
			FontFamily = Ui.Icons,
			FontSize = 13.5,
			Foreground = new SolidColorBrush(color),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		}.Gray();

		TextBlock state = Ui.Label("", 11.0, "TextFaint");
		TextBlock moveLabel = Ui.Label("", 10.5, "AccentText", bold: true);
		Border moveChip = new Border
		{
			CornerRadius = new CornerRadius(7.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(7.0, 3.0, 7.0, 3.0),
			Margin = new Thickness(0.0, 0.0, 8.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = moveLabel
		}.Res(Border.BackgroundProperty, "Row").Res(Border.BorderBrushProperty, "IslandEdge");

		bool enabled = _s.Toggles.Contains(def.Id) || _s.TogglesMore.Contains(def.Id);
		ToggleButton sw = Ui.Switch(enabled, (bool on) =>
		{
			_s.Toggles.Remove(def.Id);
			_s.TogglesMore.Remove(def.Id);
			if (on)
			{
				_s.TogglesMore.Add(def.Id);
			}
			PersistAndSync(animate: true);
		});
		AutomationProperties.SetName(sw, "Enable " + def.Name);

		Grid grid = new Grid
		{
			Margin = new Thickness(4.0, 5.0, 8.0, 5.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		grid.Children.Add(grip);
		Grid.SetColumn(badge, 1);
		grid.Children.Add(badge);

		StackPanel labelStack = new StackPanel
		{
			Margin = new Thickness(10.0, 0.0, 6.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		labelStack.Children.Add(Ui.Label(def.Name, 13.0, "Text", bold: true));
		labelStack.Children.Add(state);
		Grid.SetColumn(labelStack, 2);
		grid.Children.Add(labelStack);

		Grid.SetColumn(moveChip, 3);
		grid.Children.Add(moveChip);

		Grid.SetColumn(sw, 4);
		grid.Children.Add(sw);

		Border row = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
			Child = grid,
			BorderThickness = new Thickness(1.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		Motion.Fx(row);
		row.Cursor = Cursors.Hand;

		RowInfo info = new RowInfo(def.Id, def, row, sw, moveChip, moveLabel, state, grip);
		moveChip.Press(() =>
		{
			if (_s.Toggles.Contains(def.Id))
			{
				_s.Toggles.Remove(def.Id);
				if (!_s.TogglesMore.Contains(def.Id))
				{
					_s.TogglesMore.Add(def.Id);
				}
			}
			else if (_s.TogglesMore.Contains(def.Id))
			{
				_s.TogglesMore.Remove(def.Id);
				if (!_s.Toggles.Contains(def.Id))
				{
					_s.Toggles.Add(def.Id);
				}
			}
			PersistAndSync(animate: true);
		}, 1.03, 0.95, moveChip);

		row.MouseLeftButtonUp += (_, _) =>
		{
			if (_drag == null && !sw.IsMouseOver && !grip.IsMouseOver && !moveChip.IsMouseOver)
			{
				sw.IsChecked = !sw.IsChecked;
			}
		};
		grip.MouseLeftButtonDown += (_, e) =>
		{
			StartDrag(info, e);
			e.Handled = true;
		};
		grip.MouseMove += (_, e) =>
		{
			if (_drag == info)
			{
				DragTo(e.GetPosition(_rows).Y);
			}
		};
		grip.MouseLeftButtonUp += (_, e) =>
		{
			if (_drag == info)
			{
				EndDrag();
				e.Handled = true;
			}
		};
		grip.LostMouseCapture += (_, _) =>
		{
			if (_drag == info)
			{
				EndDrag();
			}
		};
		Paint(info);
		return info;
	}

	private void PersistAndSync(bool animate)
	{
		_s.Save();
		foreach (RowInfo r in _info)
		{
			Paint(r);
		}
		LayoutList(animate);
		_changed();
		DockWindow.SyncTogglesAll();
	}

	private void Paint(RowInfo r)
	{
		bool onDock = _s.Toggles.Contains(r.Id);
		bool inMore = !onDock && _s.TogglesMore.Contains(r.Id);
		bool active = onDock || inMore;
		r.State.Text = (onDock ? "Shown on dock" : (inMore ? "In drop-up overflow" : "Hidden"));
		r.Grip.Visibility = (active ? Visibility.Visible : Visibility.Hidden);
		r.MoveChip.Visibility = (active ? Visibility.Visible : Visibility.Collapsed);
		r.MoveLabel.Text = (onDock ? "→ More" : "→ Dock");
		r.MoveChip.ToolTip = Ui.Tip(onDock ? "Move to More toggles" : "Move onto dock bar");
		Motion.To(r.Row, UIElement.OpacityProperty, active ? 1.0 : 0.58, 180.0, Motion.Out);
	}

	private void LayoutList(bool animate)
	{
		Dictionary<string, double> oldY = animate
			? _info.ToDictionary(r => r.Id, r => SlotY(r.Row))
			: new Dictionary<string, double>();

		List<RowInfo> dockRows = _s.Toggles
			.Select(id => _info.FirstOrDefault(r => r.Id == id))
			.OfType<RowInfo>()
			.ToList();
		List<RowInfo> moreRows = _s.TogglesMore
			.Where(id => !_s.Toggles.Contains(id))
			.Select(id => _info.FirstOrDefault(r => r.Id == id))
			.OfType<RowInfo>()
			.ToList();
		List<RowInfo> hiddenRows = _info
			.Where(r => !_s.Toggles.Contains(r.Id) && !_s.TogglesMore.Contains(r.Id))
			.ToList();

		_rows.Children.Clear();
		_rows.Children.Add(_dockHeader);
		foreach (RowInfo r in dockRows)
		{
			_rows.Children.Add(r.Row);
		}
		_rows.Children.Add(_moreHeader);
		foreach (RowInfo r in moreRows)
		{
			_rows.Children.Add(r.Row);
		}
		if (hiddenRows.Count > 0)
		{
			_rows.Children.Add(_hiddenHeader);
			foreach (RowInfo r in hiddenRows)
			{
				_rows.Children.Add(r.Row);
			}
		}

		if (!animate)
		{
			return;
		}
		_rows.UpdateLayout();
		foreach (RowInfo r in _info)
		{
			if (oldY.TryGetValue(r.Id, out double y))
			{
				Slide(r.Row, y);
			}
		}
	}

	private static double SlotY(FrameworkElement e)
	{
		return LayoutInformation.GetLayoutSlot(e).Y;
	}

	private static void Slide(FrameworkElement row, double fromY)
	{
		double delta = fromY - SlotY(row);
		if (Math.Abs(delta) >= 0.5)
		{
			TranslateTransform item = Motion.Fx(row).Move;
			Motion.To(item, TranslateTransform.YProperty, 0.0, 260.0, Motion.Out, null, delta + item.Y);
		}
	}

	private void StartDrag(RowInfo info, MouseButtonEventArgs e)
	{
		if (!_s.Toggles.Contains(info.Id) && !_s.TogglesMore.Contains(info.Id))
		{
			return;
		}
		_drag = info;
		_grab = e.GetPosition(_rows).Y - SlotY(info.Row);
		info.Grip.CaptureMouse();
		Panel.SetZIndex(info.Row, 10);
		info.Row.Res(Border.BorderBrushProperty, "Accent");
		ScaleTransform scale = Motion.Fx(info.Row).Scale;
		Motion.To(scale, ScaleTransform.ScaleXProperty, 1.02, 180.0, Motion.Out);
		Motion.To(scale, ScaleTransform.ScaleYProperty, 1.02, 180.0, Motion.Out);
	}

	private void DragTo(double pointerY)
	{
		if (_drag == null)
		{
			return;
		}
		Border row = _drag.Row;
		int limitIndex = _rows.Children.Contains(_hiddenHeader) ? _rows.Children.IndexOf(_hiddenHeader) : _rows.Children.Count;
		double midY = pointerY - _grab + row.ActualHeight / 2.0;

		int targetIdx = 1;
		for (int i = 1; i < limitIndex; i++)
		{
			UIElement el = _rows.Children[i];
			if (el == row)
			{
				continue;
			}
			FrameworkElement fe = (FrameworkElement)el;
			double feMid = SlotY(fe) + fe.ActualHeight / 2.0;
			if (feMid < midY)
			{
				targetIdx = i + 1;
			}
		}
		int curIdx = _rows.Children.IndexOf(row);
		if (targetIdx > curIdx)
		{
			targetIdx--;
		}
		targetIdx = Math.Clamp(targetIdx, 1, Math.Max(1, limitIndex - 1));
		if (targetIdx != curIdx)
		{
			Dictionary<Border, double> slots = _info.Where(r => r.Row != row).ToDictionary(r => r.Row, r => SlotY(r.Row));
			_rows.Children.RemoveAt(curIdx);
			_rows.Children.Insert(targetIdx, row);
			_rows.UpdateLayout();
			foreach (var (rBorder, fy) in slots)
			{
				Slide(rBorder, fy);
			}
		}
		TranslateTransform move = Motion.Fx(row).Move;
		move.BeginAnimation(TranslateTransform.YProperty, null);
		move.Y = pointerY - _grab - SlotY(row);
	}

	private void EndDrag()
	{
		RowInfo? drag = _drag;
		if (drag == null)
		{
			return;
		}
		_drag = null;
		if (drag.Grip.IsMouseCaptured)
		{
			drag.Grip.ReleaseMouseCapture();
		}
		Panel.SetZIndex(drag.Row, 0);
		drag.Row.Res(Border.BorderBrushProperty, "IslandEdge");
		var (scale, move) = Motion.Fx(drag.Row);
		Motion.To(scale, ScaleTransform.ScaleXProperty, 1.0, 200.0, Motion.Out);
		Motion.To(scale, ScaleTransform.ScaleYProperty, 1.0, 200.0, Motion.Out);
		Motion.To(move, TranslateTransform.YProperty, 0.0, 220.0, Motion.Out);

		int moreHeaderIdx = _rows.Children.IndexOf(_moreHeader);
		int hiddenHeaderIdx = (_rows.Children.Contains(_hiddenHeader) ? _rows.Children.IndexOf(_hiddenHeader) : _rows.Children.Count);
		List<string> newDock = new List<string>();
		List<string> newMore = new List<string>();
		for (int i = 0; i < hiddenHeaderIdx; i++)
		{
			if (_rows.Children[i] is Border b)
			{
				RowInfo? info = _info.FirstOrDefault(r => r.Row == b);
				if (info != null)
				{
					if (i < moreHeaderIdx)
					{
						newDock.Add(info.Id);
					}
					else
					{
						newMore.Add(info.Id);
					}
				}
			}
		}
		bool same = newDock.SequenceEqual(_s.Toggles) && newMore.SequenceEqual(_s.TogglesMore);
		_s.Toggles = newDock;
		_s.TogglesMore = newMore;
		foreach (RowInfo r in _info)
		{
			Paint(r);
		}
		LayoutList(animate: false);
		if (!same)
		{
			_s.Save();
			_changed();
			DockWindow.SyncTogglesAll();
		}
	}
}
