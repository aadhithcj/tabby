using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Tabby.Dock;

public static class AppCatalog
{
	private static Task<IReadOnlyList<AppItem>>? _load;

	private static readonly string[] Junk = new string[8] { ".url", ".chm", ".txt", ".pdf", ".htm", ".html", ".rtf", ".msc" };

	public static Task<IReadOnlyList<AppItem>> GetAsync()
	{
		return _load ?? (_load = Load());
	}

	public static void Refresh()
	{
		_load = null;
	}

	private static Task<IReadOnlyList<AppItem>> Load()
	{
		TaskCompletionSource<IReadOnlyList<AppItem>> done = new TaskCompletionSource<IReadOnlyList<AppItem>>(TaskCreationOptions.RunContinuationsAsynchronously);
		Thread thread = new Thread(() =>
		{
			try
			{
				done.SetResult(Enumerate());
			}
			catch (Exception)
			{
				done.SetResult(Array.Empty<AppItem>());
			}
		});
		thread.IsBackground = true;
		thread.Name = "Tabby apps";
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		return done.Task;
	}

	private static List<AppItem> Enumerate()
	{
		List<AppItem> list = new List<AppItem>(256);
		Type typeFromProgID = Type.GetTypeFromProgID("Shell.Application");
		if ((object)typeFromProgID == null)
		{
			return list;
		}
		object obj = Activator.CreateInstance(typeFromProgID);
		object obj2 = null;
		object obj3 = null;
		try
		{
			obj2 = Call(obj, "NameSpace", "shell:AppsFolder");
			obj3 = ((obj2 == null) ? null : Call(obj2, "Items"));
			int num = ((obj3 != null) ? Convert.ToInt32(Get(obj3, "Count")) : 0);
			for (int i = 0; i < num; i++)
			{
				object obj4 = null;
				try
				{
					obj4 = Call(obj3, "Item", i);
					if (obj4 == null || !(Get(obj4, "Name") is string text))
					{
						continue;
					}
					object obj5 = Get(obj4, "Path");
					string id = obj5 as string;
					if (id == null || string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(id) || text.StartsWith("Uninstall", StringComparison.OrdinalIgnoreCase) || id.StartsWith("http", StringComparison.OrdinalIgnoreCase) || Junk.Any((string j) => id.EndsWith(j, StringComparison.OrdinalIgnoreCase)))
					{
						continue;
					}
					string text2 = ResolveExe(id);
					if (text2 == null)
					{
						try
						{
							text2 = Call(obj4, "ExtendedProperty", "System.Link.TargetParsingPath") as string;
						}
						catch (Exception)
						{
						}
					}
					if (text2 != null && !text2.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
					{
						text2 = null;
					}
					list.Add(new AppItem(text, "shell:AppsFolder\\" + id, text2));
				}
				catch (Exception)
				{
				}
				finally
				{
					if (obj4 != null && Marshal.IsComObject(obj4))
					{
						Marshal.ReleaseComObject(obj4);
					}
				}
			}
		}
		finally
		{
			if (obj3 != null && Marshal.IsComObject(obj3))
			{
				Marshal.ReleaseComObject(obj3);
			}
			if (obj2 != null && Marshal.IsComObject(obj2))
			{
				Marshal.ReleaseComObject(obj2);
			}
			Marshal.FinalReleaseComObject(obj);
		}
		return list.DistinctBy((AppItem a) => a.Name, StringComparer.OrdinalIgnoreCase).OrderBy((AppItem a) => a.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	private static object? Call(object target, string method, params object?[] args)
	{
		return target.GetType().InvokeMember(method, BindingFlags.InvokeMethod, null, target, args);
	}

	private static object? Get(object target, string property)
	{
		return target.GetType().InvokeMember(property, BindingFlags.GetProperty, null, target, null);
	}

	private static string? ResolveExe(string id)
	{
		if (id.Length > 3 && id[1] == ':' && File.Exists(id))
		{
			return id;
		}
		if (!id.StartsWith('{'))
		{
			return null;
		}
		int num = id.IndexOf('}');
		if (num < 0 || !Guid.TryParse(id.Substring(0, num + 1), out var id2))
		{
			return null;
		}
		if (SHGetKnownFolderPath(in id2, 0u, 0, out var path) != 0)
		{
			return null;
		}
		try
		{
			string text = Path.Combine(Marshal.PtrToStringUni(path) ?? "", id.Substring(num + 1).TrimStart('\\'));
			return File.Exists(text) ? text : null;
		}
		finally
		{
			Marshal.FreeCoTaskMem(path);
		}
	}

	public static void Launch(string target, nint monitor = 0)
	{
		SystemState.Open(target, monitor);
	}

	[DllImport("shell32.dll")]
	private static extern int SHGetKnownFolderPath(in Guid id, uint flags, nint token, out nint path);
}
