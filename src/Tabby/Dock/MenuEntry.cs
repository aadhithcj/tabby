using System;
using System.Threading.Tasks;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed record MenuEntry(string Glyph, string Text, Action Act, bool Danger = false, bool Check = false, Task<ImageSource?>? Icon = null, string? SideGlyph = null, Action? Side = null, string? SideTip = null, string? Tip = null)
{
	public bool IsHeader { get; private init; }

	public bool Folds { get; private init; }

	public bool Open { get; private init; }

	public static MenuEntry Header(string text)
	{
		return new MenuEntry("", text, () =>
		{
		})
		{
			IsHeader = true
		};
	}

	public static MenuEntry Header(string text, bool open, Action toggle)
	{
		return new MenuEntry("", text, toggle)
		{
			IsHeader = true,
			Folds = true,
			Open = open
		};
	}
}
