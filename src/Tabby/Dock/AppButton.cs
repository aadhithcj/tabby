using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class AppButton : Grid
{
	private static readonly Dictionary<ImageSource, Color> Hues = new Dictionary<ImageSource, Color>();

	private readonly AppEntry _entry;

	private readonly Metrics _m;

	private readonly AppsIsland _owner;

	private readonly Image _icon;

	private readonly Ellipse _halo;

	private readonly RadialGradientBrush _haloBrush;

	private readonly Border _indicator;

	private readonly SolidColorBrush _indicatorBrush = new SolidColorBrush(Color.FromArgb(150, byte.MaxValue, byte.MaxValue, byte.MaxValue));

	private readonly DropShadowEffect _glow = new DropShadowEffect
	{
		BlurRadius = 10.0,
		ShadowDepth = 0.0,
		Opacity = 0.0
	};

	private readonly Border _badge;

	private readonly TextBlock _badgeText;

	private string _badgeShown = "";

	private bool _fallback;

	private bool _down;

	private bool _doubleTap;

	private long _lastTapAt;

	private bool _active;

	private bool _hover;

	private bool _dragging;

	private bool _moved;

	private Point _pressAt;

	private readonly DispatcherTimer _hold = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(420L)
	};

	private bool? _litActive;

	private int _litCount = -1;

	private Color _litAccent;

	public bool Leaving { get; private set; }

	public AppEntry Entry => _entry;

	private bool Pinnable
	{
		get
		{
			if (_entry.Launch == null)
			{
				return _entry.Path != null;
			}
			return true;
		}
	}

	public AppButton(AppEntry entry, Metrics m, AppsIsland owner)
	{
		_entry = entry;
		_m = m;
		_owner = owner;
		Width = m.AppButton;
		Background = Brushes.Transparent;
		if (owner.Reach > 0.0)
		{
			Children.Add(new Rectangle
			{
				Fill = Brushes.Transparent,
				Margin = new Thickness(0.0, 0.0 - owner.ReachUp, 0.0, 0.0 - owner.Reach - 1.0)
			});
		}
		double width = m.AppButton + 4.0;
		double height = Math.Round(m.Island * 0.78);
		_haloBrush = new RadialGradientBrush
		{
			Center = new Point(0.5, 0.62),
			GradientOrigin = new Point(0.5, 0.62),
			RadiusX = 0.5,
			RadiusY = 0.5,
			GradientStops = 
			{
				new GradientStop(Color.FromArgb(120, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0),
				new GradientStop(Color.FromArgb(46, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.55),
				new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 1.0)
			}
		};
		_halo = new Ellipse
		{
			Width = width,
			Height = height,
			Fill = _haloBrush,
			Opacity = 0.0,
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(-4.0, 0.0, -4.0, -2.0)
		};
		Motion.Fx(_halo, 0.5, 0.85);
		Children.Add(_halo);
		double num = Math.Max(1.0, Math.Round(m.Island * 0.045));
		_icon = new Image
		{
			Width = m.Icon,
			Height = m.Icon,
			Opacity = 0.0,
			Margin = new Thickness(0.0, 0.0, 0.0, num * 2.0)
		};
		RenderOptions.SetBitmapScalingMode(_icon, BitmapScalingMode.HighQuality);
		Motion.Fx(_icon, 0.5, 0.62);
		Children.Add(_icon);
		_indicator = new Border
		{
			Height = 3.0,
			Width = 0.0,
			CornerRadius = new CornerRadius(1.5),
			Background = _indicatorBrush,
			VerticalAlignment = VerticalAlignment.Bottom,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 0.0, 1.0),
			IsHitTestVisible = false
		};
		Children.Add(_indicator);
		_badgeText = new TextBlock
		{
			FontSize = Math.Max(8.5, Math.Round(m.Icon * 0.34)),
			FontWeight = FontWeights.Bold,
			FontFamily = Ui.Body,
			Foreground = Brushes.White,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, -1.0, 0.0, 0.0)
		};
		_badge = new Border
		{
			Background = new SolidColorBrush(Color.FromRgb(229, 72, 77)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)),
			BorderThickness = new Thickness(1.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			IsHitTestVisible = false,
			Visibility = Visibility.Collapsed,
			Margin = new Thickness(0.0, Math.Max(0.0, (m.Island - 2.0 - m.Icon) / 2.0 - num - Math.Round(m.Icon * 0.2)), Math.Max(0.0, (m.AppButton - m.Icon) / 2.0 - Math.Round(m.Icon * 0.24)), 0.0),
			Child = _badgeText
		};
		Motion.Fx(_badge);
		Children.Add(_badge);
		LoadIcon();
		Access.Button(this, () =>
		{
			PreviewWindow.Instance.Dismiss();
			_owner.Click(_entry);
		});
		Access.Name(this, () =>
		{
			string name = _entry.Name;
			int count = _entry.Windows.Count;
			return name + count switch
			{
				0 => "", 
				1 => ", open", 
				_ => $", {count} windows", 
			};
		});
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			_hover = true;
			Halo(on: true);
			Lift(on: true);
			Indicate();
			PreviewWindow.Instance.Enter(this, () => ((string, IReadOnlyList<WindowInfo>))(_entry.Name, _entry.Windows), AppsIsland.Activate);
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			if (!_dragging && !IsMouseCaptured)
			{
				_hover = false;
				_down = false;
				_hold.Stop();
				Halo(on: false);
				Lift(on: false);
				Indicate();
				PreviewWindow.Instance.Leave();
			}
		};
		MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			long now = Environment.TickCount64;
			_doubleTap = _entry.Windows.Count > 1 && (e.ClickCount >= 2 || (_lastTapAt > 0 && now - _lastTapAt <= 450));
			_down = true;
			_moved = false;
			e.Handled = true;
			_pressAt = e.GetPosition(_owner);
			_owner.PressStarted(this);
			CaptureMouse();
			_hold.Start();
			ScaleTransform item = Motion.Fx(_icon).Scale;
			Motion.To(item, ScaleTransform.ScaleXProperty, 0.86, 110.0, Motion.Out);
			Motion.To(item, ScaleTransform.ScaleYProperty, 0.86, 110.0, Motion.Out);
			ScaleTransform item2 = Motion.Fx(_halo).Scale;
			Motion.To(item2, ScaleTransform.ScaleXProperty, 0.82, 140.0, Motion.Out);
			Motion.To(item2, ScaleTransform.ScaleYProperty, 0.82, 140.0, Motion.Out);
		};
		_hold.Tick += (object? _, EventArgs _) =>
		{
			_hold.Stop();
			if (_down && !_dragging)
			{
				BeginDrag();
			}
		};
		MouseMove += (object _, MouseEventArgs e) =>
		{
			if (_down)
			{
				Point position = e.GetPosition(_owner);
				bool flag = Math.Abs(position.X - _pressAt.X) > 5.0 || Math.Abs(position.Y - _pressAt.Y) > 5.0;
				if (flag)
				{
					_moved = true;
				}
				if (!_dragging & flag)
				{
					BeginDrag();
				}
				if (_dragging)
				{
					_owner.DragTo(this, position.X - _pressAt.X);
				}
			}
		};
		LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			if (_dragging)
			{
				EndDrag();
			}
			else if (_down)
			{
				_down = false;
				_hold.Stop();
				Settle();
			}
			_owner.PressEnded(this);
		};
		MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			_hold.Stop();
			bool flag = Inside(e);
			if (_dragging)
			{
				bool num2 = !_moved & flag;
				EndDrag();
				_owner.PressEnded(this);
				_lastTapAt = 0;
				_doubleTap = false;
				if (num2)
				{
					PreviewWindow.Instance.Dismiss();
					_owner.Click(_entry);
				}
			}
			else if (_down)
			{
				_down = false;
				ReleaseMouseCapture();
				_owner.PressEnded(this);
				Lift(flag, bounce: true);
				Halo(flag);
				if (!flag)
				{
					_lastTapAt = 0;
					_doubleTap = false;
					Settle();
				}
				else
				{
					PreviewWindow.Instance.Dismiss();
					if (_doubleTap && _entry.Windows.Count > 1)
					{
						_lastTapAt = 0;
						_doubleTap = false;
						_owner.MinimizeAll(_entry);
					}
					else
					{
						_lastTapAt = Environment.TickCount64;
						_doubleTap = false;
						_owner.Click(_entry);
					}
				}
			}
		};
		MouseDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ChangedButton == MouseButton.Middle)
			{
				e.Handled = true;
				_owner.Launch(_entry);
			}
		};
		MouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			e.Handled = true;
			_owner.Cycle(_entry, (e.Delta < 0) ? 1 : (-1));
		};
		MouseRightButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			double y = e.GetPosition(this).Y;
			if (!(y > ActualHeight) && !(y < 0.0))
			{
				e.Handled = true;
				PreviewWindow.Instance.Dismiss();
				_owner.ShowMenu(_entry, this, _icon.Source);
			}
		};
		AllowDrop = true;
		DragEnter += (object _, DragEventArgs e) =>
		{
			if (Files(e) != null)
			{
				Lift(on: true);
				Halo(on: true);
			}
		};
		DragLeave += (object _, DragEventArgs _) =>
		{
			Lift(on: false);
			Halo(on: false);
		};
		DragOver += (object _, DragEventArgs e) =>
		{
			e.Effects = ((Files(e) != null && Pinnable) ? DragDropEffects.Link : DragDropEffects.None);
			e.Handled = true;
		};
		Drop += (object _, DragEventArgs e) =>
		{
			Lift(on: false, bounce: true);
			Halo(on: false);
			string[] array = Files(e);
			if (array != null && Pinnable)
			{
				e.Handled = true;
				if ((e.KeyStates & DragDropKeyStates.ShiftKey) != 0)
				{
					_owner.PinFiles(_entry, array);
					_owner.ShowMenu(_entry, this, _icon.Source);
				}
				else
				{
					_owner.OpenFiles(_entry, array);
				}
			}
		};
	}

	private bool Inside(MouseEventArgs e)
	{
		Point position = e.GetPosition(this);
		if (position.X >= 0.0 && position.X < ActualWidth && position.Y >= 0.0 - _owner.ReachUp - 1.0)
		{
			return position.Y <= ActualHeight + _owner.Reach + 1.0;
		}
		return false;
	}

	private void Settle()
	{
		_hover = IsMouseOver;
		Lift(_hover);
		Halo(_hover);
		Indicate();
		if (!_hover)
		{
			PreviewWindow.Instance.Leave();
		}
	}

	private static string[]? Files(DragEventArgs e)
	{
		if (!e.Data.GetDataPresent(DataFormats.FileDrop) || !(e.Data.GetData(DataFormats.FileDrop) is string[] array) || array.Length <= 0)
		{
			return null;
		}
		return array;
	}

	protected override Size MeasureOverride(Size constraint)
	{
		return new Size(base.MeasureOverride(constraint).Width, 0.0);
	}

	private void BeginDrag()
	{
		_hold.Stop();
		_dragging = true;
		PreviewWindow.Instance.Dismiss();
		CaptureMouse();
		Panel.SetZIndex(this, 10);
		_owner.BeginDrag(this);
		var (target, target2) = Motion.Fx(_icon);
		Motion.To(target, ScaleTransform.ScaleXProperty, 1.2, 460.0, Motion.Bouncy);
		Motion.To(target, ScaleTransform.ScaleYProperty, 1.2, 460.0, Motion.Bouncy);
		Motion.To(target2, TranslateTransform.YProperty, -4.0, 460.0, Motion.Spring);
		Halo(on: true);
	}

	private void EndDrag()
	{
		if (_dragging)
		{
			_dragging = false;
			_down = false;
			ReleaseMouseCapture();
			Panel.SetZIndex(this, 0);
			_owner.DropDragged(this);
			_hover = IsMouseOver;
			Lift(_hover, bounce: true);
			Halo(_hover);
			Indicate();
		}
	}

	private void Halo(bool on)
	{
		ScaleTransform item = Motion.Fx(_halo).Scale;
		Motion.To(_halo, UIElement.OpacityProperty, on ? 1 : 0, on ? 180 : 260, Motion.Out);
		Motion.To(item, ScaleTransform.ScaleXProperty, on ? 1.0 : 0.6, on ? 520 : 300, on ? Motion.Spring : Motion.Out);
		Motion.To(item, ScaleTransform.ScaleYProperty, on ? 1.0 : 0.6, on ? 520 : 300, on ? Motion.Spring : Motion.Out);
	}

	private void Lift(bool on, bool bounce = false)
	{
		(ScaleTransform Scale, TranslateTransform Move) tuple = Motion.Fx(_icon);
		ScaleTransform item = tuple.Scale;
		TranslateTransform item2 = tuple.Move;
		double to = (on ? 1.1 : 1.0);
		IEasingFunction ease = (bounce ? Motion.Bouncy : Motion.Spring);
		Motion.To(item, ScaleTransform.ScaleXProperty, to, 520.0, ease);
		Motion.To(item, ScaleTransform.ScaleYProperty, to, 520.0, ease);
		Motion.To(item2, TranslateTransform.YProperty, on ? (-2) : 0, 520.0, Motion.Spring);
	}

	private async void LoadIcon()
	{
		ImageSource imageSource = await IconCache.Get(_entry.Path ?? _entry.Launch, _entry.FirstWindow);
		if (imageSource == null && _entry.FirstWindow != 0)
		{
			imageSource = await IconCache.Get(null, _entry.FirstWindow);
		}
		if (imageSource == null)
		{
			if (_icon.Source == null && !_fallback)
			{
				_fallback = true;
				Children.Insert(Children.IndexOf(_icon) + 1, Ui.Icon("\ue71d", _m.Icon * 0.7, "TextDim"));
			}
			return;
		}
		if (_fallback)
		{
			_fallback = false;
			Children.RemoveAt(Children.IndexOf(_icon) + 1);
		}
		_icon.Source = imageSource;
		TintHalo(HueOf(imageSource));
		Motion.Fade(_icon, 1.0);
	}

	private void TintHalo(Color c)
	{
		_haloBrush.GradientStops[0].Color = Color.FromArgb(150, c.R, c.G, c.B);
		_haloBrush.GradientStops[1].Color = Color.FromArgb(58, c.R, c.G, c.B);
		_haloBrush.GradientStops[2].Color = Color.FromArgb(0, c.R, c.G, c.B);
	}

	private static Color HueOf(ImageSource image)
	{
		if (Hues.TryGetValue(image, out var value))
		{
			return value;
		}
		Color color = Colors.White;
		try
		{
			if (image is BitmapSource source)
			{
				FormatConvertedBitmap formatConvertedBitmap = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0.0);
				int pixelWidth = formatConvertedBitmap.PixelWidth;
				int pixelHeight = formatConvertedBitmap.PixelHeight;
				byte[] array = new byte[pixelWidth * pixelHeight * 4];
				formatConvertedBitmap.CopyPixels(array, pixelWidth * 4, 0);
				double num = 0.0;
				double num2 = 0.0;
				double num3 = 0.0;
				double num4 = 0.0;
				for (int i = 0; i < array.Length; i += 16)
				{
					double num5 = (double)(int)array[i + 3] / 255.0;
					if (!(num5 < 0.5))
					{
						double num6 = (int)array[i];
						double num7 = (int)array[i + 1];
						double num8 = (int)array[i + 2];
						double num9 = Math.Max(num8, Math.Max(num7, num6));
						double num10 = Math.Min(num8, Math.Min(num7, num6));
						double num11 = num5 * (0.15 + (num9 - num10) / 255.0);
						num += num8 * num11;
						num2 += num7 * num11;
						num3 += num6 * num11;
						num4 += num11;
					}
				}
				if (num4 > 0.0)
				{
					double num12 = num / num4;
					double num13 = num2 / num4;
					double num14 = num3 / num4;
					double num15 = (num12 + num13 + num14) / 3.0;
					num12 = num15 + (num12 - num15) * 1.4;
					num13 = num15 + (num13 - num15) * 1.4;
					num14 = num15 + (num14 - num15) * 1.4;
					double num16 = 210.0 / Math.Max(1.0, Math.Max(num12, Math.Max(num13, num14)));
					color = Color.FromRgb((byte)Math.Clamp(num12 * num16, 0.0, 255.0), (byte)Math.Clamp(num13 * num16, 0.0, 255.0), (byte)Math.Clamp(num14 * num16, 0.0, 255.0));
				}
			}
		}
		catch (Exception)
		{
		}
		return Hues[image] = color;
	}

	private void Indicate()
	{
		int count = _entry.Windows.Count;
		double to;
		if (count != 0)
		{
			to = (_active ? (_m.Icon * 0.62) : ((double)((count <= 1) ? (_hover ? 9 : 5) : (_hover ? 14 : 10))));
		}
		else
		{
			to = 0.0;
		}
		Motion.To(_indicator, FrameworkElement.WidthProperty, to, 480.0, Motion.Spring);
	}

	public void Refresh(bool active)
	{
		int count = _entry.Windows.Count;
		_active = active;
		Color color = (Color)Application.Current.Resources["AccentColor"];
		if (_litActive != active || _litCount != count || _litAccent != color)
		{
			_litActive = active;
			_litCount = count;
			_litAccent = color;
			Indicate();
			Motion.Color(_indicatorBrush, active ? color : Color.FromArgb((byte)((count != 0) ? 170 : 0), byte.MaxValue, byte.MaxValue, byte.MaxValue), 260.0);
			_glow.Color = color;
			if (active)
			{
				_indicator.Effect = _glow;
			}
			Motion.To(_glow, DropShadowEffect.OpacityProperty, active ? 0.9 : 0.0, 260.0, null, active ? null : ((Action)(() =>
			{
				if (_glow.Opacity < 0.01)
				{
					_indicator.Effect = null;
				}
			})));
		}
		ToolTipService.SetIsEnabled(this, value: false);
		if (_icon.Source == null && count > 0)
		{
			LoadIcon();
		}
		Badge();
	}

	private void Badge()
	{
		(int Count, bool Flashing) tuple = Attention.For(_entry.Windows);
		int item = tuple.Count;
		bool item2 = tuple.Flashing;
		string text;
		if (item <= 0)
		{
			text = (item2 ? "•" : "");
		}
		else
		{
			text = ((item > 99) ? "99+" : item.ToString());
		}
		if (text == _badgeShown)
		{
			return;
		}
		bool flag = _badgeShown.Length == 0;
		_badgeShown = text;
		if (text.Length == 0)
		{
			Motion.Scale(_badge, 0.3, 160.0, Motion.Out);
			Motion.Fade(_badge, 0.0, 140.0, () =>
			{
				if (_badgeShown.Length == 0)
				{
					_badge.Visibility = Visibility.Collapsed;
				}
			});
			return;
		}
		bool flag2 = text == "•";
		double num = (flag2 ? Math.Round(_m.Icon * 0.32) : Math.Round(_m.Icon * 0.5));
		_badgeText.Text = (flag2 ? "" : text);
		_badge.Height = num;
		_badge.MinWidth = num;
		_badge.Padding = new Thickness((!flag2) ? 3 : 0, 0.0, (!flag2) ? 3 : 0, 0.0);
		_badge.CornerRadius = new CornerRadius(num / 2.0);
		_badge.Visibility = Visibility.Visible;
		if (flag)
		{
			Motion.Scale(_badge, 0.3, 1.0);
		}
		Motion.Fade(_badge, 1.0, 120.0);
		Motion.Scale(_badge, 1.0, 520.0, Motion.Bouncy);
	}

	public void Hop()
	{
		Motion.Hop(_icon, _m.Icon * 0.28);
	}

	public void AnimateIn()
	{
		Motion.To(this, FrameworkElement.WidthProperty, _m.AppButton, 520.0, Motion.Calm, null, 0.0);
		Motion.To(_icon, UIElement.OpacityProperty, 1.0, 200.0, Motion.Out, null, 0.0);
		ScaleTransform item = Motion.Fx(_icon).Scale;
		Motion.To(item, ScaleTransform.ScaleXProperty, 1.0, 620.0, Motion.Bouncy, null, 0.4);
		Motion.To(item, ScaleTransform.ScaleYProperty, 1.0, 620.0, Motion.Bouncy, null, 0.4);
	}

	public void AnimateOut(Action done)
	{
		Leaving = true;
		IsHitTestVisible = false;
		Motion.Scale(_icon, 0.4, 220.0, Motion.Out);
		Motion.Fade(_icon, 0.0, 180.0);
		Motion.Fade(_indicator, 0.0, 120.0);
		Motion.Fade(_halo, 0.0, 120.0);
		Motion.To(this, FrameworkElement.WidthProperty, 0.0, 320.0, Motion.Smooth, done);
	}
}
