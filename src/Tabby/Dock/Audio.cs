using System;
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
		int EnumAudioEndpoints(int flow, uint mask, out nint devices);

		[PreserveSig]
		int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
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
	}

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

	private static string DeviceName(IMMDevice device)
	{
		if (device.OpenPropertyStore(0u, out IPropertyStore store) < 0)
		{
			return "Speakers";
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
				return "Speakers";
			}
			try
			{
				return (value.Type == 31) ? (Marshal.PtrToStringUni(value.Pointer) ?? "Speakers") : "Speakers";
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
