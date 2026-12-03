using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

internal sealed class ShowDesktopCorner : Window
{
	private const long WsExTopmost = 8L;

	private readonly DockWindow _dock;

	private readonly Border _pill;

	private readonly Border _bar;

	private nint _hwnd;

	private bool _hover;

	private Win32.Rect _lastBounds;

	public ShowDesktopCorner(DockWindow dock)
	{
		_dock = dock;
		Title = "Tabby Show Desktop";
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		ShowActivated = false;
		Topmost = true;
		Cursor = Cursors.Hand;
		double scale = Math.Max(0.5, dock.Display.Scale);
		Width = 14.0;
		Height = Math.Max(32.0, Math.Round((double)Math.Max(32, dock.Placed.Height) / scale));
		Left = dock.Display.Bounds.Right / scale - Width;
		Top = dock.Display.Bounds.Bottom / scale - Height;

		_bar = new Border
		{
			Width = 2.5,
			Height = 16.0,
			CornerRadius = new CornerRadius(1.25),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Opacity = 0.28
		}.Res(Border.BackgroundProperty, "Text");

		_pill = new Border
		{
			Width = 10.0,
			Height = 28.0,
			CornerRadius = new CornerRadius(5.0),
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Background = new SolidColorBrush(Color.FromArgb(44, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			BorderThickness = new Thickness(1.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(42, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			Opacity = 0.0,
			IsHitTestVisible = false
		};

		Grid root = new Grid
		{
			Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)),
			Children =
			{
				(UIElement)_pill,
				(UIElement)_bar
			}
		};
		Content = root;
		ToolTip = Ui.Tip("Show desktop", "Minimize or restore all windows");
		ToolTipService.SetInitialShowDelay(this, 450);

		MouseEnter += (_, _) =>
		{
			_hover = true;
			Motion.Fade(_pill, 1.0, 120.0);
			Motion.Fade(_bar, 0.95, 120.0);
		};
		MouseLeave += (_, _) =>
		{
			_hover = false;
			Motion.Fade(_pill, 0.0, 160.0);
			Motion.Fade(_bar, 0.28, 160.0);
		};
		MouseLeftButtonUp += (_, e) =>
		{
			e.Handled = true;
			Flyout.CloseFor(_dock);
			PreviewWindow.Instance.Dismiss();
			ToggleDesktop();
			ReassertAfterDesktopToggle();
		};
		MouseRightButtonUp += (_, e) =>
		{
			e.Handled = true;
			_dock.ShowDockMenu(root, atMouse: true);
		};

		SourceInitialized += (_, _) =>
		{
			_hwnd = new WindowInteropHelper(this).Handle;
			Win32.AddExStyle(_hwnd, 134217864L, 0L);
			Win32.ExcludeFromPeek(_hwnd);
			HwndSource.FromHwnd(_hwnd)?.AddHook(delegate(nint _, int msg, nint _, nint _, ref bool handled)
			{
				if (msg == 33)
				{
					handled = true;
					return 3;
				}
				return 0;
			});
		};
	}

	public void Place(Win32.Display display, Win32.Rect placed, int barPx)
	{
		if (_hwnd == 0 || placed.Width <= 0)
		{
			return;
		}
		double scale = Math.Max(0.5, display.Scale);
		int widthPx = Math.Max(14, (int)Math.Round(14.0 * scale));
		int heightPx = Math.Max(28, barPx);
		int leftPx = display.Bounds.Right - widthPx;
		int topPx = display.Bounds.Bottom - heightPx;
		Win32.Rect target = new Win32.Rect
		{
			Left = leftPx,
			Top = topPx,
			Right = leftPx + widthPx,
			Bottom = topPx + heightPx
		};
		double barDip = (double)heightPx / scale;
		_pill.Height = Math.Max(20.0, Math.Round(barDip - 10.0));
		_bar.Height = Math.Max(12.0, Math.Round(barDip * 0.4));
		bool moved = !target.Equals(_lastBounds);
		_lastBounds = target;
		if (moved || (Win32.GetWindowLongPtr(_hwnd, -20) & WsExTopmost) == 0L)
		{
			Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, leftPx, topPx, widthPx, heightPx, 0x10u | 0x40u);
		}
		if (!_hover)
		{
			_pill.Opacity = 0.0;
			_bar.Opacity = 0.28;
		}
	}

	public void EnsureVisible(bool hidden, Win32.Display display, Win32.Rect placed, int barPx)
	{
		if (hidden)
		{
			if (IsVisible)
			{
				Hide();
			}
			return;
		}
		if (WindowState == WindowState.Minimized)
		{
			WindowState = WindowState.Normal;
		}
		if (!IsVisible)
		{
			Show();
		}
		if (_hwnd != 0)
		{
			Place(display, placed, barPx);
			Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, _lastBounds.Left, _lastBounds.Top, _lastBounds.Width, _lastBounds.Height, 0x10u | 0x40u);
		}
	}

	private void ReassertAfterDesktopToggle()
	{
		foreach (int delayMs in new[] { 80, 280, 600 })
		{
			DispatcherTimer t = new DispatcherTimer
			{
				Interval = TimeSpan.FromMilliseconds(delayMs)
			};
			t.Tick += (_, _) =>
			{
				t.Stop();
				if (!_dock.SteppedBack)
				{
					EnsureVisible(hidden: false, _dock.Display, _dock.Placed, _lastBounds.Height > 0 ? _lastBounds.Height : 44);
				}
			};
			t.Start();
		}
	}

	private static void ToggleDesktop()
	{
		try
		{
			Type? shellType = Type.GetTypeFromProgID("Shell.Application");
			if (shellType != null)
			{
				object? shell = Activator.CreateInstance(shellType);
				if (shell != null)
				{
					try
					{
						shellType.InvokeMember("ToggleDesktop", BindingFlags.InvokeMethod, null, shell, null);
						return;
					}
					finally
					{
						if (Marshal.IsComObject(shell))
						{
							Marshal.ReleaseComObject(shell);
						}
					}
				}
			}
		}
		catch (Exception)
		{
		}
		WinKey.SendChord(91, 68);
	}
}
