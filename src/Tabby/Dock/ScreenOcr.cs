using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
using Windows.Security.Cryptography;

namespace Tabby.Dock;

internal static class ScreenOcr
{
	private const int SmXVirtualScreen = 76;

	private const int SmYVirtualScreen = 77;

	private const int SmCxVirtualScreen = 78;

	private const int SmCyVirtualScreen = 79;

	private const uint Srccopy = 0x00CC0020u;

	private const uint Captureblt = 0x40000000u;

	public static BitmapSource? CaptureVirtualScreen(out int leftPx, out int topPx, out int widthPx, out int heightPx)
	{
		leftPx = GetSystemMetrics(SmXVirtualScreen);
		topPx = GetSystemMetrics(SmYVirtualScreen);
		widthPx = Math.Max(1, GetSystemMetrics(SmCxVirtualScreen));
		heightPx = Math.Max(1, GetSystemMetrics(SmCyVirtualScreen));
		nint screenDc = GetDC(0);
		if (screenDc == 0)
		{
			return null;
		}
		nint memDc = 0;
		nint bmp = 0;
		nint old = 0;
		try
		{
			memDc = CreateCompatibleDC(screenDc);
			bmp = CreateCompatibleBitmap(screenDc, widthPx, heightPx);
			if (memDc == 0 || bmp == 0)
			{
				return null;
			}
			old = SelectObject(memDc, bmp);
			if (!BitBlt(memDc, 0, 0, widthPx, heightPx, screenDc, leftPx, topPx, Srccopy | Captureblt))
			{
				return null;
			}
			BitmapSource bs = Imaging.CreateBitmapSourceFromHBitmap(bmp, 0, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
			bs.Freeze();
			return bs;
		}
		finally
		{
			if (old != 0 && memDc != 0)
			{
				SelectObject(memDc, old);
			}
			if (bmp != 0)
			{
				DeleteObject(bmp);
			}
			if (memDc != 0)
			{
				DeleteDC(memDc);
			}
			ReleaseDC(0, screenDc);
		}
	}

	public static BitmapSource Crop(BitmapSource full, Int32Rect rect)
	{
		int x = Math.Clamp(rect.X, 0, Math.Max(0, full.PixelWidth - 1));
		int y = Math.Clamp(rect.Y, 0, Math.Max(0, full.PixelHeight - 1));
		int w = Math.Clamp(rect.Width, 1, Math.Max(1, full.PixelWidth - x));
		int h = Math.Clamp(rect.Height, 1, Math.Max(1, full.PixelHeight - y));
		CroppedBitmap cropped = new CroppedBitmap(full, new Int32Rect(x, y, w, h));
		cropped.Freeze();
		return cropped;
	}

	public static async Task<string> RecognizeAsync(BitmapSource source)
	{
		if (source == null || source.PixelWidth <= 0 || source.PixelHeight <= 0)
		{
			return "";
		}
		OcrEngine? engine = CreateEngine();
		if (engine == null)
		{
			return "";
		}
		BitmapSource prepared = PrepareBitmap(source, (int)OcrEngine.MaxImageDimension);
		int width = prepared.PixelWidth;
		int height = prepared.PixelHeight;
		int stride = width * 4;
		byte[] pixels = new byte[stride * height];
		prepared.CopyPixels(pixels, stride, 0);

		return await Task.Run(async () =>
		{
			try
			{
				using SoftwareBitmap sb = SoftwareBitmap.CreateCopyFromBuffer(
					CryptographicBuffer.CreateFromByteArray(pixels),
					BitmapPixelFormat.Bgra8,
					width,
					height,
					BitmapAlphaMode.Premultiplied);
				OcrResult result = await engine.RecognizeAsync(sb);
				if (result == null || result.Lines == null || result.Lines.Count == 0)
				{
					return "";
				}
				List<string> lines = new List<string>(result.Lines.Count);
				foreach (OcrLine line in result.Lines)
				{
					string t = (line.Text ?? "").Trim();
					if (t.Length > 0)
					{
						lines.Add(t);
					}
				}
				return string.Join(Environment.NewLine, lines);
			}
			catch (Exception ex)
			{
				App.Log(ex);
				return "";
			}
		});
	}

	private static OcrEngine? CreateEngine()
	{
		OcrEngine? engine = OcrEngine.TryCreateFromUserProfileLanguages();
		if (engine != null)
		{
			return engine;
		}
		Language? first = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault();
		return (first != null) ? OcrEngine.TryCreateFromLanguage(first) : null;
	}

	private static BitmapSource PrepareBitmap(BitmapSource source, int maxDim)
	{
		BitmapSource current = source;
		int w = current.PixelWidth;
		int h = current.PixelHeight;
		double scale = 1.0;
		if (w < 120 || h < 48)
		{
			scale = 2.0;
		}
		int longest = (int)Math.Round(Math.Max(w, h) * scale);
		if (longest > maxDim && maxDim > 0)
		{
			scale = (double)maxDim / Math.Max(w, h);
		}
		if (Math.Abs(scale - 1.0) > 0.01)
		{
			TransformedBitmap scaled = new TransformedBitmap(current, new ScaleTransform(scale, scale));
			scaled.Freeze();
			current = scaled;
		}
		if (current.Format != PixelFormats.Bgra32)
		{
			FormatConvertedBitmap bgra = new FormatConvertedBitmap(current, PixelFormats.Bgra32, null, 0.0);
			bgra.Freeze();
			current = bgra;
		}
		return current;
	}

	[DllImport("user32.dll")]
	private static extern int GetSystemMetrics(int nIndex);

	[DllImport("user32.dll")]
	private static extern nint GetDC(nint hWnd);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint hWnd, nint hDc);

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleDC(nint hdc);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteDC(nint hdc);

	[DllImport("gdi32.dll")]
	private static extern nint CreateCompatibleBitmap(nint hdc, int cx, int cy);

	[DllImport("gdi32.dll")]
	private static extern nint SelectObject(nint hdc, nint h);

	[DllImport("gdi32.dll")]
	private static extern bool BitBlt(nint hdc, int x, int y, int cx, int cy, nint hdcSrc, int x1, int y1, uint rop);

	[DllImport("gdi32.dll")]
	private static extern bool DeleteObject(nint ho);
}
