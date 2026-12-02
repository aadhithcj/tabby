namespace Tabby.Dock;

public sealed class ScreenDock
{
	public string Mode { get; set; } = "Main";

	public DockLayout? Layout { get; set; }
}
