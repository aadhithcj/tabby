using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Tabby.Dock;

internal static class PowerMode
{
	private static readonly Guid Efficiency = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");

	private static readonly Guid Performance = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

	private static readonly Guid Balanced = Guid.Empty;

	private const ushort VkLControl = 162;

	private const ushort VkLShift = 160;

	private const ushort VkLMenu = 164;

	private const ushort VkF16 = 127;

	private const ushort VkF17 = 128;

	private const ushort VkF18 = 129;

	private static readonly string GHelperConfigPath = Path.Combine(
		Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
		"GHelper",
		"config.json");

	private static string? _optimisticMode;

	private static DateTime _optimisticAtUtc;

	public static string Current()
	{
		if (IsGHelperRunning())
		{
			if (_optimisticMode != null && DateTime.UtcNow - _optimisticAtUtc < TimeSpan.FromSeconds(4.0))
			{
				try
				{
					if (!File.Exists(GHelperConfigPath) || File.GetLastWriteTimeUtc(GHelperConfigPath) <= _optimisticAtUtc)
					{
						return _optimisticMode;
					}
				}
				catch (Exception)
				{
					return _optimisticMode;
				}
			}
			string? gHelperMode = ReadGHelperMode();
			if (gHelperMode != null)
			{
				_optimisticMode = null;
				return gHelperMode;
			}
		}
		return ReadWindowsMode();
	}

	public static void Set(string mode)
	{
		if (IsGHelperRunning())
		{
			ushort key = ResolveGHelperKey(mode);
			_optimisticMode = mode;
			_optimisticAtUtc = DateTime.UtcNow;
			if (WinKey.SendChord(VkLControl, VkLShift, VkLMenu, key))
			{
				return;
			}
		}
		SetWindowsMode(mode);
	}

	private static bool IsGHelperRunning()
	{
		Process[] procs = Process.GetProcessesByName("GHelper");
		bool running = procs.Length > 0;
		for (int i = 0; i < procs.Length; i++)
		{
			procs[i].Dispose();
		}
		return running;
	}

	private static string? ReadGHelperMode()
	{
		try
		{
			if (!File.Exists(GHelperConfigPath))
			{
				return null;
			}
			using FileStream stream = File.OpenRead(GHelperConfigPath);
			using JsonDocument doc = JsonDocument.Parse(stream);
			if (doc.RootElement.TryGetProperty("performance_mode", out JsonElement val) && val.TryGetInt32(out int num))
			{
				return num switch
				{
					2 => "Silent",
					1 => "Turbo",
					_ => "Balanced"
				};
			}
		}
		catch (Exception)
		{
		}
		return null;
	}

	private static ushort ResolveGHelperKey(string mode)
	{
		(string keyName, ushort fallback) = mode switch
		{
			"Silent" => ("keybind_profile_2", VkF16),
			"Turbo" => ("keybind_profile_1", VkF18),
			_ => ("keybind_profile_0", VkF17)
		};
		try
		{
			if (File.Exists(GHelperConfigPath))
			{
				using FileStream stream = File.OpenRead(GHelperConfigPath);
				using JsonDocument doc = JsonDocument.Parse(stream);
				if (doc.RootElement.TryGetProperty(keyName, out JsonElement val) && val.TryGetInt32(out int code) && code > 0 && code < 256)
				{
					return (ushort)code;
				}
			}
		}
		catch (Exception)
		{
		}
		return fallback;
	}

	private static string ReadWindowsMode()
	{
		try
		{
			if (PowerGetEffectiveOverlayScheme(out var scheme) != 0)
			{
				return "Balanced";
			}
			if (scheme == Efficiency)
			{
				return "Silent";
			}
			return (scheme == Performance) ? "Turbo" : "Balanced";
		}
		catch (Exception)
		{
			return "Balanced";
		}
	}

	private static void SetWindowsMode(string mode)
	{
		Guid scheme = mode switch
		{
			"Silent" => Efficiency,
			"Turbo" => Performance,
			_ => Balanced
		};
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
