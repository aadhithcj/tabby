using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace Tabby.Dock;

internal static class BluetoothBattery
{
	public sealed record DeviceItem(string Id, string Name, bool Connected, bool IsBle, ulong Address, Guid? ContainerId, int? BatteryPercent);

	private static readonly ConcurrentDictionary<string, GattSession> HeldSessions = new ConcurrentDictionary<string, GattSession>(StringComparer.OrdinalIgnoreCase);

	private static readonly object CacheGate = new object();

	private static List<DeviceItem> _cache = new List<DeviceItem>();

	private static bool? _cachedRadioOn;

	private static bool _hasCache;

	private static long _lastReadAt;

	private static int _reading;

	public static bool TryGetCached(out List<DeviceItem> items, out bool? radioOn)
	{
		lock (CacheGate)
		{
			items = new List<DeviceItem>(_cache);
			radioOn = _cachedRadioOn;
			return _hasCache;
		}
	}

	public static bool IsCacheFresh(int maxAgeMs = 8000)
	{
		lock (CacheGate)
		{
			return _hasCache && Environment.TickCount64 - _lastReadAt <= maxAgeMs;
		}
	}

	public static void Warm()
	{
		_ = RefreshAsync();
	}

	public static async Task<(bool? RadioOn, List<DeviceItem> Devices)> RefreshAsync()
	{
		if (System.Threading.Interlocked.CompareExchange(ref _reading, 1, 0) != 0)
		{
			await Task.Delay(80).ConfigureAwait(false);
			if (TryGetCached(out var cachedItems, out var cachedRadio))
			{
				return (cachedRadio, cachedItems);
			}
		}
		try
		{
			bool? on = (await SystemState.ReadRadiosAsync().ConfigureAwait(false)).BluetoothOn;
			List<DeviceItem> devices = (on.HasValue ? await ReadDevicesAsync().ConfigureAwait(false) : new List<DeviceItem>());
			lock (CacheGate)
			{
				_cachedRadioOn = on;
				_cache = new List<DeviceItem>(devices);
				_hasCache = true;
				_lastReadAt = Environment.TickCount64;
			}
			return (on, devices);
		}
		finally
		{
			System.Threading.Interlocked.Exchange(ref _reading, 0);
		}
	}

	public static async Task<List<DeviceItem>> ReadDevicesAsync()
	{
		Dictionary<string, DeviceItem> map = new Dictionary<string, DeviceItem>(StringComparer.OrdinalIgnoreCase);
		try
		{
			string[] props = new string[3]
			{
				"System.Devices.Aep.IsConnected",
				"System.Devices.Aep.DeviceAddress",
				"System.Devices.Aep.ContainerId"
			};
			(string Selector, bool IsBle)[] queries = new (string, bool)[2]
			{
				(BluetoothDevice.GetDeviceSelectorFromPairingState(pairingState: true), false),
				(BluetoothLEDevice.GetDeviceSelectorFromPairingState(pairingState: true), true)
			};
			for (int i = 0; i < queries.Length; i++)
			{
				var (selector, isBle) = queries[i];
				DeviceInformationCollection found = await DeviceInformation.FindAllAsync(selector, props, DeviceInformationKind.AssociationEndpoint);
				foreach (DeviceInformation d in found)
				{
					if (string.IsNullOrWhiteSpace(d.Name))
					{
						continue;
					}
					bool connected = d.Properties.TryGetValue("System.Devices.Aep.IsConnected", out object? connObj) && connObj is bool conn && conn;
					ulong addr = ParseAddress(d.Properties.TryGetValue("System.Devices.Aep.DeviceAddress", out object? addrObj) ? addrObj : null);
					Guid? container = d.Properties.TryGetValue("System.Devices.Aep.ContainerId", out object? contObj) && contObj is Guid cg && cg != Guid.Empty ? cg : null;
					string dedupKey = (addr != 0 ? $"addr:{addr:X}" : $"name:{d.Name}");
					if (map.TryGetValue(dedupKey, out DeviceItem? prev))
					{
						if ((connected && !prev.Connected) || (!prev.IsBle && isBle && connected == prev.Connected))
						{
							map[dedupKey] = new DeviceItem(d.Id, d.Name, connected, isBle, addr, container ?? prev.ContainerId, null);
						}
						continue;
					}
					map[dedupKey] = new DeviceItem(d.Id, d.Name, connected, isBle, addr, container, null);
				}
			}
		}
		catch (Exception)
		{
		}

		List<DeviceItem> list = map.Values
			.OrderByDescending(d => d.Connected)
			.ThenBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase)
			.ToList();

		List<Task> batteryTasks = new List<Task>();
		for (int i = 0; i < list.Count; i++)
		{
			if (!list[i].Connected)
			{
				continue;
			}
			int idx = i;
			DeviceItem item = list[i];
			batteryTasks.Add(Task.Run(async () =>
			{
				int? pct = await ReadBatteryForAsync(item).ConfigureAwait(false);
				if (pct.HasValue)
				{
					list[idx] = item with { BatteryPercent = pct.Value };
				}
			}));
		}
		if (batteryTasks.Count > 0)
		{
			try
			{
				await Task.WhenAny(Task.WhenAll(batteryTasks), Task.Delay(2500)).ConfigureAwait(false);
			}
			catch (Exception)
			{
			}
		}
		return list;
	}

	private static async Task<int?> ReadBatteryForAsync(DeviceItem item)
	{
		if (item.IsBle)
		{
			int? gatt = await ReadGattBatteryAsync(item.Id).ConfigureAwait(false);
			if (gatt.HasValue)
			{
				return gatt;
			}
		}
		if (item.ContainerId.HasValue)
		{
			int? pnp = await ReadContainerBatteryAsync(item.ContainerId.Value).ConfigureAwait(false);
			if (pnp.HasValue)
			{
				return pnp;
			}
		}
		return null;
	}

	private static async Task<int?> ReadGattBatteryAsync(string id)
	{
		BluetoothLEDevice? ble = null;
		try
		{
			Task<BluetoothLEDevice> devTask = BluetoothLEDevice.FromIdAsync(id).AsTask();
			if (await Task.WhenAny(devTask, Task.Delay(1500)).ConfigureAwait(false) != devTask)
			{
				return null;
			}
			ble = await devTask.ConfigureAwait(false);
			if (ble == null || ble.ConnectionStatus != BluetoothConnectionStatus.Connected)
			{
				return null;
			}
			Task<GattDeviceServicesResult> svcTask = ble.GetGattServicesForUuidAsync(GattServiceUuids.Battery, BluetoothCacheMode.Uncached).AsTask();
			if (await Task.WhenAny(svcTask, Task.Delay(1500)).ConfigureAwait(false) != svcTask)
			{
				return null;
			}
			GattDeviceServicesResult svcRes = await svcTask.ConfigureAwait(false);
			if (svcRes.Status != GattCommunicationStatus.Success || svcRes.Services.Count == 0)
			{
				return null;
			}
			using GattDeviceService svc = svcRes.Services[0];
			GattCharacteristicsResult charRes = await svc.GetCharacteristicsForUuidAsync(GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Uncached);
			if (charRes.Status != GattCommunicationStatus.Success || charRes.Characteristics.Count == 0)
			{
				return null;
			}
			GattReadResult read = await charRes.Characteristics[0].ReadValueAsync(BluetoothCacheMode.Uncached);
			if (read.Status != GattCommunicationStatus.Success || read.Value == null || read.Value.Length == 0)
			{
				return null;
			}
			using DataReader reader = DataReader.FromBuffer(read.Value);
			byte val = reader.ReadByte();
			if (val <= 100)
			{
				return val;
			}
		}
		catch (Exception)
		{
		}
		finally
		{
			ble?.Dispose();
		}
		return null;
	}

	private static async Task<int?> ReadContainerBatteryAsync(Guid containerId)
	{
		try
		{
			string selector = $"System.Devices.ContainerId:=\"{{{containerId}}}\"";
			string[] props = new string[2]
			{
				"System.Devices.BatteryLife",
				"{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2"
			};
			DeviceInformationCollection nodes = await DeviceInformation.FindAllAsync(selector, props, DeviceInformationKind.DeviceInterface).AsTask();
			int? val = ExtractBattery(nodes);
			if (val.HasValue)
			{
				return val;
			}
			DeviceInformationCollection devNodes = await DeviceInformation.FindAllAsync(selector, props, DeviceInformationKind.Device).AsTask();
			return ExtractBattery(devNodes);
		}
		catch (Exception)
		{
		}
		return null;
	}

	private static int? ExtractBattery(DeviceInformationCollection nodes)
	{
		foreach (DeviceInformation n in nodes)
		{
			foreach (string key in new[] { "System.Devices.BatteryLife", "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2" })
			{
				if (n.Properties.TryGetValue(key, out object? raw) && raw != null)
				{
					try
					{
						int v = Convert.ToInt32(raw);
						if (v >= 0 && v <= 100)
						{
							return v;
						}
					}
					catch (Exception)
					{
					}
				}
			}
		}
		return null;
	}

	public static async Task<bool> TryConnectAsync(DeviceItem item)
	{
		if (item.IsBle)
		{
			BluetoothLEDevice? ble = null;
			try
			{
				Task<BluetoothLEDevice> open = BluetoothLEDevice.FromIdAsync(item.Id).AsTask();
				if (await Task.WhenAny(open, Task.Delay(2500)).ConfigureAwait(false) != open)
				{
					return false;
				}
				ble = await open.ConfigureAwait(false);
				if (ble == null)
				{
					return false;
				}
				try
				{
					GattSession session = await GattSession.FromDeviceIdAsync(ble.BluetoothDeviceId).AsTask().ConfigureAwait(false);
					session.MaintainConnection = true;
					if (HeldSessions.TryRemove(item.Id, out GattSession? old))
					{
						old.Dispose();
					}
					HeldSessions[item.Id] = session;
				}
				catch (Exception)
				{
				}
				Task<GattDeviceServicesResult> probe = ble.GetGattServicesAsync(BluetoothCacheMode.Uncached).AsTask();
				await Task.WhenAny(probe, Task.Delay(3500)).ConfigureAwait(false);
				return ble.ConnectionStatus == BluetoothConnectionStatus.Connected;
			}
			catch (Exception)
			{
				return false;
			}
			finally
			{
				ble?.Dispose();
			}
		}

		BluetoothDevice? bt = null;
		try
		{
			Task<BluetoothDevice> open = BluetoothDevice.FromIdAsync(item.Id).AsTask();
			if (await Task.WhenAny(open, Task.Delay(2500)).ConfigureAwait(false) != open)
			{
				return false;
			}
			bt = await open.ConfigureAwait(false);
			if (bt == null)
			{
				return false;
			}
			Task<Windows.Devices.Bluetooth.Rfcomm.RfcommDeviceServicesResult> probe = bt.GetRfcommServicesAsync(BluetoothCacheMode.Uncached).AsTask();
			await Task.WhenAny(probe, Task.Delay(3500)).ConfigureAwait(false);
			return bt.ConnectionStatus == BluetoothConnectionStatus.Connected;
		}
		catch (Exception)
		{
			return false;
		}
		finally
		{
			bt?.Dispose();
		}
	}

	public static async Task<bool> TryDisconnectAsync(DeviceItem item)
	{
		if (HeldSessions.TryRemove(item.Id, out GattSession? held))
		{
			try
			{
				held.MaintainConnection = false;
				held.Dispose();
			}
			catch (Exception)
			{
			}
		}
		await Task.Delay(300).ConfigureAwait(false);
		try
		{
			DeviceInformation info = await DeviceInformation.CreateFromIdAsync(item.Id, new[] { "System.Devices.Aep.IsConnected" }, DeviceInformationKind.AssociationEndpoint).AsTask().ConfigureAwait(false);
			bool stillConnected = info.Properties.TryGetValue("System.Devices.Aep.IsConnected", out object? val) && val is bool b && b;
			return !stillConnected;
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static ulong ParseAddress(object? raw)
	{
		if (raw is ulong u)
		{
			return u;
		}
		if (raw is string s)
		{
			string hex = new string(s.Where(Uri.IsHexDigit).ToArray());
			if (ulong.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out ulong parsed))
			{
				return parsed;
			}
		}
		return 0uL;
	}
}
