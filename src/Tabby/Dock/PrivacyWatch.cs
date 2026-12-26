using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

internal static class PrivacyWatch
{
	public sealed record State(IReadOnlyList<string> Microphone, IReadOnlyList<string> Camera)
	{
		public bool HasAny => Microphone.Count > 0 || Camera.Count > 0;
	}

	private const string ConsentStore = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore";

	private static readonly nint HkeyCurrentUser = unchecked((nint)0x80000001);

	private static Thread? _thread;

	private static Dispatcher? _ui;

	private static volatile bool _started;

	public static State Current { get; private set; } = new State(Array.Empty<string>(), Array.Empty<string>());

	public static event Action? Changed;

	public static void Start()
	{
		if (_started)
		{
			return;
		}
		_started = true;
		_ui = Application.Current?.Dispatcher;
		_thread = new Thread(Run)
		{
			IsBackground = true,
			Name = "Tabby privacy"
		};
		_thread.Start();
	}

	private static void Run()
	{
		if (RegOpenKeyEx(HkeyCurrentUser, ConsentStore, 0, 0x20019u, out nint key) != 0 || key == 0)
		{
			return;
		}
		nint ev = CreateEvent(0, manualReset: false, initialState: false, null);
		if (ev == 0)
		{
			RegCloseKey(key);
			return;
		}
		try
		{
			while (true)
			{
				if (RegNotifyChangeKeyValue(key, watchSubtree: true, 5u, ev, asynchronous: true) != 0)
				{
					return;
				}
				State next = ReadState();
				if (!Same(next, Current))
				{
					Current = next;
					_ui?.BeginInvoke(DispatcherPriority.Background, () => Changed?.Invoke());
				}
				if (WaitForSingleObject(ev, uint.MaxValue) != 0u)
				{
					return;
				}
			}
		}
		catch (Exception)
		{
		}
		finally
		{
			CloseHandle(ev);
			RegCloseKey(key);
		}
	}

	private static State ReadState()
	{
		return new State(ActiveFor("microphone"), ActiveFor("webcam"));
	}

	private static List<string> ActiveFor(string kind)
	{
		List<string> list = new List<string>();
		string rootPath = ConsentStore + "\\" + kind;
		try
		{
			using RegistryKey? root = Registry.CurrentUser.OpenSubKey(rootPath);
			if (root == null)
			{
				return list;
			}
			foreach (string sub in root.GetSubKeyNames())
			{
				if (string.Equals(sub, "NonPackaged", StringComparison.OrdinalIgnoreCase))
				{
					continue;
				}
				using RegistryKey? item = root.OpenSubKey(sub);
				if (IsActive(item))
				{
					list.Add(FriendlyPackageName(sub));
				}
			}
			using RegistryKey? desktop = root.OpenSubKey("NonPackaged");
			if (desktop != null)
			{
				foreach (string sub in desktop.GetSubKeyNames())
				{
					string path = sub.Replace('#', '\\');
					if (path.Contains("\\Windows\\System32\\", StringComparison.OrdinalIgnoreCase))
					{
						continue;
					}
					using RegistryKey? item = desktop.OpenSubKey(sub);
					if (IsActive(item))
					{
						list.Add(Path.GetFileNameWithoutExtension(path));
					}
				}
			}
		}
		catch (Exception)
		{
		}
		return list.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
	}

	private static bool IsActive(RegistryKey? key)
	{
		if (key == null)
		{
			return false;
		}
		long start = ReadQword(key, "LastUsedTimeStart");
		long stop = ReadQword(key, "LastUsedTimeStop");
		return start > 0 && stop == 0;
	}

	private static long ReadQword(RegistryKey key, string name)
	{
		object? v = key.GetValue(name);
		if (v is long l)
		{
			return l;
		}
		if (v is int i)
		{
			return i;
		}
		if (v is byte[] b && b.Length == 8)
		{
			return BitConverter.ToInt64(b, 0);
		}
		return -1;
	}

	private static string FriendlyPackageName(string aumidOrFamily)
	{
		int under = aumidOrFamily.IndexOf('_');
		string core = under > 0 ? aumidOrFamily.Substring(0, under) : aumidOrFamily;
		int dot = core.LastIndexOf('.');
		return dot >= 0 && dot + 1 < core.Length ? core.Substring(dot + 1) : core;
	}

	private static bool Same(State a, State b)
	{
		return a.Microphone.SequenceEqual(b.Microphone, StringComparer.OrdinalIgnoreCase)
			&& a.Camera.SequenceEqual(b.Camera, StringComparer.OrdinalIgnoreCase);
	}

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
	private static extern int RegOpenKeyEx(nint key, string subKey, int options, uint sam, out nint result);

	[DllImport("advapi32.dll")]
	private static extern int RegNotifyChangeKeyValue(nint key, bool watchSubtree, uint filter, nint ev, bool asynchronous);

	[DllImport("advapi32.dll")]
	private static extern int RegCloseKey(nint key);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint CreateEvent(nint attrs, bool manualReset, bool initialState, string? name);

	[DllImport("kernel32.dll")]
	private static extern uint WaitForSingleObject(nint handle, uint ms);

	[DllImport("kernel32.dll")]
	private static extern bool CloseHandle(nint handle);
}
