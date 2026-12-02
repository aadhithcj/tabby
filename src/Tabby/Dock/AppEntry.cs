using System.Collections.Generic;

namespace Tabby.Dock;

public sealed class AppEntry
{
	public required string Key { get; init; }

	public string Name { get; set; } = "";

	public string? Path { get; set; }

	public string? Launch { get; set; }

	public bool Pinned { get; set; }

	public List<WindowInfo> Windows { get; set; } = new List<WindowInfo>();

	public AppButton? View { get; set; }

	public nint FirstWindow
	{
		get
		{
			if (Windows.Count <= 0)
			{
				return 0;
			}
			return Windows[0].Handle;
		}
	}
}
