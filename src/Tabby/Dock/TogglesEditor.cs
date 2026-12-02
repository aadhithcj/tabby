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
	private sealed record RowInfo(string Id, Border Row, ToggleButton Switch, TextBlock State, TextBlock Grip);

	private readonly DockSettings _s;

	private readonly Action _changed;

	private readonly StackPanel _rows = new StackPanel();

	private readonly List<RowInfo> _info = new List<RowInfo>();

	private RowInfo? _drag;

	private double _grab;

	public TogglesEditor(DockSettings s, Action changed)
		: base(352.0)
	{
		_s = s;
		_changed = changed;
		Card.Padding = new Thickness(10.0, 14.0, 10.0, 10.0);
		StackPanel stackPanel = new StackPanel();
		TextBlock textBlock = Ui.Label("Quick toggles", 15.0, "Text", bold: true, display: true);
		textBlock.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		stackPanel.Children.Add(textBlock);
		TextBlock textBlock2 = Ui.Label("Drag to reorder · switch to show or hide", 12.0, "TextFaint");
		textBlock2.Margin = new Thickness(10.0, 1.0, 0.0, 10.0);
		stackPanel.Children.Add(textBlock2);
		ToggleDef[] all = TogglesIsland.All;
		foreach (ToggleDef def in all)
		{
			_info.Add(BuildRow(def));
		}
		foreach (RowInfo item in Ordered())
		{
			_rows.Children.Add(item.Row);
		}
		stackPanel.Children.Add(_rows);
		Card.Child = stackPanel;
	}

	private IEnumerable<RowInfo> Ordered()
	{
		return (from r in _info
			where _s.Toggles.Contains(r.Id)
			orderby _s.Toggles.IndexOf(r.Id)
			select r).Concat(_info.Where((RowInfo r) => !_s.Toggles.Contains(r.Id)));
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
		Border border = new Border
		{
			Width = 34.0,
			Height = 34.0,
			CornerRadius = new CornerRadius(17.0),
			Background = new SolidColorBrush(ThemeManager.WithAlpha(color, 0.18)),
			BorderBrush = new SolidColorBrush(ThemeManager.WithAlpha(color, 0.5)),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0)
		};
		border.Child = new TextBlock
		{
			Text = def.Glyph,
			FontFamily = Ui.Icons,
			FontSize = 14.0,
			Foreground = new SolidColorBrush(color),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		}.Gray();
		TextBlock textBlock = Ui.Label("", 11.5, "TextFaint");
		bool flag = _s.Toggles.Contains(def.Id);
		ToggleButton sw = null;
		sw = Ui.Switch(flag, (bool on) =>
		{
			_s.Toggles.Remove(def.Id);
			if (on)
			{
				_s.Toggles.Add(def.Id);
			}
			_s.Save();
			Paint(_info.First((RowInfo r) => r.Id == def.Id));
			Reflow();
			_changed();
		});
		AutomationProperties.SetName(sw, "Show " + def.Name + " on the dock");
		Grid grid = new Grid
		{
			Margin = new Thickness(4.0, 6.0, 8.0, 6.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(grip);
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(Ui.Label(def.Name, 13.5, "Text", bold: true));
		stackPanel.Children.Add(textBlock);
		Grid.SetColumn(stackPanel, 2);
		grid.Children.Add(stackPanel);
		Grid.SetColumn(sw, 3);
		grid.Children.Add(sw);
		Border border2 = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
			Child = grid,
			BorderThickness = new Thickness(1.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		Motion.Fx(border2);
		border2.Cursor = Cursors.Hand;
		RowInfo info = new RowInfo(def.Id, border2, sw, textBlock, grip);
		border2.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			if ((object)_drag == null && !sw.IsMouseOver && !grip.IsMouseOver)
			{
				sw.IsChecked = !sw.IsChecked;
			}
		};
		grip.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			StartDrag(info, e);
			e.Handled = true;
		};
		grip.MouseMove += (object _, MouseEventArgs e) =>
		{
			if (_drag == info)
			{
				DragTo(e.GetPosition(_rows).Y);
			}
		};
		grip.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			if (_drag == info)
			{
				EndDrag();
				e.Handled = true;
			}
		};
		grip.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			if (_drag == info)
			{
				EndDrag();
			}
		};
		Paint(info);
		return info;
	}

	private void Paint(RowInfo r)
	{
		bool flag = _s.Toggles.Contains(r.Id);
		r.State.Text = (flag ? "Shown on dock" : "Hidden");
		r.Grip.Visibility = ((!flag) ? Visibility.Hidden : Visibility.Visible);
		Motion.To(r.Row, UIElement.OpacityProperty, flag ? 1.0 : 0.62, 200.0, Motion.Out);
	}

	private void Reflow()
	{
		Dictionary<string, double> dictionary = _info.ToDictionary((RowInfo r) => r.Id, (RowInfo r) => SlotY(r.Row));
		_rows.Children.Clear();
		foreach (RowInfo item in Ordered())
		{
			_rows.Children.Add(item.Row);
		}
		_rows.UpdateLayout();
		foreach (RowInfo item2 in _info)
		{
			Slide(item2.Row, dictionary[item2.Id]);
		}
	}

	private static double SlotY(FrameworkElement e)
	{
		return LayoutInformation.GetLayoutSlot(e).Y;
	}

	private void Slide(FrameworkElement row, double fromY)
	{
		double num = fromY - SlotY(row);
		if (!(Math.Abs(num) < 0.5))
		{
			TranslateTransform item = Motion.Fx(row).Move;
			Motion.To(item, TranslateTransform.YProperty, 0.0, 460.0, Motion.Spring, null, num + item.Y);
		}
	}

	private void StartDrag(RowInfo info, MouseButtonEventArgs e)
	{
		if (_s.Toggles.Contains(info.Id))
		{
			_drag = info;
			_grab = e.GetPosition(_rows).Y - SlotY(info.Row);
			info.Grip.CaptureMouse();
			Panel.SetZIndex(info.Row, 10);
			info.Row.Res(Border.BorderBrushProperty, "Accent");
			ScaleTransform item = Motion.Fx(info.Row).Scale;
			Motion.To(item, ScaleTransform.ScaleXProperty, 1.03, 260.0, Motion.Spring);
			Motion.To(item, ScaleTransform.ScaleYProperty, 1.03, 260.0, Motion.Spring);
		}
	}

	private void DragTo(double pointerY)
	{
		if ((object)_drag == null)
		{
			return;
		}
		Border row = _drag.Row;
		int num = Enumerable.Count(_s.Toggles, (string id) => _info.Any((RowInfo r) => r.Id == id));
		double num2 = pointerY - _grab + row.ActualHeight / 2.0;
		int num3 = 0;
		for (int num4 = 0; num4 < num; num4++)
		{
			FrameworkElement frameworkElement = (FrameworkElement)_rows.Children[num4];
			if (frameworkElement != row && SlotY(frameworkElement) + frameworkElement.ActualHeight / 2.0 < num2)
			{
				num3++;
			}
		}
		num3 = Math.Clamp(num3, 0, num - 1);
		int num5 = _rows.Children.IndexOf(row);
		if (num3 != num5)
		{
			Dictionary<Border, double> dictionary = _info.Where((RowInfo r) => r.Row != row).ToDictionary((RowInfo r) => r.Row, (RowInfo r) => SlotY(r.Row));
			_rows.Children.RemoveAt(num5);
			_rows.Children.Insert(num3, row);
			_rows.UpdateLayout();
			foreach (var (row2, fromY) in dictionary)
			{
				Slide(row2, fromY);
			}
		}
		TranslateTransform item = Motion.Fx(row).Move;
		item.BeginAnimation(TranslateTransform.YProperty, null);
		item.Y = pointerY - _grab - SlotY(row);
	}

	private void EndDrag()
	{
		RowInfo drag = _drag;
		if ((object)drag == null)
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
		var (target, target2) = Motion.Fx(drag.Row);
		Motion.To(target, ScaleTransform.ScaleXProperty, 1.0, 420.0, Motion.Spring);
		Motion.To(target, ScaleTransform.ScaleYProperty, 1.0, 420.0, Motion.Spring);
		Motion.To(target2, TranslateTransform.YProperty, 0.0, 460.0, Motion.Spring);
		List<string> list = (from b in _rows.Children.OfType<Border>()
			select _info.First((RowInfo r) => r.Row == b).Id).Where(_s.Toggles.Contains).ToList();
		if (!list.SequenceEqual(_s.Toggles))
		{
			_s.Toggles = list;
			_s.Save();
			_changed();
		}
	}
}
