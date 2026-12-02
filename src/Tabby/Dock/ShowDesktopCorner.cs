using System;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;

namespace Tabby.Dock;

internal sealed class ShowDesktopCorner : Window
{
	private readonly DockWindow _dock;

	private readonly Border _pill;

	private readonly Border _bar;

	private nint _hwnd;

	private bool _hover;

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
		Height = Math.Max(40.0, Math.Round((double)Math.Max(40, dock.Placed.Height) / scale));
		Left = dock.Display.Bounds.Right / scale - Width;
		Top = dock.Display.Bounds.Bottom / scale - Height;

		_bar = new Border
		{
			Width = 2.5,
			Height = 18.0,
			CornerRadius = new CornerRadius(1.25),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 3.0, 0.0),
			Opacity = 0.24
		}.Res(Border.BackgroundProperty, "Text");

		_pill = new Border
		{
			Margin = new Thickness(1.0, 5.0, 1.0, 5.0),
			CornerRadius = new CornerRadius(6.0),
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
			Motion.Fade(_bar, 0.24, 160.0);
		};
		MouseLeftButtonUp += (_, e) =>
		{
			e.Handled = true;
			Flyout.CloseFor(_dock);
			PreviewWindow.Instance.Dismiss();
			ToggleDesktop();
		};
		MouseRightButtonUp += (_, e) =>
		{
			e.Handled = true;
			_dock.ShowDockMenu(root, atMouse: true);
		};

		SourceInitialized += (_, _) =>
		{
			_hwnd = new WindowInteropHelper(this).Handle;
			Win32.AddExStyle(_hwnd, 134217856L, 0L);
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
		int heightPx = Math.Max(barPx, placed.Height);
		int leftPx = display.Bounds.Right - widthPx;
		int topPx = display.Bounds.Bottom - heightPx;
		_bar.Height = Math.Max(14.0, Math.Round((double)barPx / scale * 0.42));
		Win32.SetWindowPos(_hwnd, Win32.HwndTopmost, leftPx, topPx, widthPx, heightPx, 0x10u | 0x40u);
		if (!_hover)
		{
			_pill.Opacity = 0.0;
			_bar.Opacity = 0.24;
		}
	}

	public void SyncFullscreen(bool hidden, Win32.Display display, Win32.Rect placed, int barPx)
	{
		if (hidden)
		{
			if (IsVisible)
			{
				Hide();
			}
			return;
		}
		if (!IsVisible)
		{
			Show();
		}
		Place(display, placed, barPx);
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
