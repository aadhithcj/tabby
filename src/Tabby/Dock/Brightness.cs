using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace Tabby.Dock;

internal static class Brightness
{
	public sealed record Monitor(string Id, string Name, bool IsInternal, int Level, int Min, int Max, string? WmiInstance, nint HMonitor, int PhysicalIndex);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct PhysicalMonitor
	{
		public nint Handle;

		[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
		public string Description;
	}

	private static readonly object CacheGate = new object();

	private static readonly object WriteGate = new object();

	private static List<Monitor> _cache = new List<Monitor>();

	private static bool _hasRead;

	private static int _reading;

	private static int _writing;

	private static readonly Dictionary<string, (Monitor Target, int Percent)> PendingWrites = new Dictionary<string, (Monitor, int)>(StringComparer.OrdinalIgnoreCase);

	public static event Action? Changed;

	public static bool HasRead
	{
		get
		{
			lock (CacheGate)
			{
				return _hasRead;
			}
		}
	}

	public static List<Monitor> Cached()
	{
		lock (CacheGate)
		{
			return new List<Monitor>(_cache);
		}
	}

	public static int? AvgPercent()
	{
		lock (CacheGate)
		{
			if (_cache.Count == 0)
			{
				return null;
			}
			return (int)Math.Round(_cache.Average(m => m.Level));
		}
	}

	public static async Task<List<Monitor>> ReadAsync()
	{
		if (Interlocked.CompareExchange(ref _reading, 1, 0) != 0)
		{
			return Cached();
		}
		try
		{
			List<Monitor> list = await Task.Run(ReadAll).ConfigureAwait(false);
			lock (CacheGate)
			{
				_cache = new List<Monitor>(list);
				_hasRead = true;
			}
			Changed?.Invoke();
			return list;
		}
		finally
		{
			Interlocked.Exchange(ref _reading, 0);
		}
	}

	public static void Set(string id, int percent)
	{
		percent = Math.Clamp(percent, 0, 100);
		Monitor? target = null;
		lock (CacheGate)
		{
			for (int i = 0; i < _cache.Count; i++)
			{
				if (string.Equals(_cache[i].Id, id, StringComparison.OrdinalIgnoreCase))
				{
					target = _cache[i] with { Level = percent };
					_cache[i] = target;
					break;
				}
			}
		}
		if (target == null)
		{
			return;
		}
		Changed?.Invoke();
		EnqueueWrite(target, percent);
	}

	public static void SetAll(int percent)
	{
		percent = Math.Clamp(percent, 0, 100);
		List<Monitor> targets = new List<Monitor>();
		lock (CacheGate)
		{
			for (int i = 0; i < _cache.Count; i++)
			{
				Monitor updated = _cache[i] with { Level = percent };
				_cache[i] = updated;
				targets.Add(updated);
			}
		}
		if (targets.Count == 0)
		{
			return;
		}
		Changed?.Invoke();
		foreach (Monitor target in targets)
		{
			EnqueueWrite(target, percent);
		}
	}

	public static void AdjustAll(int delta)
	{
		List<Monitor> targets = new List<Monitor>();
		lock (CacheGate)
		{
			for (int i = 0; i < _cache.Count; i++)
			{
				Monitor m = _cache[i];
				int next = Math.Clamp(m.Level + delta, 0, 100);
				Monitor updated = m with { Level = next };
				_cache[i] = updated;
				targets.Add(updated);
			}
		}
		if (targets.Count == 0)
		{
			_ = ReadAsync();
			return;
		}
		Changed?.Invoke();
		foreach (Monitor target in targets)
		{
			EnqueueWrite(target, target.Level);
		}
	}

	private static void EnqueueWrite(Monitor target, int percent)
	{
		lock (WriteGate)
		{
			PendingWrites[target.Id] = (target, percent);
		}
		if (Interlocked.CompareExchange(ref _writing, 1, 0) != 0)
		{
			return;
		}
		_ = Task.Run(async () =>
		{
			try
			{
				await Task.Delay(30).ConfigureAwait(false);
				while (true)
				{
					List<(Monitor Target, int Percent)> batch;
					lock (WriteGate)
					{
						if (PendingWrites.Count == 0)
						{
							break;
						}
						batch = PendingWrites.Values.ToList();
						PendingWrites.Clear();
					}
					foreach (var (mon, pct) in batch)
					{
						ApplyHardware(mon, pct);
					}
					await Task.Delay(25).ConfigureAwait(false);
				}
			}
			finally
			{
				Interlocked.Exchange(ref _writing, 0);
				(Monitor Target, int Percent)? next = null;
				lock (WriteGate)
				{
					if (PendingWrites.Count > 0)
					{
						next = PendingWrites.Values.First();
					}
				}
				if (next.HasValue)
				{
					EnqueueWrite(next.Value.Target, next.Value.Percent);
				}
			}
		});
	}

	private static List<Monitor> ReadAll()
	{
		List<Monitor> results = new List<Monitor>();
		List<Win32.Display> displays = Win32.Displays();
		int idx = 1;

		try
		{
			foreach (var (instance, current) in ReadWmi())
			{
				string name = GuessInternalName(displays);
				results.Add(new Monitor(
					Id: "wmi:" + instance,
					Name: name,
					IsInternal: true,
					Level: Math.Clamp(current, 0, 100),
					Min: 0,
					Max: 100,
					WmiInstance: instance,
					HMonitor: 0,
					PhysicalIndex: 0));
			}
		}
		catch (Exception)
		{
		}

		foreach (Win32.Display d in displays)
		{
			try
			{
				if (!GetNumberOfPhysicalMonitorsFromHMONITOR(d.Handle, out uint count) || count == 0)
				{
					continue;
				}
				PhysicalMonitor[] arr = new PhysicalMonitor[count];
				if (!GetPhysicalMonitorsFromHMONITOR(d.Handle, count, arr))
				{
					continue;
				}
				try
				{
					for (int i = 0; i < count; i++)
					{
						if (!GetMonitorBrightness(arr[i].Handle, out uint min, out uint cur, out uint max) || max <= min)
						{
							continue;
						}
						int pct = (int)Math.Clamp(Math.Round((double)(cur - min) * 100.0 / (double)(max - min)), 0.0, 100.0);
						string label = (!string.IsNullOrWhiteSpace(d.Name) && !d.Name.Equals("Display", StringComparison.OrdinalIgnoreCase))
							? d.Name
							: (!string.IsNullOrWhiteSpace(arr[i].Description) && !arr[i].Description.Contains("Generic PnP", StringComparison.OrdinalIgnoreCase)
								? arr[i].Description.Trim()
								: $"Monitor {idx}");
						results.Add(new Monitor(
							Id: $"ddc:{d.Handle}:{i}",
							Name: label,
							IsInternal: false,
							Level: pct,
							Min: (int)min,
							Max: (int)max,
							WmiInstance: null,
							HMonitor: d.Handle,
							PhysicalIndex: i));
						idx++;
					}
				}
				finally
				{
					DestroyPhysicalMonitors(count, arr);
				}
			}
			catch (Exception)
			{
			}
		}

		return results;
	}

	private static string GuessInternalName(List<Win32.Display> displays)
	{
		Win32.Display? primary = displays.FirstOrDefault(d => d.Primary) ?? displays.FirstOrDefault();
		if (primary != null && !string.IsNullOrWhiteSpace(primary.Name) && !primary.Name.Equals("Internal display", StringComparison.OrdinalIgnoreCase))
		{
			return $"Built-in display ({primary.Name})";
		}
		return "Built-in display";
	}

	private static List<(string Instance, int Current)> ReadWmi()
	{
		List<(string, int)> items = new List<(string, int)>();
		Type? locType = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
		if (locType == null)
		{
			return items;
		}
		object? loc = null;
		object? svc = null;
		object? col = null;
		try
		{
			loc = Activator.CreateInstance(locType);
			if (loc == null)
			{
				return items;
			}
			svc = locType.InvokeMember("ConnectServer", BindingFlags.InvokeMethod, null, loc, new object[] { ".", @"root\wmi" });
			if (svc == null)
			{
				return items;
			}
			col = svc.GetType().InvokeMember("ExecQuery", BindingFlags.InvokeMethod, null, svc, new object[] { "SELECT InstanceName, CurrentBrightness FROM WmiMonitorBrightness" });
			if (col is IEnumerable enumerable)
			{
				foreach (object obj in enumerable)
				{
					try
					{
						string? inst = ReadWmiProp(obj, "InstanceName")?.ToString();
						object? curObj = ReadWmiProp(obj, "CurrentBrightness");
						if (!string.IsNullOrWhiteSpace(inst) && curObj != null)
						{
							items.Add((inst, Convert.ToInt32(curObj)));
						}
					}
					finally
					{
						if (Marshal.IsComObject(obj))
						{
							Marshal.ReleaseComObject(obj);
						}
					}
				}
			}
		}
		finally
		{
			ReleaseCom(col);
			ReleaseCom(svc);
			ReleaseCom(loc);
		}
		return items;
	}

	private static void ApplyHardware(Monitor target, int percent)
	{
		if (target.IsInternal && target.WmiInstance != null)
		{
			ApplyWmi(target.WmiInstance, percent);
		}
		else if (target.HMonitor != 0)
		{
			ApplyDdc(target.HMonitor, target.PhysicalIndex, target.Min, target.Max, percent);
		}
	}

	private static void ApplyWmi(string instanceName, int percent)
	{
		Type? locType = Type.GetTypeFromProgID("WbemScripting.SWbemLocator");
		if (locType == null)
		{
			return;
		}
		object? loc = null;
		object? svc = null;
		object? col = null;
		try
		{
			loc = Activator.CreateInstance(locType);
			if (loc == null)
			{
				return;
			}
			svc = locType.InvokeMember("ConnectServer", BindingFlags.InvokeMethod, null, loc, new object[] { ".", @"root\wmi" });
			if (svc == null)
			{
				return;
			}
			col = svc.GetType().InvokeMember("ExecQuery", BindingFlags.InvokeMethod, null, svc, new object[] { "SELECT * FROM WmiMonitorBrightnessMethods" });
			if (col is IEnumerable enumerable)
			{
				foreach (object obj in enumerable)
				{
					try
					{
						string? inst = ReadWmiProp(obj, "InstanceName")?.ToString();
						if (!string.Equals(inst, instanceName, StringComparison.OrdinalIgnoreCase))
						{
							continue;
						}
						object? methods = obj.GetType().InvokeMember("Methods_", BindingFlags.GetProperty, null, obj, null);
						object? method = methods?.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, methods, new object[] { "WmiSetBrightness" });
						object? inParams = method?.GetType().InvokeMember("InParameters", BindingFlags.GetProperty, null, method, null);
						object? instance = inParams?.GetType().InvokeMember("SpawnInstance_", BindingFlags.InvokeMethod, null, inParams, null);
						if (instance != null)
						{
							WriteWmiProp(instance, "Timeout", 1u);
							WriteWmiProp(instance, "Brightness", (byte)Math.Clamp(percent, 0, 100));
							obj.GetType().InvokeMember("ExecMethod_", BindingFlags.InvokeMethod, null, obj, new object[] { "WmiSetBrightness", instance });
							ReleaseCom(instance);
						}
						ReleaseCom(inParams);
						ReleaseCom(method);
						ReleaseCom(methods);
						break;
					}
					finally
					{
						if (Marshal.IsComObject(obj))
						{
							Marshal.ReleaseComObject(obj);
						}
					}
				}
			}
		}
		catch (Exception)
		{
		}
		finally
		{
			ReleaseCom(col);
			ReleaseCom(svc);
			ReleaseCom(loc);
		}
	}

	private static void ApplyDdc(nint hMonitor, int physicalIndex, int min, int max, int percent)
	{
		try
		{
			if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out uint count) || physicalIndex < 0 || physicalIndex >= count)
			{
				return;
			}
			PhysicalMonitor[] arr = new PhysicalMonitor[count];
			if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, count, arr))
			{
				return;
			}
			try
			{
				uint raw = (uint)Math.Clamp(Math.Round(min + (max - min) * (percent / 100.0)), min, max);
				SetMonitorBrightness(arr[physicalIndex].Handle, raw);
			}
			finally
			{
				DestroyPhysicalMonitors(count, arr);
			}
		}
		catch (Exception)
		{
		}
	}

	private static object? ReadWmiProp(object obj, string name)
	{
		object? props = obj.GetType().InvokeMember("Properties_", BindingFlags.GetProperty, null, obj, null);
		object? prop = props?.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, props, new object[] { name });
		object? val = prop?.GetType().InvokeMember("Value", BindingFlags.GetProperty, null, prop, null);
		ReleaseCom(prop);
		ReleaseCom(props);
		return val;
	}

	private static void WriteWmiProp(object obj, string name, object value)
	{
		object? props = obj.GetType().InvokeMember("Properties_", BindingFlags.GetProperty, null, obj, null);
		object? prop = props?.GetType().InvokeMember("Item", BindingFlags.InvokeMethod, null, props, new object[] { name });
		prop?.GetType().InvokeMember("Value", BindingFlags.SetProperty, null, prop, new object[] { value });
		ReleaseCom(prop);
		ReleaseCom(props);
	}

	private static void ReleaseCom(object? obj)
	{
		if (obj != null && Marshal.IsComObject(obj))
		{
			Marshal.ReleaseComObject(obj);
		}
	}

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(nint hMonitor, out uint count);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool GetPhysicalMonitorsFromHMONITOR(nint hMonitor, uint size, [Out] PhysicalMonitor[] monitors);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool DestroyPhysicalMonitors(uint size, [In] PhysicalMonitor[] monitors);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool GetMonitorBrightness(nint hPhysicalMonitor, out uint min, out uint cur, out uint max);

	[DllImport("dxva2.dll", SetLastError = true)]
	private static extern bool SetMonitorBrightness(nint hPhysicalMonitor, uint newBrightness);
}
