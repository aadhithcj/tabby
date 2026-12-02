using System;
using System.Windows;
using System.Windows.Media.Animation;

namespace Tabby.Dock;

public sealed class SpringEase : EasingFunctionBase
{
	public static readonly DependencyProperty DampingProperty = DependencyProperty.Register("Damping", typeof(double), typeof(SpringEase), new PropertyMetadata(0.6));

	public double Damping
	{
		get
		{
			return (double)GetValue(DampingProperty);
		}
		set
		{
			SetValue(DampingProperty, value);
		}
	}

	public SpringEase()
	{
		EasingMode = EasingMode.EaseIn;
	}

	protected override double EaseInCore(double t)
	{
		if (t >= 1.0)
		{
			return 1.0;
		}
		double num = Math.Clamp(Damping, 0.1, 0.95);
		double num2 = 6.8 / num * Math.Sqrt(1.0 - num * num);
		return 1.0 - Math.Exp(-6.8 * t) * (Math.Cos(num2 * t) + 6.8 / num2 * Math.Sin(num2 * t));
	}

	protected override Freezable CreateInstanceCore()
	{
		return new SpringEase();
	}
}
