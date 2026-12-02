using System.Collections.Generic;

namespace Tabby.Dock;

public interface IDockLayout
{
	string Layout { get; set; }

	string AppAlign { get; set; }

	string Size { get; set; }

	string IconSize { get; set; }

	double IconPx { get; set; }

	double FontPx { get; set; }

	double BarPx { get; set; }

	double IslandPx { get; set; }

	double FloatGap { get; set; }

	double BarWidth { get; set; }

	bool Minimal { get; set; }

	bool ShowTodo { get; set; }

	string TodoSize { get; set; }

	bool TodoShowNext { get; set; }

	bool ShowWater { get; set; }

	bool ShowBattery { get; set; }

	bool ShowTray { get; set; }

	bool ShowToggles { get; set; }

	bool ShowClock { get; set; }

	bool ShowGear { get; set; }

	bool ShowFocus { get; set; }

	bool ShowMedia { get; set; }

	bool ShowWeather { get; set; }

	bool ShowStats { get; set; }

	List<string> WidgetOrder { get; set; }
}
