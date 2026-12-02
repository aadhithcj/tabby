using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;

namespace Tabby.Dock;

public sealed class RingButton : Grid
{
	public static readonly DependencyProperty HoldProperty = DependencyProperty.Register("Hold", typeof(double), typeof(RingButton), new PropertyMetadata(0.0, (DependencyObject d, DependencyPropertyChangedEventArgs e) =>
	{
		((RingButton)d).DrawHold((double)e.NewValue);
	}));

	private Color _hue;

	private readonly double _size;

	private readonly double _hitWidth;

	private readonly SolidColorBrush _fill = new SolidColorBrush(Colors.Transparent);

	private readonly SolidColorBrush _stroke = new SolidColorBrush(Color.FromArgb(40, byte.MaxValue, byte.MaxValue, byte.MaxValue));

	private readonly SolidColorBrush _glyphBrush = new SolidColorBrush(Colors.White);

	private readonly SolidColorBrush _holdBrush;

	private readonly Ellipse _ring;

	private readonly Ellipse _pulse;

	private readonly Path _arc;

	private readonly Path _holdArc;

	private readonly Glyph _glyph;

	private readonly Grid _face;

	public ToggleDef Def { get; }

	public bool On { get; private set; }

	public bool Leaving { get; private set; }

	public double Hold
	{
		get
		{
			return (double)GetValue(HoldProperty);
		}
		set
		{
			SetValue(HoldProperty, value);
		}
	}

	public RingButton(ToggleDef def, double size, Color hue, double hitWidth, double hitHeight)
	{
		Def = def;
		_size = size;
		_hitWidth = hitWidth;
		_hue = hue;
		Width = hitWidth;
		Height = hitHeight;
		Background = Brushes.Transparent;
		ToolTip = def.Name;
		_face = new Grid
		{
			Width = size,
			Height = size,
			IsHitTestVisible = false
		};
		Motion.Fx(_face);
		Children.Add(_face);
		_pulse = new Ellipse
		{
			Stroke = new SolidColorBrush(_hue),
			StrokeThickness = 1.5,
			Opacity = 0.0,
			IsHitTestVisible = false
		};
		Motion.Fx(_pulse);
		_face.Children.Add(_pulse);
		_face.Children.Add(new Ellipse
		{
			Fill = _fill
		});
		_ring = new Ellipse
		{
			Stroke = _stroke,
			StrokeThickness = Ui.Stroke(1.6)
		};
		_face.Children.Add(_ring);
		_arc = new Path
		{
			Stroke = new SolidColorBrush(_hue),
			StrokeThickness = Ui.Stroke(2.4),
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round,
			IsHitTestVisible = false
		};
		_face.Children.Add(_arc);
		_holdBrush = new SolidColorBrush(Colors.White);
		_holdArc = new Path
		{
			Stroke = _holdBrush,
			StrokeThickness = Ui.Stroke(2.6),
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round,
			IsHitTestVisible = false
		};
		_face.Children.Add(_holdArc);
		_glyph = new Glyph
		{
			Text = def.Glyph,
			Size = Ui.Px(size * 0.46),
			Fill = _glyphBrush
		};
		_face.Children.Add(_glyph);
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			if (Def.IsAction || Def.Id == "volume")
			{
				Motion.Color(_stroke, WithA(_hue, 0.8), 160.0);
			}
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			if (Def.IsAction)
			{
				SetAction();
			}
			else if (Def.Id == "volume")
			{
				Motion.Color(_stroke, Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue));
			}
		};
	}

	private static Color WithA(Color c, double a)
	{
		return ThemeManager.WithAlpha(c, a);
	}

	private static Color Light(Color c)
	{
		return ThemeManager.Lighten(c, 0.35);
	}

	public void SetOn(bool on, bool pulse = false)
	{
		bool flag = on != On;
		On = on;
		Motion.Color(_fill, on ? WithA(_hue, 0.2) : Color.FromArgb(8, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		Motion.Color(_stroke, on ? WithA(_hue, 0.95) : Color.FromArgb(38, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		Motion.Color(_glyphBrush, on ? Light(_hue) : Color.FromArgb(150, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		if (pulse & flag & on)
		{
			Pulse();
		}
	}

	public void SetStandby(bool on = true)
	{
		On = on;
		Motion.Color(_fill, Color.FromArgb(10, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		Motion.Color(_stroke, WithA(_hue, 0.42));
		Motion.Color(_glyphBrush, Color.FromArgb(190, byte.MaxValue, byte.MaxValue, byte.MaxValue));
	}

	public void SetAction()
	{
		Motion.Color(_fill, Color.FromArgb(12, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		Motion.Color(_stroke, Color.FromArgb(40, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		Motion.Color(_glyphBrush, Color.FromArgb(235, byte.MaxValue, byte.MaxValue, byte.MaxValue));
	}

	public void SetGlyph(string glyph)
	{
		_glyph.Text = glyph;
	}

	public void SetHue(Color hue)
	{
		_hue = hue;
		_pulse.Stroke = new SolidColorBrush(hue);
		_arc.Stroke = new SolidColorBrush(hue);
	}

	public void SetLevel(double fraction, bool muted)
	{
		_arc.Data = ((fraction <= 0.001) ? null : Ui.Arc(_size, Ui.Stroke(1.6), fraction));
		Motion.Color(_fill, muted ? Color.FromArgb(8, byte.MaxValue, byte.MaxValue, byte.MaxValue) : WithA(_hue, 0.14));
		if (!IsMouseOver)
		{
			Motion.Color(_stroke, Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		}
		Motion.Color(_glyphBrush, muted ? Color.FromArgb(150, byte.MaxValue, byte.MaxValue, byte.MaxValue) : Light(_hue));
	}

	private void DrawHold(double v)
	{
		_holdArc.Data = ((v <= 0.001) ? null : Ui.Arc(_size, Ui.Stroke(2.6), v));
	}

	public void ShowHold(int ms)
	{
		_holdBrush.Color = (On ? Color.FromArgb(235, byte.MaxValue, byte.MaxValue, byte.MaxValue) : Light(_hue));
		_holdArc.Opacity = 1.0;
		DoubleAnimation animation = new DoubleAnimation(0.0, 1.0, TimeSpan.FromMilliseconds(ms - 120))
		{
			BeginTime = TimeSpan.FromMilliseconds(120L)
		};
		BeginAnimation(HoldProperty, animation);
	}

	public void HideHold(bool done = false)
	{
		if (done)
		{
			Motion.To(_holdArc, UIElement.OpacityProperty, 0.0, 260.0, Motion.Out, () =>
			{
				BeginAnimation(HoldProperty, null);
				Hold = 0.0;
				_holdArc.Opacity = 1.0;
			});
		}
		else
		{
			Motion.To(this, HoldProperty, 0.0, 160.0, Motion.Out);
		}
	}

	public void Pulse()
	{
		if (Motion.On)
		{
			ScaleTransform item = Motion.Fx(_pulse).Scale;
			Motion.To(item, ScaleTransform.ScaleXProperty, 1.55, 560.0, Motion.Out, null, 1.0);
			Motion.To(item, ScaleTransform.ScaleYProperty, 1.55, 560.0, Motion.Out, null, 1.0);
			Motion.To(_pulse, UIElement.OpacityProperty, 0.0, 560.0, Motion.Out, null, 0.9);
		}
	}

	public void Enter()
	{
		Width = 0.0;
		Motion.To(this, FrameworkElement.WidthProperty, _hitWidth, 460.0, Motion.Calm);
		ScaleTransform item = Motion.Fx(_face).Scale;
		_face.Opacity = 0.0;
		Motion.To(item, ScaleTransform.ScaleXProperty, 1.0, 620.0, Motion.Bouncy, null, 0.3);
		Motion.To(item, ScaleTransform.ScaleYProperty, 1.0, 620.0, Motion.Bouncy, null, 0.3);
		Motion.To(_face, UIElement.OpacityProperty, 1.0, 200.0, Motion.Out);
	}

	public void Leave(Action done)
	{
		Leaving = true;
		IsHitTestVisible = false;
		ScaleTransform item = Motion.Fx(_face).Scale;
		Motion.To(item, ScaleTransform.ScaleXProperty, 0.3, 220.0, Motion.Out);
		Motion.To(item, ScaleTransform.ScaleYProperty, 0.3, 220.0, Motion.Out);
		Motion.To(_face, UIElement.OpacityProperty, 0.0, 180.0, Motion.Out);
		Motion.To(this, FrameworkElement.WidthProperty, 0.0, 340.0, Motion.Smooth, done);
	}
}
