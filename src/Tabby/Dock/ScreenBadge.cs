using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

internal sealed class ScreenBadge : Window
{
	public static void ShowAll()
	{
		foreach (Win32.Display item in Win32.Displays())
		{
			new ScreenBadge(item).Show();
		}
	}

	private ScreenBadge(Win32.Display d)
	{
		ScreenBadge screenBadge = this;
		WindowStyle = WindowStyle.None;
		AllowsTransparency = true;
		Background = Brushes.Transparent;
		ShowInTaskbar = false;
		Topmost = true;
		ShowActivated = false;
		ResizeMode = ResizeMode.NoResize;
		SizeToContent = SizeToContent.WidthAndHeight;
		Opacity = 0.0;
		double num = (double)Win32.GetDpiForSystem() / 96.0;
		Left = ((double)d.Bounds.Left + (double)d.Bounds.Width / 2.0) / num;
		Top = ((double)d.Bounds.Top + (double)d.Bounds.Height / 2.0) / num;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(36.0, 22.0, 36.0, 26.0)
		};
		stackPanel.Children.Add(Ui.Label(DockWindow.ScreenLabel(d), 30.0, "Text", bold: true, display: true));
		stackPanel.Children.Add(Ui.Label($"{d.Bounds.Width} × {d.Bounds.Height} · {d.Scale * 100.0:0}%{(d.Primary ? " · main dock" : "")}", 14.0, "TextDim"));
		Content = new Border
		{
			CornerRadius = new CornerRadius(22.0),
			BorderThickness = new Thickness(1.0),
			Child = stackPanel
		}.Res(Border.BackgroundProperty, "Flyout").Res(Border.BorderBrushProperty, "FlyoutEdge");
		SourceInitialized += (object? _, EventArgs _) =>
		{
			Win32.AddExStyle(new WindowInteropHelper(screenBadge).Handle, 134217888L, 0L);
		};
		ContentRendered += (object? _, EventArgs _) =>
		{
			Center();
		};
		DpiChanged += (object _, DpiChangedEventArgs _) =>
		{
			screenBadge.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Center));
		};
		DispatcherTimer close = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(2.2)
		};
		close.Tick += (object? _, EventArgs _) =>
		{
			close.Stop();
			screenBadge.Close();
		};
		close.Start();
		void Center()
		{
			nint handle = new WindowInteropHelper(screenBadge).Handle;
			if (handle != 0 && Win32.GetWindowRect(handle, out var rect))
			{
				Win32.Rect bounds = d.Bounds;
				Win32.SetWindowPos(handle, Win32.HwndTopmost, bounds.Left + (bounds.Width - rect.Width) / 2, bounds.Top + (bounds.Height - rect.Height) / 2, 0, 0, 17u);
				screenBadge.Opacity = 1.0;
			}
		}
	}
}
