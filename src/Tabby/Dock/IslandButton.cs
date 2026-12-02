using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Tabby.Dock;

public class IslandButton : Border
{
	protected readonly Grid Body = new Grid();

	protected readonly Border Wash = new Border();

	public static double Reach { get; set; }

	public static double ReachUp { get; set; }

	protected virtual MenuEntry? SettingsEntry => null;

	public static Rectangle Apron()
	{
		return new Rectangle
		{
			Fill = Brushes.Transparent,
			Margin = new Thickness(0.0, 0.0 - Math.Max(0.0, ReachUp), 0.0, 0.0 - Math.Max(0.0, Reach) - 1.0)
		};
	}

	public IslandButton(Metrics m)
	{
		CornerRadius = new CornerRadius(m.Radius);
		BorderThickness = new Thickness(1.0);
		this.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
		Height = m.Island;
		Wash.CornerRadius = new CornerRadius(Math.Max(0.0, m.Radius - 1.0));
		if (Reach > 0.0)
		{
			Body.Children.Add(Apron());
		}
		Body.Children.Add(Wash);
		Child = Body;
		this.Press(() =>
		{
			OnClick();
		}, 1.0, 0.96, null, () =>
		{
			OnRightClick();
		}, onDown: true);
		Ui.Spotlight(this, Wash);
	}

	protected virtual void OnClick()
	{
	}

	protected virtual void OnRightClick()
	{
		List<MenuEntry> list = new List<MenuEntry>();
		MenuEntry settingsEntry = SettingsEntry;
		if ((object)settingsEntry != null)
		{
			list.Add(settingsEntry);
		}
		DockWindow.AddCustomize(list, this);
		MenuFlyout.Show(this, list, null, null, MenuFlyout.MouseX(this));
	}

	protected static MenuEntry WindowsPage(string glyph, string text, string uri)
	{
		return new MenuEntry(glyph, text, () =>
		{
			SystemState.Open(uri);
		});
	}

	public static void FillWash(Border wash, Metrics m)
	{
		double num = (ThemeManager.Minimal ? Math.Max(0.0, m.Pad - 1.0) : 0.0);
		double num2 = (ThemeManager.Minimal ? Math.Round(m.Gap / 2.0) : 0.0);
		wash.Margin = new Thickness(-1.0 - num2, -1.0 - num, -1.0 - num2, -1.0 - num);
		wash.CornerRadius = new CornerRadius(m.Radius + num);
	}

	public static double WashGrowX(Metrics m)
	{
		if (!ThemeManager.Minimal)
		{
			return 0.0;
		}
		return Math.Round(m.Gap / 2.0);
	}
}
