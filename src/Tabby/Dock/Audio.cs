using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace Tabby.Dock;

public static class Audio
{
	private sealed class Listener : IDisposable
	{
		private readonly ManualResetEvent _stop = new ManualResetEvent(initialState: false);

		public Listener(Action changed)
		{
			Listener listener = this;
			Thread thread = new Thread(() =>
			{
				try
				{
					With((IMMDevice _, IAudioEndpointVolume endpoint) =>
					{
						Callback callback = new Callback(changed);
						nint comInterfaceForObject = Marshal.GetComInterfaceForObject(callback, typeof(IVolumeCallback));
						try
						{
							if (endpoint.RegisterControlChangeNotify(comInterfaceForObject) >= 0)
							{
								listener._stop.WaitOne();
								endpoint.UnregisterControlChangeNotify(comInterfaceForObject);
							}
						}
						finally
						{
							Marshal.Release(comInterfaceForObject);
							GC.KeepAlive(callback);
						}
						return 0;
					});
				}
				catch (Exception)
				{
				}
			});
			thread.IsBackground = true;
			thread.Name = "Tabby audio";
			thread.SetApartmentState(ApartmentState.MTA);
			thread.Start();
		}

		public void Dispose()
		{
			_stop.Set();
		}
	}

	[ComVisible(true)]
	[Guid("657804FA-D6AD-4496-8A60-352752AF4F89")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	public interface IVolumeCallback
	{
		[PreserveSig]
		int OnNotify(nint data);
	}

	[ComVisible(true)]
	[ClassInterface(ClassInterfaceType.None)]
	private sealed class Callback(Action changed) : IVolumeCallback
	{
		public int OnNotify(nint data)
		{
			try
			{
				changed();
			}
			catch
			{
			}
			return 0;
		}
	}

	[ComImport]
	[Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
	private class MMDeviceEnumerator
	{
	}

	[ComImport]
	[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IMMDeviceEnumerator
	{
		[PreserveSig]
		int EnumAudioEndpoints(int flow, uint mask, out IMMDeviceCollection devices);

		[PreserveSig]
		int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
	}

	[ComImport]
	[Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IMMDeviceCollection
	{
		[PreserveSig]
		int GetCount(out uint count);

		[PreserveSig]
		int Item(uint index, out IMMDevice device);
	}

	[ComImport]
	[Guid("D666063F-1587-4E43-81F1-B948E807363F")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IMMDevice
	{
		[PreserveSig]
		int Activate(ref Guid iid, uint ctx, nint p, [MarshalAs(UnmanagedType.IUnknown)] out object instance);

		[PreserveSig]
		int OpenPropertyStore(uint access, out IPropertyStore store);

		[PreserveSig]
		int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
	}

	[ComImport]
	[Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")]
	private class PolicyConfigClient
	{
	}

	[ComImport]
	[Guid("f8679f50-850a-41cf-9c72-430f290290c8")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IPolicyConfig
	{
		[PreserveSig]
		int GetMixFormat(nint a, nint b);

		[PreserveSig]
		int GetDeviceFormat(nint a, int b, nint c);

		[PreserveSig]
		int ResetDeviceFormat(nint a);

		[PreserveSig]
		int SetDeviceFormat(nint a, nint b, nint c);

		[PreserveSig]
		int GetProcessingPeriod(nint a, int b, nint c, nint d);

		[PreserveSig]
		int SetProcessingPeriod(nint a, int b);

		[PreserveSig]
		int GetShareMode(nint a, nint b);

		[PreserveSig]
		int SetShareMode(nint a, int b);

		[PreserveSig]
		int GetPropertyValue(nint a, int b, nint c, nint d);

		[PreserveSig]
		int SetPropertyValue(nint a, int b, nint c, nint d);

		[PreserveSig]
		int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);

		[PreserveSig]
		int SetEndpointVisibility([MarshalAs(UnmanagedType.LPWStr)] string id, int visible);
	}

	public sealed record Endpoint(string Id, string Name, bool IsOutput, bool IsDefault);

	private struct PropertyKey
	{
		public Guid Format;

		public uint Id;
	}

	[StructLayout(LayoutKind.Explicit, Size = 24)]
	private struct Variant
	{
		[FieldOffset(0)]
		public ushort Type;

		[FieldOffset(8)]
		public nint Pointer;
	}

	[ComImport]
	[Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IPropertyStore
	{
		[PreserveSig]
		int GetCount(out uint count);

		[PreserveSig]
		int GetAt(uint index, out PropertyKey key);

		[PreserveSig]
		int GetValue(ref PropertyKey key, out Variant value);
	}

	[ComImport]
	[Guid("5CDF2C82-841E-4546-9722-0CF74078229A")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IAudioEndpointVolume
	{
		[PreserveSig]
		int RegisterControlChangeNotify(nint callback);

		[PreserveSig]
		int UnregisterControlChangeNotify(nint callback);

		[PreserveSig]
		int GetChannelCount(out uint count);

		[PreserveSig]
		int SetMasterVolumeLevel(float v, ref Guid ctx);

		[PreserveSig]
		int SetMasterVolumeLevelScalar(float v, ref Guid ctx);

		[PreserveSig]
		int GetMasterVolumeLevel(out float v);

		[PreserveSig]
		int GetMasterVolumeLevelScalar(out float v);

		[PreserveSig]
		int SetChannelVolumeLevel(uint ch, float v, ref Guid ctx);

		[PreserveSig]
		int SetChannelVolumeLevelScalar(uint ch, float v, ref Guid ctx);

		[PreserveSig]
		int GetChannelVolumeLevel(uint ch, out float v);

		[PreserveSig]
		int GetChannelVolumeLevelScalar(uint ch, out float v);

		[PreserveSig]
		int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);

		[PreserveSig]
		int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
	}

	public sealed record AppSession(string Key, uint ProcessId, string Name, string? ExePath, int Volume, bool Muted, bool Active, bool IsSystemSounds);

	[ComImport]
	[Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IAudioSessionManager2
	{
		[PreserveSig]
		int GetAudioSessionControl(nint sessionGuid, uint flags, out IAudioSessionControl control);

		[PreserveSig]
		int GetSimpleAudioVolume(nint sessionGuid, uint flags, out ISimpleAudioVolume volume);

		[PreserveSig]
		int GetSessionEnumerator(out IAudioSessionEnumerator enumerator);

		[PreserveSig]
		int RegisterSessionNotification(nint notification);

		[PreserveSig]
		int UnregisterSessionNotification(nint notification);

		[PreserveSig]
		int RegisterDuckNotification(string sessionId, nint notification);

		[PreserveSig]
		int UnregisterDuckNotification(nint notification);
	}

	[ComImport]
	[Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IAudioSessionEnumerator
	{
		[PreserveSig]
		int GetCount(out int count);

		[PreserveSig]
		int GetSession(int index, out IAudioSessionControl session);
	}

	[ComImport]
	[Guid("F4B1A599-7266-4319-A8CA-E70ACB11E8CD")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IAudioSessionControl
	{
		[PreserveSig]
		int GetState(out int state);

		[PreserveSig]
		int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);

		[PreserveSig]
		int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid ctx);

		[PreserveSig]
		int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);

		[PreserveSig]
		int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid ctx);

		[PreserveSig]
		int GetGroupingParam(out Guid param);

		[PreserveSig]
		int SetGroupingParam(ref Guid param, ref Guid ctx);

		[PreserveSig]
		int RegisterAudioSessionNotification(nint notifications);

		[PreserveSig]
		int UnregisterAudioSessionNotification(nint notifications);
	}

	[ComImport]
	[Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IAudioSessionControl2
	{
		[PreserveSig]
		int GetState(out int state);

		[PreserveSig]
		int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);

		[PreserveSig]
		int SetDisplayName([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid ctx);

		[PreserveSig]
		int GetIconPath([MarshalAs(UnmanagedType.LPWStr)] out string path);

		[PreserveSig]
		int SetIconPath([MarshalAs(UnmanagedType.LPWStr)] string value, ref Guid ctx);

		[PreserveSig]
		int GetGroupingParam(out Guid param);

		[PreserveSig]
		int SetGroupingParam(ref Guid param, ref Guid ctx);

		[PreserveSig]
		int RegisterAudioSessionNotification(nint notifications);

		[PreserveSig]
		int UnregisterAudioSessionNotification(nint notifications);

		[PreserveSig]
		int GetSessionIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);

		[PreserveSig]
		int GetSessionInstanceIdentifier([MarshalAs(UnmanagedType.LPWStr)] out string id);

		[PreserveSig]
		int GetProcessId(out uint pid);

		[PreserveSig]
		int IsSystemSoundsSession();

		[PreserveSig]
		int SetDuckingPreference([MarshalAs(UnmanagedType.Bool)] bool optOut);
	}

	[ComImport]
	[Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface ISimpleAudioVolume
	{
		[PreserveSig]
		int SetMasterVolume(float level, ref Guid ctx);

		[PreserveSig]
		int GetMasterVolume(out float level);

		[PreserveSig]
		int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);

		[PreserveSig]
		int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
	}

	public static (int Volume, bool Muted, string Device) Read()
	{
		try
		{
			return With((IMMDevice device, IAudioEndpointVolume endpoint) =>
			{
				endpoint.GetMasterVolumeLevelScalar(out var v);
				endpoint.GetMute(out var mute);
				return ((int)Math.Round(v * 100f), muted: mute, DeviceName(device));
			});
		}
		catch (Exception)
		{
			return (Volume: 0, Muted: true, Device: "No audio device");
		}
	}

	public static void SetVolume(int value)
	{
		try
		{
			With((IMMDevice _, IAudioEndpointVolume e) =>
			{
				Guid ctx = Guid.Empty;
				e.SetMasterVolumeLevelScalar((float)Math.Clamp(value, 0, 100) / 100f, ref ctx);
				if (value > 0)
				{
					e.SetMute(mute: false, ref ctx);
				}
				return 0;
			});
		}
		catch (Exception)
		{
		}
	}

	public static void SetMute(bool mute)
	{
		try
		{
			With((IMMDevice _, IAudioEndpointVolume e) =>
			{
				Guid ctx = Guid.Empty;
				e.SetMute(mute, ref ctx);
				return 0;
			});
		}
		catch (Exception)
		{
		}
	}

	public static IDisposable Listen(Action changed)
	{
		return new Listener(changed);
	}

	public static event Action? DefaultDeviceChanged;

	public static (List<Endpoint> Outputs, List<Endpoint> Inputs) ReadEndpoints()
	{
		List<Endpoint> outputs = EnumEndpoints(flow: 0, isOutput: true);
		List<Endpoint> inputs = EnumEndpoints(flow: 1, isOutput: false);
		return (outputs, inputs);
	}

	public static bool SetDefaultEndpoint(string id)
	{
		if (string.IsNullOrWhiteSpace(id))
		{
			return false;
		}
		PolicyConfigClient? client = null;
		try
		{
			client = new PolicyConfigClient();
			if (client is IPolicyConfig cfg)
			{
				int hr0 = cfg.SetDefaultEndpoint(id, 0);
				cfg.SetDefaultEndpoint(id, 1);
				cfg.SetDefaultEndpoint(id, 2);
				if (hr0 >= 0)
				{
					DefaultDeviceChanged?.Invoke();
					return true;
				}
			}
		}
		catch (Exception)
		{
		}
		finally
		{
			if (client != null)
			{
				Marshal.ReleaseComObject(client);
			}
		}
		return false;
	}

	private static List<Endpoint> EnumEndpoints(int flow, bool isOutput)
	{
		List<Endpoint> list = new List<Endpoint>();
		IMMDeviceEnumerator? enumerator = null;
		IMMDeviceCollection? collection = null;
		try
		{
			enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
			string? defaultId = null;
			if (enumerator.GetDefaultAudioEndpoint(flow, 0, out IMMDevice defDev) >= 0 && defDev != null)
			{
				try
				{
					if (defDev.GetId(out string did) >= 0)
					{
						defaultId = did;
					}
				}
				finally
				{
					Marshal.ReleaseComObject(defDev);
				}
			}
			if (enumerator.EnumAudioEndpoints(flow, 1u, out collection) < 0 || collection == null)
			{
				return list;
			}
			collection.GetCount(out uint count);
			for (uint i = 0; i < count; i++)
			{
				if (collection.Item(i, out IMMDevice dev) < 0 || dev == null)
				{
					continue;
				}
				try
				{
					if (dev.GetId(out string id) >= 0 && !string.IsNullOrWhiteSpace(id))
					{
						string name = DeviceName(dev, isOutput ? "Speakers" : "Microphone");
						bool isDefault = string.Equals(id, defaultId, StringComparison.OrdinalIgnoreCase);
						list.Add(new Endpoint(id, name, isOutput, isDefault));
					}
				}
				finally
				{
					Marshal.ReleaseComObject(dev);
				}
			}
		}
		catch (Exception)
		{
		}
		finally
		{
			if (collection != null)
			{
				Marshal.ReleaseComObject(collection);
			}
			if (enumerator != null)
			{
				Marshal.ReleaseComObject(enumerator);
			}
		}
		return list.OrderByDescending(e => e.IsDefault).ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
	}

	public static List<AppSession> ReadSessions()
	{
		Dictionary<string, AppSession> map = new Dictionary<string, AppSession>(StringComparer.OrdinalIgnoreCase);
		try
		{
			ForEachSession((IAudioSessionControl2 ctrl2, ISimpleAudioVolume vol, int state) =>
			{
				if (state == 2)
				{
					return;
				}
				bool isSys = ctrl2.IsSystemSoundsSession() == 0;
				ctrl2.GetProcessId(out uint pid);
				if (!isSys && pid == 0)
				{
					return;
				}
				vol.GetMasterVolume(out float level);
				vol.GetMute(out bool muted);
				int pct = (int)Math.Round(Math.Clamp(level, 0f, 1f) * 100f);
				bool active = state == 1;
				if (isSys)
				{
					const string sysKey = "sys";
					if (!map.ContainsKey(sysKey))
					{
						map[sysKey] = new AppSession(sysKey, 0u, "System Sounds", null, pct, muted, active, IsSystemSounds: true);
					}
					return;
				}
				string? exe = Win32.ProcessPath(pid);
				string name = "";
				if (exe != null)
				{
					name = AppsIsland.ProgramName(exe);
				}
				if (string.IsNullOrWhiteSpace(name) && ctrl2.GetDisplayName(out string disp) == 0 && !string.IsNullOrWhiteSpace(disp) && !disp.StartsWith('@'))
				{
					name = disp.Trim();
				}
				if (string.IsNullOrWhiteSpace(name))
				{
					name = (exe != null ? Path.GetFileNameWithoutExtension(exe) : $"App ({pid})");
				}
				string key = (exe != null ? exe.ToLowerInvariant() : $"pid:{pid}");
				if (map.TryGetValue(key, out AppSession? existing))
				{
					map[key] = existing with
					{
						Active = existing.Active || active,
						Volume = Math.Max(existing.Volume, pct),
						Muted = existing.Muted && muted
					};
				}
				else
				{
					map[key] = new AppSession(key, pid, name, exe, pct, muted, active, IsSystemSounds: false);
				}
			});
		}
		catch (Exception)
		{
		}
		return map.Values
			.OrderBy(s => s.IsSystemSounds ? 1 : 0)
			.ThenByDescending(s => s.Active)
			.ThenBy(s => s.Name, StringComparer.CurrentCultureIgnoreCase)
			.ToList();
	}

	public static void SetSessionVolume(string key, int volume)
	{
		try
		{
			float f = (float)Math.Clamp(volume, 0, 100) / 100f;
			ForEachSession((IAudioSessionControl2 ctrl2, ISimpleAudioVolume vol, int state) =>
			{
				if (Matches(ctrl2, key))
				{
					Guid ctx = Guid.Empty;
					vol.SetMasterVolume(f, ref ctx);
					if (volume > 0)
					{
						vol.SetMute(mute: false, ref ctx);
					}
				}
			});
		}
		catch (Exception)
		{
		}
	}

	public static void SetSessionMute(string key, bool mute)
	{
		try
		{
			ForEachSession((IAudioSessionControl2 ctrl2, ISimpleAudioVolume vol, int state) =>
			{
				if (Matches(ctrl2, key))
				{
					Guid ctx = Guid.Empty;
					vol.SetMute(mute, ref ctx);
				}
			});
		}
		catch (Exception)
		{
		}
	}

	private static bool Matches(IAudioSessionControl2 ctrl2, string key)
	{
		bool isSys = ctrl2.IsSystemSoundsSession() == 0;
		if (key == "sys")
		{
			return isSys;
		}
		if (isSys)
		{
			return false;
		}
		ctrl2.GetProcessId(out uint pid);
		if (pid == 0)
		{
			return false;
		}
		string? exe = Win32.ProcessPath(pid);
		string k = (exe != null ? exe.ToLowerInvariant() : $"pid:{pid}");
		return string.Equals(k, key, StringComparison.OrdinalIgnoreCase);
	}

	private static void ForEachSession(Action<IAudioSessionControl2, ISimpleAudioVolume, int> visitor)
	{
		IMMDeviceEnumerator enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
		IMMDevice device = null;
		object mgrObj = null;
		IAudioSessionEnumerator sessionEnum = null;
		try
		{
			Marshal.ThrowExceptionForHR(enumerator.GetDefaultAudioEndpoint(0, 1, out device));
			Guid iid = typeof(IAudioSessionManager2).GUID;
			Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23u, 0, out mgrObj));
			IAudioSessionManager2 mgr = (IAudioSessionManager2)mgrObj;
			Marshal.ThrowExceptionForHR(mgr.GetSessionEnumerator(out sessionEnum));
			sessionEnum.GetCount(out int count);
			for (int i = 0; i < count; i++)
			{
				if (sessionEnum.GetSession(i, out IAudioSessionControl ctrl) != 0 || ctrl == null)
				{
					continue;
				}
				try
				{
					if (ctrl is IAudioSessionControl2 ctrl2 && ctrl is ISimpleAudioVolume vol)
					{
						ctrl.GetState(out int state);
						visitor(ctrl2, vol, state);
					}
				}
				finally
				{
					Marshal.ReleaseComObject(ctrl);
				}
			}
		}
		finally
		{
			if (sessionEnum != null)
			{
				Marshal.ReleaseComObject(sessionEnum);
			}
			if (mgrObj != null)
			{
				Marshal.ReleaseComObject(mgrObj);
			}
			if (device != null)
			{
				Marshal.ReleaseComObject(device);
			}
			Marshal.ReleaseComObject(enumerator);
		}
	}

	private static string DeviceName(IMMDevice device, string fallback = "Speakers")
	{
		if (device.OpenPropertyStore(0u, out IPropertyStore store) < 0)
		{
			return fallback;
		}
		try
		{
			PropertyKey key = new PropertyKey
			{
				Format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),
				Id = 14u
			};
			if (store.GetValue(ref key, out var value) < 0)
			{
				return fallback;
			}
			try
			{
				return (value.Type == 31) ? (Marshal.PtrToStringUni(value.Pointer) ?? fallback) : fallback;
			}
			finally
			{
				PropVariantClear(ref value);
			}
		}
		finally
		{
			Marshal.ReleaseComObject(store);
		}
	}

	private static T With<T>(Func<IMMDevice, IAudioEndpointVolume, T> action)
	{
		IMMDeviceEnumerator iMMDeviceEnumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
		IMMDevice device = null;
		object instance = null;
		try
		{
			Marshal.ThrowExceptionForHR(iMMDeviceEnumerator.GetDefaultAudioEndpoint(0, 1, out device));
			Guid iid = typeof(IAudioEndpointVolume).GUID;
			Marshal.ThrowExceptionForHR(device.Activate(ref iid, 23u, 0, out instance));
			return action(device, (IAudioEndpointVolume)instance);
		}
		finally
		{
			if (instance != null)
			{
				Marshal.ReleaseComObject(instance);
			}
			if (device != null)
			{
				Marshal.ReleaseComObject(device);
			}
			Marshal.ReleaseComObject(iMMDeviceEnumerator);
		}
	}

	[DllImport("ole32.dll")]
	private static extern int PropVariantClear(ref Variant v);
}
