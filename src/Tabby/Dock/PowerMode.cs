using System;
using System.Runtime.InteropServices;

namespace Tabby.Dock;

internal static class PowerMode
{
	private static readonly Guid Efficiency = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");

	private static readonly Guid Performance = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

	private static readonly Guid Balanced = Guid.Empty;

	public static string Current()
	{
		try
		{
			if (PowerGetEffectiveOverlayScheme(out var scheme) != 0)
			{
				return "Balanced";
			}
			string result;
			if (scheme == Efficiency)
			{
				result = "Efficiency";
			}
			else
			{
				result = ((scheme == Performance) ? "Performance" : "Balanced");
			}
			return result;
		}
		catch (Exception)
		{
			return "Balanced";
		}
	}

	public static void Set(string mode)
	{
		Guid guid;
		if (mode == "Efficiency")
		{
			guid = Efficiency;
		}
		else
		{
			guid = ((!(mode == "Performance")) ? Balanced : Performance);
		}
		Guid scheme = guid;
		try
		{
			PowerSetActiveOverlayScheme(scheme);
		}
		catch (Exception)
		{
		}
	}

	[DllImport("powrprof.dll")]
	private static extern uint PowerGetEffectiveOverlayScheme(out Guid scheme);

	[DllImport("powrprof.dll")]
	private static extern uint PowerSetActiveOverlayScheme(Guid scheme);
}
