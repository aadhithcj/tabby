using System;
using System.Runtime.InteropServices;

namespace Tabby.Dock;

internal sealed class Thumbnail : IDisposable
{
	private struct S
	{
		public int W;

		public int H;
	}

	private struct R
	{
		public int L;

		public int T;

		public int Rr;

		public int B;
	}

	private struct Props
	{
		public uint Flags;

		public R Dest;

		public R Source;

		public byte Opacity;

		[MarshalAs(UnmanagedType.Bool)]
		public bool Visible;

		[MarshalAs(UnmanagedType.Bool)]
		public bool ClientOnly;
	}

	private nint _handle;

	private Thumbnail(nint handle)
	{
		_handle = handle;
	}

	public static Thumbnail? Register(nint destination, nint source)
	{
		if (destination == 0 || !Win32.IsWindow(source))
		{
			return null;
		}
		if (DwmRegisterThumbnail(destination, source, out var thumb) < 0 || thumb == 0)
		{
			return null;
		}
		return new Thumbnail(thumb);
	}

	public bool SourceSize(out int width, out int height)
	{
		width = (height = 0);
		if (_handle == 0 || DwmQueryThumbnailSourceSize(_handle, out var size) < 0)
		{
			return false;
		}
		width = size.W;
		height = size.H;
		if (width > 0)
		{
			return height > 0;
		}
		return false;
	}

	public void Update(int left, int top, int right, int bottom, byte opacity)
	{
		if (_handle != 0)
		{
			Props props = new Props
			{
				Flags = 29u,
				Dest = new R
				{
					L = left,
					T = top,
					Rr = right,
					B = bottom
				},
				Opacity = opacity,
				Visible = true,
				ClientOnly = true
			};
			DwmUpdateThumbnailProperties(_handle, ref props);
		}
	}

	public void Dispose()
	{
		if (_handle != 0)
		{
			DwmUnregisterThumbnail(_handle);
		}
		_handle = 0;
	}

	[DllImport("dwmapi.dll")]
	private static extern int DwmRegisterThumbnail(nint dest, nint src, out nint thumb);

	[DllImport("dwmapi.dll")]
	private static extern int DwmUpdateThumbnailProperties(nint thumb, ref Props props);

	[DllImport("dwmapi.dll")]
	private static extern int DwmQueryThumbnailSourceSize(nint thumb, out S size);

	[DllImport("dwmapi.dll")]
	private static extern int DwmUnregisterThumbnail(nint thumb);
}
