using System;
using System.Runtime.InteropServices;

namespace Tabby.Dock;

internal sealed class AppBar : IDisposable
{
	internal struct AppBarData
	{
		public uint Size;

		public nint Hwnd;

		public uint Callback;

		public uint Edge;

		public Win32.Rect Rc;

		public nint Param;
	}

	public const int CallbackMessage = 32809;

	private nint _hwnd;

	public Win32.Rect Reserve(nint hwnd, Win32.Rect monitor, int height)
	{
		AppBarData data = New(hwnd);
		if (_hwnd == 0)
		{
			data.Callback = 32809u;
			SHAppBarMessage(0u, ref data);
			_hwnd = hwnd;
		}
		data.Edge = 3u;
		data.Rc = new Win32.Rect
		{
			Left = monitor.Left,
			Right = monitor.Right,
			Top = monitor.Bottom - height,
			Bottom = monitor.Bottom
		};
		if (_hwnd == 0)
		{
			return data.Rc;
		}
		SHAppBarMessage(2u, ref data);
		data.Rc.Top = data.Rc.Bottom - height;
		SHAppBarMessage(3u, ref data);
		return data.Rc;
	}

	public Win32.Rect? Query(Win32.Rect monitor, int height)
	{
		if (_hwnd == 0)
		{
			return null;
		}
		AppBarData data = New(_hwnd);
		data.Edge = 3u;
		data.Rc = new Win32.Rect
		{
			Left = monitor.Left,
			Right = monitor.Right,
			Top = monitor.Bottom - height,
			Bottom = monitor.Bottom
		};
		SHAppBarMessage(2u, ref data);
		data.Rc.Top = data.Rc.Bottom - height;
		return data.Rc;
	}

	public void Forget()
	{
		_hwnd = 0;
	}

	public void Dispose()
	{
		if (_hwnd != 0)
		{
			AppBarData data = New(_hwnd);
			SHAppBarMessage(1u, ref data);
			_hwnd = 0;
		}
	}

	private static AppBarData New(nint hwnd)
	{
		return new AppBarData
		{
			Size = (uint)Marshal.SizeOf<AppBarData>(),
			Hwnd = hwnd
		};
	}

	internal static nuint SHAppBarMessage(uint msg, ref AppBarData data)
	{
		AppBarData copy = data;
		nuint result = TrayHost.Aside(() => ShellCall(msg, ref copy));
		data = copy;
		return result;
	}

	[DllImport("shell32.dll", EntryPoint = "SHAppBarMessage")]
	private static extern nuint ShellCall(uint msg, ref AppBarData data);
}
