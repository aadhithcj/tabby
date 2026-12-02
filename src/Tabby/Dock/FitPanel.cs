using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace Tabby.Dock;

internal sealed class FitPanel : Decorator
{
	public double ContentWidth { get; private set; }

	public event Action? ContentWidthChanged;

	protected override Size MeasureOverride(Size available)
	{
		if (Child == null)
		{
			return default;
		}
		Child.Measure(new Size(double.PositiveInfinity, available.Height));
		double width = Child.DesiredSize.Width;
		if (Math.Abs(width - ContentWidth) > 0.25)
		{
			ContentWidth = width;
			Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)(() =>
			{
				ContentWidthChanged?.Invoke();
			}));
		}
		return new Size(double.IsInfinity(available.Width) ? width : Math.Min(width, available.Width), Child.DesiredSize.Height);
	}

	protected override Size ArrangeOverride(Size final)
	{
		if (Child == null)
		{
			return final;
		}
		double width = Child.DesiredSize.Width;
		Child.Arrange(new Rect(Math.Round((final.Width - width) / 2.0), 0.0, width, final.Height));
		return final;
	}
}
