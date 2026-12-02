using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class MediaPanel : Flyout
{
	private sealed class Marquee : Border
	{
		private const double Gap = 44.0;

		private const double Speed = 30.0;

		private readonly TextBlock _a;

		private readonly TextBlock _b;

		private readonly StackPanel _row = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};

		private readonly TranslateTransform _move = new TranslateTransform();

		private readonly Canvas _canvas = new Canvas
		{
			ClipToBounds = true
		};

		private bool _live;

		private bool _sliding;

		public string Text
		{
			get
			{
				return _a.Text;
			}
			set
			{
				if (!(_a.Text == value))
				{
					TextBlock a = _a;
					string text = (_b.Text = value);
					a.Text = text;
					Update();
				}
			}
		}

		public bool Live
		{
			get
			{
				return _live;
			}
			set
			{
				_live = value;
				Update();
			}
		}

		public Marquee(double size, Brush brush, bool bold)
		{
			_a = Ui.Label("", size, "Text", bold);
			_b = Ui.Label("", size, "Text", bold);
			_a.Foreground = (_b.Foreground = brush);
			_b.Margin = new Thickness(44.0, 0.0, 0.0, 0.0);
			_row.Children.Add(_a);
			_row.Children.Add(_b);
			_row.RenderTransform = _move;
			_canvas.Children.Add(_row);
			Child = _canvas;
			SizeChanged += (object _, SizeChangedEventArgs _) =>
			{
				Update();
			};
		}

		private void Update()
		{
			_a.MaxWidth = double.PositiveInfinity;
			_a.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
			double width = _a.DesiredSize.Width;
			double actualWidth = ActualWidth;
			_canvas.Height = _a.DesiredSize.Height;
			bool flag = (_sliding = _live && Motion.On && actualWidth > 0.0 && width > actualWidth + 1.0);
			_b.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
			_a.MaxWidth = ((flag || actualWidth <= 0.0) ? double.PositiveInfinity : actualWidth);
			_a.TextTrimming = TextTrimming.CharacterEllipsis;
			if (!flag)
			{
				_move.BeginAnimation(TranslateTransform.XProperty, null);
				_move.X = 0.0;
				OpacityMask = null;
				return;
			}
			double num = width + 44.0;
			double num2 = num / 30.0;
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames
			{
				RepeatBehavior = RepeatBehavior.Forever
			};
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.Zero)));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new DiscreteDoubleKeyFrame(0.0, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.2))));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(new LinearDoubleKeyFrame(0.0 - num, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2.2 + num2))));
			_move.BeginAnimation(TranslateTransform.XProperty, doubleAnimationUsingKeyFrames);
			double num3 = Math.Min(0.12, 16.0 / Math.Max(1.0, actualWidth));
			OpacityMask = new LinearGradientBrush(new GradientStopCollection
			{
				new GradientStop(Colors.Transparent, 0.0),
				new GradientStop(Colors.Black, num3),
				new GradientStop(Colors.Black, 1.0 - num3),
				new GradientStop(Colors.Transparent, 1.0)
			}, new Point(0.0, 0.0), new Point(1.0, 0.0));
		}
	}

	private sealed class SeekBar : FrameworkElement
	{
		private const double Thick = 5.0;

		private const double Knob = 7.5;

		private const double Hill = 13.0;

		private double _fraction;

		private double _t;

		private double _amp;

		private bool _playing;

		private bool _live;

		private bool _hooked;

		private TimeSpan _last;

		private Color _color = Colors.White;

		public bool Dragging { get; private set; }

		public TimeSpan Duration { get; set; }

		public Color Color
		{
			get
			{
				return _color;
			}
			set
			{
				if (!(_color == value))
				{
					_color = value;
					InvalidateVisual();
				}
			}
		}

		public double Fraction
		{
			get
			{
				return _fraction;
			}
			set
			{
				if (!Dragging)
				{
					_fraction = value;
					if (!_hooked)
					{
						InvalidateVisual();
					}
				}
			}
		}

		public bool Playing
		{
			get
			{
				return _playing;
			}
			set
			{
				_playing = value;
				Hook();
			}
		}

		public bool Live
		{
			get
			{
				return _live;
			}
			set
			{
				_live = value;
				Hook();
			}
		}

		public event Action<double>? Seek;

		public event Action? Moved;

		public SeekBar()
		{
			Cursor = Cursors.Hand;
		}

		private void Hook()
		{
			if (!Motion.On)
			{
				_amp = (_playing ? 1 : 0);
			}
			bool flag = _live && Motion.On && (_playing || _amp > 0.01);
			if (flag == _hooked)
			{
				InvalidateVisual();
				return;
			}
			_hooked = flag;
			_last = TimeSpan.Zero;
			if (flag)
			{
				CompositionTarget.Rendering += Frame;
			}
			else
			{
				CompositionTarget.Rendering -= Frame;
			}
			InvalidateVisual();
		}

		private void Frame(object? sender, EventArgs e)
		{
			TimeSpan renderingTime = ((RenderingEventArgs)e).RenderingTime;
			if (!(renderingTime == _last))
			{
				double num = ((_last == TimeSpan.Zero) ? 0.016 : Math.Min(0.1, (renderingTime - _last).TotalSeconds));
				_last = renderingTime;
				_t += num;
				_amp += ((double)(_playing ? 1 : 0) - _amp) * Math.Min(1.0, num * 3.2);
				if (_playing && !Dragging && Duration.TotalSeconds > 0.0)
				{
					_fraction = Math.Min(1.0, _fraction + num / Duration.TotalSeconds);
				}
				if (!_playing && _amp < 0.01)
				{
					_amp = 0.0;
					Hook();
				}
				else
				{
					InvalidateVisual();
				}
			}
		}

		private static double Smooth(double x)
		{
			x = Math.Clamp(x, 0.0, 1.0);
			return x * x * (3.0 - 2.0 * x);
		}

		protected override void OnRender(DrawingContext dc)
		{
			double actualWidth = ActualWidth;
			double actualHeight = ActualHeight;
			if (actualWidth <= 15.0)
			{
				return;
			}
			dc.DrawRectangle(Brushes.Transparent, null, new Rect(0.0, 0.0, actualWidth, actualHeight));
			double num = actualHeight - 7.5 - 1.5;
			double num2 = num - 2.5;
			double num3 = 0.0;
			double num4 = actualWidth;
			double num5 = Math.Round(7.5 + (actualWidth - 15.0) * Math.Clamp(_fraction, 0.0, 1.0), 1);
			if (_amp > 0.01 && num5 - num3 > 24.0)
			{
				for (int i = 0; i < 2; i++)
				{
					double num6 = ((i == 0) ? 120 : 84);
					double num7 = ((i == 0) ? 52 : 66);
					double num8 = ((i == 0) ? 0.55 : (-0.4));
					double num9 = ((i == 0) ? (-0.9) : 0.75);
					double num10 = 13.0 * ((i == 0) ? 1.0 : 0.75) * _amp;
					StreamGeometry streamGeometry = new StreamGeometry();
					using (StreamGeometryContext streamGeometryContext = streamGeometry.Open())
					{
						streamGeometryContext.BeginFigure(new Point(num3, num2 + 1.0), isFilled: true, isClosed: true);
						for (double num11 = num3; num11 <= num5; num11 += 2.0)
						{
							double num12 = Smooth((num11 - num3) / 46.0) * Smooth((num5 - num11) / 30.0);
							double value = 0.5 + 0.32 * Math.Sin(Math.PI * 2.0 * (num11 / num6 - _t * num8 * 0.35)) + 0.18 * Math.Sin(Math.PI * 2.0 * (num11 / num7 - _t * num9 * 0.35) + (double)i * 1.7);
							streamGeometryContext.LineTo(new Point(num11, num2 + 1.0 - num10 * num12 * Math.Clamp(value, 0.0, 1.0)), isStroked: true, isSmoothJoin: true);
						}
						streamGeometryContext.LineTo(new Point(num5, num2 + 1.0), isStroked: true, isSmoothJoin: true);
					}
					streamGeometry.Freeze();
					dc.DrawGeometry(new SolidColorBrush(Color.FromArgb((byte)((i == 0) ? 86u : 64u), byte.MaxValue, byte.MaxValue, byte.MaxValue)), null, streamGeometry);
				}
			}
			SolidColorBrush brush = new SolidColorBrush(Color.FromArgb(78, _color.R, _color.G, _color.B));
			dc.DrawRoundedRectangle(brush, null, new Rect(num3, num2, num4 - num3, 5.0), 2.5, 2.5);
			dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(235, _color.R, _color.G, _color.B)), null, new Rect(num3, num2, Math.Max(5.0, num5 - num3), 5.0), 2.5, 2.5);
			Color color = Color.FromRgb((byte)((double)(int)_color.R + (double)(255 - _color.R) * 0.55), (byte)((double)(int)_color.G + (double)(255 - _color.G) * 0.55), (byte)((double)(int)_color.B + (double)(255 - _color.B) * 0.55));
			double num13 = (Dragging ? 9.0 : 7.5);
			dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(55, 0, 0, 0)), null, new Point(num5, num + 1.0), num13 + 1.0, num13 + 1.0);
			dc.DrawEllipse(new SolidColorBrush(color), null, new Point(num5, num), num13, num13);
		}

		private double At(MouseEventArgs e)
		{
			return Math.Clamp((e.GetPosition(this).X - 7.5) / Math.Max(1.0, ActualWidth - 15.0), 0.0, 1.0);
		}

		protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
		{
			e.Handled = true;
			Dragging = true;
			CaptureMouse();
			_fraction = At(e);
			Moved?.Invoke();
			InvalidateVisual();
		}

		protected override void OnMouseMove(MouseEventArgs e)
		{
			if (Dragging)
			{
				_fraction = At(e);
				Moved?.Invoke();
				InvalidateVisual();
			}
		}

		protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
		{
			if (Dragging)
			{
				e.Handled = true;
				Finish();
			}
		}

		protected override void OnLostMouseCapture(MouseEventArgs e)
		{
			if (Dragging)
			{
				Finish();
			}
		}

		private void Finish()
		{
			Dragging = false;
			if (IsMouseCaptured)
			{
				ReleaseMouseCapture();
			}
			Seek?.Invoke(_fraction);
			InvalidateVisual();
		}
	}

	private static readonly Brush White = Brushes.White;

	private static readonly Brush Faint = new SolidColorBrush(Color.FromArgb(165, byte.MaxValue, byte.MaxValue, byte.MaxValue));

	private readonly Grid _backdrop = new Grid
	{
		IsHitTestVisible = false
	};

	private readonly Marquee _title;

	private readonly Marquee _artist;

	private readonly Image _artImage = new Image
	{
		Stretch = Stretch.UniformToFill
	};

	private readonly Border _artBox;

	private Color? _accentFor;

	private readonly TextBlock _device;

	private readonly TextBlock _at;

	private readonly TextBlock _length;

	private readonly Image _appIcon = new Image
	{
		Width = 16.0,
		Height = 16.0,
		Margin = new Thickness(0.0, 0.0, 9.0, 0.0),
		VerticalAlignment = VerticalAlignment.Center
	};

	private readonly SeekBar _seek;

	private readonly FrameworkElement _bar;

	private readonly StackPanel _controls = new StackPanel
	{
		Orientation = Orientation.Horizontal,
		HorizontalAlignment = HorizontalAlignment.Center,
		Margin = new Thickness(0.0, -2.0, 0.0, 0.0)
	};

	private readonly DispatcherTimer _clock = new DispatcherTimer
	{
		Interval = TimeSpan.FromMilliseconds(500L)
	};

	private ImageSource? _shownArt;

	private string _iconFor = "\0";

	private bool _drawnOnce;

	public MediaPanel()
		: base(340.0)
	{
		Card.Padding = new Thickness(0.0);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(22.0, 14.0, 22.0, 8.0)
		};
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition(),
				new ColumnDefinition
				{
					Width = GridLength.Auto
				}
			}
		};
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		RenderOptions.SetBitmapScalingMode(_appIcon, BitmapScalingMode.HighQuality);
		stackPanel2.Children.Add(_appIcon);
		_device = Ui.Label("", 12.5, "Text", bold: true);
		_device.Foreground = Faint;
		_device.TextTrimming = TextTrimming.CharacterEllipsis;
		stackPanel2.Children.Add(_device);
		grid.Children.Add(stackPanel2);
		TextBlock textBlock = Ui.Label("Media output", 12.5, "Text", bold: true);
		textBlock.Foreground = White;
		Border border = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			Height = 28.0,
			Padding = new Thickness(13.0, 0.0, 13.0, 0.0),
			Child = textBlock,
			Background = new SolidColorBrush(Color.FromArgb(70, 0, 0, 0)),
			ToolTip = Ui.Tip("Media output", "Choose where the sound plays, in the sound settings")
		};
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		border.Press(() =>
		{
			Dismiss();
			SystemState.Open("ms-settings:sound");
		}, 1.04, 0.95);
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		stackPanel.Children.Add(grid);
		_title = new Marquee(17.0, White, bold: true);
		_artist = new Marquee(13.5, Faint, bold: true)
		{
			Margin = new Thickness(0.0, 1.0, 0.0, 0.0)
		};
		RenderOptions.SetBitmapScalingMode(_artImage, BitmapScalingMode.HighQuality);
		_artImage.Clip = new RectangleGeometry(new Rect(0.0, 0.0, 46.0, 46.0), 8.0, 8.0);
		_artBox = new Border
		{
			Width = 48.0,
			Height = 48.0,
			CornerRadius = new CornerRadius(9.0),
			BorderThickness = new Thickness(1.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(40, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			Background = new SolidColorBrush(Color.FromArgb(30, 0, 0, 0)),
			Child = _artImage,
			Margin = new Thickness(0.0, 0.0, 12.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Visibility = Visibility.Collapsed
		};
		StackPanel trackInfo = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Children =
			{
				(UIElement)_title,
				(UIElement)_artist
			}
		};
		Grid.SetColumn(trackInfo, 1);
		Grid trackRow = new Grid
		{
			Margin = new Thickness(0.0, 7.0, 0.0, 2.0),
			ColumnDefinitions =
			{
				new ColumnDefinition
				{
					Width = GridLength.Auto
				},
				new ColumnDefinition()
			},
			Children =
			{
				(UIElement)_artBox,
				(UIElement)trackInfo
			}
		};
		stackPanel.Children.Add(trackRow);
		_seek = new SeekBar
		{
			Height = 26.0,
			Margin = new Thickness(0.0, 0.0, 0.0, 0.0)
		};
		_seek.Seek += (double f) =>
		{
			MediaNow now = Media.Now;
			if ((object)now != null && now.Duration.TotalSeconds > 0.0 && now.CanSeek)
			{
				Media.Seek(TimeSpan.FromSeconds(now.Duration.TotalSeconds * f));
			}
		};
		_seek.Moved += Progress;
		Grid grid2 = new Grid
		{
			Margin = new Thickness(0.0, -1.0, 0.0, 0.0)
		};
		_at = Ui.Label("", 11.0, "Text", bold: true);
		_length = Ui.Label("", 11.0, "Text", bold: true);
		_at.Foreground = (_length.Foreground = Faint);
		_length.HorizontalAlignment = HorizontalAlignment.Right;
		grid2.Children.Add(_at);
		grid2.Children.Add(_length);
		StackPanel element = (StackPanel)(_bar = new StackPanel
		{
			Children = 
			{
				(UIElement)_seek,
				(UIElement)grid2
			}
		});
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(_controls);
		Grid child = new Grid
		{
			Children = 
			{
				(UIElement)_backdrop,
				(UIElement)stackPanel
			}
		};
		_backdrop.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			_backdrop.Clip = new RectangleGeometry(new Rect(e.NewSize), 19.0, 19.0);
		};
		Card.Child = child;
		_clock.Tick += (object? _, EventArgs _) =>
		{
			Progress();
		};
		Shown += () =>
		{
			Media.Changed += Render;
			_clock.Start();
			SeekBar seek = _seek;
			Marquee title = _title;
			bool flag = (_artist.Live = true);
			bool live = (title.Live = flag);
			seek.Live = live;
		};
		Gone += () =>
		{
			Media.Changed -= Render;
			_clock.Stop();
			SeekBar seek = _seek;
			Marquee title = _title;
			bool flag = (_artist.Live = false);
			bool live = (title.Live = flag);
			seek.Live = live;
		};
		Media.Start();
	}

	protected override void OnOpening()
	{
		_device.Text = ShortDevice(Audio.Read().Device);
		_device.MaxWidth = 150.0;
		Render();
	}

	private void Render()
	{
		MediaNow now = Media.Now;
		_title.Text = now?.Title ?? "Nothing playing";
		Marquee artist = _artist;
		string text = now?.Artist;
		Marquee marquee = artist;
		string text2;
		if (text != null && text.Length > 0)
		{
			text2 = text;
		}
		else
		{
			text2 = (((object)now == null) ? "Play something in any app" : now.App);
		}
		marquee.Text = text2;
		string text3 = now?.AppId ?? "";
		if (text3 != _iconFor)
		{
			_iconFor = text3;
			_appIcon.Source = null;
			_appIcon.Visibility = Visibility.Collapsed;
			Image appIcon = _appIcon;
			string text4 = now?.App;
			appIcon.ToolTip = ((text4 != null && text4.Length > 0) ? Ui.Tip(text4) : null);
			ShowIcon(text3);
		}
		Color c = Ui.AccentColor;
		ImageSource imageSource = now?.Art;
		if (!object.Equals(imageSource, _shownArt))
		{
			_shownArt = imageSource;
			_artImage.Source = imageSource;
			_artBox.Visibility = ((imageSource != null) ? Visibility.Visible : Visibility.Collapsed);
		}
		if (!_drawnOnce || _accentFor != c)
		{
			_drawnOnce = true;
			_accentFor = c;
			_backdrop.Children.Clear();
			_backdrop.Children.Add(new Border
			{
				Background = new LinearGradientBrush(Dim(0.5), Dim(0.16), new Point(0.0, 0.0), new Point(1.0, 1.0))
			});
		}
		_seek.Color = Light(Ui.AccentColor);
		_seek.Playing = now?.Playing ?? false;
		_bar.Visibility = (((object)now == null || !(now.Duration.TotalSeconds > 0.0)) ? Visibility.Collapsed : Visibility.Visible);
		_seek.IsHitTestVisible = now?.CanSeek ?? false;
		_controls.Children.Clear();
		if ((object)now == null || now.CanPrevious)
		{
			Add(Control("prev", 17.0, Media.Previous, "Previous"));
		}
		Add(Control(((object)now != null && now.Playing) ? "pause" : "play", 20.0, Media.PlayPause, ((object)now != null && now.Playing) ? "Pause" : "Play"));
		if ((object)now == null || now.CanNext)
		{
			Add(Control("next", 17.0, Media.Next, "Next"));
		}
		_controls.Opacity = (((object)now == null) ? 0.5 : 1.0);
		Progress();
		void Add(Border b)
		{
			if (_controls.Children.Count > 0)
			{
				b.Margin = new Thickness(30.0, 0.0, 0.0, 0.0);
			}
			_controls.Children.Add(b);
		}
		Color Dim(double k)
		{
			return Color.FromRgb((byte)((double)(int)c.R * k), (byte)((double)(int)c.G * k), (byte)((double)(int)c.B * k));
		}
	}

	private async Task ShowIcon(string id)
	{
		ImageSource imageSource = await Media.AppIcon(id);
		if (!(id != _iconFor))
		{
			_appIcon.Source = imageSource;
			_appIcon.Visibility = ((imageSource == null) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private static Border Control(string kind, double size, Action click, string tip)
	{
		Path path = new Path
		{
			Data = Shape(kind),
			Fill = White,
			Stretch = Stretch.Uniform,
			Height = size,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		if (kind == "play")
		{
			path.Margin = new Thickness(size * 0.12, 0.0, 0.0, 0.0);
		}
		double num = 38.0;
		Border b = new Border
		{
			Width = num,
			Height = num,
			CornerRadius = new CornerRadius(num / 2.0),
			Child = path,
			Background = Brushes.Transparent,
			ToolTip = Ui.Tip(tip)
		};
		b.MouseEnter += (object _, MouseEventArgs _) =>
		{
			b.Background = new SolidColorBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue));
		};
		b.MouseLeave += (object _, MouseEventArgs _) =>
		{
			b.Background = Brushes.Transparent;
		};
		return b.Press(click, 1.08, 0.86);
	}

	private static Geometry Shape(string kind)
	{
		Geometry geometry;
		if (kind == "pause")
		{
			geometry = new GeometryGroup
			{
				Children = 
				{
					(Geometry)new RectangleGeometry(new Rect(0.0, 0.0, 5.6, 20.0), 2.0, 2.0),
					(Geometry)new RectangleGeometry(new Rect(10.4, 0.0, 5.6, 20.0), 2.0, 2.0)
				}
			};
		}
		else
		{
			geometry = ((!(kind == "play")) ? new GeometryGroup
			{
				Children = 
				{
					Geometry.Parse("M0,2.4 C0,0.6 1.9,-0.5 3.4,0.5 L13.8,8 C15.1,8.9 15.1,10.9 13.8,11.8 L3.4,19.3 C1.9,20.3 0,19.2 0,17.4 Z"),
					(Geometry)new RectangleGeometry(new Rect(16.0, 0.6, 3.6, 18.6), 1.8, 1.8)
				}
			} : Geometry.Parse("M2,1.9 C2,0.4 3.6,-0.5 4.9,0.3 L17.2,7.9 C18.4,8.6 18.4,10.4 17.2,11.1 L4.9,18.7 C3.6,19.5 2,18.6 2,17.1 Z"));
		}
		Geometry geometry2 = geometry;
		if (kind == "prev")
		{
			geometry2 = new GeometryGroup
			{
				Children = { geometry2 },
				Transform = new ScaleTransform(-1.0, 1.0)
			};
		}
		geometry2.Freeze();
		return geometry2;
	}

	private static string ShortDevice(string name)
	{
		int num = name.IndexOf(" (", StringComparison.Ordinal);
		if (num <= 0 || !name.EndsWith(')'))
		{
			return name;
		}
		string text = name.Substring(0, num).Trim();
		int num2 = num + 2;
		string text2 = Regex.Replace(name.Substring(num2, name.Length - 1 - num2).Trim(), "^\\d+-\\s*", "");
		bool flag = Regex.IsMatch(text2, "Realtek|High Definition|Intel|AMD|NVIDIA|Audio Device|USB Audio|Microsoft|Generic", RegexOptions.IgnoreCase);
		if (!Regex.IsMatch(text, "^(Speakers?|Headphones?|Headset( Earphone)?|Earphones?|Speaker/HP|Digital Output|Line Out)$", RegexOptions.IgnoreCase) || flag || text2.Length <= 0)
		{
			return text;
		}
		return text2;
	}

	private static Color Light(Color c)
	{
		return Color.FromRgb((byte)((double)(int)c.R + (double)(255 - c.R) * 0.62), (byte)((double)(int)c.G + (double)(255 - c.G) * 0.62), (byte)((double)(int)c.B + (double)(255 - c.B) * 0.62));
	}

	private void Progress()
	{
		MediaNow now = Media.Now;
		if ((object)now != null && now.Duration.TotalSeconds > 0.0)
		{
			TimeSpan timeSpan = now.PositionNow;
			if (timeSpan > now.Duration)
			{
				timeSpan = now.Duration;
			}
			_seek.Fraction = Math.Clamp(timeSpan / now.Duration, 0.0, 1.0);
			_seek.Duration = now.Duration;
			_at.Text = Time(_seek.Dragging ? (now.Duration * _seek.Fraction) : timeSpan);
			_length.Text = Time(now.Duration);
		}
	}

	private static string Time(TimeSpan t)
	{
		if (!(t.TotalHours >= 1.0))
		{
			return t.ToString("mm\\:ss", CultureInfo.InvariantCulture);
		}
		return t.ToString("h\\:mm\\:ss", CultureInfo.InvariantCulture);
	}
}
