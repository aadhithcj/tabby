using System;
using System.IO;
using System.Linq;
using System.Security;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Windows.Data.Xml.Dom;
using Windows.UI.Notifications;

namespace Tabby.Dock;

public static class Notify
{
	private const string AppId = "Tabby.Dock";

	private static bool _ready;

	public static void Show(string title, string body, string? tag = null)
	{
		try
		{
			Register();
			XmlDocument xmlDocument = new XmlDocument();
			xmlDocument.LoadXml($"<toast><visual><binding template=\"ToastGeneric\"><text>{SecurityElement.Escape(title)}</text><text>{SecurityElement.Escape(body)}</text></binding></visual><audio src=\"ms-winsoundevent:Notification.Reminder\"/></toast>");
			ToastNotification toastNotification = new ToastNotification(xmlDocument);
			if (tag != null)
			{
				toastNotification.Tag = ((tag.Length > 60) ? tag.Substring(0, 60) : tag);
				toastNotification.Group = "tabby";
			}
			ToastNotificationManager.CreateToastNotifier("Tabby.Dock").Show(toastNotification);
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	private static void Register()
	{
		if (_ready)
		{
			return;
		}
		string path = DataFolder.Path;
		string text = Path.Combine(path, "notify-icon.png");
		if (!File.Exists(text))
		{
			Directory.CreateDirectory(path);
			SaveIcon(text);
		}
		using RegistryKey registryKey = Registry.CurrentUser.CreateSubKey("Software\\Classes\\AppUserModelId\\Tabby.Dock");
		registryKey.SetValue("DisplayName", "Tabby Taskbar");
		registryKey.SetValue("IconUri", text);
		registryKey.SetValue("IconBackgroundColor", "FF000000");
		_ready = true;
	}

	private static void SaveIcon(string path)
	{
		IconBitmapDecoder decoder = new IconBitmapDecoder(new Uri("pack://application:,,,/assets/tabby.ico"), BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
		BitmapFrame frame = decoder.Frames.OrderByDescending((BitmapFrame f) => f.PixelWidth).First();
		DrawingVisual drawingVisual = new DrawingVisual();
		using (DrawingContext drawingContext = drawingVisual.RenderOpen())
		{
			drawingContext.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(20, 21, 26)), null, new Rect(0.0, 0.0, 128.0, 128.0), 28.0, 28.0);
			drawingContext.DrawImage(frame, new Rect(16.0, 16.0, 96.0, 96.0));
		}
		RenderTargetBitmap renderTargetBitmap = new RenderTargetBitmap(128, 128, 96.0, 96.0, PixelFormats.Pbgra32);
		renderTargetBitmap.Render(drawingVisual);
		PngBitmapEncoder pngBitmapEncoder = new PngBitmapEncoder();
		pngBitmapEncoder.Frames.Add(BitmapFrame.Create(renderTargetBitmap));
		using FileStream stream = File.Create(path);
		pngBitmapEncoder.Save(stream);
	}
}
