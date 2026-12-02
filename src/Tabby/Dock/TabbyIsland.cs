using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Tabby.Dock;

public sealed class TabbyIsland : Border
{
	public TabbyIsland(Metrics m, double reachLeft, double reachDown)
	{
		CornerRadius = new CornerRadius(m.Radius);
		BorderThickness = new Thickness(1.0);
		Height = m.Island;
		this.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
		double uniformRadius = Math.Max(0.0, m.Radius - 1.0);
		Logo logo = new Logo(Ui.Px(Math.Min(m.Island * 0.66, m.Icon * 1.0)));
		Border tabby = Cell(logo, new CornerRadius(uniformRadius), reachLeft, reachDown, 1.05);
		IslandButton.FillWash(tabby, m);
		tabby.Width = m.Island + 2.0 * IslandButton.WashGrowX(m);
		tabby.ToolTip = Ui.Tip("Tabby", "Apps, search and power");
		ToolTipService.SetInitialShowDelay(tabby, 900);
		tabby.Press(() =>
		{
			Flyout.Toggle("launcher", tabby, () => new LauncherPanel());
		}, 1.0, 1.0, null, () =>
		{
			DockWindow.Of(this)?.ShowDockMenu(this, atMouse: true, quit: true);
		}, onDown: true);
		tabby.MouseEnter += (object _, MouseEventArgs _) =>
		{
			logo.Lit(on: true);
		};
		tabby.MouseLeave += (object _, MouseEventArgs _) =>
		{
			logo.Lit(on: false);
		};
		Child = tabby;
	}

	private static Border Cell(FrameworkElement content, CornerRadius corners, double reachLeft, double reachDown, double hoverScale)
	{
		Grid grid = new Grid();
		grid.Children.Add(new Rectangle
		{
			Fill = Brushes.Transparent,
			Margin = new Thickness(0.0 - reachLeft, 0.0 - IslandButton.ReachUp, 0.0, 0.0 - reachDown)
		});
		Border border = new Border
		{
			CornerRadius = corners,
			IsHitTestVisible = false
		};
		grid.Children.Add(border);
		grid.Children.Add(content);
		Motion.Fx(content);
		Border cell = new Border
		{
			CornerRadius = corners,
			Child = grid
		};
		Ui.Spotlight(cell, border);
		cell.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(content, hoverScale);
		};
		cell.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(content, 1.0);
		};
		cell.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs _) =>
		{
			Motion.Scale(content, 0.86, 120.0, Motion.Out);
		};
		cell.PreviewMouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			Motion.Scale(content, cell.IsMouseOver ? hoverScale : 1.0, 520.0, Motion.Bouncy);
		};
		return cell;
	}
}
