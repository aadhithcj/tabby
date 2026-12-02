using System;

namespace Tabby.Dock;

public sealed record TodoParsed(string Text, DateTime? Due, bool HasTime, bool Important, string? Repeat)
{
	public bool Any
	{
		get
		{
			if (!Due.HasValue && !Important)
			{
				return Repeat != null;
			}
			return true;
		}
	}
}
