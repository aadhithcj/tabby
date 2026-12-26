using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;

namespace Tabby.Dock;

public static class PanelMenu
{
	public sealed record Entry(string Glyph, string Text, Action Act, string? Keys = null, string? Confirm = null, bool Danger = false);

	private static Popup? _open;

	private static Action? _unhook;

	public static bool IsOpen => _open?.IsOpen ?? false;

	public static void Show(FrameworkElement anchor, IEnumerable<(string Glyph, string Text, string? Keys, Action Act)> items, Action? closed = null)
	{
		Show(anchor, items.Select(((string Glyph, string Text, string Keys, Action Act) i) => new Entry(i.Glyph, i.Text, i.Act, i.Keys)), null, closed);
	}

	public static void Show(FrameworkElement anchor, IEnumerable<Entry?> items, FrameworkElement? header = null, Action? closed = null, bool above = false)
	{
		Close();
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(5.0)
		};
		if (header != null)
		{
			header.Margin = new Thickness(10.0, 7.0, 10.0, 4.0);
			stackPanel.Children.Add(header);
			Border border = Ui.Divider();
			border.Margin = new Thickness(6.0, 4.0, 6.0, 3.0);
			stackPanel.Children.Add(border);
		}
		foreach (Entry item in items)
		{
			if ((object)item == null)
			{
				continue;
			}
			TextBlock textBlock = ((item.Keys == null) ? null : Ui.Label(item.Keys, 11.0, "TextFaint"));
			if (textBlock != null)
			{
				textBlock.VerticalAlignment = VerticalAlignment.Center;
				textBlock.Margin = new Thickness(18.0, 0.0, 0.0, 0.0);
			}
			bool armed = false;
			TextBlock title = null;
			Border border2 = Ui.Row(item.Glyph, item.Text, () =>
			{
				if (item.Confirm != null && !armed)
				{
					armed = true;
					if (title != null)
					{
						title.Text = item.Confirm;
					}
				}
				else
				{
					Close();
					item.Act();
				}
			}, null, textBlock, item.Danger ? "Danger" : "TextDim");
			Grid grid = (Grid)border2.Child;
			grid.Margin = new Thickness(8.0, 6.0, 10.0, 6.0);
			StackPanel? stackPanel2 = grid.Children.OfType<StackPanel>().FirstOrDefault();
			title = ((stackPanel2 != null) ? stackPanel2.Children.OfType<TextBlock>().FirstOrDefault() : null);
			if (item.Danger)
			{
				title?.Res(TextBlock.ForegroundProperty, "Danger");
			}
			stackPanel.Children.Add(border2);
		}
		Border border3 = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(1.0),
			Child = stackPanel,
			MinWidth = 210.0,
			MaxWidth = 320.0
		}.Res(Border.BackgroundProperty, "SubMenu").Res(Border.BorderBrushProperty, "FlyoutEdge");
		Ui.SmoothText(border3, clearType: true);
		Border element = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Effect = Ui.Shadow(18.0, 5.0, 0.45),
			IsHitTestVisible = false
		}.Res(Border.BackgroundProperty, "SubMenu");
		Grid host = new Grid
		{
			Margin = new Thickness(10.0, 4.0, 16.0, 18.0)
		};
		host.Children.Add(element);
		host.Children.Add(border3);
		TextElement.SetFontFamily(host, Ui.Body);
		host.SetResourceReference(TextElement.FontWeightProperty, "PanelWeight");
		Popup menu = (_open = new Popup
		{
			Child = host,
			AllowsTransparency = true,
			StaysOpen = false,
			PlacementTarget = anchor,
			Placement = PlacementMode.MousePoint,
			PopupAnimation = PopupAnimation.Fade,
			HorizontalOffset = -10.0,
			VerticalOffset = -4.0
		});
		if (above)
		{
			Thickness m = host.Margin;
			menu.Placement = PlacementMode.Custom;
			Popup popup = menu;
			double horizontalOffset = (menu.VerticalOffset = 0.0);
			popup.HorizontalOffset = horizontalOffset;
			menu.CustomPopupPlacementCallback = (Size size, Size target, Point _) =>
			{
				double dpiScaleX = VisualTreeHelper.GetDpi(anchor).DpiScaleX;
				double x = target.Width / 2.0 - (m.Left + (size.Width / dpiScaleX - m.Left - m.Right) / 2.0) * dpiScaleX;
				double num2 = 6.0 * dpiScaleX;
				return new CustomPopupPlacement[2]
				{
					new CustomPopupPlacement(new Point(x, 0.0 - size.Height + (m.Bottom - 0.0) * dpiScaleX - num2), PopupPrimaryAxis.Horizontal),
					new CustomPopupPlacement(new Point(x, target.Height - m.Top * dpiScaleX + num2), PopupPrimaryAxis.Horizontal)
				};
			};
		}
		menu.Opened += (object? _, EventArgs _) =>
		{
			if (PresentationSource.FromVisual(host) is HwndSource hwndSource)
			{
				Win32.AddExStyle(hwndSource.Handle, 134217728L, 0L);
			}
			if (Motion.On)
			{
				Motion.To(host, UIElement.OpacityProperty, 1.0, 120.0, Motion.Out, null, 0.0);
				ScaleTransform st = Motion.Fx(host, 0.5, above ? 1.0 : 0.0).Scale;
				Motion.To(st, ScaleTransform.ScaleXProperty, 1.0, 180.0, Motion.Out, null, 0.96);
				Motion.To(st, ScaleTransform.ScaleYProperty, 1.0, 180.0, Motion.Out, null, 0.96);
			}
		};
		Window owner = Window.GetWindow(anchor);
		if (owner != null)
		{
			EventHandler gone = (object? _, EventArgs _) =>
			{
				Close();
			};
			owner.Deactivated += gone;
			_unhook = () =>
			{
				owner.Deactivated -= gone;
			};
		}
		menu.Closed += (object? _, EventArgs _) =>
		{
			if (_open == menu)
			{
				_open = null;
				_unhook?.Invoke();
				_unhook = null;
			}
			closed?.Invoke();
		};
		menu.IsOpen = true;
	}

	public static void Close()
	{
		if (_open != null)
		{
			Popup? open = _open;
			_open = null;
			_unhook?.Invoke();
			_unhook = null;
			open.IsOpen = false;
		}
	}

	public static FrameworkElement Header(ImageSource? icon, string name, string? sub = null)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		if (icon != null)
		{
			Image image = new Image
			{
				Source = icon,
				Width = 20.0,
				Height = 20.0,
				Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
				VerticalAlignment = VerticalAlignment.Center
			};
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			grid.Children.Add(image);
		}
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock textBlock = Ui.Label(name, 13.0, "Text", bold: true);
		textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		stackPanel.Children.Add(textBlock);
		if (sub != null)
		{
			TextBlock textBlock2 = Ui.Label(sub, 11.0, "TextFaint");
			textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
			stackPanel.Children.Add(textBlock2);
		}
		Grid.SetColumn(stackPanel, 1);
		grid.Children.Add(stackPanel);
		return grid;
	}
}
