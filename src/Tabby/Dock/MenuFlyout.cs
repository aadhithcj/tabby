using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class MenuFlyout : Flyout
{
	public MenuFlyout(IEnumerable<MenuEntry?> items, string? header = null, ImageSource? icon = null, Action? headerAct = null)
		: this(items.ToList(), header, icon, headerAct)
	{
	}

	private MenuFlyout(List<MenuEntry?> items, string? header, ImageSource? icon, Action? headerAct)
		: base(items.Any((MenuEntry i) => i?.Icon != null) ? 300 : 236)
	{
		MenuFlyout menuFlyout = this;
		Reusable = false;
		CardGap = 3.0;
		Card.Padding = new Thickness(0.0);
		Card.CornerRadius = new CornerRadius(16.0);
		StackPanel stackPanel = new StackPanel();
		if (header != null)
		{
			StackPanel stackPanel2 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Margin = new Thickness(10.0, 8.0, 10.0, 8.0)
			};
			if (icon != null)
			{
				stackPanel2.Children.Add(new Image
				{
					Source = icon,
					Width = 20.0,
					Height = 20.0,
					Margin = new Thickness(0.0, 0.0, 10.0, 0.0)
				});
			}
			stackPanel2.Children.Add(Ui.Label(header, 13.0, "Text", bold: true));
			Border border = new Border
			{
				CornerRadius = new CornerRadius(10.0),
				Child = stackPanel2,
				Margin = new Thickness(6.0, 6.0, 6.0, -4.0)
			};
			if (headerAct != null)
			{
				border.Press(() =>
				{
					menuFlyout.Dismiss(instant: true);
					headerAct();
				}, 1.0, 0.98, border);
				border.ToolTip = Ui.Tip("Open a new window");
			}
			stackPanel.Children.Add(border);
			stackPanel.Children.Add(Ui.Divider());
			UIElementCollection children = stackPanel.Children;
			((Border)children[children.Count - 1]).Margin = new Thickness(12.0, 6.0, 12.0, 0.0);
		}
		StackPanel stackPanel3 = null;
		foreach (MenuEntry item in items)
		{
			if ((object)item == null || item.IsHeader)
			{
				stackPanel3 = null;
			}
			if ((object)item == null)
			{
				Border border2 = Ui.Divider();
				border2.Margin = new Thickness(12.0, 0.0, 12.0, 0.0);
				stackPanel.Children.Add(border2);
				continue;
			}
			UIElement trailing = (item.Check ? Ui.Icon("\ue73e", 12.0, "Accent") : null);
			if (item.IsHeader)
			{
				TextBlock textBlock = Ui.Label(item.Text.ToUpperInvariant(), 10.5, "TextFaint", bold: true);
				if (!item.Folds)
				{
					textBlock.Margin = new Thickness(18.0, 8.0, 18.0, 2.0);
					stackPanel.Children.Add(textBlock);
					continue;
				}
				Grid grid = new Grid
				{
					Margin = new Thickness(12.0, 4.0, 12.0, 0.0)
				};
				grid.ColumnDefinitions.Add(new ColumnDefinition());
				grid.ColumnDefinitions.Add(new ColumnDefinition
				{
					Width = GridLength.Auto
				});
				textBlock.VerticalAlignment = VerticalAlignment.Center;
				grid.Children.Add(textBlock);
				RotateTransform turn = new RotateTransform((!item.Open) ? (-90) : 0);
				TextBlock textBlock2 = Ui.Icon("\ue70d", 9.0, "TextFaint");
				textBlock2.VerticalAlignment = VerticalAlignment.Center;
				textBlock2.RenderTransformOrigin = new Point(0.5, 0.5);
				textBlock2.RenderTransform = turn;
				Grid.SetColumn(textBlock2, 1);
				grid.Children.Add(textBlock2);
				Border border3 = new Border
				{
					CornerRadius = new CornerRadius(8.0),
					Padding = new Thickness(6.0, 5.0, 6.0, 5.0),
					Child = grid,
					Margin = new Thickness(6.0, 2.0, 6.0, 2.0)
				};
				StackPanel group = new StackPanel();
				Border box = new Border
				{
					Child = group,
					ClipToBounds = true
				};
				if (!item.Open)
				{
					box.Height = 0.0;
					group.Opacity = 0.0;
				}
				bool open = item.Open;
				border3.Press(() =>
				{
					open = !open;
					item.Act();
					group.Measure(new Size((box.ActualWidth > 0.0) ? box.ActualWidth : double.PositiveInfinity, double.PositiveInfinity));
					double height = group.DesiredSize.Height;
					double actualHeight = box.ActualHeight;
					Motion.To(turn, RotateTransform.AngleProperty, (!open) ? (-90) : 0, 220.0, Motion.Out);
					Motion.To(group, UIElement.OpacityProperty, open ? 1 : 0, open ? 260 : 140, Motion.Out);
					Motion.To(box, FrameworkElement.HeightProperty, open ? height : 0.0, 260.0, Motion.Smooth, () =>
					{
						if (open)
						{
							box.BeginAnimation(FrameworkElement.HeightProperty, null);
							box.Height = double.NaN;
						}
					}, actualHeight);
				}, 1.0, 0.98, border3);
				stackPanel.Children.Add(border3);
				stackPanel.Children.Add(box);
				stackPanel3 = group;
				continue;
			}
			Action side = item.Side;
			if (side != null)
			{
				Border border4 = new Border
				{
					Width = 26.0,
					Height = 26.0,
					CornerRadius = new CornerRadius(8.0),
					Margin = new Thickness(6.0, -4.0, -4.0, -4.0),
					Child = Ui.Icon(item.SideGlyph ?? "\ue718", 11.0, "TextDim"),
					ToolTip = ((item.SideTip == null) ? null : Ui.Tip(item.SideTip))
				};
				border4.Press(() =>
				{
					menuFlyout.Dismiss(instant: true);
					side();
				}, 1.1, 0.88, border4);
				trailing = border4;
			}
			Border border5 = Ui.Row(item.Glyph, item.Text, null, null, trailing, item.Danger ? "Danger" : "TextDim");
			if (border5.Child is Grid grid2 && grid2.Children[1] is StackPanel stackPanel4 && stackPanel4.Children[0] is TextBlock textBlock3)
			{
				if (item.Danger)
				{
					textBlock3.Res(TextBlock.ForegroundProperty, "Danger");
				}
				textBlock3.TextTrimming = TextTrimming.CharacterEllipsis;
				Task<ImageSource> icon2 = item.Icon;
				if (icon2 != null && grid2.Children[0] is FrameworkElement glyph)
				{
					ShowIcon(grid2, glyph, icon2);
				}
			}
			if (item.Tip != null)
			{
				border5.ToolTip = Ui.Tip(item.Tip);
			}
			Border border6 = new Border
			{
				Child = border5,
				Padding = new Thickness(6.0, 0.0, 6.0, 0.0)
			};
			border6.Press(() =>
			{
				menuFlyout.Dismiss(instant: true);
				item.Act();
			}, 1.0, 0.98, border5);
			if (stackPanel3 != null && item.Icon == null)
			{
				stackPanel3 = null;
			}
			(stackPanel3 ?? stackPanel).Children.Add(border6);
		}
		List<FrameworkElement> list = stackPanel.Children.Cast<FrameworkElement>().ToList();
		for (int num = 0; num < list.Count; num++)
		{
			if (list[num] is Border border7 && border7.Child is Border)
			{
				bool flag = num > 0 && (!(list[num - 1] is Border border8) || !(border8.Child is Border));
				bool flag2 = num < list.Count - 1 && (!(list[num + 1] is Border border9) || !(border9.Child is Border));
				double top = ((num == 0) ? 6 : (flag ? 4 : 0));
				double bottom = ((num == list.Count - 1) ? 6 : (flag2 ? 4 : 0));
				border7.Padding = new Thickness(6.0, top, 6.0, bottom);
			}
		}
		Card.Child = stackPanel;
	}

	private static async Task ShowIcon(Grid grid, FrameworkElement glyph, Task<ImageSource?> icon)
	{
		ImageSource imageSource;
		try
		{
			imageSource = await icon;
		}
		catch (Exception)
		{
			return;
		}
		if (imageSource != null && grid.Children.Contains(glyph))
		{
			Image image = new Image
			{
				Source = imageSource,
				Width = 16.0,
				Height = 16.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Center
			};
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			grid.Children.Remove(glyph);
			grid.Children.Insert(0, image);
		}
	}

	public static void Show(FrameworkElement anchor, IEnumerable<MenuEntry?> items, string? header = null, ImageSource? icon = null, double? atX = null, Action? headerAct = null)
	{
		new MenuFlyout(items, header, icon, headerAct).ShowAt(anchor, atX);
	}

	public static double MouseX(Visual relativeTo)
	{
		Win32.GetCursorPos(out var point);
		return (double)point.X / VisualTreeHelper.GetDpi(relativeTo).DpiScaleX;
	}
}
