using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Tabby.Dock;

internal static class WidgetParts
{
	public static Border Round(string glyph, double size, Action click, string tip, bool primary = false)
	{
		TextBlock textBlock = Ui.Icon(glyph, Math.Round(size * 0.38));
		if (primary)
		{
			textBlock.Foreground = new SolidColorBrush((ThemeManager.Luma(Ui.AccentColor) > 0.6) ? Color.FromRgb(22, 23, 28) : Colors.White);
		}
		Border border = new Border
		{
			Width = size,
			Height = size,
			CornerRadius = new CornerRadius(size / 2.0),
			Child = textBlock,
			ToolTip = Ui.Tip(tip),
			BorderThickness = new Thickness((!primary) ? 1 : 0)
		};
		if (primary)
		{
			border.Res(Border.BackgroundProperty, "Accent");
		}
		else
		{
			border.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		}
		return border.Press(click, 1.08, 0.88, primary ? null : border);
	}

	public static TextBlock Center(TextBlock t)
	{
		t.HorizontalAlignment = HorizontalAlignment.Center;
		t.TextAlignment = TextAlignment.Center;
		return t;
	}
}
