using System.Linq;

namespace Tabby.Dock;

public static class DockLayoutExtensions
{
	public static void CopyTo(this IDockLayout from, IDockLayout to)
	{
		to.Layout = from.Layout;
		to.AppAlign = from.AppAlign;
		to.Size = from.Size;
		to.IconSize = from.IconSize;
		to.IconPx = from.IconPx;
		to.FontPx = from.FontPx;
		to.BarPx = from.BarPx;
		to.IslandPx = from.IslandPx;
		to.FloatGap = from.FloatGap;
		to.BarWidth = from.BarWidth;
		to.Minimal = from.Minimal;
		to.ShowTodo = from.ShowTodo;
		to.TodoSize = from.TodoSize;
		to.TodoShowNext = from.TodoShowNext;
		to.ShowWater = from.ShowWater;
		to.ShowBattery = from.ShowBattery;
		to.ShowTray = from.ShowTray;
		to.ShowToggles = from.ShowToggles;
		to.ShowClock = from.ShowClock;
		to.ShowGear = from.ShowGear;
		to.ShowFocus = from.ShowFocus;
		to.ShowMedia = from.ShowMedia;
		to.ShowWeather = from.ShowWeather;
		to.ShowStats = from.ShowStats;
		to.WidgetOrder = from.WidgetOrder.ToList();
	}
}
