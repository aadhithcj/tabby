using System;
using System.Collections.Concurrent;
using System.Runtime.InteropServices;

namespace Tabby.Dock;

internal static class AppIds
{
	private struct PropertyKey
	{
		public Guid Format;

		public uint Id;
	}

	[StructLayout(LayoutKind.Explicit, Size = 24)]
	private struct Variant
	{
		[FieldOffset(0)]
		public ushort Type;

		[FieldOffset(8)]
		public nint Pointer;
	}

	[ComImport]
	[Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IPropertyStore
	{
		[PreserveSig]
		int GetCount(out uint count);

		[PreserveSig]
		int GetAt(uint index, out PropertyKey key);

		[PreserveSig]
		int GetValue(ref PropertyKey key, out Variant value);
	}

	private static readonly ConcurrentDictionary<nint, string> Known = new ConcurrentDictionary<nint, string>();

	public static string? Of(nint window)
	{
		if (Known.TryGetValue(window, out string value))
		{
			return value;
		}
		if (Known.Count > 512)
		{
			Known.Clear();
		}
		value = Read(window);
		if (value != null)
		{
			Known[window] = value;
		}
		return value;
	}

	private static string? Read(nint window)
	{
		Guid iid = new Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99");
		if (SHGetPropertyStoreForWindow(window, ref iid, out IPropertyStore store) < 0 || store == null)
		{
			return null;
		}
		try
		{
			PropertyKey key = new PropertyKey
			{
				Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),
				Id = 5u
			};
			if (store.GetValue(ref key, out var value) < 0)
			{
				return null;
			}
			try
			{
				object result;
				if (value.Type == 31)
				{
					string text = Marshal.PtrToStringUni(value.Pointer);
					if (text != null && text.Length > 0)
					{
						result = text;
						goto IL_0080;
					}
				}
				result = null;
				goto IL_0080;
				IL_0080:
				return (string?)result;
			}
			finally
			{
				PropVariantClear(ref value);
			}
		}
		catch (Exception)
		{
			return null;
		}
		finally
		{
			Marshal.ReleaseComObject(store);
		}
	}

	[DllImport("ole32.dll")]
	private static extern int PropVariantClear(ref Variant v);

	[DllImport("shell32.dll")]
	private static extern int SHGetPropertyStoreForWindow(nint window, ref Guid iid, out IPropertyStore store);
}
