using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Net.Sockets;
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

	public static int BatterySecondsLeft()
	{
		if (!Win32.GetSystemPowerStatus(out var status) || status.LifeTime == uint.MaxValue)
		{
			return -1;
		}
		return (int)Math.Min(2147483647u, status.LifeTime);
	}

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
					return;
				}
			}
			registryKey.DeleteValue("Tabby Dock", throwOnMissingValue: false);
			Schtasks("/delete /tn \"Tabby Dock\" /f");
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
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
		string contents = $"<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n  <RegistrationInfo><Description>Starts Tabby Taskbar as soon as you sign in.</Description></RegistrationInfo>\r\n  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>{X(name)}</UserId></LogonTrigger></Triggers>\r\n  <Principals><Principal id=\"Author\"><UserId>{X(name)}</UserId><LogonType>InteractiveToken</LogonType><RunLevel>LeastPrivilege</RunLevel></Principal></Principals>\r\n  <Settings>\r\n    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>\r\n    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>\r\n    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>\r\n    <AllowHardTerminate>false</AllowHardTerminate>\r\n    <StartWhenAvailable>false</StartWhenAvailable>\r\n    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>\r\n    <AllowStartOnDemand>true</AllowStartOnDemand>\r\n    <Enabled>true</Enabled>\r\n    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>\r\n    <Priority>4</Priority>\r\n  </Settings>\r\n  <Actions Context=\"Author\"><Exec><Command>\"{X(exe)}\"</Command><WorkingDirectory>{X(Path.GetDirectoryName(exe) ?? "")}</WorkingDirectory></Exec></Actions>\r\n</Task>";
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
