using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

internal static class Perf
{
	private static readonly bool On = Environment.GetEnvironmentVariable("TABBY_PERF") == "1";

	private static readonly string File = Path.Combine(DataFolder.Path, "perf.log");

	private static string Marks = "";

	private static readonly Stopwatch Since = new Stopwatch();

	public static void Start()
	{
		if (On)
		{
			Since.Restart();
			Marks = "";
		}
	}

	public static void Mark(string step)
	{
		if (On)
		{
			Marks += $"  {step}@{Since.Elapsed.TotalMilliseconds:0}";
		}
	}

	public static void Note(string what)
	{
		if (!On)
		{
			return;
		}
		try
		{
			System.IO.File.AppendAllText(File, $"{DateTime.Now:HH:mm:ss.fff} {what}\n");
		}
		catch (Exception)
		{
		}
	}

	public static void WatchMemory()
	{
		if (!On)
		{
			return;
		}
		DispatcherTimer dispatcherTimer = new DispatcherTimer();
		dispatcherTimer.Interval = TimeSpan.FromSeconds(15L);
		dispatcherTimer.Tick += (object? _, EventArgs _) =>
		{
			using Process process = Process.GetCurrentProcess();
			GCMemoryInfo gCMemoryInfo = GC.GetGCMemoryInfo();
			Note($"memory: working set {process.WorkingSet64 >> 20} MB, private {process.PrivateMemorySize64 >> 20} MB, .NET heap {GC.GetTotalMemory(forceFullCollection: false) >> 20} MB (committed {gCMemoryInfo.TotalCommittedBytes >> 20} MB, gen2 {GC.CollectionCount(2)}), threads {process.Threads.Count}");
		};
		dispatcherTimer.Start();
	}

	public static void Watch(string what, double ms)
	{
		if (!On)
		{
			return;
		}
		Stopwatch clock = Stopwatch.StartNew();
		List<double> frames = new List<double>();
		TimeSpan last = TimeSpan.MinValue;
		EventHandler tick = null;
		tick = (object? _, EventArgs e) =>
		{
			if (e is RenderingEventArgs e2)
			{
				if (e2.RenderingTime == last)
				{
					return;
				}
				last = e2.RenderingTime;
			}
			frames.Add(clock.Elapsed.TotalMilliseconds);
			if (frames.Count <= 3)
			{
				Mark("frame" + frames.Count);
			}
			if (clock.Elapsed.TotalMilliseconds < ms)
			{
				return;
			}
			CompositionTarget.Rendering -= tick;
			double num = frames[0];
			List<double> list = frames;
			double num2 = list[list.Count - 1] - num;
			double num3 = 0.0;
			List<string> list2 = new List<string>();
			for (int i = 1; i < frames.Count; i++)
			{
				num3 = Math.Max(num3, frames[i] - frames[i - 1]);
				list2.Add((frames[i] - frames[i - 1]).ToString("0"));
			}
			double value = ((num2 > 0.0) ? ((double)((frames.Count - 1) * 1000) / num2) : 0.0);
			try
			{
				System.IO.File.AppendAllText(File, $"{DateTime.Now:HH:mm:ss} {what,-16} gpu={Flyout.Gpu,-5} first frame {num,5:0} ms  {value,5:0} fps  worst gap {num3,5:0} ms  ({frames.Count} frames)  [{string.Join(" ", list2)}]{Marks}\n");
				Marks = "";
			}
			catch (Exception)
			{
			}
		};
		CompositionTarget.Rendering += tick;
	}
}
