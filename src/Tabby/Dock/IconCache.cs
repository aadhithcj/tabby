using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Tabby.Dock;

public static class IconCache
{
	private sealed record Job(string Key, string? Path, nint Window, TaskCompletionSource<ImageSource?> Done, int Size = 96, bool Thumb = false);

	[ComImport]
	[Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IShellItemImageFactory
	{
		[PreserveSig]
		int GetImage(NativeSize size, uint flags, out nint bitmap);
	}

	private readonly struct NativeSize(int w, int h)
	{
		public readonly int Width = w;

		public readonly int Height = h;
	}

	private const int Pixels = 96;

	private static readonly BlockingCollection<Job> Queue;

	private static readonly Dictionary<string, Task<ImageSource?>> Cache;

	private static readonly object Gate;

	static IconCache()
	{
		Queue = new BlockingCollection<Job>(new ConcurrentQueue<Job>());
		Cache = new Dictionary<string, Task<ImageSource>>(StringComparer.OrdinalIgnoreCase);
		Gate = new object();
		Thread thread = new Thread(Work);
		thread.IsBackground = true;
		thread.Name = "Tabby icons";
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
	}

	public static Task<ImageSource?> Get(string? path, nint window = 0)
	{
		bool flag = path?.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase) ?? false;
		string key = ((!string.IsNullOrEmpty(path) && !flag) ? path : ("hwnd:" + (IntPtr)window));
		lock (Gate)
		{
			if (Cache.TryGetValue(key, out Task<ImageSource> value))
			{
				return value;
			}
			TaskCompletionSource<ImageSource> taskCompletionSource = new TaskCompletionSource<ImageSource>(TaskCreationOptions.RunContinuationsAsynchronously);
			Cache[key] = taskCompletionSource.Task;
			Queue.Add(new Job(key, flag ? null : path, window, taskCompletionSource));
			return taskCompletionSource.Task;
		}
	}

	public static Task<ImageSource?> ForFile(string path, bool folder)
	{
		string text = (folder ? "" : Path.GetExtension(path));
		bool flag = !folder;
		if (flag)
		{
			bool flag2 = text.Length == 0;
			if (!flag2)
			{
				bool flag3;
				switch (text.ToLowerInvariant())
				{
				case ".exe":
				case ".lnk":
				case ".ico":
				case ".url":
				case ".appref-ms":
					flag3 = true;
					break;
				default:
					flag3 = false;
					break;
				}
				flag2 = flag3;
			}
			flag = flag2;
		}
		string key;
		if (flag)
		{
			key = path;
		}
		else
		{
			key = (folder ? "kind:folder" : ("kind:" + text));
		}
		lock (Gate)
		{
			if (Cache.TryGetValue(key, out Task<ImageSource> value))
			{
				return value;
			}
			TaskCompletionSource<ImageSource> taskCompletionSource = new TaskCompletionSource<ImageSource>(TaskCreationOptions.RunContinuationsAsynchronously);
			Cache[key] = taskCompletionSource.Task;
			Queue.Add(new Job(key, folder ? Path.GetTempPath() : path, 0, taskCompletionSource));
			return taskCompletionSource.Task;
		}
	}

	private static void Work()
	{
		foreach (Job item in Queue.GetConsumingEnumerable())
		{
			ImageSource imageSource = null;
			try
			{
				if (item.Path != null)
				{
					imageSource = FromShell(item.Path, item.Size, item.Thumb);
				}
				if (imageSource == null && !item.Thumb && item.Window != 0)
				{
					string? appId = AppIds.Of(item.Window);
					if (!string.IsNullOrEmpty(appId) && appId.Contains('!'))
					{
						imageSource = PackagedIcon.For("shell:AppsFolder\\" + appId, item.Size);
					}
				}
				if (imageSource == null && item.Window != 0)
				{
					imageSource = FromWindow(item.Window);
				}
			}
			catch (Exception)
			{
				imageSource = null;
			}
			if (imageSource == null && item.Path == null)
			{
				lock (Gate)
				{
					Cache.Remove(item.Key);
				}
			}
			item.Done.TrySetResult(imageSource);
		}
	}

	public static Task<ImageSource?> Thumbnail(string path, int px)
	{
		TaskCompletionSource<ImageSource> taskCompletionSource = new TaskCompletionSource<ImageSource>(TaskCreationOptions.RunContinuationsAsynchronously);
		Queue.Add(new Job("", path, 0, taskCompletionSource, px, Thumb: true));
		return taskCompletionSource.Task;
	}

	private static ImageSource? FromShell(string path, int size = 96, bool thumb = false)
	{
		if (!path.StartsWith("shell:", StringComparison.OrdinalIgnoreCase) && !File.Exists(path) && !Directory.Exists(path))
		{
			return null;
		}
		if (!thumb)
		{
			BitmapSource bitmapSource = PackagedIcon.For(path, size) ?? PackagedIcon.ForPackageExe(path, size);
			if (bitmapSource != null)
			{
				return bitmapSource;
			}
		}
		Guid iid = typeof(IShellItemImageFactory).GUID;
		if (SHCreateItemFromParsingName(path, 0, ref iid, out IShellItemImageFactory item) != 0 || item == null)
		{
			return null;
		}
		nint bitmap = 0;
		try
		{
			if (item.GetImage(new NativeSize(size, size), (!thumb) ? 5u : 0u, out bitmap) != 0 || bitmap == 0)
			{
				return null;
			}
			BitmapSource bitmapSource2 = Imaging.CreateBitmapSourceFromHBitmap(bitmap, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			bitmapSource2.Freeze();
			return bitmapSource2;
		}
		finally
		{
			if (bitmap != 0)
			{
				DeleteObject(bitmap);
			}
			Marshal.FinalReleaseComObject(item);
		}
	}

	private static ImageSource? FromWindow(nint window)
	{
		nint num = 0;
		if (Win32.SendMessageTimeout(window, 127, 1, 0, 2u, 80u, out var result) != 0)
		{
			num = result;
		}
		if (num == 0 && Win32.SendMessageTimeout(window, 127, 2, 0, 2u, 80u, out var result2) != 0)
		{
			num = result2;
		}
		if (num == 0)
		{
			num = Win32.GetClassLongPtr(window, -14);
		}
		if (num == 0)
		{
			return null;
		}
		BitmapSource bitmapSource = Imaging.CreateBitmapSourceFromHIcon(num, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
		bitmapSource.Freeze();
		return bitmapSource;
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHCreateItemFromParsingName([MarshalAs(UnmanagedType.LPWStr)] string path, nint ctx, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory? item);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint obj);
}
