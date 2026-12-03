using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Reflection;
using System.Runtime.InteropServices;

namespace Tabby.Dock;

internal static class SystemStats
{
	public sealed record GpuInfo(string Name, double? LoadPercent, double? TempC, double? FanPercent, double? VramUsedGb, double? VramTotalGb);

	public sealed record DiskInfo(string Drive, double UsedGb, double TotalGb, double UsedPercent);

	public sealed record Snapshot(
		double CpuPercent,
		double? CpuTempC,
		double RamPercent,
		double RamUsedGb,
		double RamTotalGb,
		double DownBytesPerSec,
		double UpBytesPerSec,
		TimeSpan Uptime,
		GpuInfo? Gpu,
		DiskInfo? Disk,
		bool HasBattery,
		int BatteryPercent,
		bool BatteryCharging,
		int BatterySecondsLeft);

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

	private static readonly object GpuGate = new object();

	private static GpuInfo? _cachedGpu;

	private static long _gpuTick;

	private static bool _gpuUnavailable;

	private static string? _nvidiaSmiPath;

	private static readonly object TempGate = new object();

	private static double? _cachedCpuTemp;

	private static long _cpuTempTick;

	private static bool _cpuTempUnavailable;

	private static readonly object DiskGate = new object();

	private static DiskInfo? _cachedDisk;

	private static long _diskTick;

	public static Snapshot Read()
	{
		double cpu;
		double ramPct;
		double usedGb;
		double totalGb;
		double down;
		double up;
		lock (Gate)
		{
			cpu = ReadCpu();
			(ramPct, usedGb, totalGb) = ReadMemory();
			(down, up) = ReadNetwork();
		}
		GpuInfo? gpu = ReadGpu();
		double? cpuTemp = ReadCpuTempC();
		DiskInfo? disk = ReadDisk();
		var (hasBat, batPct, batChg) = SystemState.Battery();
		int batSecs = (hasBat && !batChg) ? SystemState.BatterySecondsLeft() : -1;
		return new Snapshot(
			cpu,
			cpuTemp,
			ramPct,
			usedGb,
			totalGb,
			down,
			up,
			TimeSpan.FromMilliseconds(Environment.TickCount64),
			gpu,
			disk,
			hasBat,
			batPct,
			batChg,
			batSecs);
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

	public static string FormatDuration(int seconds)
	{
		if (seconds <= 0)
		{
			return "—";
		}
		TimeSpan ts = TimeSpan.FromSeconds(seconds);
		int hours = (int)ts.TotalHours;
		if (hours > 0)
		{
			return $"{hours}h {ts.Minutes}m";
		}
		return $"{Math.Max(1, ts.Minutes)}m";
	}

	private static GpuInfo? ReadGpu()
	{
		lock (GpuGate)
		{
			if (_gpuUnavailable)
			{
				return null;
			}
			long now = Environment.TickCount64;
			if (_gpuTick != 0 && now - _gpuTick < 2500L)
			{
				return _cachedGpu;
			}
			_nvidiaSmiPath ??= ResolveNvidiaSmi();
			if (_nvidiaSmiPath == null)
			{
				_gpuUnavailable = true;
				return null;
			}
			try
			{
				using Process proc = new Process();
				proc.StartInfo = new ProcessStartInfo
				{
					FileName = _nvidiaSmiPath,
					Arguments = "--query-gpu=name,utilization.gpu,temperature.gpu,fan.speed,memory.used,memory.total --format=csv,noheader,nounits",
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardOutput = true,
					RedirectStandardError = true
				};
				if (!proc.Start())
				{
					_gpuTick = now;
					return _cachedGpu;
				}
				string output = proc.StandardOutput.ReadToEnd();
				proc.WaitForExit(1000);
				string? line = output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
				if (!string.IsNullOrWhiteSpace(line))
				{
					string[] cols = line.Split(',');
					if (cols.Length >= 6)
					{
						string name = cols[0].Trim();
						double? load = ParseNullable(cols[1]);
						double? temp = ParseNullable(cols[2]);
						double? fan = ParseNullable(cols[3]);
						double? memUsedMb = ParseNullable(cols[4]);
						double? memTotalMb = ParseNullable(cols[5]);
						_cachedGpu = new GpuInfo(
							string.IsNullOrWhiteSpace(name) ? "NVIDIA GPU" : name,
							load,
							temp,
							fan,
							memUsedMb.HasValue ? memUsedMb.Value / 1024.0 : null,
							memTotalMb.HasValue ? memTotalMb.Value / 1024.0 : null);
					}
				}
				_gpuTick = Environment.TickCount64;
				return _cachedGpu;
			}
			catch (Exception)
			{
				_gpuTick = Environment.TickCount64;
				return _cachedGpu;
			}
		}
	}

	private static string? ResolveNvidiaSmi()
	{
		string sys = Path.Combine(Environment.SystemDirectory, "nvidia-smi.exe");
		if (File.Exists(sys))
		{
			return sys;
		}
		string nv = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "NVIDIA Corporation", "NVSMI", "nvidia-smi.exe");
		return File.Exists(nv) ? nv : null;
	}

	private static double? ParseNullable(string raw)
	{
		string s = raw.Trim();
		if (s.Length == 0 || s.Contains("N/A", StringComparison.OrdinalIgnoreCase) || s.Contains("Not Supported", StringComparison.OrdinalIgnoreCase))
		{
			return null;
		}
		return double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double val) ? val : null;
	}

	private static double? ReadCpuTempC()
	{
		lock (TempGate)
		{
			if (_cpuTempUnavailable)
			{
				return null;
			}
			long now = Environment.TickCount64;
			if (_cpuTempTick != 0 && now - _cpuTempTick < 5000L)
			{
				return _cachedCpuTemp;
			}
			_cpuTempTick = now;
			object? loc = null;
			object? svc = null;
			object? col = null;
			try
			{
				Type? locType = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
				if (locType == null)
				{
					_cpuTempUnavailable = true;
					return null;
				}
				loc = Activator.CreateInstance(locType);
				if (loc == null)
				{
					_cpuTempUnavailable = true;
					return null;
				}
				svc = locType.InvokeMember("ConnectServer", BindingFlags.InvokeMethod, null, loc, new object[] { ".", @"root\wmi" });
				if (svc == null)
				{
					_cpuTempUnavailable = true;
					return null;
				}
				col = svc.GetType().InvokeMember("ExecQuery", BindingFlags.InvokeMethod, null, svc, new object[] { "SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature" });
				double best = double.NaN;
				if (col is IEnumerable enumerable)
				{
					foreach (object item in enumerable)
					{
						try
						{
							object? props = item.GetType().InvokeMember("Properties_", BindingFlags.GetProperty, null, item, null);
							object? prop = props?.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, props, new object[] { "CurrentTemperature", 0 });
							object? val = prop?.GetType().InvokeMember("Value", BindingFlags.GetProperty, null, prop, null);
							if (val != null)
							{
								double c = Convert.ToDouble(val, CultureInfo.InvariantCulture) / 10.0 - 273.15;
								if (c > 0.0 && c < 140.0 && (double.IsNaN(best) || c > best))
								{
									best = c;
								}
							}
						}
						finally
						{
							if (Marshal.IsComObject(item))
							{
								Marshal.ReleaseComObject(item);
							}
						}
					}
				}
				if (double.IsNaN(best))
				{
					_cpuTempUnavailable = true;
					_cachedCpuTemp = null;
				}
				else
				{
					_cachedCpuTemp = best;
				}
				return _cachedCpuTemp;
			}
			catch (Exception)
			{
				_cpuTempUnavailable = true;
				_cachedCpuTemp = null;
				return null;
			}
			finally
			{
				ReleaseCom(col);
				ReleaseCom(svc);
				ReleaseCom(loc);
			}
		}
	}

	private static void ReleaseCom(object? obj)
	{
		if (obj != null && Marshal.IsComObject(obj))
		{
			Marshal.ReleaseComObject(obj);
		}
	}

	private static DiskInfo? ReadDisk()
	{
		lock (DiskGate)
		{
			long now = Environment.TickCount64;
			if (_diskTick != 0 && now - _diskTick < 5000L && _cachedDisk != null)
			{
				return _cachedDisk;
			}
			_diskTick = now;
			try
			{
				string root = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
				DriveInfo di = new DriveInfo(root);
				if (di.IsReady && di.TotalSize > 0)
				{
					double totalGb = (double)di.TotalSize / 1073741824.0;
					double usedGb = (double)(di.TotalSize - di.AvailableFreeSpace) / 1073741824.0;
					double pct = Math.Clamp(usedGb / totalGb * 100.0, 0.0, 100.0);
					_cachedDisk = new DiskInfo(di.Name.TrimEnd('\\'), usedGb, totalGb, pct);
				}
			}
			catch (Exception)
			{
			}
			return _cachedDisk;
		}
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
