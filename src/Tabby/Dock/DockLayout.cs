using System.Collections.Generic;

namespace Tabby.Dock;

public sealed class DockLayout : IDockLayout
{
	public string Layout { get; set; } = "Floating";

	public string AppAlign { get; set; } = "Left";

	public string Size { get; set; } = "M";

	public string IconSize { get; set; } = "M";

	public double IconPx { get; set; }

	public double FontPx { get; set; }

	public double BarPx { get; set; }

	public double IslandPx { get; set; }

	public double FloatGap { get; set; } = 8.0;

	public double BarWidth { get; set; } = 100.0;

	public bool Minimal { get; set; }

	public bool ShowTodo { get; set; } = true;

	public string TodoSize { get; set; } = "M";

	public bool TodoShowNext { get; set; } = true;

	public bool ShowWater { get; set; } = true;

	public bool ShowBattery { get; set; } = true;

	public bool ShowTray { get; set; } = true;

	public bool ShowToggles { get; set; } = true;

	public bool ShowClock { get; set; } = true;

	public bool ShowGear { get; set; } = true;

	public bool ShowFocus { get; set; }

	public bool ShowMedia { get; set; }

	public bool ShowWeather { get; set; }

	public bool ShowStats { get; set; } = true;

	public List<string> WidgetOrder { get; set; } = new List<string>();

	public static DockLayout From(IDockLayout l)
	{
		DockLayout dockLayout = new DockLayout();
		l.CopyTo(dockLayout);
		return dockLayout;
	}

	public static DockLayout Pared(IDockLayout main)
	{
		DockLayout dockLayout = From(main);
		bool flag = (dockLayout.ShowWeather = false);
		bool flag3 = (dockLayout.ShowMedia = flag);
		bool flag5 = (dockLayout.ShowFocus = flag3);
		bool flag7 = (dockLayout.ShowGear = flag5);
		bool flag9 = (dockLayout.ShowToggles = flag7);
		bool flag11 = (dockLayout.ShowTray = flag9);
		bool flag13 = (dockLayout.ShowBattery = flag11);
		bool showTodo = (dockLayout.ShowWater = flag13);
		dockLayout.ShowTodo = showTodo;
		dockLayout.ShowStats = false;
		dockLayout.ShowClock = true;
		return dockLayout;
	}
}
