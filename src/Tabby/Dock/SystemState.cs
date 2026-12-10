using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;
using Windows.ApplicationModel;
using Windows.Devices.Radios;
using Windows.Networking.Connectivity;
using Windows.Networking.NetworkOperators;
using Windows.Networking.Vpn;
using Windows.System.Power;

namespace Tabby.Dock;

public static class SystemState
{
	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct ShellExecuteInfo
	{
		public int Size;

		public uint Mask;

		public nint Hwnd;

		public string? Verb;

		public string File;

		public string? Parameters;

		public string? Directory;

		public int Show;

		public nint InstApp;

		public nint IdList;

		public string? Class;

		public nint ClassKey;

		public uint HotKey;

		public nint IconOrMonitor;

		public nint Process;
	}

	private static readonly List<Radio> Watched = new List<Radio>();

	private const string PersonalizeKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize";

	private const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";

	private const string TaskName = "Tabby Dock";

	public sealed record VpnInfo(string Name, bool Connected, bool CanRasDial);

	public sealed record EthernetInfo(bool HasAdapter, bool Connected, string? AdapterName, string? Description, long SpeedBps, string? Ipv4, string? Gateway, string? Mac)
	{
		public string SpeedText
		{
			get
			{
				if (SpeedBps >= 1_000_000_000L)
				{
					double gbps = (double)SpeedBps / 1_000_000_000.0;
					return Math.Abs(gbps - Math.Round(gbps)) < 0.05 ? $"{Math.Round(gbps):0} Gbps" : $"{gbps:0.#} Gbps";
				}
				if (SpeedBps >= 1_000_000L)
				{
					return $"{SpeedBps / 1_000_000L} Mbps";
				}
				return SpeedBps > 0 ? $"{SpeedBps / 1000L} kbps" : "";
			}
		}
	}

	public static event Action? RadiosChanged;

	public static EthernetInfo ReadEthernet()
	{
		try
		{
			List<NetworkInterface> list = NetworkInterface.GetAllNetworkInterfaces().Where(IsPhysicalEthernet).ToList();
			if (list.Count == 0)
			{
				return new EthernetInfo(HasAdapter: false, Connected: false, null, null, 0L, null, null, null);
			}
			NetworkInterface? networkInterface = list.FirstOrDefault((NetworkInterface n) => n.OperationalStatus == OperationalStatus.Up && n.Speed > 0) ?? list.FirstOrDefault((NetworkInterface n) => n.OperationalStatus == OperationalStatus.Up);
			if (networkInterface == null)
			{
				NetworkInterface first = list[0];
				return new EthernetInfo(HasAdapter: true, Connected: false, first.Name, first.Description, Math.Max(0L, first.Speed), null, null, FormatMac(first));
			}
			IPInterfaceProperties ipProperties = networkInterface.GetIPProperties();
			string? ipv4 = ipProperties.UnicastAddresses.FirstOrDefault((UnicastIPAddressInformation u) => u.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
			string? gateway = ipProperties.GatewayAddresses.FirstOrDefault((GatewayIPAddressInformation g) => g.Address.AddressFamily == AddressFamily.InterNetwork)?.Address.ToString();
			return new EthernetInfo(HasAdapter: true, Connected: true, networkInterface.Name, networkInterface.Description, Math.Max(0L, networkInterface.Speed), ipv4, gateway, FormatMac(networkInterface));
		}
		catch (Exception)
		{
			return new EthernetInfo(HasAdapter: false, Connected: false, null, null, 0L, null, null, null);
		}
	}

	private static bool IsPhysicalEthernet(NetworkInterface n)
	{
		NetworkInterfaceType type = n.NetworkInterfaceType;
		if (type != NetworkInterfaceType.Ethernet && type != NetworkInterfaceType.Ethernet3Megabit && type != NetworkInterfaceType.FastEthernetT && type != NetworkInterfaceType.FastEthernetFx && type != NetworkInterfaceType.GigabitEthernet)
		{
			return false;
		}
		string d = n.Description ?? "";
		string name = n.Name ?? "";
		string[] virtualHints = new string[12]
		{
			"Bluetooth", "TAP-", "TUN", "Virtual", "Hyper-V", "VMware",
			"VirtualBox", "Loopback", "Tailscale", "WireGuard", "ZeroTier", "Npcap"
		};
		foreach (string hint in virtualHints)
		{
			if (d.Contains(hint, StringComparison.OrdinalIgnoreCase) || name.Contains(hint, StringComparison.OrdinalIgnoreCase))
			{
				return false;
			}
		}
		return !d.Contains("WAN Miniport", StringComparison.OrdinalIgnoreCase);
	}

	private static string? FormatMac(NetworkInterface n)
	{
		byte[] bytes = n.GetPhysicalAddress().GetAddressBytes();
		if (bytes.Length == 0)
		{
			return null;
		}
		return string.Join(":", bytes.Select((byte b) => b.ToString("X2")));
	}

	public static Task<(bool? WifiOn, bool WifiConnected, bool? BluetoothOn, string? WifiName)> ReadRadiosAsync()
	{
		return Task.Run(async () =>
		{
			var (item, flag, item2) = await ReadRadios();
			return (wifi: item, connected: flag, bt: item2, flag ? WifiName() : null);
		});
	}

	private static async Task<(bool? WifiOn, bool WifiConnected, bool? BluetoothOn)> ReadRadios()
	{
		try
		{
			IReadOnlyList<Radio> source = await Radio.GetRadiosAsync();
			lock (Watched)
			{
				foreach (Radio item in source.Where((Radio r) => Watched.All((Radio w) => w.Name != r.Name || w.Kind != r.Kind)))
				{
					item.StateChanged += (Radio _, object _) =>
					{
						RadiosChanged?.Invoke();
					};
					Watched.Add(item);
				}
			}
			return new ValueTuple<bool?, bool, bool?>(source.Any((Radio r) => r.Kind == RadioKind.WiFi) ? new bool?(source.Any((Radio r) => r.Kind == RadioKind.WiFi && r.State == RadioState.On)) : ((bool?)null), item3: source.Any((Radio r) => r.Kind == RadioKind.Bluetooth) ? new bool?(source.Any((Radio r) => r.Kind == RadioKind.Bluetooth && r.State == RadioState.On)) : ((bool?)null), item2: WifiConnected());
		}
		catch (Exception)
		{
			return (WifiOn: null, WifiConnected: WifiConnected(), BluetoothOn: null);
		}
	}

	private static bool WifiConnected()
	{
		try
		{
			return NetworkInterface.GetAllNetworkInterfaces().Any((NetworkInterface n) => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 && n.OperationalStatus == OperationalStatus.Up);
		}
		catch (Exception)
		{
			return false;
		}
	}

	public static Task<bool> SetRadioAsync(RadioKind kind, bool on)
	{
		return Task.Run(() => SetRadio(kind, on));
	}

	public static bool IsAirplaneMode()
	{
		try
		{
			using RegistryKey? key = Registry.LocalMachine.OpenSubKey("SYSTEM\\CurrentControlSet\\Control\\RadioManagement\\SystemRadioState");
			if (key?.GetValue("") is int v)
			{
				return v == 1;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	public static async Task<bool> SetAirplaneModeAsync(bool on)
	{
		return await Task.Run(async () =>
		{
			try
			{
				if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
				{
					return false;
				}
				IReadOnlyList<Radio> radios = await Radio.GetRadiosAsync();
				if (radios.Count == 0)
				{
					return false;
				}
				bool anySuccess = false;
				foreach (Radio r in radios)
				{
					if (on || r.Kind == RadioKind.WiFi)
					{
						if (await r.SetStateAsync(on ? RadioState.Off : RadioState.On) == RadioAccessStatus.Allowed)
						{
							anySuccess = true;
						}
					}
				}
				return anySuccess;
			}
			catch (Exception)
			{
				return false;
			}
		}).ConfigureAwait(false);
	}

	public static bool IsNightLightOn()
	{
		try
		{
			using RegistryKey? key = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\CloudStore\\Store\\DefaultAccount\\Current\\default$windows.data.bluelightreduction.bluelightreductionstate\\windows.data.bluelightreduction.bluelightreductionstate");
			if (key?.GetValue("Data") is byte[] data && data.Length > 24)
			{
				return data[18] == 0x15;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	public static bool IsDndOn()
	{
		try
		{
			using RegistryKey? key = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\PushNotifications");
			if (key?.GetValue("ToastEnabled") is int v)
			{
				return v == 0;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	public static bool SetDnd(bool on)
	{
		try
		{
			using RegistryKey key = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\PushNotifications");
			key.SetValue("ToastEnabled", on ? 0 : 1, RegistryValueKind.DWord);
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	public static bool IsGameModeOn()
	{
		try
		{
			using RegistryKey? key = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\GameBar");
			if (key?.GetValue("AllowAutoGameMode") is int v)
			{
				return v != 0;
			}
		}
		catch (Exception)
		{
		}
		return true;
	}

	public static bool SetGameMode(bool on)
	{
		try
		{
			using RegistryKey key = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\GameBar");
			key.SetValue("AllowAutoGameMode", on ? 1 : 0, RegistryValueKind.DWord);
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	public static bool IsRotationLocked()
	{
		try
		{
			using RegistryKey? key = Registry.LocalMachine.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\AutoRotation");
			if (key?.GetValue("Enable") is int v)
			{
				return v == 0;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	public static async Task<(bool Available, bool On)> ReadHotspotAsync()
	{
		return await Task.Run(() =>
		{
			try
			{
				ConnectionProfile? profile = NetworkInformation.GetInternetConnectionProfile();
				if (profile == null)
				{
					return (false, false);
				}
				NetworkOperatorTetheringManager mgr = NetworkOperatorTetheringManager.CreateFromConnectionProfile(profile);
				if (mgr == null)
				{
					return (false, false);
				}
				return (true, mgr.TetheringOperationalState == TetheringOperationalState.On);
			}
			catch (Exception)
			{
				return (false, false);
			}
		}).ConfigureAwait(false);
	}

	public static async Task<bool> SetHotspotAsync(bool on)
	{
		return await Task.Run(async () =>
		{
			try
			{
				ConnectionProfile? profile = NetworkInformation.GetInternetConnectionProfile();
				if (profile == null)
				{
					return false;
				}
				NetworkOperatorTetheringManager mgr = NetworkOperatorTetheringManager.CreateFromConnectionProfile(profile);
				if (mgr == null)
				{
					return false;
				}
				NetworkOperatorTetheringOperationResult res = (on
					? await mgr.StartTetheringAsync().AsTask().ConfigureAwait(false)
					: await mgr.StopTetheringAsync().AsTask().ConfigureAwait(false));
				return res.Status == TetheringOperationStatus.Success;
			}
			catch (Exception)
			{
				return false;
			}
		}).ConfigureAwait(false);
	}

	public static async Task<List<VpnInfo>> ReadVpnsAsync()
	{
		return await Task.Run(async () =>
		{
			Dictionary<string, VpnInfo> map = new Dictionary<string, VpnInfo>(StringComparer.OrdinalIgnoreCase);
			HashSet<string> activeRas = ReadRasDialConnected();
			string pbk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Network\\Connections\\Pbk\\rasphone.pbk");
			if (File.Exists(pbk))
			{
				try
				{
					foreach (string line in File.ReadLines(pbk))
					{
						string trimmed = line.Trim();
						if (trimmed.StartsWith('[') && trimmed.EndsWith(']') && trimmed.Length > 2)
						{
							string name = trimmed.Substring(1, trimmed.Length - 2).Trim();
							if (name.Length > 0)
							{
								map[name] = new VpnInfo(name, activeRas.Contains(name), CanRasDial: true);
							}
						}
					}
				}
				catch (Exception)
				{
				}
			}
			try
			{
				VpnManagementAgent agent = new VpnManagementAgent();
				IReadOnlyList<IVpnProfile> profiles = await agent.GetProfilesAsync().AsTask().ConfigureAwait(false);
				foreach (IVpnProfile p in profiles)
				{
					string name = p.ProfileName;
					if (string.IsNullOrWhiteSpace(name))
					{
						continue;
					}
					bool isNative = p is VpnNativeProfile;
					bool connected = activeRas.Contains(name);
					if (p is VpnPlugInProfile plug)
					{
						try
						{
							connected = connected || plug.ConnectionStatus == VpnManagementConnectionStatus.Connected;
						}
						catch (Exception)
						{
						}
					}
					if (!map.ContainsKey(name))
					{
						map[name] = new VpnInfo(name, connected, CanRasDial: isNative);
					}
				}
			}
			catch (Exception)
			{
			}
			foreach (string conn in activeRas)
			{
				if (!map.ContainsKey(conn))
				{
					map[conn] = new VpnInfo(conn, Connected: true, CanRasDial: true);
				}
			}
			return map.Values.OrderByDescending(v => v.Connected).ThenBy(v => v.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
		}).ConfigureAwait(false);
	}

	private static HashSet<string> ReadRasDialConnected()
	{
		HashSet<string> set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		try
		{
			ProcessStartInfo psi = new ProcessStartInfo("rasdial.exe")
			{
				RedirectStandardOutput = true,
				UseShellExecute = false,
				CreateNoWindow = true
			};
			using Process? p = Process.Start(psi);
			if (p != null)
			{
				string output = p.StandardOutput.ReadToEnd();
				p.WaitForExit(1500);
				bool inList = false;
				foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
				{
					string line = raw.Trim();
					if (line.StartsWith("Connected to", StringComparison.OrdinalIgnoreCase))
					{
						inList = true;
						continue;
					}
					if (line.StartsWith("Command completed", StringComparison.OrdinalIgnoreCase) || line.StartsWith("No connections", StringComparison.OrdinalIgnoreCase))
					{
						break;
					}
					if (inList && line.Length > 0)
					{
						set.Add(line);
					}
				}
			}
		}
		catch (Exception)
		{
		}
		return set;
	}

	public static async Task<bool> ToggleVpnAsync(string name, bool connect)
	{
		return await Task.Run(() =>
		{
			try
			{
				string args = (connect ? $"\"{name}\"" : $"\"{name}\" /DISCONNECT");
				ProcessStartInfo psi = new ProcessStartInfo("rasdial.exe", args)
				{
					UseShellExecute = false,
					CreateNoWindow = true,
					RedirectStandardOutput = true,
					RedirectStandardError = true
				};
				using Process? p = Process.Start(psi);
				if (p == null)
				{
					return false;
				}
				if (!p.WaitForExit(8000))
				{
					return false;
				}
				return p.ExitCode == 0;
			}
			catch (Exception)
			{
				return false;
			}
		}).ConfigureAwait(false);
	}

	public static void Project(string modeArg = "")
	{
		Run("DisplaySwitch.exe", modeArg);
	}

	private static async Task<bool> SetRadio(RadioKind kind, bool on)
	{
		try
		{
			if (await Radio.RequestAccessAsync() != RadioAccessStatus.Allowed)
			{
				return false;
			}
			List<Radio> list = (await Radio.GetRadiosAsync()).Where((Radio r) => r.Kind == kind).ToList();
			if (list.Count == 0)
			{
				return false;
			}
			foreach (Radio item in list)
			{
				if (await item.SetStateAsync(on ? RadioState.On : RadioState.Off) != RadioAccessStatus.Allowed)
				{
					return false;
				}
			}
			return true;
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static string? WifiName()
	{
		try
		{
			ConnectionProfile internetConnectionProfile = NetworkInformation.GetInternetConnectionProfile();
			if ((object)internetConnectionProfile == null || !internetConnectionProfile.IsWlanConnectionProfile)
			{
				return null;
			}
			string text = internetConnectionProfile.WlanConnectionProfileDetails?.GetConnectedSsid();
			return string.IsNullOrWhiteSpace(text) ? internetConnectionProfile.ProfileName : text;
		}
		catch (Exception)
		{
			return null;
		}
	}

	public static bool IsDarkMode()
	{
		using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
		return registryKey?.GetValue("AppsUseLightTheme") is int num && num == 0;
	}

	public static void SetDarkMode(bool dark)
	{
		using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
		registryKey.SetValue("AppsUseLightTheme", (!dark) ? 1 : 0, RegistryValueKind.DWord);
		registryKey.SetValue("SystemUsesLightTheme", (!dark) ? 1 : 0, RegistryValueKind.DWord);
		Win32.SendMessageTimeout(65535, 26, 0, "ImmersiveColorSet", 2u, 200u, out var _);
	}

	public static (bool HasBattery, int Percent, bool Charging) Battery()
	{
		if (!Win32.GetSystemPowerStatus(out var status) || status.BatteryFlag == 128 || status.BatteryFlag == byte.MaxValue)
		{
			return (HasBattery: false, Percent: 0, Charging: false);
		}
		return (HasBattery: true, Percent: Math.Min(100, (int)status.Percent), Charging: status.AcLine == 1);
	}

	private static readonly Guid SubEnergySaver = new Guid("de830923-a562-41af-a086-e3a2c6bad2da");

	private static readonly Guid EsBattThreshold = new Guid("e69653ca-cf7f-4f05-aa73-cb833fa90ad4");

	// Windows 11 "Energy saver" - the Quick Settings / taskbar toggle, and the "Always use energy
	// saver" switch in Settings - is owned by the user-mode power orchestrator. Its state lives in
	// HKLM\SYSTEM\CurrentControlSet\Control\Power\EnergySaverState (1 = on, 2 = off). Settings flips
	// it by publishing this WNF state; a plain process may do the same. The legacy
	// ESBATTTHRESHOLD/ESPOLICY pair only drives auto-battery-saver on DC and does not touch it.
	private const string PowerKeyPath = "SYSTEM\\CurrentControlSet\\Control\\Power";

	private const ulong WnfEnergySaverState = 0x41C6013DA3BC3075UL;

	private const int EnergySaverOn = 1;

	private const int EnergySaverOff = 2;

	private static uint? _savedBatteryThreshold;

	private static int _batterySaverHooked;

	private static int _winRtBatterySaverHooked;

	private static Timer? _saverWatch;

	private static int? _saverWatchLast;

	public static event Action? BatterySaverChanged;

	private static void EnsureBatterySaverWatch()
	{
		if (Interlocked.Exchange(ref _batterySaverHooked, 1) != 0)
		{
			return;
		}
		try
		{
			SystemEvents.PowerModeChanged += (_, _) => BatterySaverChanged?.Invoke();
		}
		catch (Exception)
		{
		}
		// The WinRT/SystemEvents signals above are stale on current builds, so also poll the real
		// registry state to notice the taskbar/Settings toggle changing it behind our back.
		try
		{
			_saverWatchLast = ReadEnergySaverState();
			_saverWatch = new Timer(delegate
			{
				int? state = ReadEnergySaverState();
				if (state != _saverWatchLast)
				{
					_saverWatchLast = state;
					if (state.HasValue)
					{
						BatterySaverChanged?.Invoke();
					}
				}
			}, null, 1200, 1200);
		}
		catch (Exception)
		{
		}
	}

	private static int? ReadEnergySaverState()
	{
		try
		{
			using RegistryKey? key = Registry.LocalMachine.OpenSubKey(PowerKeyPath);
			if (key?.GetValue("EnergySaverState") is int value)
			{
				return value;
			}
		}
		catch (Exception)
		{
		}
		return null;
	}

	private static bool PublishEnergySaverState(bool on)
	{
		nint buffer = 0;
		try
		{
			buffer = Marshal.AllocHGlobal(4);
			Marshal.WriteInt32(buffer, on ? EnergySaverOn : EnergySaverOff);
			return RtlPublishWnfStateData(WnfEnergySaverState, 0, buffer, 4u, 0) == 0;
		}
		catch (Exception)
		{
			return false;
		}
		finally
		{
			if (buffer != 0)
			{
				Marshal.FreeHGlobal(buffer);
			}
		}
	}

	private static int? WaitForEnergySaverState(bool on)
	{
		for (int i = 0; i < 30; i++)
		{
			int? state = ReadEnergySaverState();
			if (state.HasValue && ((state.Value == EnergySaverOn) == on))
			{
				return state;
			}
			Thread.Sleep(10);
		}
		return ReadEnergySaverState();
	}

	public static int BatterySecondsLeft()
	{
		if (!Win32.GetSystemPowerStatus(out var status) || status.LifeTime == uint.MaxValue)
		{
			return -1;
		}
		return (int)Math.Min(2147483647u, status.LifeTime);
	}

	public static void WarmBatterySaverWatch()
	{
		EnsureBatterySaverWatch();
		if (Interlocked.Exchange(ref _winRtBatterySaverHooked, 1) == 0)
		{
			HookWinRtPowerManager();
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void HookWinRtPowerManager()
	{
		try
		{
			PowerManager.EnergySaverStatusChanged += (_, _) => BatterySaverChanged?.Invoke();
		}
		catch (Exception)
		{
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static bool ReadWinRtEnergySaverOn()
	{
		try
		{
			return PowerManager.EnergySaverStatus == EnergySaverStatus.On;
		}
		catch (Exception)
		{
			return false;
		}
	}

	public static bool IsBatterySaverOn()
	{
		EnsureBatterySaverWatch();
		// Current Windows 11 builds only mirror the taskbar "Energy saver" here.
		if (ReadEnergySaverState() is int state)
		{
			if (state == EnergySaverOn)
			{
				return true;
			}
			if (state == EnergySaverOff)
			{
				return false;
			}
		}
		if (Win32.GetSystemPowerStatus(out var status) && (status.Reserved & 1) != 0)
		{
			return true;
		}
		return ReadWinRtEnergySaverOn();
	}

	public static bool SetBatterySaver(bool on)
	{
		EnsureBatterySaverWatch();
		// Matches the Windows taskbar toggle: works on battery and while plugged in, and is the
		// same state the "Always use energy saver" option in Settings shows.
		if (ReadEnergySaverState().HasValue && PublishEnergySaverState(on))
		{
			int? applied = WaitForEnergySaverState(on);
			if (applied.HasValue)
			{
				_saverWatchLast = applied;
				BatterySaverChanged?.Invoke();
				return (applied.Value == EnergySaverOn) == on;
			}
		}
		return SetBatterySaverLegacy(on);
	}

	private static bool SetBatterySaverLegacy(bool on)
	{
		var (hasBattery, percent, _) = Battery();
		if (!hasBattery)
		{
			return false;
		}
		try
		{
			if (PowerGetActiveScheme(0, out nint ptr) != 0 || ptr == 0)
			{
				return false;
			}
			Guid scheme;
			try
			{
				scheme = Marshal.PtrToStructure<Guid>(ptr);
			}
			finally
			{
				LocalFree(ptr);
			}
			Guid sub = SubEnergySaver;
			Guid setting = EsBattThreshold;
			if (on)
			{
				if (PowerReadDCValueIndex(0, ref scheme, ref sub, ref setting, out uint prev) == 0 && prev < 100)
				{
					_savedBatteryThreshold = prev;
				}
				if (PowerWriteDCValueIndex(0, ref scheme, ref sub, ref setting, 100u) != 0)
				{
					return false;
				}
				PowerWriteACValueIndex(0, ref scheme, ref sub, ref setting, 100u);
			}
			else
			{
				uint off = (_savedBatteryThreshold is uint saved && (percent <= 0 || percent > saved)) ? saved : 0u;
				if (PowerWriteDCValueIndex(0, ref scheme, ref sub, ref setting, off) != 0)
				{
					return false;
				}
				PowerWriteACValueIndex(0, ref scheme, ref sub, ref setting, off);
			}
			if (PowerSetActiveScheme(0, ref scheme) != 0)
			{
				return false;
			}
			bool active = IsBatterySaverOn();
			BatterySaverChanged?.Invoke();
			return active == on;
		}
		catch (Exception)
		{
			return false;
		}
	}

	[DllImport("powrprof.dll")]
	private static extern uint PowerGetActiveScheme(nint userRootPowerKey, out nint activePolicyGuid);

	[DllImport("powrprof.dll")]
	private static extern uint PowerReadDCValueIndex(nint rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, out uint dcValueIndex);

	[DllImport("powrprof.dll")]
	private static extern uint PowerWriteDCValueIndex(nint rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, uint dcValueIndex);

	[DllImport("powrprof.dll")]
	private static extern uint PowerWriteACValueIndex(nint rootPowerKey, ref Guid schemeGuid, ref Guid subGroupGuid, ref Guid settingGuid, uint acValueIndex);

	[DllImport("powrprof.dll")]
	private static extern uint PowerSetActiveScheme(nint userRootPowerKey, ref Guid schemeGuid);

	[DllImport("kernel32.dll")]
	private static extern nint LocalFree(nint hMem);

	[DllImport("ntdll.dll")]
	private static extern int RtlPublishWnfStateData(ulong stateName, nint typeId, nint buffer, uint length, nint explicitScope);

	public static void ShowInFolder(string path)
	{
		try
		{
			Process.Start(new ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")
			{
				UseShellExecute = false
			});
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}
	public static void SearchFiles(string text)
	{
		string folderPath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
		try
		{
			Process.Start(new ProcessStartInfo("search-ms:query=" + Uri.EscapeDataString(text) + "&crumb=location:" + Uri.EscapeDataString(folderPath))
			{
				UseShellExecute = true
			});
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}
	public static void Open(string target, nint monitor = 0)
	{
		Thread thread = new Thread(() =>
		{
			try
			{
				if (monitor != 0)
				{
					ShellExecuteInfo info = new ShellExecuteInfo
					{
						Size = Marshal.SizeOf<ShellExecuteInfo>(),
						File = target,
						Show = 1,
						IconOrMonitor = monitor,
						Mask = 2098432u
					};
					if (ShellExecuteEx(ref info))
					{
						return;
					}
				}
				Process.Start(new ProcessStartInfo(target)
				{
					UseShellExecute = true
				});
			}
			catch (Exception)
			{
			}
		});
		thread.IsBackground = true;
		thread.Name = "Tabby open";
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern bool ShellExecuteEx(ref ShellExecuteInfo info);

	public static void Lock()
	{
		Win32.LockWorkStation();
	}

	public static void Sleep()
	{
		Win32.SetSuspendState(hibernate: false, force: false, disableWake: false);
	}

	public static void Restart()
	{
		Run("shutdown.exe", "/r /t 0");
	}

	public static void ShutDown()
	{
		Run("shutdown.exe", "/s /t 0");
	}

	public static void SignOut()
	{
		Run("shutdown.exe", "/l");
	}

	private static void Run(string file, string args)
	{
		try
		{
			Process.Start(new ProcessStartInfo(file, args)
			{
				CreateNoWindow = true,
				UseShellExecute = false
			});
		}
		catch (Exception)
		{
		}
	}

	public static void SetStartWithWindows(bool on)
	{
		if (Updater.FromStore)
		{
			SetStoreStartup(on);
		}
		else
		{
			SetStartWithWindowsClassic(on);
		}
	}

	private const int StartupTaskVersion = 2;

	private static void SetStartWithWindowsClassic(bool on)
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Run");
			if (on)
			{
				string processPath = Environment.ProcessPath;
				if (processPath != null)
				{
					if (MakeLogonTask(processPath))
					{
						registryKey.DeleteValue("Tabby Dock", throwOnMissingValue: false);
					}
					else
					{
						registryKey.SetValue("Tabby Dock", "\"" + processPath + "\"");
					}
					RecordStartupTask(processPath, StartupTaskVersion);
					return;
				}
			}
			registryKey.DeleteValue("Tabby Dock", throwOnMissingValue: false);
			Schtasks("/delete /tn \"Tabby Dock\" /f");
			RecordStartupTask(null, 0);
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	private static void RecordStartupTask(string? exe, int version)
	{
		try
		{
			using RegistryKey key = Registry.CurrentUser.CreateSubKey("Software\\Tabby\\Dock");
			if (exe == null)
			{
				key.DeleteValue("StartupExe", throwOnMissingValue: false);
				key.DeleteValue("StartupTaskVer", throwOnMissingValue: false);
			}
			else
			{
				key.SetValue("StartupExe", exe);
				key.SetValue("StartupTaskVer", version, RegistryValueKind.DWord);
			}
		}
		catch (Exception)
		{
		}
	}

	private static bool IsStartupTaskCurrent(string exe)
	{
		try
		{
			using RegistryKey? key = Registry.CurrentUser.OpenSubKey("Software\\Tabby\\Dock");
			if (key?.GetValue("StartupTaskVer") is int ver && ver == StartupTaskVersion &&
				key.GetValue("StartupExe") is string savedExe &&
				string.Equals(savedExe, exe, StringComparison.OrdinalIgnoreCase))
			{
				return true;
			}
		}
		catch (Exception)
		{
		}
		return false;
	}

	private static void SetStoreStartup(bool on)
	{
		try
		{
			StartupTask result = StartupTask.GetAsync("TabbyDockStartup").AsTask().GetAwaiter()
				.GetResult();
			if (on)
			{
				if (result.State == StartupTaskState.Disabled)
				{
					result.RequestEnableAsync().AsTask().GetAwaiter()
						.GetResult();
				}
			}
			else
			{
				result.Disable();
			}
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	public static void RefreshStartWithWindows(bool on)
	{
		if (on)
		{
			string? exe = Environment.ProcessPath;
			if (!Updater.FromStore && exe != null && IsStartupTaskCurrent(exe))
			{
				return;
			}
			Thread thread = new Thread(() =>
			{
				SetStartWithWindows(on: true);
			});
			thread.IsBackground = true;
			thread.Priority = ThreadPriority.BelowNormal;
			thread.Start();
		}
	}

	private static bool MakeLogonTask(string exe)
	{
		string name = WindowsIdentity.GetCurrent().Name;
		string contents = $"<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n  <RegistrationInfo><Description>Starts Tabby Taskbar as soon as you sign in.</Description></RegistrationInfo>\r\n  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{X(name)}</UserId></LogonTrigger></Triggers>\r\n  <Principals><Principal id=\"Author\"><UserId>{X(name)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n  <Settings>\r\n    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n    <AllowHardTerminate>false</AllowHardTerminate>\r\n    <StartWhenAvailable>false</StartWhenAvailable>\r\n    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n    <Enabled>true</Enabled>\r\n    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n    <Priority>2</Priority>\r\n  </Settings>\r\n  <Actions Context=\"Author\"><Exec><Command>\"{X(exe)}\"</Command><WorkingDirectory>{X(Path.GetDirectoryName(exe) ?? "")}</WorkingDirectory></Exec></Actions>\r\n</Task>";
		string text = Path.Combine(Path.GetTempPath(), "tabby-dock-task.xml");
		try
		{
			File.WriteAllText(text, contents, Encoding.Unicode);
			return Schtasks($"/create /tn \"{"Tabby Dock"}\" /xml \"{text}\" /f");
		}
		finally
		{
			try
			{
				File.Delete(text);
			}
			catch (Exception)
			{
			}
		}
		static string X(string v)
		{
			return SecurityElement.Escape(v);
		}
	}

	private static bool Schtasks(string args)
	{
		try
		{
			using Process process = Process.Start(new ProcessStartInfo("schtasks.exe", args)
			{
				CreateNoWindow = true,
				UseShellExecute = false,
				RedirectStandardOutput = true,
				RedirectStandardError = true
			});
			if (process == null)
			{
				return false;
			}
			process.StandardOutput.ReadToEnd();
			process.StandardError.ReadToEnd();
			return process.WaitForExit(15000) && process.ExitCode == 0;
		}
		catch (Exception)
		{
			return false;
		}
	}
}
