using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace Tabby.Dock;

internal static class Wallpaper
{
	[ComImport]
	[Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IDesktopWallpaper
	{
		void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId, [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

		[return: MarshalAs(UnmanagedType.LPWStr)]
		string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string? monitorId);

		[return: MarshalAs(UnmanagedType.LPWStr)]
		string GetMonitorDevicePathAt(uint index);

		uint GetMonitorDevicePathCount();

		Win32.Rect GetMonitorRECT([MarshalAs(UnmanagedType.LPWStr)] string monitorId);

		void SetBackgroundColor(uint color);

		uint GetBackgroundColor();

		void SetPosition(int position);

		int GetPosition();
	}

	[ComImport]
	[Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")]
	private class DesktopWallpaperClass
	{
	}

	private const int Down = 4;

	private const int BlurRadius = 5;

	public static WallSource SourceFor(Win32.Rect monitor)
	{
		try
		{
			IDesktopWallpaper desktopWallpaper = (IDesktopWallpaper)new DesktopWallpaperClass();
			try
			{
				int position = desktopWallpaper.GetPosition();
				uint backgroundColor = desktopWallpaper.GetBackgroundColor();
				Color bg = Color.FromRgb((byte)(backgroundColor & 0xFF), (byte)((backgroundColor >> 8) & 0xFF), (byte)((backgroundColor >> 16) & 0xFF));
				string text = null;
				List<Win32.Rect> list = new List<Win32.Rect>();
				uint monitorDevicePathCount = desktopWallpaper.GetMonitorDevicePathCount();
				for (uint num = 0u; num < monitorDevicePathCount; num++)
				{
					string monitorDevicePathAt = desktopWallpaper.GetMonitorDevicePathAt(num);
					Win32.Rect monitorRECT;
					try
					{
						monitorRECT = desktopWallpaper.GetMonitorRECT(monitorDevicePathAt);
					}
					catch (COMException)
					{
						continue;
					}
					if (monitorRECT.Width > 0 && monitorRECT.Height > 0)
					{
						list.Add(monitorRECT);
						if (monitorRECT.Equals(monitor))
						{
							text = monitorDevicePathAt;
						}
					}
				}
				if (position == 5 && list.Count > 0)
				{
					Win32.Rect canvas = new Win32.Rect
					{
						Left = list.Min((Win32.Rect r) => r.Left),
						Top = list.Min((Win32.Rect r) => r.Top),
						Right = list.Max((Win32.Rect r) => r.Right),
						Bottom = list.Max((Win32.Rect r) => r.Bottom)
					};
					return Make(Existing(Get(desktopWallpaper, null)) ?? CurrentPath(), "fill", bg, canvas);
				}
				string text2 = ((text == null) ? null : Existing(Get(desktopWallpaper, text)));
				string style = position switch
				{
					0 => "center", 
					1 => "tile", 
					2 => "stretch", 
					3 => "fit", 
					_ => "fill", 
				};
				return Make(text2 ?? CurrentPath(), style, bg, monitor);
			}
			finally
			{
				Marshal.ReleaseComObject(desktopWallpaper);
			}
		}
		catch (Exception)
		{
			return Make(CurrentPath(), Style(), BackgroundColor(), monitor);
		}
		static string? Existing(string? p)
		{
			if (string.IsNullOrEmpty(p) || !File.Exists(p))
			{
				return null;
			}
			return p;
		}
		static string? Get(IDesktopWallpaper wp, string? id)
		{
			try
			{
				return wp.GetWallpaper(id);
			}
			catch (Exception)
			{
				return null;
			}
		}
		static WallSource Make(string? path, string text3, Color color, Win32.Rect canvas2)
		{
			long value = 0L;
			try
			{
				if (path != null)
				{
					value = File.GetLastWriteTimeUtc(path).Ticks;
				}
			}
			catch (Exception)
			{
			}
			return new WallSource(path, text3, color, canvas2, $"{path}|{value}|{text3}|{color}|{canvas2.Left},{canvas2.Top},{canvas2.Right},{canvas2.Bottom}");
		}
	}

	public static BitmapSource? Render(WallSource source, Win32.Rect strip)
	{
		Win32.Rect canvas = source.Canvas;
		try
		{
			int num = Math.Max(1, (int)Math.Ceiling((double)strip.Width / 4.0));
			int num2 = Math.Max(1, (int)Math.Ceiling((double)strip.Height / 4.0));
			int num3 = 15;
			int num4 = num + num3 * 2;
			int num5 = num2 + num3 * 2;
			float[] array = new float[num4 * num5 * 3];
			Color background = source.Background;
			(byte[]? Pixels, int W, int H, double ImgW, double ImgH) tuple = Decode(source.Path, canvas);
			byte[] item = tuple.Pixels;
			int item2 = tuple.W;
			int item3 = tuple.H;
			double item4 = tuple.ImgW;
			double item5 = tuple.ImgH;
			string style = source.Style;
			double num6 = canvas.Width;
			double num7 = canvas.Height;
			double num8 = 1.0;
			double num9 = 0.0;
			double num10 = 0.0;
			if (item != null)
			{
				switch (style)
				{
				case "fill":
					num8 = Math.Max(num6 / item4, num7 / item5);
					break;
				case "fit":
					num8 = Math.Min(num6 / item4, num7 / item5);
					break;
				default:
					num8 = 1.0;
					break;
				case "stretch":
					break;
				}
				if (style == "stretch")
				{
					num9 = 0.0;
					num10 = 0.0;
				}
				else if (style != "tile")
				{
					num9 = (num6 - item4 * num8) / 2.0;
					num10 = (num7 - item5 * num8) / 2.0;
				}
			}
			double num11 = ((style == "stretch") ? (num6 / item4) : num8);
			double num12 = ((style == "stretch") ? (num7 / item5) : num8);
			for (int i = 0; i < num5; i++)
			{
				double num13 = Math.Clamp((double)(strip.Top - canvas.Top) + ((double)(i - num3) + 0.5) * 4.0, 0.0, num7 - 1.0);
				for (int j = 0; j < num4; j++)
				{
					double num14 = Math.Clamp((double)(strip.Left - canvas.Left) + ((double)(j - num3) + 0.5) * 4.0, 0.0, num6 - 1.0);
					float r = (int)background.R;
					float g = (int)background.G;
					float b = (int)background.B;
					if (item != null)
					{
						double num15 = (num14 - num9) / num11;
						double num16 = (num13 - num10) / num12;
						if (style == "tile")
						{
							num15 = (num15 % item4 + item4) % item4;
							num16 = (num16 % item5 + item5) % item5;
						}
						if (num15 >= 0.0 && num16 >= 0.0 && num15 < item4 && num16 < item5)
						{
							Sample(item, item2, item3, num15 * (double)item2 / item4, num16 * (double)item3 / item5, out r, out g, out b);
						}
					}
					int num17 = (i * num4 + j) * 3;
					array[num17] = r;
					array[num17 + 1] = g;
					array[num17 + 2] = b;
				}
			}
			for (int k = 0; k < 3; k++)
			{
				BlurH(array, num4, num5);
				BlurV(array, num4, num5);
			}
			byte[] array2 = new byte[num * num2 * 4];
			for (int l = 0; l < num2; l++)
			{
				for (int m = 0; m < num; m++)
				{
					int num18 = ((l + num3) * num4 + m + num3) * 3;
					float num19 = array[num18];
					float num20 = array[num18 + 1];
					float num21 = array[num18 + 2];
					float num22 = 0.299f * num19 + 0.587f * num20 + 0.114f * num21;
					num19 = Math.Clamp((num22 + (num19 - num22) * 1.35f) * 0.8f, 0f, 255f);
					num20 = Math.Clamp((num22 + (num20 - num22) * 1.35f) * 0.8f, 0f, 255f);
					num21 = Math.Clamp((num22 + (num21 - num22) * 1.35f) * 0.8f, 0f, 255f);
					int num23 = (l * num + m) * 4;
					array2[num23] = (byte)num21;
					array2[num23 + 1] = (byte)num20;
					array2[num23 + 2] = (byte)num19;
					array2[num23 + 3] = byte.MaxValue;
				}
			}
			BitmapSource bitmapSource = BitmapSource.Create(num, num2, 96.0, 96.0, PixelFormats.Bgra32, null, array2, num * 4);
			bitmapSource.Freeze();
			return bitmapSource;
		}
		catch (Exception)
		{
			return null;
		}
	}

	private static void Sample(byte[] src, int w, int h, double x, double y, out float r, out float g, out float b)
	{
		x = Math.Clamp(x - 0.5, 0.0, w - 1);
		y = Math.Clamp(y - 0.5, 0.0, h - 1);
		int x2 = (int)x;
		int y2 = (int)y;
		int x3 = Math.Min(x2 + 1, w - 1);
		int y3 = Math.Min(y2 + 1, h - 1);
		float fx = (float)(x - (double)x2);
		float fy = (float)(y - (double)y2);
		b = Lerp(0);
		g = Lerp(1);
		r = Lerp(2);
		float Ch(int px, int py, int c)
		{
			return (int)src[(py * w + px) * 4 + c];
		}
		float Lerp(int c)
		{
			return (Ch(x2, y2, c) * (1f - fx) + Ch(x3, y2, c) * fx) * (1f - fy) + (Ch(x2, y3, c) * (1f - fx) + Ch(x3, y3, c) * fx) * fy;
		}
	}

	private static void BlurH(float[] p, int w, int h)
	{
		float[] array = new float[w * 3];
		int num = 11;
		for (int i = 0; i < h; i++)
		{
			Array.Copy(p, i * w * 3, array, 0, w * 3);
			for (int j = 0; j < 3; j++)
			{
				float num2 = 0f;
				for (int k = -5; k <= 5; k++)
				{
					num2 += array[Math.Clamp(k, 0, w - 1) * 3 + j];
				}
				for (int l = 0; l < w; l++)
				{
					p[(i * w + l) * 3 + j] = num2 / (float)num;
					num2 += array[Math.Min(l + 5 + 1, w - 1) * 3 + j] - array[Math.Max(l - 5, 0) * 3 + j];
				}
			}
		}
	}

	private static void BlurV(float[] p, int w, int h)
	{
		float[] array = new float[h * 3];
		int num = 11;
		for (int i = 0; i < w; i++)
		{
			for (int j = 0; j < h; j++)
			{
				int num2 = (j * w + i) * 3;
				array[j * 3] = p[num2];
				array[j * 3 + 1] = p[num2 + 1];
				array[j * 3 + 2] = p[num2 + 2];
			}
			for (int k = 0; k < 3; k++)
			{
				float num3 = 0f;
				for (int l = -5; l <= 5; l++)
				{
					num3 += array[Math.Clamp(l, 0, h - 1) * 3 + k];
				}
				for (int m = 0; m < h; m++)
				{
					p[(m * w + i) * 3 + k] = num3 / (float)num;
					num3 += array[Math.Min(m + 5 + 1, h - 1) * 3 + k] - array[Math.Max(m - 5, 0) * 3 + k];
				}
			}
		}
	}

	private static (byte[]? Pixels, int W, int H, double ImgW, double ImgH) Decode(string? path, Win32.Rect monitor)
	{
		if (path == null || !File.Exists(path))
		{
			return (Pixels: null, W: 0, H: 0, ImgW: 1.0, ImgH: 1.0);
		}
		using FileStream bitmapStream = File.OpenRead(path);
		BitmapFrame bitmapFrame = BitmapDecoder.Create(bitmapStream, BitmapCreateOptions.IgnoreColorProfile, BitmapCacheOption.OnLoad).Frames[0];
		double num = bitmapFrame.PixelWidth;
		double num2 = bitmapFrame.PixelHeight;
		double num3 = Math.Clamp(Math.Max((double)monitor.Width / num, (double)monitor.Height / num2) / 4.0, 0.02, 1.0);
		FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(new TransformedBitmap(bitmapFrame, new ScaleTransform(num3, num3)), PixelFormats.Bgra32, null, 0.0);
		int pixelWidth = formatConvertedBitmap.PixelWidth;
		int pixelHeight = formatConvertedBitmap.PixelHeight;
		byte[] array = new byte[pixelWidth * pixelHeight * 4];
		formatConvertedBitmap.CopyPixels(array, pixelWidth * 4, 0);
		return (Pixels: array, W: pixelWidth, H: pixelHeight, ImgW: num, ImgH: num2);
	}

	private static string? CurrentPath()
	{
		StringBuilder stringBuilder = new StringBuilder(1024);
		if (Win32.SystemParametersInfo(115u, (uint)stringBuilder.Capacity, stringBuilder, 0u) && stringBuilder.Length > 0 && File.Exists(stringBuilder.ToString()))
		{
			return stringBuilder.ToString();
		}
		string text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Microsoft\\Windows\\Themes\\TranscodedWallpaper");
		if (!File.Exists(text))
		{
			return null;
		}
		return text;
	}

	private static string Style()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\Desktop");
			string text = (registryKey?.GetValue("WallpaperStyle") as string) ?? "10";
			string text2 = (registryKey?.GetValue("TileWallpaper") as string) ?? "0";
			return text switch
			{
				"10" => "fill", 
				"6" => "fit", 
				"2" => "stretch", 
				"22" => "fill", 
				_ => (text2 == "1") ? "tile" : "center", 
			};
		}
		catch (Exception)
		{
			return "fill";
		}
	}

	private static Color BackgroundColor()
	{
		try
		{
			using RegistryKey registryKey = Registry.CurrentUser.OpenSubKey("Control Panel\\Colors");
			string[] array = ((registryKey?.GetValue("Background") as string) ?? "0 0 0").Split(' ', StringSplitOptions.RemoveEmptyEntries);
			return Color.FromRgb(byte.Parse(array[0]), byte.Parse(array[1]), byte.Parse(array[2]));
		}
		catch (Exception)
		{
			return Colors.Black;
		}
	}
}
