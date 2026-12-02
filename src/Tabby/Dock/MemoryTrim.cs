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
		DispatcherTimer dispatcherTimer = new DispatcherTimer(DispatcherPriority.ApplicationIdle)
		{
			Interval = TimeSpan.FromSeconds(20L)
		};
		long started = Environment.TickCount64;
		dispatcherTimer.Tick += (object? _, EventArgs _) =>
		{
			long tickCount = Environment.TickCount64;
			if (Flyout.Open != null)
			{
				_busyAt = tickCount;
			}
			else if (tickCount - started >= 25000 && tickCount - _busyAt >= 15000 && (_lastAt == 0L || tickCount - _lastAt >= 300000))
			{
				using (Process process = Process.GetCurrentProcess())
				{
					long workingSet = process.WorkingSet64;
					if (_lastAt == 0L || workingSet >= _lastSize + 41943040)
					{
						SetProcessWorkingSetSize(GetCurrentProcess(), -1, -1);
						process.Refresh();
						_lastAt = tickCount;
						_lastSize = process.WorkingSet64;
						Perf.Note($"memory trimmed: {workingSet >> 20} MB → {_lastSize >> 20} MB");
					}
				}
			}
		};
		dispatcherTimer.Start();
	}
}
