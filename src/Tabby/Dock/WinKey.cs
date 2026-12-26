using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public static class WinKey
{
	private delegate nint HookProc(int code, nint message, nint data);

	private struct KbdLlHookStruct
	{
		public uint VkCode;

		public uint ScanCode;

		public uint Flags;

		public uint Time;

		public nint Extra;
	}

	private struct KeybdInput
	{
		public ushort Vk;

		public ushort Scan;

		public uint Flags;

		public uint Time;

		public nint Extra;
	}

	[StructLayout(LayoutKind.Explicit, Size = 40)]
	private struct Input
	{
		[FieldOffset(0)]
		public uint Type;

		[FieldOffset(8)]
		public KeybdInput Key;
	}

	private struct Msg
	{
		public nint Hwnd;

		public uint Message;

		public nint W;

		public nint L;

		public uint Time;

		public int X;

		public int Y;
	}

	private const int WhKeyboardLl = 13;

	private const int WmKeyDown = 256;

	private const int WmKeyUp = 257;

	private const int WmSysKeyDown = 260;

	private const int WmSysKeyUp = 261;

	private const uint WmQuit = 18u;

	private const uint LlkhfInjected = 16u;

	private const uint KeyUp = 2u;

	private const ushort LWin = 91;

	private const ushort RWin = 92;

	private const ushort VkShift = 16;

	private const ushort VkControl = 17;

	private const ushort VkMenu = 18;

	private const ushort VkB = 66;

	private const ushort VkV = 86;

	private const ushort VkReturn = 13;

	private const ushort VkLControl = 162;

	private const ushort VkRControl = 163;

	private const ushort VkEscape = 27;

	private const ushort Mask = 232;

	private static readonly object Gate = new object();

	private static nint _hook;

	private static HookProc? _proc;

	private static Thread? _thread;

	private static uint _threadId;

	private static bool _want;

	private static bool _winDown;

	private static uint _winVk;

	private static long _downAt;

	private static bool _other;

	private static bool _withCtrl;

	private static bool _eventsWired;

	public static bool On => _hook != 0;

	public static void Set(bool on)
	{
		lock (Gate)
		{
			_want = on;
			if (!on)
			{
				StopLocked();
				return;
			}
			if (_thread != null && _thread.IsAlive && _hook != 0)
			{
				return;
			}
			StopLocked();
			EnsureSessionEvents();
			using ManualResetEventSlim ready = new ManualResetEventSlim();
			_proc = OnKey;
			Thread thread = new Thread(() => Pump(ready))
			{
				IsBackground = true,
				Name = "Tabby WinKey",
				Priority = ThreadPriority.AboveNormal
			};
			_thread = thread;
			thread.Start();
			ready.Wait(1000);
		}
	}

	public static void Refresh()
	{
		bool want;
		lock (Gate)
		{
			want = _want;
			_winDown = false;
			_winVk = 0u;
			_other = false;
		}
		if (want)
		{
			lock (Gate)
			{
				StopLocked();
			}
			Set(on: true);
		}
	}

	private static void EnsureSessionEvents()
	{
		if (!_eventsWired)
		{
			_eventsWired = true;
			SystemEvents.SessionSwitch += (_, _) =>
			{
				_winDown = false;
				_winVk = 0u;
				_other = false;
				_withCtrl = false;
			};
		}
	}

	private static void Pump(ManualResetEventSlim ready)
	{
		_threadId = GetCurrentThreadId();
		PeekMessage(out _, 0, 0u, 0u, 0u);
		nint hook = SetWindowsHookEx(13, _proc!, GetModuleHandle(null), 0u);
		_hook = hook;
		if (hook == 0)
		{
			App.Log(new InvalidOperationException("Couldn't watch the Windows key; tapping it won't open Tabby search."));
		}
		ready.Set();
		if (hook == 0)
		{
			return;
		}
		try
		{
			while (GetMessage(out Msg msg, 0, 0u, 0u) > 0)
			{
				TranslateMessage(ref msg);
				DispatchMessage(ref msg);
			}
		}
		finally
		{
			UnhookWindowsHookEx(hook);
			if (_hook == hook)
			{
				_hook = 0;
			}
			_threadId = 0u;
			_winDown = false;
			_winVk = 0u;
			_other = false;
			_withCtrl = false;
		}
	}

	private static void StopLocked()
	{
		uint tid = _threadId;
		Thread? t = _thread;
		_thread = null;
		_winDown = false;
		_winVk = 0u;
		_other = false;
		_withCtrl = false;
		if (tid != 0)
		{
			PostThreadMessage(tid, WmQuit, 0, 0);
		}
		if (t != null && t.IsAlive && t != Thread.CurrentThread)
		{
			t.Join(400);
		}
	}

	private static nint OnKey(int code, nint message, nint data)
	{
		if (code >= 0)
		{
			KbdLlHookStruct kbd = Marshal.PtrToStructure<KbdLlHookStruct>(data);
			bool injected = (kbd.Flags & LlkhfInjected) != 0;
			long m = message;
			bool isDown = m == WmKeyDown || m == WmSysKeyDown;
			bool isUp = m == WmKeyUp || m == WmSysKeyUp;
			uint vkCode = kbd.VkCode;
			bool isWin = vkCode == LWin || vkCode == RWin;
			bool isCtrl = vkCode == VkControl || vkCode == VkLControl || vkCode == VkRControl;
			if (!injected)
			{
				if (isWin && isDown)
				{
					bool stale = _winDown && Environment.TickCount64 - _downAt > 5000 && (GetAsyncKeyState((int)_winVk) & 0x8000) == 0;
					if (!_winDown || stale)
					{
						_winDown = true;
						_winVk = vkCode;
						_downAt = Environment.TickCount64;
						_withCtrl = (GetAsyncKeyState(VkControl) & 0x8000) != 0;
						_other = (GetAsyncKeyState(VkShift) & 0x8000) != 0 || (GetAsyncKeyState(VkMenu) & 0x8000) != 0;
					}
					else if (vkCode != _winVk)
					{
						_other = true;
					}
				}
				else if (isDown && _winDown && isCtrl)
				{
					_withCtrl = true;
				}
				else if ((isDown || isUp) && _winDown && !isWin && !isCtrl)
				{
					bool shift = (GetAsyncKeyState(VkShift) & 0x8000) != 0;
					bool alt = (GetAsyncKeyState(VkMenu) & 0x8000) != 0;
					if (vkCode == VkB && !_withCtrl && !shift && !alt)
					{
						_other = true;
						if (isDown)
						{
							SendMask();
							Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
							{
								DockWindow.OpenTrayHere();
							});
						}
						return 1;
					}
					_other = true;
				}
				else if (isWin && isUp && _winDown)
				{
					bool matches = vkCode == _winVk;
					bool timedOut = Environment.TickCount64 - _downAt > 5000;
					if (!matches)
					{
						_other = true;
					}
					else
					{
						_winDown = false;
						_winVk = 0u;
						if (!_other && !timedOut)
						{
							if (_withCtrl)
							{
								bool ctrlHeld = (GetAsyncKeyState(VkControl) & 0x8000) != 0;
								if (SendStartMenu((ushort)vkCode, ctrlHeld))
								{
									return 1;
								}
							}
							else
							{
								bool masked = SendMaskAndRelease((ushort)vkCode);
								Application.Current?.Dispatcher.BeginInvoke(DispatcherPriority.Send, () =>
								{
									DockWindow.ToggleLauncherHere(fromWinKey: true);
								});
								if (masked)
								{
									return 1;
								}
							}
						}
					}
				}
			}
		}
		return CallNextHookEx(_hook, code, message, data);
	}

	private static bool SendMaskAndRelease(ushort winVk)
	{
		Input[] array = new Input[3]
		{
			new Input
			{
				Type = 1u,
				Key = new KeybdInput
				{
					Vk = Mask
				}
			},
			new Input
			{
				Type = 1u,
				Key = new KeybdInput
				{
					Vk = Mask,
					Flags = KeyUp
				}
			},
			new Input
			{
				Type = 1u,
				Key = new KeybdInput
				{
					Vk = winVk,
					Flags = KeyUp
				}
			}
		};
		return SendInput((uint)array.Length, array, Marshal.SizeOf<Input>()) == (uint)array.Length;
	}

	private static bool SendStartMenu(ushort winVk, bool ctrlHeld)
	{
		Input[] array = (ctrlHeld
			? new Input[5]
			{
				KeyInput(Mask, 0u),
				KeyInput(Mask, KeyUp),
				KeyInput(winVk, KeyUp),
				KeyInput(VkEscape, 0u),
				KeyInput(VkEscape, KeyUp)
			}
			: new Input[7]
			{
				KeyInput(Mask, 0u),
				KeyInput(Mask, KeyUp),
				KeyInput(winVk, KeyUp),
				KeyInput(VkLControl, 0u),
				KeyInput(VkEscape, 0u),
				KeyInput(VkEscape, KeyUp),
				KeyInput(VkLControl, KeyUp)
			});
		return SendInput((uint)array.Length, array, Marshal.SizeOf<Input>()) == (uint)array.Length;
	}

	internal static bool SendChord(params ushort[] vks)
	{
		if (vks == null || vks.Length == 0)
		{
			return false;
		}
		Input[] array = new Input[vks.Length * 2];
		for (int i = 0; i < vks.Length; i++)
		{
			array[i] = KeyInput(vks[i], 0u);
			array[vks.Length + i] = KeyInput(vks[vks.Length - 1 - i], KeyUp);
		}
		return SendInput((uint)array.Length, array, Marshal.SizeOf<Input>()) == (uint)array.Length;
	}

	public static bool AnyTriggerKeyDown()
	{
		return (GetAsyncKeyState(VkControl) & 0x8000) != 0
			|| (GetAsyncKeyState(VkShift) & 0x8000) != 0
			|| (GetAsyncKeyState(VkMenu) & 0x8000) != 0
			|| (GetAsyncKeyState(LWin) & 0x8000) != 0
			|| (GetAsyncKeyState(RWin) & 0x8000) != 0
			|| (GetAsyncKeyState(VkReturn) & 0x8000) != 0;
	}

	public static void SendPaste()
	{
		SendChord(VkControl, VkV);
	}

	private static void SendMask()
	{
		Input[] array = new Input[2]
		{
			KeyInput(Mask, 0u),
			KeyInput(Mask, KeyUp)
		};
		SendInput((uint)array.Length, array, Marshal.SizeOf<Input>());
	}

	private static Input KeyInput(ushort vk, uint flags)
	{
		return new Input
		{
			Type = 1u,
			Key = new KeybdInput
			{
				Vk = vk,
				Flags = flags
			}
		};
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern nint SetWindowsHookEx(int id, HookProc proc, nint module, uint thread);

	[DllImport("user32.dll")]
	private static extern bool UnhookWindowsHookEx(nint hook);

	[DllImport("user32.dll")]
	private static extern nint CallNextHookEx(nint hook, int code, nint message, nint data);

	[DllImport("user32.dll")]
	private static extern short GetAsyncKeyState(int vKey);

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandle(string? name);

	[DllImport("kernel32.dll")]
	private static extern uint GetCurrentThreadId();

	[DllImport("user32.dll")]
	private static extern uint SendInput(uint count, Input[] inputs, int size);

	[DllImport("user32.dll")]
	private static extern int GetMessage(out Msg msg, nint hwnd, uint min, uint max);

	[DllImport("user32.dll")]
	private static extern bool PeekMessage(out Msg msg, nint hwnd, uint min, uint max, uint remove);

	[DllImport("user32.dll")]
	private static extern bool TranslateMessage(ref Msg msg);

	[DllImport("user32.dll")]
	private static extern nint DispatchMessage(ref Msg msg);

	[DllImport("user32.dll")]
	private static extern bool PostThreadMessage(uint threadId, uint msg, nint w, nint l);
}
