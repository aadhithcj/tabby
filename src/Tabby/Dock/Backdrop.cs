using System.Windows;
using System.Windows.Controls;

namespace Tabby.Dock;

public sealed class Backdrop : Grid
{
	protected override Size MeasureOverride(Size constraint)
	{
		return new Size(0.0, 0.0);
	}

	protected override Size ArrangeOverride(Size size)
	{
		foreach (UIElement internalChild in InternalChildren)
		{
			internalChild.Measure(size);
			internalChild.Arrange(new Rect(size));
		}
		return size;
	}
}
