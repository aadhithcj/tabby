using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class GearIsland : IslandButton
{
	public GearIsland(Metrics m)
		: base(m)
	{
		Width = Math.Round(m.Island * 0.86);
		IslandButton.FillWash(Wash, m);
		Glyph gear = Ui.Glyph("\ue713", Math.Round(m.Icon * 0.6), "TextDim");
		RotateTransform turn = new RotateTransform();
		gear.RenderTransform = turn;
		gear.RenderTransformOrigin = new Point(0.5, 0.5);
		gear.IsHitTestVisible = false;
		Body.Children.Add(gear);
		ToolTip = Ui.Tip("Customize dock");
		ToolTipService.SetInitialShowDelay(this, 700);
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			gear.Res(Glyph.FillProperty, "Text");
			Motion.To(turn, RotateTransform.AngleProperty, 60.0, 520.0, Motion.Spring);
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			gear.Res(Glyph.FillProperty, "TextDim");
			Motion.To(turn, RotateTransform.AngleProperty, 0.0, 520.0, Motion.Spring);
		};
	}

	protected override void OnClick()
	{
		DockWindow.Of(this)?.OpenCustomize(this);
	}
}
