using System;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class LanguageIsland : IslandButton, IDisposable
{
	private struct GuiThreadInfo
	{
		public int Size;

		public int Flags;

		public nint Active;

		public nint Focus;

		public nint Capture;

		public nint MenuOwner;

		public nint MoveSize;

		public nint Caret;

		public Win32.Rect CaretRect;
	}

	private readonly TextBlock _code;

	private readonly DispatcherTimer _tick = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(250L)
	};

	private nint _target;

	private int _lang = -1;

	protected override MenuEntry? SettingsEntry => IslandButton.WindowsPage("\ue765", "Keyboard settings", "ms-settings:keyboard");

	public static bool Wanted()
	{
		return GetKeyboardLayoutList(0, null) > 1;
	}

	public LanguageIsland(Metrics m)
		: base(m)
	{
		IslandButton.FillWash(Wash, m);
		MinWidth = Math.Round(m.Island * 0.95);
		_code = Ui.DockLabel("", m.Font, "Text", bold: true);
		_code.HorizontalAlignment = HorizontalAlignment.Center;
		_code.VerticalAlignment = VerticalAlignment.Center;
		_code.Margin = new Thickness(Math.Round(m.Island * 0.22), 0.0, Math.Round(m.Island * 0.22), 0.0);
		_code.IsHitTestVisible = false;
		Body.Children.Add(_code);
		ToolTip = Ui.Tip("Keyboard language · click to switch");
		ToolTipService.SetInitialShowDelay(this, 700);
		_tick.Tick += (object? _, EventArgs _) =>
		{
			Update();
		};
		Update();
		_tick.Start();
	}

	private void Update()
	{
		nint foregroundWindow = Win32.GetForegroundWindow();
		Win32.GetWindowThreadProcessId(foregroundWindow, out var pid);
		if (foregroundWindow != 0 && pid != (uint)Environment.ProcessId)
		{
			_target = foregroundWindow;
		}
		nint keyboardLayout = GetKeyboardLayout(TypingThread(_target));
		int lang = (int)(keyboardLayout & 0xFFFF);
		if (lang == _lang && _code.Text.Length > 0)
		{
			return;
		}
		_lang = lang;
		string text;
		try
		{
			text = new CultureInfo(lang).TwoLetterISOLanguageName.ToUpperInvariant();
		}
		catch (CultureNotFoundException)
		{
			text = "??";
		}
		if (_code.Text != text)
		{
			_code.Text = text;
		}
	}

	protected override void OnClick()
	{
		if (_target != 0 && Win32.IsWindow(_target))
		{
			Win32.PostMessage(_target, 80, 0, 1);
			Win32.Activate(_target);
			DispatcherTimer soon = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(80L)
			};
			soon.Tick += (object? _, EventArgs _) =>
			{
				soon.Stop();
				Update();
			};
			soon.Start();
		}
	}

	public void Dispose()
	{
		_tick.Stop();
	}

	private static uint TypingThread(nint window)
	{
		if (window == 0)
		{
			return 0u;
		}
		uint windowThreadProcessId = Win32.GetWindowThreadProcessId(window, out var pid);
		GuiThreadInfo info = new GuiThreadInfo
		{
			Size = Marshal.SizeOf<GuiThreadInfo>()
		};
		if (GetGUIThreadInfo(windowThreadProcessId, ref info) && info.Focus != 0)
		{
			uint windowThreadProcessId2 = Win32.GetWindowThreadProcessId(info.Focus, out pid);
			if (windowThreadProcessId2 != 0)
			{
				return windowThreadProcessId2;
			}
		}
		info = new GuiThreadInfo
		{
			Size = info.Size
		};
		if (GetGUIThreadInfo(0u, ref info) && info.Focus != 0)
		{
			Win32.GetWindowThreadProcessId(info.Focus, out var pid2);
			if (pid2 != (uint)Environment.ProcessId)
			{
				return Win32.GetWindowThreadProcessId(info.Focus, out pid);
			}
		}
		return windowThreadProcessId;
	}

	[DllImport("user32.dll")]
	private static extern bool GetGUIThreadInfo(uint thread, ref GuiThreadInfo info);

	[DllImport("user32.dll")]
	private static extern nint GetKeyboardLayout(uint thread);

	[DllImport("user32.dll")]
	private static extern int GetKeyboardLayoutList(int count, nint[]? list);
}
