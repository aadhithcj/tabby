using System;
using System.Windows;
using System.Windows.Controls;

namespace Tabby.Dock;

public sealed class StatsIsland : IslandButton, IDisposable
{
	protected override MenuEntry? SettingsEntry => new MenuEntry("\ue9d9", "Task Manager", () =>
	{
		SystemState.Open("taskmgr.exe");
	});

	public StatsIsland(Metrics m)
		: base(m)
	{
		IslandButton.FillWash(Wash, m);
		double pad = Math.Round(m.Island * 0.24);
		StackPanel row = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(pad, 0.0, pad + 2.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		};
		Glyph glyph = Ui.Glyph("\ue9d9", Math.Round(m.Icon * 0.62), "AccentText");
		glyph.Margin = new Thickness(0.0, 0.0, Math.Round(m.Island * 0.16), 0.0);
		row.Children.Add(glyph);
		TextBlock label = Ui.DockLabel("Stats", m.Font - 0.5, "Text", bold: true, display: true);
		label.VerticalAlignment = VerticalAlignment.Center;
		row.Children.Add(label);
		Body.Children.Add(row);
		ToolTipService.SetInitialShowDelay(this, 650);
		ToolTip = Ui.Tip("Stats", "CPU, GPU, RAM, disk & battery", "Click to open · Right-click for Task Manager");
	}

	protected override void OnClick()
	{
		Flyout.Toggle("stats", this, () => new StatsPanel());
	}

	public void Dispose()
	{
	}
}
