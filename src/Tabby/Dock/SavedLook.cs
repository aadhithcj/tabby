using System.Collections.Generic;

namespace Tabby.Dock;

public sealed class SavedLook
{
	public string Theme { get; set; } = "Basalt";

	public string CustomColor { get; set; } = "#22304A";

	public string Accent { get; set; } = "#2EE6C5";

	public double Tint { get; set; } = 0.72;

	public bool Blur { get; set; } = true;

	public bool Colorful { get; set; }

	public Dictionary<string, string> Islands { get; set; } = new Dictionary<string, string>();
}
