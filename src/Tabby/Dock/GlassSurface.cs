using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;

namespace Tabby.Dock;

internal sealed class GlassSurface : Grid
{
	private sealed class PaintLayer : FrameworkElement
	{
		public static readonly DependencyProperty TintBrushProperty = DependencyProperty.Register(
			"TintBrush", typeof(Brush), typeof(PaintLayer),
			new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

		public static readonly DependencyProperty WallOpacityProperty = DependencyProperty.Register(
			"WallOpacity", typeof(double), typeof(PaintLayer),
			new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

		private readonly Pen _edgePen;

		private BitmapSource? _wallSource;

		private ImageBrush? _wallBrush;

		private Size _wallSize;

		private Rect _shape;

		private double _radius;

		private double _lift;

		public double WallOpacity
		{
			get => (double)GetValue(WallOpacityProperty);
			set => SetValue(WallOpacityProperty, value);
		}

		public PaintLayer()
		{
			IsHitTestVisible = false;
			RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.LowQuality);
			SetResourceReference(TintBrushProperty, "Bar");
			LinearGradientBrush edgeBrush = new LinearGradientBrush(
				Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue),
				Color.FromArgb(8, byte.MaxValue, byte.MaxValue, byte.MaxValue),
				90.0);
			edgeBrush.Freeze();
			_edgePen = new Pen(edgeBrush, 1.0);
			_edgePen.Freeze();
			SizeChanged += (_, _) => SyncWallViewport();
		}

		public bool HasWall => _wallSource != null;

		public void SetWallSource(BitmapSource? source)
		{
			_wallSource = source;
			if (source == null)
			{
				_wallBrush = null;
				InvalidateVisual();
				return;
			}
			_wallSize = RenderSize;
			_wallBrush = new ImageBrush(source)
			{
				Stretch = Stretch.Fill,
				ViewportUnits = BrushMappingMode.Absolute,
				Viewport = new Rect(0.0, 0.0, Math.Max(1.0, _wallSize.Width), Math.Max(1.0, _wallSize.Height))
			};
			if (_wallBrush.CanFreeze)
			{
				_wallBrush.Freeze();
			}
			InvalidateVisual();
		}

		private void SyncWallViewport()
		{
			if (_wallSource == null)
			{
				return;
			}
			Size cur = RenderSize;
			if (Math.Abs(cur.Width - _wallSize.Width) > 0.5 || Math.Abs(cur.Height - _wallSize.Height) > 0.5)
			{
				_wallSize = cur;
				_wallBrush = new ImageBrush(_wallSource)
				{
					Stretch = Stretch.Fill,
					ViewportUnits = BrushMappingMode.Absolute,
					Viewport = new Rect(0.0, 0.0, Math.Max(1.0, cur.Width), Math.Max(1.0, cur.Height))
				};
				if (_wallBrush.CanFreeze)
				{
					_wallBrush.Freeze();
				}
				InvalidateVisual();
			}
		}

		public void SetShape(Rect shape, double radius, double lift)
		{
			if (!shape.Equals(_shape) || Math.Abs(radius - _radius) > 0.01 || Math.Abs(lift - _lift) > 0.002)
			{
				_shape = shape;
				_radius = radius;
				_lift = lift;
				InvalidateVisual();
			}
		}

		protected override void OnRender(DrawingContext dc)
		{
			if (_shape.Width <= 0.0 || _shape.Height <= 0.0)
			{
				return;
			}
			double r = Math.Max(0.0, _radius);
			double wo = WallOpacity;
			if (_wallBrush != null && wo > 0.01)
			{
				if (_wallSize.Width <= 0.5 || _wallSize.Height <= 0.5)
				{
					SyncWallViewport();
				}
				if (wo < 0.999)
				{
					dc.PushOpacity(wo);
					dc.DrawRoundedRectangle(_wallBrush, null, _shape, r, r);
					dc.Pop();
				}
				else
				{
					dc.DrawRoundedRectangle(_wallBrush, null, _shape, r, r);
				}
			}
			if (GetValue(TintBrushProperty) is Brush tint)
			{
				dc.DrawRoundedRectangle(tint, null, _shape, r, r);
			}
			if (_lift > 0.01 && _shape.Width > 1.0 && _shape.Height > 1.0)
			{
				Rect er = new Rect(_shape.X + 0.5, _shape.Y + 0.5, _shape.Width - 1.0, _shape.Height - 1.0);
				double erR = Math.Max(0.0, r - 0.5);
				if (_lift < 0.999)
				{
					dc.PushOpacity(_lift);
					dc.DrawRoundedRectangle(null, _edgePen, er, erR, erR);
					dc.Pop();
				}
				else
				{
					dc.DrawRoundedRectangle(null, _edgePen, er, erR, erR);
				}
			}
		}
	}

	private readonly PaintLayer _paint = new PaintLayer();

	private readonly Canvas _shadowLayer = new Canvas
	{
		IsHitTestVisible = false
	};

	private readonly Border _shadow = new Border
	{
		IsHitTestVisible = false,
		Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0))
	};

	private readonly ScaleTransform _shadowScale = new ScaleTransform();

	private readonly TranslateTransform _shadowMove = new TranslateTransform();

	private Rect _shadowBase;

	public GlassSurface()
	{
		IsHitTestVisible = false;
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
		_shadowLayer.Children.Add(_shadow);
		Children.Add(_shadowLayer);
		Children.Add(_paint);
	}

	public void SetWallpaper(BitmapSource? image, bool instant = false)
	{
		if (image == null)
		{
			Motion.To(_paint, PaintLayer.WallOpacityProperty, 0.0, 200.0, Motion.Out, () =>
			{
				if (_paint.WallOpacity < 0.01)
				{
					_paint.SetWallSource(null);
				}
			});
			return;
		}
		bool wasEmpty = !_paint.HasWall;
		_paint.SetWallSource(image);
		if (wasEmpty && !instant)
		{
			Motion.To(_paint, PaintLayer.WallOpacityProperty, 1.0, 260.0, Motion.Out);
			return;
		}
		_paint.BeginAnimation(PaintLayer.WallOpacityProperty, null);
		_paint.WallOpacity = 1.0;
	}

	public void SetShape(Rect shape, double radius, double lift, bool animating = false)
	{
		_paint.SetShape(shape, radius, lift);
		Rect sr = new Rect(shape.X + 10.0, shape.Y + 6.0, Math.Max(0.0, shape.Width - 20.0), Math.Max(0.0, shape.Height - 6.0));
		if (!animating || _shadowBase.Width <= 0.0 || _shadowBase.Height <= 0.0)
		{
			Canvas.SetLeft(_shadow, sr.X);
			Canvas.SetTop(_shadow, sr.Y);
			_shadow.Width = sr.Width;
			_shadow.Height = sr.Height;
			_shadow.CornerRadius = new CornerRadius(radius);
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
}
