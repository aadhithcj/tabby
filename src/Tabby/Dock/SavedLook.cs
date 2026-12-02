using System.Collections.Generic;

namespace Tabby.Dock;

public sealed class SavedLook
{
	public string Theme { get; set; } = "Graphite";

	public string CustomColor { get; set; } = "#2B3350";

	public string Accent { get; set; } = "#8B7CFF";

	public double Tint { get; set; } = 0.72;

	public bool Blur { get; set; } = true;

	public bool Colorful { get; set; }

	public Dictionary<string, string> Islands { get; set; } = new Dictionary<string, string>();
}
