using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Tabby.Dock;

internal static class Glass
{
	private struct AccentPolicy
	{
		public int State;

		public int Flags;

		public uint Gradient;

		public int Animation;
	}

	private struct CompositionData
	{
		public int Attribute;

		public nint Data;

		public int Size;
	}

	private const int DwmUseDarkMode = 20;

	private const int DwmCorner = 33;

	private const int DwmBorderColor = 34;

	private const int DwmBackdrop = 38;

	public static void Clear(Window window)
	{
		nint num = Prepare(window, rounded: false);
		if (num != 0)
		{
			int value = 1;
			Win32.DwmSetWindowAttribute(num, 38, ref value, 4);
			SetAccent(num, 0);
		}
	}

	public static void Acrylic(Window window, bool rounded = true)
	{
		nint num = Prepare(window, rounded, Colors.Transparent);
		if (num != 0)
		{
			int value = 3;
			if (Win32.DwmSetWindowAttribute(num, 38, ref value, 4) != 0)
			{
				SetAccent(num, 4, 2566914048u);
			}
		}
	}

	public static void AcrylicDark(Window window, bool rounded = true)
	{
		Color dark = Color.FromRgb(14, 15, 18);
		nint num = Prepare(window, rounded, dark);
		if (num != 0)
		{
			int value = 3;
			if (Win32.DwmSetWindowAttribute(num, 38, ref value, 4) != 0)
			{
				SetAccent(num, 4, 3423473426u);
			}
		}
	}

	// Opaque dark surface, no system backdrop. The acrylic tint settles a
	// frame or two after the window appears, which shows as a light flash.
	public static void Dark(Window window, bool rounded = true)
	{
		Color dark = Color.FromRgb(14, 15, 18);
		nint num = Prepare(window, rounded, dark, extendFrame: false);
		if (num != 0)
		{
			int value = 1;
			Win32.DwmSetWindowAttribute(num, 38, ref value, 4);
			SetAccent(num, 0);
		}
	}

	private static nint Prepare(Window window, bool rounded)
	{
		return Prepare(window, rounded, Colors.Transparent);
	}

	private static nint Prepare(Window window, bool rounded, Color bgColor, bool extendFrame = true)
	{
		nint handle = new WindowInteropHelper(window).Handle;
		if (handle == 0)
		{
			return 0;
		}
		HwndTarget hwndTarget = HwndSource.FromHwnd(handle)?.CompositionTarget;
		if (hwndTarget != null)
		{
			hwndTarget.BackgroundColor = bgColor;
		}
		int value = 1;
		Win32.DwmSetWindowAttribute(handle, 20, ref value, 4);
		int value2 = ((!rounded) ? 1 : 2);
		Win32.DwmSetWindowAttribute(handle, 33, ref value2, 4);
		int value3 = -2;
		Win32.DwmSetWindowAttribute(handle, 34, ref value3, 4);
		if (extendFrame)
		{
			Win32.Margins margins = new Win32.Margins
			{
				Left = -1,
				Right = -1,
				Top = -1,
				Bottom = -1
			};
			Win32.DwmExtendFrameIntoClientArea(handle, ref margins);
		}
		return handle;
	}

	private static void SetAccent(nint hwnd, int state, uint gradient = 0u)
	{
		AccentPolicy structure = new AccentPolicy
		{
			State = state,
			Flags = 2,
			Gradient = gradient
		};
		int num = Marshal.SizeOf(structure);
		nint num2 = Marshal.AllocHGlobal(num);
		try
		{
			Marshal.StructureToPtr(structure, num2, fDeleteOld: false);
			CompositionData data = new CompositionData
			{
				Attribute = 19,
				Data = num2,
				Size = num
			};
			SetWindowCompositionAttribute(hwnd, ref data);
		}
		finally
		{
			Marshal.FreeHGlobal(num2);
		}
	}

	[DllImport("user32.dll")]
	private static extern int SetWindowCompositionAttribute(nint hwnd, ref CompositionData data);
}
