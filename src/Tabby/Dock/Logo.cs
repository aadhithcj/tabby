using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Tabby.Dock;

public sealed class Logo : Viewbox
{
	public static readonly Color Red = Color.FromRgb(byte.MaxValue, 42, 61);

	private static readonly Uri IconUri = new Uri("pack://application:,,,/assets/tabby.ico");

	private static BitmapFrame? _frame;

	private readonly ScaleTransform _scale = new ScaleTransform(1.0, 1.0);

	private readonly DropShadowEffect _glow = new DropShadowEffect
	{
		BlurRadius = 12.0,
		ShadowDepth = 0.0,
		Opacity = 0.0
	};

	public Logo(double size, string ink = "Text", Color? spark = null)
	{
		Width = size;
		Height = size;
		Stretch = Stretch.Uniform;
		IsHitTestVisible = false;
		_ = ink;
		_glow.Color = new SolidColorBrush(spark ?? ThemeManager.LogoSpark).Color;
		Image image = new Image
		{
			Source = Frame(),
			Stretch = Stretch.Uniform,
			RenderTransformOrigin = new Point(0.5, 0.5),
			RenderTransform = _scale,
			Effect = _glow
		};
		RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
		Child = image;
	}

	private static BitmapFrame Frame()
	{
		if (_frame == null)
		{
			IconBitmapDecoder decoder = new IconBitmapDecoder(IconUri, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
			BitmapFrame source = decoder.Frames.OrderByDescending((BitmapFrame f) => f.PixelWidth).First();
			_frame = Trim(source);
			_frame.Freeze();
		}
		return _frame;
	}

	// The icon file carries a wide transparent margin; crop to the mark so it
	// fills the same box as the app icons in the dock.
	private static BitmapFrame Trim(BitmapSource source)
	{
		BitmapSource bitmap = source;
		if (bitmap.Format != PixelFormats.Bgra32 && bitmap.Format != PixelFormats.Pbgra32)
		{
			bitmap = new FormatConvertedBitmap(bitmap, PixelFormats.Pbgra32, null, 0.0);
		}
		int width = bitmap.PixelWidth;
		int height = bitmap.PixelHeight;
		int stride = width * 4;
		byte[] pixels = new byte[stride * height];
		bitmap.CopyPixels(pixels, stride, 0);
		int minX = width;
		int minY = height;
		int maxX = -1;
		int maxY = -1;
		for (int y = 0; y < height; y++)
		{
			int row = y * stride;
			for (int x = 0; x < width; x++)
			{
				if (pixels[row + x * 4 + 3] > 8)
				{
					if (x < minX) minX = x;
					if (x > maxX) maxX = x;
					if (y < minY) minY = y;
					if (y > maxY) maxY = y;
				}
			}
		}
		if (maxX < minX || maxY < minY)
		{
			return BitmapFrame.Create(bitmap);
		}
		int pad = Math.Max(1, Math.Min(width, height) / 64);
		minX = Math.Max(0, minX - pad);
		minY = Math.Max(0, minY - pad);
		maxX = Math.Min(width - 1, maxX + pad);
		maxY = Math.Min(height - 1, maxY + pad);
		CroppedBitmap cropped = new CroppedBitmap(bitmap, new Int32Rect(minX, minY, maxX - minX + 1, maxY - minY + 1));
		cropped.Freeze();
		return BitmapFrame.Create(cropped);
	}

	public void Lit(bool on)
	{
		Motion.To(_scale, ScaleTransform.ScaleXProperty, on ? 1.08 : 1.0, on ? 420 : 520, Motion.Spring);
		Motion.To(_scale, ScaleTransform.ScaleYProperty, on ? 1.08 : 1.0, on ? 420 : 520, Motion.Spring);
		Motion.To(_glow, DropShadowEffect.OpacityProperty, on ? 0.95 : 0.0, on ? 220 : 320);
	}
}
