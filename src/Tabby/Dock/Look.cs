using System.Collections.Generic;

namespace Tabby.Dock;

public sealed record Look(string Name, string Tagline, string Top, string Bottom, string Second, bool Diagonal, string Accent, double Tint, bool Blur, bool Colorful, string Spark, string[] Water, Dictionary<string, string> Islands)
{
	public ThemePreset Glass => new ThemePreset(Name, Top, Bottom, Second, Diagonal);
}
