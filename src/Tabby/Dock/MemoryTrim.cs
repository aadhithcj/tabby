using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Threading;

namespace Tabby.Dock;

internal static class MemoryTrim
{
	private static long _lastAt;

	private static long _lastSize;

	private static long _busyAt;

	[DllImport("kernel32.dll")]
	private static extern nint GetCurrentProcess();

	[DllImport("kernel32.dll")]
	private static extern bool SetProcessWorkingSetSize(nint process, nint min, nint max);

	public static void Start()
	{
		// Keep Tabby's working set resident in memory so returning from fullscreen
		// or opening tray apps does not trigger page-fault hitches.
	}
}
