using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace Tabby.Dock;

internal static class SystemStats
{
	public sealed record Snapshot(double CpuPercent, double RamPercent, double RamUsedGb, double RamTotalGb, double DownBytesPerSec, double UpBytesPerSec, TimeSpan Uptime);

	public sealed record ProcInfo(int Pid, string Name, string? Path, double CpuPercent, double MemoryMb);

	[StructLayout(LayoutKind.Sequential)]
	private struct MemoryStatusEx
	{
		public uint Length;

		public uint MemoryLoad;

		public ulong TotalPhys;

		public ulong AvailPhys;

		public ulong TotalPageFile;

		public ulong AvailPageFile;

		public ulong TotalVirtual;

		public ulong AvailVirtual;

		public ulong AvailExtendedVirtual;
	}

	private static ulong _prevIdle;

	private static ulong _prevKernel;

	private static ulong _prevUser;

	private static bool _hasCpu;

	private static long _prevRx;

	private static long _prevTx;

	private static long _prevNetTick;

	private static readonly Dictionary<int, (TimeSpan Cpu, long Tick)> ProcCpu = new Dictionary<int, (TimeSpan, long)>();

	private static readonly object Gate = new object();

	public static Snapshot Read()
	{
		lock (Gate)
		{
			double cpu = ReadCpu();
			(double ramPct, double usedGb, double totalGb) = ReadMemory();
			(double down, double up) = ReadNetwork();
			return new Snapshot(cpu, ramPct, usedGb, totalGb, down, up, TimeSpan.FromMilliseconds(Environment.TickCount64));
		}
	}

	public static List<ProcInfo> TopProcesses(int count = 6)
	{
		long now = Environment.TickCount64;
		int cores = Math.Max(1, Environment.ProcessorCount);
		List<ProcInfo> list = new List<ProcInfo>(16);
		HashSet<int> alive = new HashSet<int>();
		Process[] procs = Process.GetProcesses();
		try
		{
			foreach (Process p in procs)
			{
				try
				{
					if (p.Id <= 4)
					{
						continue;
					}
					alive.Add(p.Id);
					double memMb = (double)p.WorkingSet64 / 1048576.0;
					if (memMb < 8.0)
					{
						continue;
					}
					double cpuPct = 0.0;
					try
					{
						TimeSpan totalCpu = p.TotalProcessorTime;
						if (ProcCpu.TryGetValue(p.Id, out var prev) && now > prev.Tick)
						{
							double elapsedMs = (now - prev.Tick) * cores;
							cpuPct = Math.Clamp((totalCpu - prev.Cpu).TotalMilliseconds / elapsedMs * 100.0, 0.0, 100.0);
						}
						ProcCpu[p.Id] = (totalCpu, now);
					}
					catch (Exception)
					{
					}
					string? path = Win32.ProcessPath((uint)p.Id);
					string name = (path != null ? AppsIsland.ProgramName(path) : p.ProcessName);
					list.Add(new ProcInfo(p.Id, name, path, cpuPct, memMb));
				}
				catch (Exception)
				{
				}
				finally
				{
					p.Dispose();
				}
			}
			foreach (int dead in ProcCpu.Keys.Where((int id) => !alive.Contains(id)).ToList())
			{
				ProcCpu.Remove(dead);
			}
		}
		catch (Exception)
		{
		}
		return list.OrderByDescending((ProcInfo x) => x.CpuPercent * 40.0 + x.MemoryMb).Take(count).ToList();
	}

	public static string FormatRate(double bytesPerSec)
	{
		if (bytesPerSec >= 1048576.0)
		{
			return $"{bytesPerSec / 1048576.0:0.0} MB/s";
		}
		if (bytesPerSec >= 1024.0)
		{
			return $"{bytesPerSec / 1024.0:0} KB/s";
		}
		return $"{Math.Max(0.0, bytesPerSec):0} B/s";
	}

	private static double ReadCpu()
	{
		if (!GetSystemTimes(out ulong idle, out ulong kernel, out ulong user))
		{
			return 0.0;
		}
		if (!_hasCpu)
		{
			_prevIdle = idle;
			_prevKernel = kernel;
			_prevUser = user;
			_hasCpu = true;
			return 0.0;
		}
		ulong dIdle = idle - _prevIdle;
		ulong dKernel = kernel - _prevKernel;
		ulong dUser = user - _prevUser;
		_prevIdle = idle;
		_prevKernel = kernel;
		_prevUser = user;
		ulong total = dKernel + dUser;
		if (total == 0)
		{
			return 0.0;
		}
		double busy = (double)(total - dIdle) / (double)total * 100.0;
		return Math.Clamp(busy, 0.0, 100.0);
	}

	private static (double Percent, double UsedGb, double TotalGb) ReadMemory()
	{
		MemoryStatusEx mem = new MemoryStatusEx
		{
			Length = (uint)Marshal.SizeOf<MemoryStatusEx>()
		};
		if (!GlobalMemoryStatusEx(ref mem) || mem.TotalPhys == 0)
		{
			return (0.0, 0.0, 0.0);
		}
		double totalGb = (double)mem.TotalPhys / 1073741824.0;
		double usedGb = (double)(mem.TotalPhys - mem.AvailPhys) / 1073741824.0;
		double pct = Math.Clamp(usedGb / totalGb * 100.0, 0.0, 100.0);
		return (pct, usedGb, totalGb);
	}

	private static (double Down, double Up) ReadNetwork()
	{
		try
		{
			long rx = 0L;
			long tx = 0L;
			foreach (NetworkInterface ni in NetworkInterface.GetAllNetworkInterfaces())
			{
				if (ni.OperationalStatus == OperationalStatus.Up && ni.NetworkInterfaceType != NetworkInterfaceType.Loopback && ni.NetworkInterfaceType != NetworkInterfaceType.Tunnel)
				{
					IPInterfaceStatistics stats = ni.GetIPStatistics();
					rx += stats.BytesReceived;
					tx += stats.BytesSent;
				}
			}
			long now = Environment.TickCount64;
			if (_prevNetTick == 0 || now <= _prevNetTick)
			{
				_prevRx = rx;
				_prevTx = tx;
				_prevNetTick = now;
				return (0.0, 0.0);
			}
			double secs = (double)(now - _prevNetTick) / 1000.0;
			double down = Math.Max(0.0, (double)(rx - _prevRx) / secs);
			double up = Math.Max(0.0, (double)(tx - _prevTx) / secs);
			_prevRx = rx;
			_prevTx = tx;
			_prevNetTick = now;
			return (down, up);
		}
		catch (Exception)
		{
			return (0.0, 0.0);
		}
	}

	[DllImport("kernel32.dll")]
	private static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);

	[DllImport("kernel32.dll")]
	private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);
}
