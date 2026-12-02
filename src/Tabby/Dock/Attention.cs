using System;
using System.CodeDom.Compiler;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Text.RegularExpressions.Generated;

namespace Tabby.Dock;

public static class Attention
{
	private static readonly HashSet<nint> Flashing = new HashSet<nint>();

	public static event Action? Changed;

	public static void Flash(nint window)
	{
		if (window != 0 && window != Win32.ForegroundRoot() && Flashing.Add(window))
		{
			Changed?.Invoke();
		}
	}

	public static void Clear(nint window)
	{
		if (Flashing.Remove(window))
		{
			Changed?.Invoke();
		}
	}

	public static void Prune(IReadOnlyList<WindowInfo> open, nint foreground)
	{
		Flashing.Remove(foreground);
		Flashing.RemoveWhere((nint h) => !open.Any((WindowInfo w) => w.Handle == h));
	}

	public static (int Count, bool Flashing) For(IReadOnlyList<WindowInfo> windows)
	{
		int num = 0;
		bool item = false;
		foreach (WindowInfo window in windows)
		{
			if (Flashing.Contains(window.Handle))
			{
				item = true;
			}
			num = Math.Max(num, TitleCount(window.Title));
		}
		return (Count: num, Flashing: item);
	}

	private static int TitleCount(string title)
	{
		Match match = Leading().Match(title);
		if (!match.Success)
		{
			match = Inbox().Match(title);
		}
		if (!match.Success || !int.TryParse(match.Groups[1].Value, out var result))
		{
			return 0;
		}
		return Math.Min(result, 999);
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.504")]
	private static Regex Leading()
	{
		return _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Leading_0.Instance;
	}

	[GeneratedCode("System.Text.RegularExpressions.Generator", "10.0.15.504")]
	private static Regex Inbox()
	{
		return _003CRegexGenerator_g_003EF6FD9865190EC704A1F593FF44FD27070D98179F5929D20DB2867CD7138DFC4AC__Inbox_1.Instance;
	}
}
