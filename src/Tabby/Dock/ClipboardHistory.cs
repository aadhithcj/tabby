using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace Tabby.Dock;

public static class ClipboardHistory
{
	public sealed class Entry
	{
		public string Id { get; init; } = Guid.NewGuid().ToString("N");

		public string? Text { get; set; }

		public BitmapSource? Image { get; set; }

		public int ImageWidth { get; set; }

		public int ImageHeight { get; set; }

		public DateTime CopiedAt { get; set; } = DateTime.Now;

		public bool Pinned { get; set; }

		public bool IsImage => Image != null;
	}

	private sealed record StoredEntry(string Id, string Text, DateTime CopiedAt, bool Pinned);

	[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
	private struct WndClass
	{
		public uint Style;

		public WndProc Proc;

		public int ClassExtra;

		public int WindowExtra;

		public nint Instance;

		public nint Icon;

		public nint Cursor;

		public nint Background;

		public string? Menu;

		public string? Name;
	}

	private struct Msg
	{
		public nint Window;

		public uint Message;

		public nint W;

		public nint L;

		public uint Time;

		public int X;

		public int Y;
	}

	private delegate nint WndProc(nint hwnd, uint msg, nint w, nint l);

	private const int MaxEntries = 35;

	private const uint WmClipboardUpdate = 797u;

	private const uint WmClose = 16u;

	private const uint WmDestroy = 2u;

	private static readonly string StorePath = Path.Combine(DataFolder.Path, "clipboard.json");

	private static readonly object Gate = new object();

	private static readonly List<Entry> Entries = new List<Entry>();

	private static readonly WndProc Proc = WindowProc;

	private static Thread? _thread;

	private static volatile nint _hwnd;

	private static volatile bool _stopping;

	private static uint _lastSeq;

	private static uint _suppressSeq;

	private static Dispatcher? _ui;

	public static int Count
	{
		get
		{
			lock (Gate)
			{
				return Entries.Count;
			}
		}
	}

	public static event Action? Changed;

	public static void Start()
	{
		Load();
		_stopping = false;
		if (_thread != null)
		{
			return;
		}
		_ui = Dispatcher.CurrentDispatcher;
		_thread = new Thread(Run)
		{
			IsBackground = true,
			Name = "Tabby clipboard"
		};
		_thread.SetApartmentState(ApartmentState.STA);
		_thread.Start();
	}

	public static void Stop()
	{
		_stopping = true;
		nint hwnd = _hwnd;
		if (hwnd != 0)
		{
			PostMessage(hwnd, WmClose, 0, 0);
		}
	}

	public static List<Entry> All()
	{
		lock (Gate)
		{
			return Entries.OrderByDescending(e => e.Pinned).ThenByDescending(e => e.CopiedAt).ToList();
		}
	}

	public static bool Select(string id)
	{
		Entry? target;
		lock (Gate)
		{
			target = Entries.FirstOrDefault(e => e.Id == id);
		}
		if (target == null)
		{
			return false;
		}
		bool ok = false;
		for (int i = 0; i < 6 && !ok; i++)
		{
			try
			{
				if (target.Image != null)
				{
					Clipboard.SetImage(target.Image);
					ok = true;
				}
				else if (target.Text != null)
				{
					Clipboard.SetText(target.Text);
					ok = true;
				}
				if (ok)
				{
					_suppressSeq = GetClipboardSequenceNumber();
					lock (Gate)
					{
						target.CopiedAt = DateTime.Now;
					}
					Save();
					Notify();
				}
			}
			catch (ExternalException)
			{
				Thread.Sleep(25);
			}
			catch (Exception)
			{
				break;
			}
		}
		return ok;
	}

	public static void TogglePin(string id)
	{
		lock (Gate)
		{
			Entry? item = Entries.FirstOrDefault(e => e.Id == id);
			if (item == null)
			{
				return;
			}
			item.Pinned = !item.Pinned;
		}
		Save();
		Notify();
	}

	public static void Delete(string id)
	{
		lock (Gate)
		{
			Entries.RemoveAll(e => e.Id == id);
		}
		Save();
		Notify();
	}

	public static void Clear(bool keepPinned = true)
	{
		lock (Gate)
		{
			if (keepPinned)
			{
				Entries.RemoveAll(e => !e.Pinned);
			}
			else
			{
				Entries.Clear();
			}
		}
		Save();
		Notify();
	}

	private static void Run()
	{
		try
		{
			nint inst = GetModuleHandle(null);
			WndClass wc = new WndClass
			{
				Proc = Proc,
				Instance = inst,
				Name = "TabbyClipboardListener"
			};
			RegisterClass(ref wc);
			nint hwnd = CreateWindowEx(0, "TabbyClipboardListener", "", 0, 0, 0, 0, 0, -3, 0, inst, 0);
			if (hwnd == 0)
			{
				return;
			}
			_hwnd = hwnd;
			if (_stopping)
			{
				PostMessage(hwnd, WmClose, 0, 0);
			}
			AddClipboardFormatListener(hwnd);
			_lastSeq = GetClipboardSequenceNumber();
			Msg msg;
			while (GetMessage(out msg, 0, 0u, 0u) > 0)
			{
				TranslateMessage(ref msg);
				DispatchMessage(ref msg);
			}
			RemoveClipboardFormatListener(hwnd);
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
		finally
		{
			_hwnd = 0;
			_thread = null;
		}
	}

	private static nint WindowProc(nint hwnd, uint msg, nint w, nint l)
	{
		switch (msg)
		{
		case WmClipboardUpdate:
			Capture();
			return 0;
		case WmClose:
			DestroyWindow(hwnd);
			return 0;
		case WmDestroy:
			PostQuitMessage(0);
			return 0;
		default:
			return DefWindowProc(hwnd, msg, w, l);
		}
	}

	private static void Capture()
	{
		uint seq = GetClipboardSequenceNumber();
		if (seq == _lastSeq || seq == _suppressSeq)
		{
			_lastSeq = seq;
			return;
		}
		_lastSeq = seq;
		for (int i = 0; i < 5; i++)
		{
			try
			{
				if (Clipboard.ContainsText())
				{
					string text = Clipboard.GetText();
					if (!string.IsNullOrWhiteSpace(text))
					{
						AddText(text);
					}
					return;
				}
				if (Clipboard.ContainsImage())
				{
					BitmapSource? bmp = Clipboard.GetImage();
					if (bmp != null)
					{
						AddImage(bmp);
					}
					return;
				}
				return;
			}
			catch (ExternalException)
			{
				Thread.Sleep(30);
			}
			catch (Exception)
			{
				return;
			}
		}
	}

	private static void AddText(string text)
	{
		if (text.Length > 200000)
		{
			text = text.Substring(0, 200000);
		}
		lock (Gate)
		{
			Entry? existing = Entries.FirstOrDefault(e => string.Equals(e.Text, text, StringComparison.Ordinal));
			if (existing != null)
			{
				existing.CopiedAt = DateTime.Now;
			}
			else
			{
				Entries.Insert(0, new Entry
				{
					Text = text,
					CopiedAt = DateTime.Now
				});
				TrimLocked();
			}
		}
		Save();
		Notify();
	}

	private static void AddImage(BitmapSource source)
	{
		int w = source.PixelWidth;
		int h = source.PixelHeight;
		if (w <= 0 || h <= 0)
		{
			return;
		}
		FormatConvertedBitmap converted = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0.0);
		int stride = w * 4;
		byte[] pixels = new byte[stride * h];
		converted.CopyPixels(pixels, stride, 0);
		BitmapSource frozen = BitmapSource.Create(w, h, 96.0, 96.0, PixelFormats.Bgra32, null, pixels, stride);
		frozen.Freeze();
		lock (Gate)
		{
			Entries.Insert(0, new Entry
			{
				Image = frozen,
				ImageWidth = w,
				ImageHeight = h,
				CopiedAt = DateTime.Now
			});
			TrimLocked();
		}
		Notify();
	}

	private static void TrimLocked()
	{
		int unpinned = Entries.Count(e => !e.Pinned);
		while (unpinned > MaxEntries)
		{
			int idx = Entries.FindLastIndex(e => !e.Pinned);
			if (idx < 0)
			{
				break;
			}
			Entries.RemoveAt(idx);
			unpinned--;
		}
	}

	private static void Notify()
	{
		_ui?.BeginInvoke(DispatcherPriority.Background, () =>
		{
			Changed?.Invoke();
		});
	}

	public static void SmartPaste(string id, nint targetHwnd)
	{
		Select(id);
		if (targetHwnd == 0 || !Win32.IsWindow(targetHwnd))
		{
			return;
		}
		System.Threading.Tasks.Task.Run(() =>
		{
			if (!Win32.IsForeground(targetHwnd))
			{
				Win32.Activate(targetHwnd);
				long fgWait = Environment.TickCount64 + 400;
				while (!Win32.IsForeground(targetHwnd) && Environment.TickCount64 < fgWait)
				{
					Thread.Sleep(15);
				}
			}
			if (!Win32.IsForeground(targetHwnd))
			{
				return;
			}
			long keyWait = Environment.TickCount64 + 1200;
			while (WinKey.AnyTriggerKeyDown() && Environment.TickCount64 < keyWait)
			{
				Thread.Sleep(12);
			}
			Thread.Sleep(20);
			WinKey.SendPaste();
		});
	}

	private static void Load()
	{
		try
		{
			if (!File.Exists(StorePath))
			{
				return;
			}
			List<StoredEntry>? stored = JsonSerializer.Deserialize<List<StoredEntry>>(File.ReadAllText(StorePath));
			if (stored == null)
			{
				return;
			}
			lock (Gate)
			{
				Entries.Clear();
				foreach (StoredEntry s in stored.Take(MaxEntries + 15))
				{
					if (!string.IsNullOrWhiteSpace(s.Text))
					{
						Entries.Add(new Entry
						{
							Id = s.Id,
							Text = s.Text,
							CopiedAt = s.CopiedAt,
							Pinned = s.Pinned
						});
					}
				}
			}
		}
		catch (Exception)
		{
		}
	}

	private static void Save()
	{
		try
		{
			List<StoredEntry> data;
			lock (Gate)
			{
				data = Entries
					.Where(e => e.Text != null)
					.Select(e => new StoredEntry(e.Id, e.Text!, e.CopiedAt, e.Pinned))
					.Take(MaxEntries + 15)
					.ToList();
			}
			Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
			File.WriteAllText(StorePath, JsonSerializer.Serialize(data));
		}
		catch (Exception)
		{
		}
	}

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern ushort RegisterClass(ref WndClass c);

	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern nint CreateWindowEx(int ex, string cls, string title, int style, int x, int y, int w, int h, nint parent, nint menu, nint instance, nint param);

	[DllImport("user32.dll")]
	private static extern nint DefWindowProc(nint hwnd, uint msg, nint w, nint l);

	[DllImport("user32.dll")]
	private static extern bool DestroyWindow(nint hwnd);

	[DllImport("user32.dll")]
	private static extern void PostQuitMessage(int code);

	[DllImport("user32.dll")]
	private static extern int GetMessage(out Msg msg, nint hwnd, uint min, uint max);

	[DllImport("user32.dll")]
	private static extern bool TranslateMessage(ref Msg msg);

	[DllImport("user32.dll")]
	private static extern nint DispatchMessage(ref Msg msg);

	[DllImport("user32.dll")]
	private static extern bool PostMessage(nint hwnd, uint msg, nint w, nint l);

	[DllImport("user32.dll", SetLastError = true)]
	private static extern bool AddClipboardFormatListener(nint hwnd);

	[DllImport("user32.dll")]
	private static extern bool RemoveClipboardFormatListener(nint hwnd);

	[DllImport("user32.dll")]
	private static extern uint GetClipboardSequenceNumber();

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
	private static extern nint GetModuleHandle(string? name);
}
