using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class UpdateIsland : IslandButton
{
	private bool _closing;

	public UpdateIsland(Metrics m)
		: base(m)
	{
		UpdateIsland updateIsland = this;
		IslandButton.FillWash(Wash, m);
		this.Res(Border.BackgroundProperty, "AccentSoft").Res(Border.BorderBrushProperty, "Accent");
		double num = Math.Round(m.Island * 0.3);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(num, 0.0, Math.Round(num * 0.4), 0.0)
		};
		TextBlock arrow = Ui.Icon("\ue74a", Math.Round(m.Font * 0.95), "AccentText");
		arrow.VerticalAlignment = VerticalAlignment.Center;
		arrow.IsHitTestVisible = false;
		TextBlock text = Ui.DockLabel("Update", m.Font, "Text", bold: true);
		text.VerticalAlignment = VerticalAlignment.Center;
		text.Margin = new Thickness(Math.Round(m.Font * 0.45), 0.0, Math.Round(m.Font * 0.3), 0.0);
		text.IsHitTestVisible = false;
		Border close = new Border
		{
			Width = Math.Round(m.Island * 0.5),
			Height = Math.Round(m.Island * 0.5),
			CornerRadius = new CornerRadius(m.Island),
			VerticalAlignment = VerticalAlignment.Center,
			Child = Ui.Icon("\ue711", Math.Round(m.Font * 0.6), "TextDim"),
			ToolTip = Ui.Tip("Not now")
		};
		((TextBlock)close.Child).HorizontalAlignment = HorizontalAlignment.Center;
		((TextBlock)close.Child).VerticalAlignment = VerticalAlignment.Center;
		close.Press(() =>
		{
			if (!updateIsland._closing)
			{
				updateIsland._closing = true;
				TextBlock textBlock = arrow;
				Visibility visibility = (close.Visibility = Visibility.Collapsed);
				textBlock.Visibility = visibility;
				text.Text = "Update anytime in Customize";
				text.Res(TextBlock.ForegroundProperty, "TextDim");
				text.FontWeight = FontWeights.Normal;
				updateIsland.Cursor = null;
				DispatcherTimer wait = new DispatcherTimer
				{
					Interval = TimeSpan.FromSeconds(4L)
				};
				wait.Tick += (object? _, EventArgs _) =>
				{
					wait.Stop();
					DockSettings dockSettings = DockWindow.Current?.Settings;
					if (dockSettings != null)
					{
						Updater.Dismiss(dockSettings);
					}
				};
				wait.Start();
			}
		}, 1.1, 0.9, close);
		AutomationProperties.SetName(close, "Not now");
		stackPanel.Children.Add(arrow);
		stackPanel.Children.Add(text);
		stackPanel.Children.Add(close);
		Body.Children.Add(stackPanel);
		ToolTip = Ui.Tip("Update", (Updater.Dock.Ready ? ("Tabby " + Updater.Dock.Offer.Version + ". ") : "") + "Nothing is lost");
		ToolTipService.SetInitialShowDelay(this, 500);
	}

	protected override void OnClick()
	{
		if (!_closing)
		{
			Updater.Install();
		}
	}

	protected override void OnRightClick()
	{
		List<MenuEntry> items = new List<MenuEntry>
		{
			new MenuEntry("\ue74a", "Update now", Updater.Install),
			new MenuEntry("\ue711", "Not now", () =>
			{
				DockSettings dockSettings = DockWindow.Current?.Settings;
				if (dockSettings != null)
				{
					Updater.Dismiss(dockSettings);
				}
			})
		};
		DockWindow.AddCustomize(items, this);
		MenuFlyout.Show(this, items, null, null, MenuFlyout.MouseX(this));
	}
}
