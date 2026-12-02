using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace Tabby.Dock;

public static class JumpLists
{
	public sealed record Lists(List<string> Pinned, List<string> Recent);

	[ComImport]
	[Guid("0000000b-0000-0000-C000-000000000046")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IStorage
	{
		void CreateStream([MarshalAs(UnmanagedType.LPWStr)] string name, uint mode, uint reserved1, uint reserved2, out IStream stream);

		[PreserveSig]
		int OpenStream([MarshalAs(UnmanagedType.LPWStr)] string name, nint reserved1, uint mode, uint reserved2, out IStream? stream);
	}

	private static readonly Lazy<(string Guid, string Folder)[]> KnownFolders = new Lazy<(string, string)[]>(() => new string[11]
	{
		"{6D809377-6AF0-444B-8957-A3773F02200E}", "{7C5A40EF-A0FB-4BFC-874A-C0F2E0B9FA8E}", "{6365D5A7-0F0D-45E5-87F6-0DA56B6A4F7D}", "{DE974D24-D9C6-4D3E-BF91-F4455120B917}", "{5CD7AEE2-2219-4A67-B85D-6C9CE15660CB}", "{F1B32785-6FBA-4FCF-9D55-7B8E7F157091}", "{3EB685DB-65F9-4CF6-A03A-E3EF65729F3D}", "{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}", "{D65231B0-B2F1-4857-A4CE-A8E7C6EA7D27}", "{F38BF404-1D43-42F2-9305-67DE0B28FC23}",
		"{5E6C858F-0E22-4760-9AFE-EA3317B67173}"
	}.Select((string g) =>
	{
		Guid id = Guid.Parse(g);
		nint path;
		return (g: g, (SHGetKnownFolderPath(ref id, 0u, 0, out path) == 0) ? TakeString(path).TrimEnd('\\') : "");
	}).ToArray());

	private static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Windows\\Recent\\AutomaticDestinations");

	public static Lists Read(IEnumerable<string> ids, int recent = 6)
	{
		List<(int, string)> list = new List<(int, string)>();
		List<(long, string)> list2 = new List<(long, string)>();
		foreach (string item in ids.Select((string id) => Path.Combine(Folder, Hash(id) + ".automaticDestinations-ms")).Distinct(StringComparer.OrdinalIgnoreCase))
		{
			try
			{
				if (File.Exists(item))
				{
					Parse(item, list, list2);
				}
			}
			catch (Exception ex)
			{
				App.Log(ex);
			}
		}
		HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		List<string> pinned = (from x in list.OrderBy(((int Order, string Path) x) => x.Order).Select(((int Order, string Path) x) => x.Path)
			where Exists(x) && seen.Add(x)
			select x).ToList();
		List<string> recent2 = (from x in list2.OrderByDescending(((long When, string Path) x) => x.When).Select(((long When, string Path) x) => x.Path)
			where Exists(x) && seen.Add(x)
			select x).Take(recent).ToList();
		return new Lists(pinned, recent2);
	}

	public static IEnumerable<string> IdsFor(string? exe, IEnumerable<string?> known)
	{
		List<string> list = new List<string>();
		foreach (string item in known)
		{
			if (!string.IsNullOrWhiteSpace(item))
			{
				list.Add(item);
			}
		}
		if (!string.IsNullOrWhiteSpace(exe))
		{
			list.Add(exe);
			(string, string)[] value = KnownFolders.Value;
			for (int i = 0; i < value.Length; i++)
			{
				var (text, text2) = value[i];
				if (text2.Length > 0 && exe.StartsWith(text2 + "\\", StringComparison.OrdinalIgnoreCase))
				{
					list.Add(text + exe.Substring(text2.Length));
				}
			}
		}
		return list.Distinct(StringComparer.OrdinalIgnoreCase);
	}

	public static string Hash(string id)
	{
		ulong num = ulong.MaxValue;
		byte[] bytes = Encoding.Unicode.GetBytes(id.ToUpperInvariant());
		foreach (byte b in bytes)
		{
			num ^= b;
			for (int j = 0; j < 8; j++)
			{
				num = (((num & 1) != 0L) ? ((num >> 1) ^ 0x92C64265D32139A4uL) : (num >> 1));
			}
		}
		return num.ToString("x");
	}

	private static bool Exists(string path)
	{
		if (!File.Exists(path))
		{
			return Directory.Exists(path);
		}
		return true;
	}

	private static void Parse(string file, List<(int, string)> pinned, List<(long, string)> recents)
	{
		byte[] array = DestList(file);
		if (array == null || array.Length < 32)
		{
			return;
		}
		int num = BitConverter.ToInt32(array, 0);
		int num2 = BitConverter.ToInt32(array, 4);
		if (num < 3)
		{
			return;
		}
		int num3 = 32;
		for (int i = 0; i < num2; i++)
		{
			if (num3 + 130 > array.Length)
			{
				break;
			}
			long item = BitConverter.ToInt64(array, num3 + 100);
			int num4 = BitConverter.ToInt32(array, num3 + 108);
			int num5 = BitConverter.ToUInt16(array, num3 + 128);
			if (num3 + 130 + num5 * 2 > array.Length)
			{
				break;
			}
			string text = Resolve(Encoding.Unicode.GetString(array, num3 + 130, num5 * 2));
			num3 += 130 + num5 * 2 + 4;
			if (text.Length != 0)
			{
				if (num4 >= 0)
				{
					pinned.Add((num4, text));
				}
				else
				{
					recents.Add((item, text));
				}
			}
		}
	}

	private static string Resolve(string path)
	{
		if (path.StartsWith("knownfolder:", StringComparison.OrdinalIgnoreCase))
		{
			if (!Guid.TryParse(path.Substring("knownfolder:".Length), out var result))
			{
				return "";
			}
			if (SHGetKnownFolderPath(ref result, 0u, 0, out var path2) != 0)
			{
				return "";
			}
			return TakeString(path2);
		}
		if (path.Length <= 2 || (path[1] != ':' && !path.StartsWith("\\\\", StringComparison.Ordinal)))
		{
			return "";
		}
		return path;
	}

	private static string TakeString(nint p)
	{
		try
		{
			return Marshal.PtrToStringUni(p) ?? "";
		}
		finally
		{
			Marshal.FreeCoTaskMem(p);
		}
	}

	private static byte[]? DestList(string file)
	{
		string text = null;
		try
		{
			if (!Open(file, out IStorage storage))
			{
				text = Path.Combine(Path.GetTempPath(), "tabby-jl-" + Guid.NewGuid().ToString("N"));
				using (FileStream fileStream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
				{
					using FileStream destination = File.Create(text);
					fileStream.CopyTo(destination);
				}
				if (!Open(text, out storage))
				{
					return null;
				}
			}
			try
			{
				if (storage.OpenStream("DestList", 0, 16u, 0u, out IStream stream) != 0 || stream == null)
				{
					return null;
				}
				try
				{
					return ReadAll(stream);
				}
				finally
				{
					Marshal.ReleaseComObject(stream);
				}
			}
			finally
			{
				Marshal.ReleaseComObject(storage);
			}
		}
		finally
		{
			if (text != null)
			{
				try
				{
					File.Delete(text);
				}
				catch (Exception)
				{
				}
			}
		}
	}

	private static bool Open(string file, out IStorage? storage)
	{
		Guid iid = typeof(IStorage).GUID;
		if (StgOpenStorageEx(file, 16u, 0, 0u, 0, 0, ref iid, out storage) == 0)
		{
			return storage != null;
		}
		return false;
	}

	private static byte[] ReadAll(IStream stream)
	{
		using MemoryStream memoryStream = new MemoryStream();
		byte[] array = new byte[65536];
		nint num = Marshal.AllocHGlobal(4);
		try
		{
			do
			{
				stream.Read(array, array.Length, num);
				int num2 = Marshal.ReadInt32(num);
				if (num2 <= 0)
				{
					break;
				}
				memoryStream.Write(array, 0, num2);
			}
			while (memoryStream.Length <= 16777216);
		}
		finally
		{
			Marshal.FreeHGlobal(num);
		}
		return memoryStream.ToArray();
	}

	[DllImport("ole32.dll")]
	private static extern int StgOpenStorageEx([MarshalAs(UnmanagedType.LPWStr)] string name, uint mode, int format, uint attributes, nint options, nint security, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IStorage? storage);

	[DllImport("shell32.dll")]
	private static extern int SHGetKnownFolderPath(ref Guid id, uint flags, nint token, out nint path);
}
