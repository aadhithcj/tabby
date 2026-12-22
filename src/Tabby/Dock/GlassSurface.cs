using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Tabby.Dock;

internal sealed class GlassSurface : Grid
{
	private readonly Image _wall = new Image
	{
		Stretch = Stretch.Fill,
		IsHitTestVisible = false,
		Opacity = 0.0
	};

	private readonly Canvas _layer = new Canvas
	{
		IsHitTestVisible = false
	};

	private readonly Border _tint = new Border
	{
		IsHitTestVisible = false
	};

	private readonly Border _edge = new Border
	{
		IsHitTestVisible = false,
		BorderThickness = new Thickness(1.0)
	};

	private readonly Border _shadow = new Border
	{
		IsHitTestVisible = false,
		Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0))
	};

	private readonly ScaleTransform _shadowScale = new ScaleTransform();

	private readonly TranslateTransform _shadowMove = new TranslateTransform();

	private Rect _shadowBase;

	private readonly RectangleGeometry _clip = new RectangleGeometry();

	public GlassSurface()
	{
		IsHitTestVisible = false;
		RenderOptions.SetBitmapScalingMode(_wall, BitmapScalingMode.LowQuality);
		_wall.Clip = _clip;
		_shadow.Effect = new BlurEffect
		{
			Radius = 16.0,
			RenderingBias = RenderingBias.Performance
		};
		_shadow.CacheMode = new BitmapCache();
		_shadow.RenderTransform = new TransformGroup
		{
			Children =
			{
				(Transform)_shadowScale,
				(Transform)_shadowMove
			}
		};
		_tint.Res(Border.BackgroundProperty, "Bar");
		_edge.BorderBrush = new LinearGradientBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue), Color.FromArgb(8, byte.MaxValue, byte.MaxValue, byte.MaxValue), 90.0);
		_layer.Children.Add(_shadow);
		_layer.Children.Add(_tint);
		_layer.Children.Add(_edge);
		Children.Add(_wall);
		Children.Add(_layer);
	}

	public void SetWallpaper(BitmapSource? image, bool instant = false)
	{
		if (image == null)
		{
			Motion.Fade(_wall, 0.0, 200.0, () =>
			{
				if (_wall.Opacity < 0.01)
				{
					_wall.Source = null;
				}
			});
			return;
		}
		bool flag = _wall.Source == null;
		_wall.Source = image;
		if (flag && !instant)
		{
			Motion.Fade(_wall, 1.0, 260.0);
			return;
		}
		_wall.BeginAnimation(UIElement.OpacityProperty, null);
		_wall.Opacity = 1.0;
	}

	public void SetShape(Rect shape, double radius, double lift, bool animating = false)
	{
		_clip.Rect = shape;
		RectangleGeometry clip = _clip;
		double radiusX = (_clip.RadiusY = radius);
		clip.RadiusX = radiusX;
		Place(_tint, shape, radius);
		Place(_edge, shape, radius);
		_edge.Opacity = lift;
		Rect sr = new Rect(shape.X + 10.0, shape.Y + 6.0, Math.Max(0.0, shape.Width - 20.0), Math.Max(0.0, shape.Height - 6.0));
		if (!animating || _shadowBase.Width <= 0.0 || _shadowBase.Height <= 0.0)
		{
			Place(_shadow, sr, radius);
			_shadowBase = sr;
			_shadowScale.ScaleX = 1.0;
			_shadowScale.ScaleY = 1.0;
			_shadowMove.X = 0.0;
			_shadowMove.Y = 0.0;
		}
		else
		{
			_shadowScale.ScaleX = sr.Width / _shadowBase.Width;
			_shadowScale.ScaleY = sr.Height / _shadowBase.Height;
			_shadowMove.X = sr.X - _shadowBase.X;
			_shadowMove.Y = sr.Y - _shadowBase.Y;
		}
		_shadow.Opacity = 0.55 * lift;
	}

	private static void Place(Border b, Rect r, double radius)
	{
		Canvas.SetLeft(b, r.X);
		Canvas.SetTop(b, r.Y);
		b.Width = r.Width;
		b.Height = r.Height;
		b.CornerRadius = new CornerRadius(radius);
	}
}
