using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Tabby.Dock;

public static class PinRepair
{
	private const string AppsFolder = "shell:AppsFolder\\";

	public static bool IsBroken(PinnedApp pin, IReadOnlyList<AppItem>? catalog)
	{
		string l = pin.Launch.Trim().Trim('"');
		if (l.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
		{
			if (catalog != null && catalog.Count > 0)
			{
				return !catalog.Any((AppItem a) => string.Equals(a.Launch, l, StringComparison.OrdinalIgnoreCase));
			}
			return false;
		}
		if (Path.IsPathFullyQualified(l))
		{
			if (!File.Exists(l))
			{
				return !Directory.Exists(l);
			}
			return false;
		}
		return false;
	}

	public static PinnedApp? Find(PinnedApp pin, IReadOnlyList<AppItem>? catalog, string? running = null)
	{
		if (running != null && File.Exists(running) && Startable(running))
		{
			return pin with
			{
				Launch = running,
				Path = running
			};
		}
		if (catalog == null)
		{
			catalog = Array.Empty<AppItem>();
		}
		if (pin.Path != null)
		{
			string stem = AppsIsland.Stem(pin.Path);
			AppItem appItem = catalog.FirstOrDefault((AppItem a) => a.Path != null && AppsIsland.Stem(a.Path) == stem && File.Exists(a.Path));
			if ((object)appItem != null)
			{
				return pin with
				{
					Launch = appItem.Path,
					Path = appItem.Path
				};
			}
		}
		foreach (string item in new string[2]
		{
			pin.AppId,
			Id(pin.Launch)
		}.OfType<string>())
		{
			string[] array = item.Split('!');
			if (array == null || array.Length != 2)
			{
				continue;
			}
			string family = array[0];
			if (family.Length > 0)
			{
				AppItem appItem2 = catalog.FirstOrDefault((AppItem a) => a.Launch.StartsWith("shell:AppsFolder\\" + family + "!", StringComparison.OrdinalIgnoreCase));
				if ((object)appItem2 != null)
				{
					return pin with
					{
						Launch = appItem2.Launch,
						Path = null
					};
				}
			}
		}
		AppItem appItem3 = catalog.FirstOrDefault((AppItem a) => string.Equals(a.Name, pin.Name, StringComparison.OrdinalIgnoreCase));
		if ((object)appItem3 != null)
		{
			return pin with
			{
				Launch = ((appItem3.Path != null && File.Exists(appItem3.Path)) ? appItem3.Path : appItem3.Launch),
				Path = ((appItem3.Path != null && File.Exists(appItem3.Path)) ? appItem3.Path : null)
			};
		}
		return null;
	}

	private static string? Id(string launch)
	{
		if (!launch.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		return launch.Substring("shell:AppsFolder\\".Length);
	}

	private static bool Startable(string exe)
	{
		if (!exe.Contains("\\WindowsApps\\", StringComparison.OrdinalIgnoreCase))
		{
			return !exe.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase);
		}
		return false;
	}

	public static bool Replace(DockSettings s, PinnedApp old, PinnedApp fixedPin)
	{
		int num = s.Pinned.IndexOf(old);
		if (num < 0 || old == fixedPin)
		{
			return false;
		}
		string text = AppsIsland.KeyOf(old);
		string text2 = AppsIsland.KeyOf(fixedPin);
		s.Pinned[num] = fixedPin;
		if (text != text2)
		{
			if (s.AppFiles.Remove(text, out List<string> value) && !s.AppFiles.ContainsKey(text2))
			{
				s.AppFiles[text2] = value;
			}
			if (s.AppIds.Remove(text, out string value2) && !s.AppIds.ContainsKey(text2))
			{
				s.AppIds[text2] = value2;
			}
		}
		s.Save();
		return true;
	}

	public static async void RepairAll(DockSettings s)
	{
		try
		{
			IReadOnlyList<AppItem> catalog = await AppCatalog.GetAsync();
			bool flag = false;
			foreach (PinnedApp item in s.Pinned.ToList())
			{
				if (IsBroken(item, catalog))
				{
					PinnedApp pinnedApp = Find(item, catalog);
					if ((object)pinnedApp != null && Replace(s, item, pinnedApp))
					{
						flag = true;
					}
				}
			}
			if (flag)
			{
				DockWindow.PinChangedAll();
			}
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}
}
