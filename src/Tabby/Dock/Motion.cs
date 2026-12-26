using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace Tabby.Dock;

public static class Motion
{
	public const double Speed = 0.55;

	public static readonly IEasingFunction Out = Freeze(new CubicEase
	{
		EasingMode = EasingMode.EaseOut
	});

	public static readonly IEasingFunction Smooth = Freeze(new QuinticEase
	{
		EasingMode = EasingMode.EaseOut
	});

	public static readonly IEasingFunction Retreat = Freeze(new QuadraticEase
	{
		EasingMode = EasingMode.EaseOut
	});

	private static readonly IEasingFunction SoftSpring = Freeze(new SpringEase
	{
		Damping = 0.72
	});

	private static readonly IEasingFunction LiveSpring = Freeze(new SpringEase
	{
		Damping = 0.56
	});

	public static IEasingFunction Spring => CalmMode ? Smooth : SoftSpring;

	public static IEasingFunction Bouncy => CalmMode ? Out : LiveSpring;

	public static IEasingFunction Calm => CalmMode ? Out : Smooth;

	public static bool On { get; set; } = true;

	public static bool CalmMode { get; set; }

	public static double SpeedScale { get; set; } = 1.0;

	public static void Configure(DockSettings s)
	{
		On = s.Animations && SystemParameters.ClientAreaAnimation;
		CalmMode = string.Equals(s.MotionStyle, "Calm", StringComparison.OrdinalIgnoreCase);
		SpeedScale = s.MotionSpeed switch
		{
			"Relaxed" => 1.38,
			"Snappy" => 0.71,
			_ => 1.0
		};
	}

	public static TimeSpan Ms(double ms)
	{
		return TimeSpan.FromMilliseconds(On ? Math.Max(1.0, ms * Speed * SpeedScale) : 1.0);
	}

	private static IEasingFunction Freeze(EasingFunctionBase e)
	{
		e.Freeze();
		return e;
	}

	public static int DesiredFps { get; } = DetectRefreshRate();

	private static int DetectRefreshRate()
	{
		try
		{
			nint dc = GetDC(0);
			if (dc != 0)
			{
				try
				{
					int hz = GetDeviceCaps(dc, 116);
					if (hz >= 60 && hz <= 240)
					{
						return hz;
					}
				}
				finally
				{
					ReleaseDC(0, dc);
				}
			}
		}
		catch (Exception)
		{
		}
		return 120;
	}

	[DllImport("user32.dll")]
	private static extern nint GetDC(nint hwnd);

	[DllImport("user32.dll")]
	private static extern int ReleaseDC(nint hwnd, nint dc);

	[DllImport("gdi32.dll")]
	private static extern int GetDeviceCaps(nint hdc, int index);

	public static void To(IAnimatable target, DependencyProperty property, double to, double ms, IEasingFunction? ease = null, Action? done = null, double? from = null)
	{
		DoubleAnimation doubleAnimation = new DoubleAnimation(to, Ms(ms))
		{
			EasingFunction = (ease ?? Out)
		};
		Timeline.SetDesiredFrameRate(doubleAnimation, DesiredFps);
		if (from.HasValue)
		{
			double valueOrDefault = from.GetValueOrDefault();
			doubleAnimation.From = valueOrDefault;
		}
		if (done != null)
		{
			doubleAnimation.Completed += (object? _, EventArgs _) =>
			{
				done();
			};
		}
		target.BeginAnimation(property, doubleAnimation, HandoffBehavior.SnapshotAndReplace);
	}

	public static void Color(SolidColorBrush brush, Color to, double ms = 220.0)
	{
		if (!brush.IsFrozen)
		{
			ColorAnimation animation = new ColorAnimation(to, Ms(ms))
			{
				EasingFunction = Out
			};
			Timeline.SetDesiredFrameRate(animation, DesiredFps);
			brush.BeginAnimation(SolidColorBrush.ColorProperty, animation);
		}
	}

	public static (ScaleTransform Scale, TranslateTransform Move) Fx(UIElement e, double originX = 0.5, double originY = 0.5)
	{
		if (e.RenderTransform is TransformGroup transformGroup && transformGroup.Children.Count == 2 && transformGroup.Children[0] is ScaleTransform item && transformGroup.Children[1] is TranslateTransform item2)
		{
			return (Scale: item, Move: item2);
		}
		ScaleTransform scaleTransform = new ScaleTransform();
		TranslateTransform translateTransform = new TranslateTransform();
		e.RenderTransform = new TransformGroup
		{
			Children = 
			{
				(Transform)scaleTransform,
				(Transform)translateTransform
			}
		};
		e.RenderTransformOrigin = new Point(originX, originY);
		return (Scale: scaleTransform, Move: translateTransform);
	}

	public static void Scale(UIElement e, double to, double ms = 420.0, IEasingFunction? ease = null)
	{
		ScaleTransform item = Fx(e).Scale;
		To(item, ScaleTransform.ScaleXProperty, to, ms, ease ?? Spring);
		To(item, ScaleTransform.ScaleYProperty, to, ms, ease ?? Spring);
	}

	public static void Fade(UIElement e, double to, double ms = 160.0, Action? done = null)
	{
		To(e, UIElement.OpacityProperty, to, ms, Out, done);
	}

	public static void AfterFrames(int frames, Action act, int settleMs = 0)
	{
		TimeSpan last = TimeSpan.MinValue;
		EventHandler tick = null;
		tick = (object? _, EventArgs e) =>
		{
			if (e is RenderingEventArgs e2)
			{
				if (e2.RenderingTime == last)
				{
					return;
				}
				last = e2.RenderingTime;
			}
			if (--frames <= 0)
			{
				CompositionTarget.Rendering -= tick;
				if (settleMs <= 0)
				{
					act();
				}
				else
				{
					DispatcherTimer settle = new DispatcherTimer
					{
						Interval = TimeSpan.FromMilliseconds(settleMs)
					};
					settle.Tick += (object? obj, EventArgs e3) =>
					{
						settle.Stop();
						act();
					};
					settle.Start();
				}
			}
		};
		CompositionTarget.Rendering += tick;
	}

	public static void Hop(UIElement e, double height = 9.0)
	{
		if (!On)
		{
			return;
		}
		var (scale, move) = Fx(e);
		var rise = new CubicEase { EasingMode = EasingMode.EaseOut };
		var fall = new CubicEase { EasingMode = EasingMode.EaseIn };
		double total = CalmMode ? 280.0 : 420.0;
		var yAnim = new DoubleAnimationUsingKeyFrames();
		yAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0 - height, KeyTime.FromTimeSpan(Ms(total * 0.36)), rise));
		yAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(Ms(total * 0.64)), fall));
		if (!CalmMode)
		{
			yAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0 - height * 0.18, KeyTime.FromTimeSpan(Ms(total * 0.80)), rise));
			yAnim.KeyFrames.Add(new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(Ms(total)), fall));
		}
		move.BeginAnimation(TranslateTransform.YProperty, yAnim);
		if (!CalmMode)
		{
			var sx = new DoubleAnimationUsingKeyFrames();
			sx.KeyFrames.Add(new EasingDoubleKeyFrame(1.08, KeyTime.FromTimeSpan(Ms(total * 0.08)), fall));
			sx.KeyFrames.Add(new EasingDoubleKeyFrame(0.95, KeyTime.FromTimeSpan(Ms(total * 0.24)), rise));
			sx.KeyFrames.Add(new EasingDoubleKeyFrame(1.06, KeyTime.FromTimeSpan(Ms(total * 0.66)), fall));
			sx.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(Ms(total)), rise));
			scale.BeginAnimation(ScaleTransform.ScaleXProperty, sx);

			var sy = new DoubleAnimationUsingKeyFrames();
			sy.KeyFrames.Add(new EasingDoubleKeyFrame(0.88, KeyTime.FromTimeSpan(Ms(total * 0.08)), fall));
			sy.KeyFrames.Add(new EasingDoubleKeyFrame(1.07, KeyTime.FromTimeSpan(Ms(total * 0.24)), rise));
			sy.KeyFrames.Add(new EasingDoubleKeyFrame(0.92, KeyTime.FromTimeSpan(Ms(total * 0.66)), fall));
			sy.KeyFrames.Add(new EasingDoubleKeyFrame(1.0, KeyTime.FromTimeSpan(Ms(total)), rise));
			scale.BeginAnimation(ScaleTransform.ScaleYProperty, sy);
		}
	}
}
