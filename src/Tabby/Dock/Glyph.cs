using System;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class Glyph : FrameworkElement
{
	public static readonly DependencyProperty TextProperty = DependencyProperty.Register("Text", typeof(string), typeof(Glyph), new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, Reset));

	public static readonly DependencyProperty SizeProperty = DependencyProperty.Register("Size", typeof(double), typeof(Glyph), new FrameworkPropertyMetadata(12.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender, Reset));

	public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(Glyph), new FrameworkPropertyMetadata(Brushes.White, FrameworkPropertyMetadataOptions.AffectsRender));

	private static readonly Typeface Face = new Typeface(Ui.Icons, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

	private Geometry? _shape;

	private Size _box;

	public string Text
	{
		get
		{
			return (string)GetValue(TextProperty);
		}
		set
		{
			SetValue(TextProperty, value);
		}
	}

	public double Size
	{
		get
		{
			return (double)GetValue(SizeProperty);
		}
		set
		{
			SetValue(SizeProperty, value);
		}
	}

	public Brush Fill
	{
		get
		{
			return (Brush)GetValue(FillProperty);
		}
		set
		{
			SetValue(FillProperty, value);
		}
	}

	public Glyph()
	{
		IsHitTestVisible = false;
		HorizontalAlignment = HorizontalAlignment.Center;
		VerticalAlignment = VerticalAlignment.Center;
	}

	private static void Reset(DependencyObject d, DependencyPropertyChangedEventArgs e)
	{
		((Glyph)d)._shape = null;
	}

	private void Build()
	{
		if (_shape == null)
		{
			FormattedText formattedText = new FormattedText(Text ?? "", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Math.Max(1.0, Size), Brushes.White, VisualTreeHelper.GetDpi(this).PixelsPerDip);
			_box = new Size(formattedText.WidthIncludingTrailingWhitespace, formattedText.Height);
			_shape = formattedText.BuildGeometry(new Point(0.0, 0.0));
			double num = Ui.GlyphGrow * Size;
			if (num < 0.0)
			{
				_shape = Geometry.Combine(_shape, _shape.GetWidenedPathGeometry(new Pen(Brushes.Black, 0.0 - num)
				{
					LineJoin = PenLineJoin.Round
				}), GeometryCombineMode.Exclude, null);
			}
			_shape.Freeze();
		}
	}

	protected override Size MeasureOverride(Size available)
	{
		Build();
		return _box;
	}

	protected override void OnRender(DrawingContext dc)
	{
		Build();
		if (_shape != null && !_shape.IsEmpty())
		{
			Brush fill = Fill;
			double num = Ui.GlyphGrow * Size;
			Pen pen = ((num > 0.0) ? new Pen(fill, num)
			{
				LineJoin = PenLineJoin.Round
			} : null);
			dc.DrawGeometry(fill, pen, _shape);
		}
	}
}
