using System;
using System.Windows;
using System.Windows.Controls;

namespace Tabby.Dock;

internal static class PanelParts
{
	public static (Grid Header, Border Badge, TextBlock Status) Header(string glyph, string title, FrameworkElement? trailing = null)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(4.0, 2.0, 2.0, 12.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		Border border = new Border
		{
			Width = 40.0,
			Height = 40.0,
			CornerRadius = new CornerRadius(20.0),
			BorderThickness = new Thickness(1.0),
			Child = Ui.Icon(glyph, 16.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		grid.Children.Add(border);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(12.0, 0.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(Ui.Label(title, 15.0, "Text", bold: true, display: true));
		TextBlock textBlock = Ui.Label("", 12.0, "TextFaint");
		stackPanel.Children.Add(textBlock);
		Grid.SetColumn(stackPanel, 1);
		grid.Children.Add(stackPanel);
		if (trailing != null)
		{
			Grid.SetColumn(trailing, 2);
			grid.Children.Add(trailing);
		}
		return (Header: grid, Badge: border, Status: textBlock);
	}

	public static void PaintBadge(Border badge, bool on)
	{
		if (on)
		{
			badge.Res(Border.BackgroundProperty, "AccentSoft");
			badge.Res(Border.BorderBrushProperty, "Accent");
			((TextBlock)badge.Child).Res(TextBlock.ForegroundProperty, "AccentText");
		}
		else
		{
			badge.Res(Border.BackgroundProperty, "Field");
			badge.Res(Border.BorderBrushProperty, "IslandEdge");
			((TextBlock)badge.Child).Res(TextBlock.ForegroundProperty, "TextDim");
		}
	}

	public static Border Card(UIElement child)
	{
		return new Border
		{
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(4.0),
			Child = child,
			Margin = new Thickness(0.0, 0.0, 0.0, 4.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
	}

	public static TextBlock Note(string text)
	{
		TextBlock textBlock = Ui.Label(text, 12.0, "TextFaint");
		textBlock.Margin = new Thickness(10.0, 8.0, 10.0, 8.0);
		textBlock.TextWrapping = TextWrapping.Wrap;
		return textBlock;
	}

	public static Border Link(string text, Action click)
	{
		TextBlock element = Ui.Label(text, 12.0, "TextDim");
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Left,
			IsHitTestVisible = false
		};
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(new TextBlock
		{
			Text = "\ue76c",
			FontFamily = Ui.Icons,
			FontSize = 9.0,
			Margin = new Thickness(6.0, 1.0, 0.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		}.Gray().Res(TextBlock.ForegroundProperty, "TextFaint"));
		Border border = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(10.0, 7.0, 10.0, 7.0),
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0),
			Child = stackPanel
		};
		return border.Press(click, 1.0, 0.97, border);
	}

	public static string Bars(int bars)
	{
		if (bars < 4)
		{
			return bars switch
			{
				3 => "\ue874", 
				2 => "\ue873", 
				_ => "\ue872", 
			};
		}
		return "\ue701";
	}
}
