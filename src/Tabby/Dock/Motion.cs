using System;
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

	public static readonly IEasingFunction Spring = Freeze(new SpringEase
	{
		Damping = 0.58
	});

	public static readonly IEasingFunction Bouncy = Freeze(new SpringEase
	{
		Damping = 0.42
	});

	public static readonly IEasingFunction Calm = Freeze(new SpringEase
	{
		Damping = 0.78
	});

	public static bool On { get; set; } = true;

	public static TimeSpan Ms(double ms)
	{
		return TimeSpan.FromMilliseconds(On ? (ms * 0.55) : 1.0);
	}

	private static IEasingFunction Freeze(EasingFunctionBase e)
	{
		e.Freeze();
		return e;
	}

	public static void To(IAnimatable target, DependencyProperty property, double to, double ms, IEasingFunction? ease = null, Action? done = null, double? from = null)
	{
		DoubleAnimation doubleAnimation = new DoubleAnimation(to, Ms(ms))
		{
			EasingFunction = (ease ?? Out)
		};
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
		if (On)
		{
			Fx(e).Move.BeginAnimation(animation: new DoubleAnimationUsingKeyFrames
			{
				KeyFrames = 
				{
					(DoubleKeyFrame)new EasingDoubleKeyFrame(0.0 - height, KeyTime.FromTimeSpan(Ms(150.0)), new CubicEase
					{
						EasingMode = EasingMode.EaseOut
					}),
					(DoubleKeyFrame)new EasingDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(Ms(620.0)), new SpringEase
					{
						Damping = 0.4
					})
				}
			}, dp: TranslateTransform.YProperty);
		}
	}
}
