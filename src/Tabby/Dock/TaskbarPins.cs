using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Tabby.Dock;

public static class TaskbarPins
{
	private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Internet Explorer\\Quick Launch\\User Pinned\\TaskBar");

	private static string Store => Path.Combine(DataFolder.Path, "Pins");

	public static int Import(DockSettings s)
	{
		int num = 0;
		try
		{
			if (!Directory.Exists(Folder))
			{
				return 0;
			}
			Type typeFromProgID = Type.GetTypeFromProgID("Shell.Application");
			if ((object)typeFromProgID == null)
			{
				return 0;
			}
			object obj = Activator.CreateInstance(typeFromProgID);
			try
			{
				object obj2 = Call(obj, "NameSpace", Folder);
				if (obj2 == null)
				{
					return 0;
				}
				foreach (string item in Directory.GetFiles(Folder, "*.lnk").OrderBy(File.GetCreationTimeUtc))
				{
					try
					{
						PinnedApp pinnedApp = Read(obj2, item);
						if ((object)pinnedApp != null && !Has(s, pinnedApp))
						{
							s.Pinned.Add(pinnedApp);
							num++;
						}
					}
					catch (Exception ex)
					{
						App.Log(ex);
					}
				}
				Marshal.ReleaseComObject(obj2);
			}
			finally
			{
				Marshal.FinalReleaseComObject(obj);
			}
		}
		catch (Exception ex2)
		{
			App.Log(ex2);
		}
		return num;
	}

	public static async void ImportJumpPins(DockSettings s)
	{
		if (s.JumpPinsImported)
		{
			return;
		}
		try
		{
			IReadOnlyList<AppItem> catalog = await AppCatalog.GetAsync();
			List<PinnedApp> pins = s.Pinned.ToList();
			TaskCompletionSource<List<(string Key, List<string> Files)>> done = new TaskCompletionSource<List<(string, List<string>)>>(TaskCreationOptions.RunContinuationsAsynchronously);
			Thread thread = new Thread(() =>
			{
				try
				{
					done.SetResult(FindJumpPins(pins, catalog));
				}
				catch (Exception exception)
				{
					done.SetException(exception);
				}
			});
			thread.IsBackground = true;
			thread.Name = "Tabby jump lists";
			thread.SetApartmentState(ApartmentState.STA);
			thread.Start();
			List<(string, List<string>)> list = await done.Task;
			int num = 0;
			foreach (var (key, list2) in list)
			{
				if (!s.AppFiles.TryGetValue(key, out List<string> value))
				{
					value = (s.AppFiles[key] = new List<string>());
				}
				foreach (string item in list2)
				{
					if (!value.Contains(item, StringComparer.OrdinalIgnoreCase))
					{
						value.Add(item);
						num++;
					}
				}
				if (value.Count == 0)
				{
					s.AppFiles.Remove(key);
				}
			}
			s.JumpPinsImported = true;
			s.Save();
			if (num > 0)
			{
				DockWindow.PinChangedAll();
			}
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	private static List<(string Key, List<string> Files)> FindJumpPins(List<PinnedApp> pins, IReadOnlyList<AppItem> catalog)
	{
		Dictionary<string, string> dictionary = ShortcutIds();
		List<(string, List<string>)> list = new List<(string, List<string>)>();
		foreach (PinnedApp pin in pins)
		{
			try
			{
				List<string> list2 = new List<string> { pin.AppId };
				if (pin.Path != null && dictionary.TryGetValue(pin.Path, out var value))
				{
					list2.Add(value);
				}
				if (pin.Launch.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
				{
					list2.Add(pin.Launch.Substring("shell:AppsFolder\\".Length));
				}
				if (pin.Path != null)
				{
					list2.AddRange(from a in catalog
						where string.Equals(a.Path, pin.Path, StringComparison.OrdinalIgnoreCase) && a.Launch.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase)
						select a.Launch.Substring("shell:AppsFolder\\".Length));
				}
				List<string> pinned = JumpLists.Read(JumpLists.IdsFor(pin.Path, list2), 0).Pinned;
				if (pinned.Count > 0)
				{
					list.Add((AppsIsland.KeyOf(pin), pinned));
				}
			}
			catch (Exception ex)
			{
				App.Log(ex);
			}
		}
		return list;
	}

	private static Dictionary<string, string> ShortcutIds()
	{
		Dictionary<string, string> dictionary = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
		if (!Directory.Exists(Folder))
		{
			return dictionary;
		}
		Type typeFromProgID = Type.GetTypeFromProgID("Shell.Application");
		if ((object)typeFromProgID == null)
		{
			return dictionary;
		}
		object obj = Activator.CreateInstance(typeFromProgID);
		try
		{
			object obj2 = Call(obj, "NameSpace", Folder);
			if (obj2 == null)
			{
				return dictionary;
			}
			string[] files = Directory.GetFiles(Folder, "*.lnk");
			foreach (string path in files)
			{
				object obj3 = null;
				try
				{
					obj3 = Call(obj2, "ParseName", Path.GetFileName(path));
					if (obj3 != null)
					{
						string text = null;
						object obj4 = Get(obj3, "GetLink");
						if (obj4 != null)
						{
							text = Get(obj4, "Path") as string;
							Marshal.ReleaseComObject(obj4);
						}
						if (Call(obj3, "ExtendedProperty", "System.AppUserModel.ID") is string value && !string.IsNullOrWhiteSpace(value) && !string.IsNullOrWhiteSpace(text))
						{
							dictionary[text] = value;
						}
					}
				}
				catch (Exception)
				{
				}
				finally
				{
					if (obj3 != null)
					{
						Marshal.ReleaseComObject(obj3);
					}
				}
			}
			Marshal.ReleaseComObject(obj2);
			return dictionary;
		}
		finally
		{
			Marshal.FinalReleaseComObject(obj);
		}
	}

	private static PinnedApp? Read(object dir, string file)
	{
		string text = Path.GetFileNameWithoutExtension(file);
		if (text.EndsWith(" - Shortcut", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = text;
			int length = " - Shortcut".Length;
			text = text2.Substring(0, text2.Length - length);
		}
		if (text.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
		{
			string text2 = text;
			text = text2.Substring(0, text2.Length - 4);
		}
		object obj = Call(dir, "ParseName", Path.GetFileName(file));
		if (obj == null)
		{
			return null;
		}
		try
		{
			string text3 = null;
			string value = null;
			try
			{
				object obj2 = Get(obj, "GetLink");
				if (obj2 != null)
				{
					text3 = Get(obj2, "Path") as string;
					value = Get(obj2, "Arguments") as string;
					Marshal.ReleaseComObject(obj2);
				}
			}
			catch (Exception)
			{
			}
			string text4 = null;
			try
			{
				text4 = Call(obj, "ExtendedProperty", "System.AppUserModel.ID") as string;
			}
			catch (Exception)
			{
			}
			if (string.IsNullOrWhiteSpace(text4))
			{
				text4 = null;
			}
			if (!string.IsNullOrWhiteSpace(text3) && text3.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(text3))
			{
				if (string.IsNullOrWhiteSpace(value))
				{
					return new PinnedApp(text, text3, text3);
				}
				return new PinnedApp(text, Keep(file), null, text4);
			}
			if (text4 != null)
			{
				return new PinnedApp(text, "shell:AppsFolder\\" + text4, null, text4);
			}
			return null;
		}
		finally
		{
			Marshal.ReleaseComObject(obj);
		}
	}

	public static bool FillAppIds(DockSettings s)
	{
		bool result = false;
		object obj = null;
		try
		{
			for (int i = 0; i < s.Pinned.Count; i++)
			{
				PinnedApp pinnedApp = s.Pinned[i];
				if (pinnedApp.AppId == null && pinnedApp.Launch.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) && File.Exists(pinnedApp.Launch))
				{
					if (obj == null)
					{
						obj = Activator.CreateInstance(Type.GetTypeFromProgID("Shell.Application"));
					}
					object obj2 = Call(obj, "NameSpace", Path.GetDirectoryName(pinnedApp.Launch));
					object obj3 = ((obj2 == null) ? null : Call(obj2, "ParseName", Path.GetFileName(pinnedApp.Launch)));
					string text = null;
					try
					{
						text = ((obj3 == null) ? null : (Call(obj3, "ExtendedProperty", "System.AppUserModel.ID") as string));
					}
					catch (Exception)
					{
					}
					if (obj3 != null)
					{
						Marshal.ReleaseComObject(obj3);
					}
					if (obj2 != null)
					{
						Marshal.ReleaseComObject(obj2);
					}
					if (!string.IsNullOrWhiteSpace(text))
					{
						s.Pinned[i] = pinnedApp with
						{
							AppId = text
						};
						result = true;
					}
				}
			}
		}
		catch (Exception ex2)
		{
			App.Log(ex2);
		}
		finally
		{
			if (obj != null)
			{
				Marshal.FinalReleaseComObject(obj);
			}
		}
		return result;
	}

	private static string Keep(string file)
	{
		Directory.CreateDirectory(Store);
		string text = Path.Combine(Store, Path.GetFileName(file));
		File.Copy(file, text, overwrite: true);
		return text;
	}

	private static bool Has(DockSettings s, PinnedApp pin)
	{
		return s.Pinned.Any((PinnedApp p) => (pin.Path != null && string.Equals(p.Path, pin.Path, StringComparison.OrdinalIgnoreCase)) || string.Equals(p.Launch, pin.Launch, StringComparison.OrdinalIgnoreCase) || (pin.Path != null && string.Equals(p.Launch, pin.Path, StringComparison.OrdinalIgnoreCase)));
	}

	private static object? Call(object target, string method, params object?[] args)
	{
		return target.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, target, args);
	}

	private static object? Get(object target, string property)
	{
		return target.GetType().InvokeMember(property, BindingFlags.GetProperty, null, target, null);
	}
}
