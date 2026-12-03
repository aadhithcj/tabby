using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public sealed class TodoPanel : Flyout
{
	private readonly TextBox _input;

	private readonly TextBlock _hint;

	private readonly TextBlock _count;

	private readonly TextBlock _undoText;

	private readonly Border _clear;

	private readonly Border _undoBar;

	private readonly StackPanel _list = new StackPanel();

	private readonly Grid _body = new Grid();

	private bool _held;

	private readonly DispatcherTimer _undoTimer = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(8L)
	};

	private readonly HashSet<string> _busy = new HashSet<string>();

	private readonly List<FrameworkElement> _doneViews = new List<FrameworkElement>();

	private HashSet<string> _shownKeys = new HashSet<string>();

	private Action? _cancelEdit;

	private readonly Grid _backdrop = new Backdrop
	{
		IsHitTestVisible = false
	};

	private RadialGradientBrush? _glowA;

	private RadialGradientBrush? _glowB;

	private readonly Border _walls;

	private TextBlock? _wallGlyph;

	private readonly WrapPanel _wallGrid = new WrapPanel();

	private readonly List<(string Value, Border Ring)> _wallRings = new List<(string, Border)>();

	private string _paintedWall = "-";

	private static readonly string PicturePath = System.IO.Path.Combine(DataFolder.Path, "todo-picture.img");

	private static readonly (string Name, string Hex)[] WallColors = new (string, string)[6]
	{
		("Abyssal", "#142038"),
		("Basalt", "#272B36"),
		("Lagoon", "#0E425E"),
		("Canopy", "#143D2F"),
		("Garnet", "#4D1A2B"),
		("Ochre", "#5E462B")
	};

	private readonly WrapPanel _tags = new WrapPanel();

	private readonly Border _tagsHost;

	private readonly HashSet<string> _ignore = new HashSet<string>();

	private string _tagsShown = "";

	private double _growFrom;

	private Border? _emptyView;

	private readonly List<(TodoItem Item, Border Row)> _openRows = new List<(TodoItem, Border)>();

	private List<(TodoItem Item, Border Row)> _drag = new List<(TodoItem, Border)>();

	private Border? _pressRow;

	private Point _pressAt;

	private bool _dragging;

	private int _dragFrom;

	private int _dragTo;

	private double[] _tops = Array.Empty<double>();

	private double[] _heights = Array.Empty<double>();

	private bool _undoHiding;

	public TodoPanel()
		: base(400.0)
	{
		Card.Padding = new Thickness(0.0);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(16.0, 14.0, 16.0, 12.0)
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(2.0, 0.0, 0.0, 10.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(Ui.Label("To-do", 15.0, "Text", bold: true, display: true));
		_count = Ui.Label("", 12.0, "TextFaint");
		_count.Margin = new Thickness(10.0, 2.0, 0.0, 0.0);
		Grid.SetColumn(_count, 1);
		grid.Children.Add(_count);
		_clear = TextLink("Clear done", ClearDone);
		_clear.Margin = new Thickness(0.0, -4.0, 0.0, -4.0);
		Grid.SetColumn(_clear, 2);
		grid.Children.Add(_clear);
		Border element = WallButton();
		Grid.SetColumn(element, 3);
		grid.Children.Add(element);
		stackPanel.Children.Add(grid);
		StackPanel stackPanel2 = new StackPanel
		{
			Children = { (UIElement)_wallGrid }
		};
		DockPanel dockPanel = new DockPanel
		{
			Margin = new Thickness(2.0, 2.0, 6.0, 0.0)
		};
		TextBlock textBlock = Ui.Label("On the dock", 12.0, "TextDim");
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.ToolTip = Ui.Tip("On the dock", "Always: the to-do island shows this wallpaper, even with minimal islands. Adaptive: it follows the island style.");
		string[] options = new string[2] { "Always", "Adaptive" };
		DockWindow? current = DockWindow.Current;
		Border element2 = Ui.Segmented(options, (current != null && current.Settings.TodoWallAdaptive) ? "Adaptive" : "Always", (string v) =>
		{
			DockSettings dockSettings = DockWindow.Current?.Settings;
			if (dockSettings != null)
			{
				dockSettings.TodoWallAdaptive = v == "Adaptive";
				dockSettings.Save();
				DockWindow.RetintAll();
			}
		});
		DockPanel.SetDock(element2, System.Windows.Controls.Dock.Right);
		dockPanel.Children.Add(element2);
		dockPanel.Children.Add(textBlock);
		stackPanel2.Children.Add(dockPanel);
		_walls = new Border
		{
			Child = stackPanel2,
			Margin = new Thickness(0.0, -2.0, 0.0, 10.0),
			Visibility = Visibility.Collapsed
		};
		stackPanel.Children.Add(_walls);
		Border field = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			Height = 44.0,
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			BorderThickness = new Thickness(1.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		Grid grid2 = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(26.0)
				},
				new ColumnDefinition()
			}
		};
		TextBlock textBlock2 = Ui.Icon("\ue710", 13.0, "Accent");
		textBlock2.HorizontalAlignment = HorizontalAlignment.Left;
		grid2.Children.Add(textBlock2);
		_hint = Ui.Label("Add a task · “gym tomorrow 7am”", 14.0, "TextFaint");
		_hint.IsHitTestVisible = false;
		Grid.SetColumn(_hint, 1);
		grid2.Children.Add(_hint);
		_input = new TextBox
		{
			VerticalAlignment = VerticalAlignment.Center,
			MaxLength = 400
		};
		_input.SetResourceReference(FrameworkElement.StyleProperty, "Search");
		_input.FontSize = Ui.T(14.0);
		Grid.SetColumn(_input, 1);
		grid2.Children.Add(_input);
		field.Child = grid2;
		_input.GotKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			field.Res(Border.BorderBrushProperty, "Accent");
		};
		_input.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			field.Res(Border.BorderBrushProperty, "IslandEdge");
		};
		stackPanel.Children.Add(field);
		_tags.Margin = new Thickness(0.0, 0.0, 0.0, 0.0);
		_tagsHost = new Border
		{
			Child = _tags,
			Visibility = Visibility.Collapsed,
			ClipToBounds = true
		};
		stackPanel.Children.Add(_tagsHost);
		_body.RowDefinitions.Add(new RowDefinition());
		_body.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		_body.Children.Add(new ScrollViewer
		{
			Content = _list,
			MaxHeight = 400.0,
			Margin = new Thickness(-6.0, 8.0, -10.0, 0.0),
			Padding = new Thickness(0.0, 0.0, 4.0, 0.0),
			VerticalAlignment = VerticalAlignment.Top,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
		});
		stackPanel.Children.Add(_body);
		Grid grid3 = new Grid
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
		_undoText = Ui.Label("", 12.5, "TextDim");
		grid3.Children.Add(_undoText);
		Border element3 = TextLink("Undo", Undo, accent: true);
		Grid.SetColumn(element3, 1);
		grid3.Children.Add(element3);
		Border child = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(12.0, 2.0, 4.0, 2.0),
			Child = grid3
		}.Res(Border.BackgroundProperty, "Field");
		_undoBar = new Border
		{
			Padding = new Thickness(0.0, 8.0, 0.0, 0.0),
			Child = child,
			Visibility = Visibility.Collapsed
		};
		Grid.SetRow(_undoBar, 1);
		_body.Children.Add(_undoBar);
		double corner = Math.Max(0.0, Card.CornerRadius.TopLeft - 1.0);
		_backdrop.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			_backdrop.Clip = new RectangleGeometry(new Rect(e.NewSize), corner, corner);
		};
		Grid child2 = new Grid
		{
			Children = 
			{
				(UIElement)_backdrop,
				(UIElement)stackPanel
			}
		};
		Card.Child = child2;
		_input.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			_hint.Visibility = ((_input.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
			if (_input.Text.Length == 0)
			{
				_ignore.Clear();
			}
			ShowTags();
		};
		_input.PreviewKeyDown += OnInputKey;
		_undoTimer.Tick += (object? _, EventArgs _) =>
		{
			Hold();
			HideUndo();
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			Release();
		};
		Todos.Changed += Render;
		Gone += () =>
		{
			Release(instant: true);
			RadialGradientBrush[] array = new RadialGradientBrush[2] { _glowA, _glowB };
			foreach (RadialGradientBrush obj in array)
			{
				obj?.BeginAnimation(RadialGradientBrush.CenterProperty, null);
				obj?.BeginAnimation(RadialGradientBrush.GradientOriginProperty, null);
			}
		};
		Render();
	}

	protected override void OnOpening()
	{
		Paint();
		_walls.Visibility = Visibility.Collapsed;
		TextBlock? wallGlyph = _wallGlyph;
		if (wallGlyph != null)
		{
			wallGlyph.Res(TextBlock.ForegroundProperty, "TextDim");
		}
		_cancelEdit?.Invoke();
		HideUndo(instant: true);
		Render();
		Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)(() =>
		{
			if (IsOpen)
			{
				_input.Focus();
				Keyboard.Focus(_input);
				_input.SelectAll();
			}
		}));
	}

	private void Paint()
	{
		string text = (DockWindow.Current?.Settings)?.TodoWallpaper ?? "";
		string text2 = $"{text}|{ThemeManager.ActiveLook?.Name}|{Application.Current.Resources["AccentColor"]}|{File.Exists(PicturePath)}";
		if (text2 == _paintedWall && _backdrop.Children.Count > 0)
		{
			Drifts();
			return;
		}
		_paintedWall = text2;
		_backdrop.Children.Clear();
		_glowA = (_glowB = null);
		PaintWallRings();
		FrameworkElement frameworkElement = WallArt();
		if (frameworkElement != null || text == "plain")
		{
			if (frameworkElement != null)
			{
				_backdrop.Children.Add(frameworkElement);
			}
			if (!text.StartsWith("color:") && frameworkElement != null)
			{
				LinearGradientBrush linearGradientBrush = new LinearGradientBrush
				{
					StartPoint = new Point(0.0, 0.0),
					EndPoint = new Point(0.0, 1.0)
				};
				linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(70, 0, 0, 0), 0.0));
				linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(120, 0, 0, 0), 0.22));
				linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(165, 0, 0, 0), 0.55));
				linearGradientBrush.GradientStops.Add(new GradientStop(Color.FromArgb(190, 0, 0, 0), 1.0));
				_backdrop.Children.Add(new Border
				{
					Background = linearGradientBrush
				});
			}
			LinearGradientBrush linearGradientBrush2 = new LinearGradientBrush
			{
				StartPoint = new Point(0.0, 0.0),
				EndPoint = new Point(0.0, 1.0)
			};
			linearGradientBrush2.GradientStops.Add(new GradientStop(Color.FromArgb(30, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0));
			linearGradientBrush2.GradientStops.Add(new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.12));
			_backdrop.Children.Add(new Border
			{
				Background = linearGradientBrush2
			});
			return;
		}
		Color color = ((Application.Current.Resources["AccentColor"] is Color color2) ? color2 : Color.FromRgb(124, 140, byte.MaxValue));
		double uniformRadius = Math.Max(0.0, Card.CornerRadius.TopLeft - 1.0);
		CornerRadius cornerRadius = new CornerRadius(uniformRadius);
		_backdrop.Children.Clear();
		_glowA = Glow(color, 0.3, new Point(0.12, -0.05), 0.85, 0.75);
		_glowB = Glow(Turn(color, 48.0), 0.2, new Point(0.92, 0.08), 0.7, 0.6);
		RadialGradientBrush radialGradientBrush = Glow(Turn(color, -36.0), 0.1, new Point(0.5, 1.15), 0.9, 0.5);
		Brush[] array = new Brush[3] { _glowA, _glowB, radialGradientBrush };
		foreach (Brush background in array)
		{
			_backdrop.Children.Add(new Border
			{
				CornerRadius = cornerRadius,
				Background = background
			});
		}
		DrawingBrush background2 = new DrawingBrush(new GeometryDrawing(new SolidColorBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue)), null, new EllipseGeometry(new Point(1.0, 1.0), 0.8, 0.8)))
		{
			TileMode = TileMode.Tile,
			Viewport = new Rect(0.0, 0.0, 14.0, 14.0),
			ViewportUnits = BrushMappingMode.Absolute,
			Viewbox = new Rect(0.0, 0.0, 14.0, 14.0),
			ViewboxUnits = BrushMappingMode.Absolute
		};
		LinearGradientBrush linearGradientBrush3 = new LinearGradientBrush(Color.FromArgb(byte.MaxValue, 0, 0, 0), Color.FromArgb(0, 0, 0, 0), 90.0);
		linearGradientBrush3.GradientStops[1].Offset = 0.55;
		_backdrop.Children.Add(new Border
		{
			CornerRadius = cornerRadius,
			Background = background2,
			OpacityMask = linearGradientBrush3,
			Opacity = 0.9
		});
		LinearGradientBrush linearGradientBrush4 = new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(0.0, 1.0)
		};
		linearGradientBrush4.GradientStops.Add(new GradientStop(Color.FromArgb(26, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.0));
		linearGradientBrush4.GradientStops.Add(new GradientStop(Color.FromArgb(0, byte.MaxValue, byte.MaxValue, byte.MaxValue), 0.18));
		_backdrop.Children.Add(new Border
		{
			CornerRadius = cornerRadius,
			Background = linearGradientBrush4
		});
		Drifts();
	}

	private void Drifts()
	{
		if (Motion.On && _glowA != null && _glowB != null)
		{
			Drift(_glowA, new Point(0.32, 0.02), 9.0);
			Drift(_glowB, new Point(0.7, 0.16), 11.0);
		}
	}

	public static FrameworkElement? WallArt()
	{
		string text = DockWindow.Current?.Settings.TodoWallpaper ?? "";
		if (text == "picture")
		{
			return Picture();
		}
		if (text.StartsWith("color:"))
		{
			return ColorArt(text.Substring(6));
		}
		string name;
		if (text.StartsWith("scene:"))
		{
			name = text.Substring(6);
		}
		else
		{
			name = ((!(text == "")) ? null : ThemeManager.ActiveLook?.Name);
		}
		if ((object)Looks.Find(name) == null)
		{
			return null;
		}
		return Scenes.Fill(name);
	}

	public static string WallKey()
	{
		return $"{DockWindow.Current?.Settings.TodoWallpaper}|{ThemeManager.ActiveLook?.Name}|{(File.Exists(PicturePath) ? File.GetLastWriteTimeUtc(PicturePath).Ticks : 0)}";
	}

	private static FrameworkElement? ColorArt(string hex)
	{
		if (!(ColorConverter.ConvertFromString(hex) is Color endColor))
		{
			return null;
		}
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush(Color.FromRgb((byte)Math.Min(255, endColor.R + 22), (byte)Math.Min(255, endColor.G + 22), (byte)Math.Min(255, endColor.B + 22)), endColor, 90.0);
		linearGradientBrush.Freeze();
		return new Border
		{
			Background = linearGradientBrush
		};
	}

	private static Image? Picture()
	{
		if (!File.Exists(PicturePath))
		{
			return null;
		}
		try
		{
			BitmapImage bitmapImage = new BitmapImage();
			bitmapImage.BeginInit();
			bitmapImage.UriSource = new Uri(PicturePath);
			bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
			bitmapImage.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
			bitmapImage.DecodePixelWidth = 900;
			bitmapImage.EndInit();
			bitmapImage.Freeze();
			Image image = new Image
			{
				Source = bitmapImage,
				Stretch = Stretch.UniformToFill,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
			return image;
		}
		catch (Exception)
		{
			return null;
		}
	}

	private Border WallButton()
	{
		TextBlock glyph = (_wallGlyph = Ui.Icon("\ue91b", 14.0, "TextDim"));
		Border b = new Border
		{
			Width = 30.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(8.0),
			Margin = new Thickness(6.0, -2.0, -4.0, 0.0),
			Child = glyph,
			ToolTip = Ui.Tip("Wallpaper", "A scene or your own picture behind the list")
		};
		b.Press(() =>
		{
			bool flag = _walls.Visibility != Visibility.Visible;
			if (flag)
			{
				BuildWalls();
				PaintWallRings();
				_walls.Visibility = Visibility.Visible;
				Motion.Fade(_walls, 1.0, 200.0);
				int num = 0;
				foreach (UIElement child in _wallGrid.Children)
				{
					ScaleTransform item = Motion.Fx((FrameworkElement)child).Scale;
					Motion.To(item, ScaleTransform.ScaleXProperty, 1.0, 460 + num * 25, Motion.Bouncy, null, 0.7);
					Motion.To(item, ScaleTransform.ScaleYProperty, 1.0, 460 + num * 25, Motion.Bouncy, null, 0.7);
					num++;
				}
			}
			else
			{
				Motion.Fade(_walls, 0.0, 140.0, () =>
				{
					_walls.Visibility = Visibility.Collapsed;
				});
			}
			glyph.Res(TextBlock.ForegroundProperty, flag ? "Accent" : "TextDim");
		}, 1.08, 0.9, b);
		b.MouseEnter += (object _, MouseEventArgs _) =>
		{
			b.Res(Border.BackgroundProperty, "Row");
		};
		b.MouseLeave += (object _, MouseEventArgs _) =>
		{
			b.Background = Brushes.Transparent;
		};
		return b;
	}

	private void BuildWalls()
	{
		_wallGrid.Children.Clear();
		_wallRings.Clear();
		_wallGrid.Children.Add(Thumb("plain", "Plain", new Border()));
		_wallGrid.Children.Add(Thumb("glow", "Soft glow", GlowThumb()));
		(string, string)[] wallColors = WallColors;
		for (int i = 0; i < wallColors.Length; i++)
		{
			var (tip, text) = wallColors[i];
			_wallGrid.Children.Add(Thumb("color:" + text, tip, ColorArt(text)));
		}
		string[] names = Scenes.Names;
		foreach (string text2 in names)
		{
			if (text2 != "Mirage" || ThemeManager.ActiveLook?.Name == text2)
			{
				_wallGrid.Children.Add(Thumb("scene:" + text2, text2, Scenes.Fill(text2)));
			}
		}
		Image image = Picture();
		if (image != null)
		{
			_wallGrid.Children.Add(Thumb("picture", "Your picture", image));
		}
		TextBlock art = Ui.Icon("\ue710", 13.0, "TextDim");
		_wallGrid.Children.Add(Thumb("choose", "Choose a picture…", art));
	}

	private static Border GlowThumb()
	{
		Color color = ((Application.Current.Resources["AccentColor"] is Color color2) ? color2 : Colors.SlateBlue);
		return new Border
		{
			Background = Glow(color, 0.55, new Point(0.2, 0.0), 1.1, 1.0)
		};
	}

	private Border Thumb(string value, string tip, FrameworkElement art)
	{
		Border border = new Border
		{
			Width = 52.0,
			Height = 36.0,
			CornerRadius = new CornerRadius(8.0),
			Child = art,
			BorderThickness = new Thickness(1.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		border.Clip = new RectangleGeometry(new Rect(0.0, 0.0, 52.0, 36.0), 8.0, 8.0);
		Border border2 = new Border
		{
			Padding = new Thickness(2.0),
			Margin = new Thickness(0.0, 0.0, 5.0, 5.0),
			CornerRadius = new CornerRadius(10.0),
			BorderThickness = new Thickness(1.5),
			Child = border,
			ToolTip = Ui.Tip(tip)
		};
		border2.Press(() =>
		{
			if (value == "choose")
			{
				ChoosePicture();
			}
			else
			{
				SetWall(value);
			}
		}, 1.08, 0.92);
		_wallRings.Add((value, border2));
		return border2;
	}

	private void PaintWallRings()
	{
		string text = DockWindow.Current?.Settings.TodoWallpaper ?? "";
		object obj;
		if (text.Length <= 0)
		{
			Look activeLook = ThemeManager.ActiveLook;
			obj = (((object)activeLook != null) ? ("scene:" + activeLook.Name) : "glow");
		}
		else
		{
			obj = text;
		}
		string text2 = (string)obj;
		foreach (var (text3, border) in _wallRings)
		{
			if (text3 == text2)
			{
				border.Res(Border.BorderBrushProperty, "Accent");
			}
			else
			{
				border.BorderBrush = Brushes.Transparent;
			}
		}
	}

	private void SetWall(string value)
	{
		DockSettings dockSettings = DockWindow.Current?.Settings;
		if (dockSettings == null)
		{
			return;
		}
		Look activeLook = ThemeManager.ActiveLook;
		dockSettings.TodoWallpaper = (((object)activeLook != null && value == "scene:" + activeLook.Name) ? "" : value);
		dockSettings.Save();
		DockWindow.RetintAll();
		Paint();
		foreach (UIElement child in _backdrop.Children)
		{
			child.Opacity = 0.0;
			Motion.Fade(child, 1.0, 260.0);
		}
	}

	private void ChoosePicture()
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "Choose a picture for your to-do list",
			Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp;*.gif;*.webp;*.tif;*.tiff|All files|*.*"
		};
		if (openFileDialog.ShowDialog() == true)
		{
			try
			{
				Directory.CreateDirectory(System.IO.Path.GetDirectoryName(PicturePath));
				File.Copy(openFileDialog.FileName, PicturePath, overwrite: true);
			}
			catch (Exception)
			{
				return;
			}
			_wallGrid.Children.Clear();
			_paintedWall = "-";
			SetWall("picture");
			(Dock ?? DockWindow.Current)?.OpenTodo();
		}
	}

	private static RadialGradientBrush Glow(Color color, double alpha, Point center, double rx, double ry)
	{
		return new RadialGradientBrush
		{
			Center = center,
			GradientOrigin = center,
			RadiusX = rx,
			RadiusY = ry,
			GradientStops = 
			{
				new GradientStop(ThemeManager.WithAlpha(color, alpha), 0.0),
				new GradientStop(ThemeManager.WithAlpha(color, alpha * 0.4), 0.45),
				new GradientStop(ThemeManager.WithAlpha(color, 0.0), 1.0)
			}
		};
	}

	private void Drift(RadialGradientBrush brush, Point to, double seconds)
	{
		PointAnimation pointAnimation = new PointAnimation(brush.Center, to, TimeSpan.FromSeconds(seconds))
		{
			AutoReverse = true,
			RepeatBehavior = RepeatBehavior.Forever,
			EasingFunction = new SineEase
			{
				EasingMode = EasingMode.EaseInOut
			}
		};
		Timeline.SetDesiredFrameRate(pointAnimation, 20);
		brush.BeginAnimation(RadialGradientBrush.CenterProperty, pointAnimation);
		brush.BeginAnimation(RadialGradientBrush.GradientOriginProperty, pointAnimation);
	}

	private static Color Turn(Color c, double degrees)
	{
		double num = (double)(int)c.R / 255.0;
		double num2 = (double)(int)c.G / 255.0;
		double num3 = (double)(int)c.B / 255.0;
		double num4 = Math.Max(num, Math.Max(num2, num3));
		double num5 = Math.Min(num, Math.Min(num2, num3));
		double num6 = num4 - num5;
		double num7;
		if (num6 == 0.0)
		{
			num7 = 0.0;
		}
		else if (num4 == num)
		{
			num7 = (num2 - num3) / num6 % 6.0;
		}
		else
		{
			num7 = ((num4 == num2) ? ((num3 - num) / num6 + 2.0) : ((num - num2) / num6 + 4.0));
		}
		double num8 = (num4 + num5) / 2.0;
		double num9 = ((num6 == 0.0) ? 0.0 : (num6 / (1.0 - Math.Abs(2.0 * num8 - 1.0))));
		num7 = ((num7 * 60.0 + degrees) % 360.0 + 360.0) % 360.0;
		double num10 = (1.0 - Math.Abs(2.0 * num8 - 1.0)) * num9;
		double num11 = num10 * (1.0 - Math.Abs(num7 / 60.0 % 2.0 - 1.0));
		double num12 = num8 - num10 / 2.0;
		double num14;
		double num15;
		double num16;
		if (!(num7 < 60.0))
		{
			if (!(num7 < 120.0))
			{
				if (!(num7 < 180.0))
				{
					if (!(num7 < 240.0))
					{
						if (!(num7 < 300.0))
						{
							double num13 = num11;
							num14 = num13;
							num15 = 0.0;
							num16 = num10;
						}
						else
						{
							double num13 = num10;
							num14 = num13;
							num15 = 0.0;
							num16 = num11;
						}
					}
					else
					{
						double num13 = num11;
						double num17 = num10;
						num14 = num17;
						num15 = num13;
						num16 = 0.0;
					}
				}
				else
				{
					double num17 = num10;
					double num13 = num11;
					num14 = num13;
					num15 = num17;
					num16 = 0.0;
				}
			}
			else
			{
				double num13 = num10;
				num14 = 0.0;
				num15 = num13;
				num16 = num11;
			}
		}
		else
		{
			double num13 = num11;
			num14 = 0.0;
			num15 = num13;
			num16 = num10;
		}
		return Color.FromRgb((byte)Math.Round((num16 + num12) * 255.0), (byte)Math.Round((num15 + num12) * 255.0), (byte)Math.Round((num14 + num12) * 255.0));
	}

	protected override bool OnEscape()
	{
		if (_cancelEdit == null)
		{
			return false;
		}
		_cancelEdit();
		return true;
	}

	private void OnInputKey(object sender, KeyEventArgs e)
	{
		if (e.Key == Key.Return)
		{
			Release();
			if (Todos.Add(_input.Text, _ignore) != null)
			{
				_input.Clear();
				_ignore.Clear();
				ShowTags();
			}
			e.Handled = true;
		}
		else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control && _input.Text.Length == 0)
		{
			Undo();
			e.Handled = true;
		}
	}

	private void ShowTags()
	{
		TodoParsed todoParsed = TodoParse.Parse(_input.Text, _ignore);
		List<(string, string, string, string)> list = new List<(string, string, string, string)>();
		if (todoParsed.Text.Length > 0)
		{
			DateTime? due = todoParsed.Due;
			if (due.HasValue)
			{
				DateTime valueOrDefault = due.GetValueOrDefault();
				if (todoParsed.Repeat == null || todoParsed.HasTime || !(valueOrDefault.Date == DateTime.Today) || _input.Text.Contains("today", StringComparison.OrdinalIgnoreCase))
				{
					list.Add(("date", "\ue787", TodoParse.Describe(valueOrDefault, todoParsed.HasTime), "AccentText"));
				}
			}
			string repeat = todoParsed.Repeat;
			if (repeat != null)
			{
				list.Add(("repeat", "\ue8ee", TodoParse.DescribeRepeat(repeat), "AccentText"));
			}
			if (todoParsed.Important)
			{
				list.Add(("important", "\ue735", "Important", "AccentText"));
			}
		}
		string text = string.Join("|", list.Select(((string Kind, string Glyph, string Text, string Brush) t) => t.Text));
		if (text == _tagsShown)
		{
			return;
		}
		bool flag = _tagsShown.Length > 0;
		_tagsShown = text;
		_tags.Children.Clear();
		foreach (var (kind, glyph, text2, brush) in list)
		{
			_tags.Children.Add(TagChip(kind, glyph, text2, brush));
		}
		bool flag2 = list.Count > 0;
		if (flag2 == flag)
		{
			if (!flag2 || !Motion.On)
			{
				return;
			}
			{
				foreach (UIElement child in _tags.Children)
				{
					ScaleTransform item = Motion.Fx(child).Scale;
					Motion.To(item, ScaleTransform.ScaleXProperty, 1.0, 380.0, Motion.Spring, null, 0.92);
					Motion.To(item, ScaleTransform.ScaleYProperty, 1.0, 380.0, Motion.Spring, null, 0.92);
				}
				return;
			}
		}
		if (flag2)
		{
			_tagsHost.Visibility = Visibility.Visible;
			Grow(_tagsHost);
		}
		else if (Motion.On && IsOpen)
		{
			double actualHeight = _tagsHost.ActualHeight;
			Motion.To(_tagsHost, FrameworkElement.HeightProperty, 0.0, 180.0, Motion.Out, () =>
			{
				_tagsHost.BeginAnimation(FrameworkElement.HeightProperty, null);
				_tagsHost.Height = double.NaN;
				if (_tagsShown.Length == 0)
				{
					_tagsHost.Visibility = Visibility.Collapsed;
				}
			}, actualHeight);
		}
		else
		{
			_tagsHost.Visibility = Visibility.Collapsed;
		}
	}

	private Border TagChip(string kind, string glyph, string text, string brush)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		TextBlock textBlock = Ui.Icon(glyph, 11.0, brush);
		textBlock.Margin = new Thickness(0.0, 1.0, 6.0, 0.0);
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(Ui.Label(text, 12.0, brush, bold: true));
		Border border = new Border
		{
			Width = 18.0,
			Height = 18.0,
			CornerRadius = new CornerRadius(9.0),
			Margin = new Thickness(6.0, 0.0, -4.0, 0.0),
			Child = Ui.Icon("\ue711", 8.0, "TextDim"),
			ToolTip = Ui.Tip("Keep as words", "The task keeps these words instead")
		};
		border.Press(() =>
		{
			_ignore.Add(kind);
			ShowTags();
			_input.Focus();
		}, 1.15, 0.85, border);
		stackPanel.Children.Add(border);
		return new Border
		{
			CornerRadius = new CornerRadius(9.0),
			Padding = new Thickness(9.0, 4.0, 8.0, 4.0),
			Margin = new Thickness(0.0, 8.0, 6.0, 0.0),
			Child = stackPanel
		}.Res(Border.BackgroundProperty, "AccentSoft");
	}

	private void Undo()
	{
		if (_busy.Count <= 0)
		{
			Hold();
			if (Todos.Undo())
			{
				HideUndo();
			}
		}
	}

	private void Render()
	{
		_cancelEdit = null;
		List<TodoItem> list = Todos.Open.ToList();
		List<TodoItem> list2 = Todos.Finished.ToList();
		TextBlock count = _count;
		string text;
		if (list.Count != 0)
		{
			text = ((list.Count == 1) ? "1 open" : $"{list.Count} open");
		}
		else
		{
			text = "";
		}
		count.Text = text;
		_clear.Visibility = ((list2.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
		bool animate = IsOpen;
		HashSet<string> keys = new HashSet<string>();
		List<FrameworkElement> grow = new List<FrameworkElement>();
		double num = _growFrom;
		_growFrom = 0.0;
		if (num == 0.0)
		{
			Border emptyView = _emptyView;
			if (emptyView != null && _list.Children.Contains(emptyView) && list.Count + list2.Count > 0)
			{
				num = emptyView.ActualHeight;
			}
		}
		_list.Children.Clear();
		_doneViews.Clear();
		_emptyView = null;
		if (list.Count == 0 && list2.Count == 0)
		{
			TextBlock child = Ui.Label("Nothing on your list. Enjoy it.", 12.5, "TextFaint");
			_emptyView = new Border
			{
				Padding = new Thickness(10.0, 10.0, 0.0, 6.0),
				Child = child
			};
			Add(_emptyView, "empty");
		}
		_openRows.Clear();
		bool grouped = Todos.Grouped;
		string group = null;
		foreach (TodoItem item in list)
		{
			if (grouped && item.Group != group)
			{
				group = item.Group;
				int value = Enumerable.Count(list, (TodoItem i) => i.Group == group);
				string text2 = $"{group} · {value}";
				string brush;
				if (group == "Overdue")
				{
					brush = "Danger";
				}
				else
				{
					brush = ((group == "Today") ? "AccentText" : "TextFaint");
				}
				TextBlock textBlock = Ui.Label(text2, 11.5, brush, bold: true);
				textBlock.Margin = new Thickness(10.0, (_list.Children.Count == 0) ? 4 : 12, 0.0, 2.0);
				Add(textBlock, "g:" + group);
			}
			Border border = Row(item);
			_openRows.Add((item, border));
			Add(border, StateKey(item));
		}
		if (list2.Count > 0)
		{
			TextBlock textBlock2 = Ui.Label($"Done · {list2.Count}", 11.5, "TextFaint", bold: true);
			textBlock2.Margin = new Thickness(10.0, (list.Count > 0) ? 12 : 4, 0.0, 4.0);
			Add(textBlock2, "done");
			_doneViews.Add(textBlock2);
			foreach (TodoItem item2 in list2)
			{
				Border border2 = Row(item2);
				Add(border2, StateKey(item2));
				_doneViews.Add(border2);
			}
		}
		_shownKeys = keys;
		foreach (FrameworkElement item3 in grow)
		{
			Grow(item3, num);
			num = 0.0;
		}
		void Add(FrameworkElement view, string key)
		{
			_list.Children.Add(view);
			keys.Add(key);
			if (animate && !_shownKeys.Contains(key))
			{
				grow.Add(view);
			}
		}
	}

	private static string StateKey(TodoItem item)
	{
		return $"{item.Id}:{item.Done}:{item.Group}";
	}

	private static FrameworkElement Meta(TodoItem item)
	{
		WrapPanel line = new WrapPanel
		{
			Margin = new Thickness(0.0, 2.0, 0.0, 0.0)
		};
		DateTime? doneAt;
		if (item.Done)
		{
			doneAt = item.DoneAt;
			string text;
			if (doneAt.HasValue)
			{
				DateTime valueOrDefault = doneAt.GetValueOrDefault();
				text = "Done " + When(valueOrDefault, lower: true);
			}
			else
			{
				text = "Done";
			}
			Bit(null, text, "TextFaint");
			return line;
		}
		if (item.Important)
		{
			Bit("\ue735", "Important", "AccentText");
		}
		doneAt = item.Due;
		if (doneAt.HasValue)
		{
			DateTime valueOrDefault2 = doneAt.GetValueOrDefault();
			string text2 = TodoParse.Describe(valueOrDefault2, item.HasTime);
			string brush;
			if (item.Late)
			{
				brush = "Danger";
			}
			else
			{
				brush = ((valueOrDefault2.Date == DateTime.Today) ? "AccentText" : "TextDim");
			}
			Bit("\ue787", text2, brush);
		}
		string repeat = item.Repeat;
		if (repeat != null)
		{
			Bit("\ue8ee", TodoParse.DescribeRepeat(repeat), "TextDim");
		}
		if (line.Children.Count == 0)
		{
			Bit(null, When(item.Created), "TextFaint");
		}
		return line;
		void Bit(string? glyph, string text3, string brush2)
		{
			if (line.Children.Count > 0)
			{
				TextBlock textBlock = Ui.Label("·", 11.0, "TextFaint");
				textBlock.Margin = new Thickness(5.0, 0.0, 5.0, 0.0);
				line.Children.Add(textBlock);
			}
			if (glyph != null)
			{
				TextBlock textBlock2 = Ui.Icon(glyph, 9.5, brush2);
				textBlock2.Margin = new Thickness(0.0, 1.0, 4.0, 0.0);
				line.Children.Add(textBlock2);
			}
			line.Children.Add(Ui.Label(text3, 11.0, brush2));
		}
	}

	private Border Row(TodoItem item)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 7.0, 6.0, 7.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(14.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(32.0)
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		Border row = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Child = grid
		};
		Color accent = Ui.AccentColor;
		Color faint = Ui.ColorOf("TextFaint");
		SolidColorBrush fill = new SolidColorBrush(item.Done ? accent : Colors.Transparent);
		SolidColorBrush edge = new SolidColorBrush(item.Done ? accent : faint);
		TextBlock tick = Ui.Icon("\ue73e", 10.0);
		tick.Foreground = Brushes.White;
		tick.Opacity = (item.Done ? 1 : 0);
		ScaleTransform item2 = Motion.Fx(tick).Scale;
		double scaleX = (item2.ScaleY = (item.Done ? 1.0 : 0.4));
		item2.ScaleX = scaleX;
		Border element = new Border
		{
			Width = 20.0,
			Height = 20.0,
			CornerRadius = new CornerRadius(10.0),
			BorderThickness = new Thickness(1.5),
			Background = fill,
			BorderBrush = edge,
			Child = tick
		};
		Ellipse ripple = new Ellipse
		{
			Width = 20.0,
			Height = 20.0,
			Stroke = new SolidColorBrush(accent),
			StrokeThickness = 1.5,
			Opacity = 0.0,
			IsHitTestVisible = false
		};
		Grid grid2 = new Grid
		{
			VerticalAlignment = VerticalAlignment.Top,
			HorizontalAlignment = HorizontalAlignment.Left,
			Margin = new Thickness(0.0, 1.0, 0.0, 0.0)
		};
		grid2.Children.Add(ripple);
		grid2.Children.Add(element);
		Border border = new Border
		{
			Child = grid2,
			Padding = new Thickness(0.0, 0.0, 8.0, 0.0),
			ToolTip = Ui.Tip(item.Done ? "Mark not done" : "Mark done")
		};
		border.MouseEnter += (object _, MouseEventArgs _) =>
		{
			if (!item.Done)
			{
				Motion.Color(edge, accent, 120.0);
			}
		};
		border.MouseLeave += (object _, MouseEventArgs _) =>
		{
			if (!item.Done && !_busy.Contains(item.Id))
			{
				Motion.Color(edge, faint, 200.0);
			}
		};
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		GradientStop strikeStart = new GradientStop(WithAlpha(Ui.ColorOf("TextDim"), 220), item.Done ? 1 : 0);
		GradientStop strikeEnd = new GradientStop(Colors.Transparent, item.Done ? 1 : 0);
		Pen pen = new Pen(new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.5),
			EndPoint = new Point(1.0, 0.5),
			GradientStops = { strikeStart, strikeEnd }
		}, 1.3);
		TextBlock text = new TextBlock
		{
			Text = item.Text,
			FontSize = Ui.T(13.5),
			FontFamily = Ui.Body,
			TextWrapping = TextWrapping.Wrap,
			Opacity = (item.Done ? 0.5 : 1.0),
			TextDecorations = new TextDecorationCollection
			{
				new TextDecoration(TextDecorationLocation.Strikethrough, pen, 0.0, TextDecorationUnit.FontRecommended, TextDecorationUnit.FontRecommended)
			}
		}.Res(TextBlock.ForegroundProperty, "Text");
		FrameworkElement element2 = Meta(item);
		StackPanel words = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Background = Brushes.Transparent,
			ToolTip = (item.Done ? null : Ui.Tip("Double-click to edit"))
		};
		ToolTipService.SetInitialShowDelay(words, 1200);
		words.Children.Add(text);
		words.Children.Add(element2);
		Grid.SetColumn(words, 2);
		grid.Children.Add(words);
		border.Press(() =>
		{
			Toggle(item, row, fill, edge, tick, ripple, text, strikeStart, strikeEnd);
		}, 1.08, 0.86);
		words.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ClickCount == 2 && !item.Done)
			{
				e.Handled = true;
				int caret = item.Text.Length;
				TextPointer positionFromPoint = text.GetPositionFromPoint(e.GetPosition(text), snapToText: true);
				if (positionFromPoint != null)
				{
					caret = Math.Clamp(new TextRange(text.ContentStart, positionFromPoint).Text.Length, 0, item.Text.Length);
				}
				BeginEdit(item, row, words, caret);
			}
		};
		StackPanel actions = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Top,
			Margin = new Thickness(6.0, -3.0, 0.0, -3.0)
		};
		Border border2 = Action("\ue711", "Delete", () =>
		{
			Delete(item, row);
		});
		border2.Opacity = 0.0;
		actions.Children.Add(border2);
		Grid.SetColumn(actions, 3);
		grid.Children.Add(actions);
		Border grip = null;
		if (!item.Done && !item.Due.HasValue)
		{
			Grid grid3 = new Grid
			{
				Width = 6.0,
				Height = 10.0,
				VerticalAlignment = VerticalAlignment.Center,
				HorizontalAlignment = HorizontalAlignment.Center
			};
			for (int num2 = 0; num2 < 3; num2++)
			{
				for (int num3 = 0; num3 < 2; num3++)
				{
					grid3.Children.Add(new Ellipse
					{
						Width = 2.2,
						Height = 2.2,
						HorizontalAlignment = HorizontalAlignment.Left,
						VerticalAlignment = VerticalAlignment.Top,
						Margin = new Thickness((double)num3 * 3.8, (double)num2 * 3.9, 0.0, 0.0)
					}.Res(Shape.FillProperty, "TextFaint"));
				}
			}
			grip = new Border
			{
				Background = Brushes.Transparent,
				Cursor = Cursors.SizeAll,
				Opacity = 0.0,
				Child = grid3,
				ToolTip = Ui.Tip("Drag to reorder")
			};
			ToolTipService.SetInitialShowDelay(grip, 900);
			grid.Children.Add(grip);
		}
		SolidColorBrush wash = new SolidColorBrush(Colors.Transparent);
		Color rest = wash.Color;
		row.Background = wash;
		row.MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.Color(wash, (rest.A > 0) ? WithAlpha(accent, 36) : Color.FromArgb(16, byte.MaxValue, byte.MaxValue, byte.MaxValue), 120.0);
			foreach (UIElement child in actions.Children)
			{
				Motion.Fade(child, 1.0, 120.0);
			}
			if (grip != null)
			{
				Motion.Fade(grip, 1.0, 120.0);
			}
		};
		if (grip != null)
		{
			Draggable(row, grip);
		}
		row.MouseRightButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			e.Handled = true;
			RowMenu(item, row);
		};
		row.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Color(wash, rest, 200.0);
			foreach (UIElement child2 in actions.Children)
			{
				Motion.Fade(child2, 0.0);
			}
			if (grip != null && !_dragging)
			{
				Motion.Fade(grip, 0.0);
			}
		};
		return row;
	}

	private void RowMenu(TodoItem item, Border row)
	{
		DockWindow dock = Dock;
		List<MenuEntry> list = new List<MenuEntry>();
		if (!item.Done)
		{
			list.Add(new MenuEntry("\ue916", "Focus on this", () =>
			{
				Dismiss(instant: true);
				FocusTimer.Start(item.Text);
			}));
			list.Add(new MenuEntry("\ue735", item.Important ? "Not important" : "Important", () =>
			{
				Todos.SetImportant(item, !item.Important);
				Reopen();
			}));
			if (item.Due.HasValue || item.Repeat != null)
			{
				list.Add(new MenuEntry("\ue787", (item.Repeat == null) ? "Remove date" : "Remove date and repeat", () =>
				{
					Todos.ClearDate(item);
					Reopen();
				}));
			}
		}
		if (list.Count != 0)
		{
			MenuFlyout.Show(row, list, null, null, MenuFlyout.MouseX(row));
		}
		void Reopen()
		{
			Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
			{
				(dock ?? DockWindow.Current)?.OpenTodo();
			}));
		}
	}

	private static Border Action(string glyph, string tip, Action click, string brush = "TextDim")
	{
		Border border = new Border
		{
			Width = 26.0,
			Height = 26.0,
			CornerRadius = new CornerRadius(8.0),
			Child = Ui.Icon(glyph, 11.0, brush),
			ToolTip = Ui.Tip(tip)
		};
		return border.Press(click, 1.1, 0.86, border);
	}

	private void Draggable(Border row, Border grip)
	{
		grip.MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (e.ClickCount <= 1 && _busy.Count <= 0 && _cancelEdit == null)
			{
				e.Handled = true;
				_pressRow = row;
				_pressAt = e.GetPosition(_list);
				grip.CaptureMouse();
			}
		};
		grip.MouseMove += (object _, MouseEventArgs e) =>
		{
			if (_pressRow == row && !_dragging)
			{
				if (e.LeftButton != MouseButtonState.Pressed)
				{
					_pressRow = null;
					grip.ReleaseMouseCapture();
				}
				else if (Math.Abs(e.GetPosition(_list).Y - _pressAt.Y) > 4.0)
				{
					grip.ReleaseMouseCapture();
					StartDrag(row);
				}
			}
		};
		grip.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			if (!_dragging)
			{
				_pressRow = null;
				grip.ReleaseMouseCapture();
			}
		};
		row.MouseMove += (object _, MouseEventArgs e) =>
		{
			if (_pressRow == row)
			{
				if (e.LeftButton != MouseButtonState.Pressed)
				{
					_pressRow = null;
				}
				else
				{
					double num = e.GetPosition(_list).Y - _pressAt.Y;
					if (!_dragging && Math.Abs(num) > 4.0)
					{
						StartDrag(row);
					}
					if (_dragging)
					{
						DragTo(num);
					}
				}
			}
		};
		row.MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			if (_dragging)
			{
				e.Handled = true;
				DropDragged();
			}
			_pressRow = null;
		};
		row.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			if (_dragging)
			{
				DropDragged();
			}
		};
	}

	private void StartDrag(Border row)
	{
		TodoItem me = _openRows.FirstOrDefault(((TodoItem Item, Border Row) r) => r.Row == row).Item;
		_drag = ((me == null) ? new List<(TodoItem, Border)>() : _openRows.Where(((TodoItem Item, Border Row) r) => !r.Item.Due.HasValue && r.Item.Important == me.Important).ToList());
		_dragFrom = (_dragTo = _drag.FindIndex(((TodoItem Item, Border Row) r) => r.Row == row));
		if (_dragFrom < 0 || _drag.Count < 2)
		{
			_pressRow = null;
			return;
		}
		_dragging = true;
		_tops = _drag.Select(((TodoItem Item, Border Row) r) => r.Row.TranslatePoint(default, _list).Y).ToArray();
		_heights = _drag.Select(((TodoItem Item, Border Row) r) => r.Row.ActualHeight).ToArray();
		row.CaptureMouse();
		Panel.SetZIndex(row, 10);
		row.Res(Border.BackgroundProperty, "AccentSoft");
		row.Cursor = Cursors.SizeNS;
		Motion.Scale(row, 1.02, 260.0, Motion.Spring);
	}

	private void DragTo(double dy)
	{
		int count = _drag.Count;
		double num = _heights[_dragFrom];
		dy = Math.Clamp(dy, _tops[0] - _tops[_dragFrom] - 8.0, _tops[count - 1] + _heights[count - 1] - (_tops[_dragFrom] + num) + 8.0);
		TranslateTransform item = Motion.Fx(_drag[_dragFrom].Row).Move;
		item.BeginAnimation(TranslateTransform.YProperty, null);
		item.Y = dy;
		double num2 = _tops[_dragFrom] + dy + num / 2.0;
		int i;
		for (i = _dragFrom; i < count - 1 && _tops[i + 1] + _heights[i + 1] / 2.0 < num2; i++)
		{
		}
		while (i > 0 && _tops[i - 1] + _heights[i - 1] / 2.0 > num2)
		{
			i--;
		}
		if (i == _dragTo)
		{
			return;
		}
		_dragTo = i;
		for (int j = 0; j < count; j++)
		{
			if (j != _dragFrom)
			{
				double to;
				if (j > _dragFrom && j <= i)
				{
					to = 0.0 - num;
				}
				else
				{
					to = ((j < _dragFrom && j >= i) ? num : 0.0);
				}
				Motion.To(Motion.Fx(_drag[j].Row).Move, TranslateTransform.YProperty, to, 300.0, Motion.Spring);
			}
		}
	}

	private void DropDragged()
	{
		if (!_dragging)
		{
			return;
		}
		_dragging = false;
		_pressRow = null;
		(TodoItem, Border) tuple = _drag[_dragFrom];
		TodoItem item = tuple.Item1;
		Border row = tuple.Item2;
		int from = _dragFrom;
		int to = _dragTo;
		row.ReleaseMouseCapture();
		row.Cursor = null;
		Motion.Scale(row, 1.0, 260.0, Motion.Spring);
		double to2;
		if (to > from)
		{
			to2 = _tops[to] + _heights[to] - (_tops[from] + _heights[from]);
		}
		else
		{
			to2 = ((to < from) ? (_tops[to] - _tops[from]) : 0.0);
		}
		Motion.To(Motion.Fx(row).Move, TranslateTransform.YProperty, to2, 200.0, Motion.Out, () =>
		{
			Panel.SetZIndex(row, 0);
			if (from != to)
			{
				List<TodoItem> list = _drag.Select(((TodoItem Item, Border Row) r) => r.Item).ToList();
				list.RemoveAt(from);
				list.Insert(to, item);
				Todos.Reorder(list);
			}
			else
			{
				Render();
			}
		});
	}

	private void Toggle(TodoItem item, Border row, SolidColorBrush fill, SolidColorBrush edge, TextBlock tick, Ellipse ripple, TextBlock text, GradientStop strikeStart, GradientStop strikeEnd)
	{
		if (!_busy.Add(item.Id))
		{
			return;
		}
		Hold();
		bool done = !item.Done;
		Color accentColor = Ui.AccentColor;
		Motion.Color(fill, done ? accentColor : Colors.Transparent, done ? 160 : 220);
		Motion.Color(edge, done ? accentColor : Ui.ColorOf("TextFaint"));
		ScaleTransform item2 = Motion.Fx(tick).Scale;
		Motion.To(item2, ScaleTransform.ScaleXProperty, done ? 1.0 : 0.4, done ? 520 : 180, done ? Motion.Bouncy : Motion.Out);
		Motion.To(item2, ScaleTransform.ScaleYProperty, done ? 1.0 : 0.4, done ? 520 : 180, done ? Motion.Bouncy : Motion.Out);
		Motion.Fade(tick, done ? 1 : 0, done ? 120 : 160);
		if (done)
		{
			ScaleTransform item3 = Motion.Fx(ripple).Scale;
			Motion.To(item3, ScaleTransform.ScaleXProperty, 2.0, 480.0, Motion.Out, null, 1.0);
			Motion.To(item3, ScaleTransform.ScaleYProperty, 2.0, 480.0, Motion.Out, null, 1.0);
			Motion.To(ripple, UIElement.OpacityProperty, 0.0, 480.0, Motion.Out, null, 0.7);
		}
		Motion.To(strikeStart, GradientStop.OffsetProperty, done ? 1 : 0, 320.0, Motion.Smooth);
		Motion.To(strikeEnd, GradientStop.OffsetProperty, done ? 1 : 0, 320.0, Motion.Smooth);
		Motion.To(text, UIElement.OpacityProperty, done ? 0.5 : 1.0, 320.0);
		After(done ? 560 : 340, () =>
		{
			if (done)
			{
				ShowUndo("Task done");
			}
			Fold(row, () =>
			{
				_busy.Remove(item.Id);
				Todos.SetDone(item, done);
			});
		});
	}

	private void Change(TodoItem item, Border row, Action apply)
	{
		if (_busy.Add(item.Id))
		{
			Fold(row, () =>
			{
				_busy.Remove(item.Id);
				apply();
			});
		}
	}

	private void Delete(TodoItem item, Border row)
	{
		if (!_busy.Add(item.Id))
		{
			return;
		}
		Hold();
		bool last = Todos.Items.Count == 1;
		double h = row.ActualHeight;
		ShowUndo("Task deleted");
		if (!last)
		{
			Fold(row, Apply);
			return;
		}
		row.IsHitTestVisible = false;
		if (Motion.On)
		{
			Motion.Fade(row, 0.0, 160.0, Apply);
		}
		else
		{
			Apply();
		}
		void Apply()
		{
			_busy.Remove(item.Id);
			if (last)
			{
				_growFrom = h;
			}
			Todos.Remove(item);
		}
	}

	private void ClearDone()
	{
		if (_doneViews.Count == 0)
		{
			return;
		}
		Hold();
		int pending = _doneViews.Count;
		int num = Todos.Finished.Count();
		string message = ((num == 1) ? "Cleared 1 finished task" : $"Cleared {num} finished tasks");
		ShowUndo(message);
		foreach (FrameworkElement item in _doneViews.ToList())
		{
			Fold(item, () =>
			{
				if (--pending <= 0 && Todos.ClearFinished() == 0)
				{
					HideUndo();
				}
			});
		}
	}

	private static void Fold(FrameworkElement view, Action done)
	{
		view.IsHitTestVisible = false;
		double actualHeight = view.ActualHeight;
		if (!Motion.On || actualHeight <= 0.0)
		{
			done();
			return;
		}
		Motion.To(view, FrameworkElement.HeightProperty, 0.0, 220.0, Motion.Out, done, actualHeight);
		Motion.To(view, UIElement.OpacityProperty, 0.0, 150.0);
	}

	private void Grow(FrameworkElement view, double from = 0.0)
	{
		if (!Motion.On)
		{
			return;
		}
		double width = ((_list.ActualWidth > 0.0) ? _list.ActualWidth : 380.0);
		view.BeginAnimation(FrameworkElement.HeightProperty, null);
		view.Height = double.NaN;
		view.Measure(new Size(width, double.PositiveInfinity));
		double num = view.DesiredSize.Height - view.Margin.Top - view.Margin.Bottom;
		if (!(num <= 0.0))
		{
			Motion.To(view, FrameworkElement.HeightProperty, num, 300.0, Motion.Smooth, () =>
			{
				view.BeginAnimation(FrameworkElement.HeightProperty, null);
				view.Height = double.NaN;
			}, from);
			Motion.To(view, UIElement.OpacityProperty, 1.0, (from > 0.0) ? 220 : 260, Motion.Out, null, 0.0);
			Motion.To(Motion.Fx(view).Move, TranslateTransform.YProperty, 0.0, 460.0, Motion.Spring, null, (from > 0.0) ? (-3) : (-6));
		}
	}

	private static void After(double ms, Action act)
	{
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(Motion.On ? ms : 1.0)
		};
		timer.Tick += (object? _, EventArgs _) =>
		{
			timer.Stop();
			act();
		};
		timer.Start();
	}

	private void BeginEdit(TodoItem item, Border row, StackPanel words, int caret)
	{
		_cancelEdit?.Invoke();
		Brush background = row.Background;
		TextBlock text = (TextBlock)words.Children[0];
		TextBox box = new TextBox
		{
			Text = item.Text,
			MaxLength = 400,
			TextWrapping = TextWrapping.Wrap,
			Margin = new Thickness(-2.0, 0.0, -2.0, 0.0),
			Padding = new Thickness(0.0)
		};
		box.SetResourceReference(FrameworkElement.StyleProperty, "Search");
		box.FontSize = text.FontSize;
		box.FontFamily = text.FontFamily;
		box.FontWeight = text.FontWeight;
		Border underline = new Border
		{
			Height = 1.5,
			CornerRadius = new CornerRadius(1.0),
			Margin = new Thickness(0.0, 3.0, 0.0, 0.0)
		}.Res(Border.BackgroundProperty, "Accent");
		int index = words.Children.IndexOf(text);
		words.Children.RemoveAt(index);
		words.Children.Insert(index, box);
		words.Children.Insert(index + 1, underline);
		row.Res(Border.BackgroundProperty, "AccentSoft");
		bool finished = false;
		_cancelEdit = () =>
		{
			End(save: false);
		};
		box.PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				End(save: true);
				e.Handled = true;
			}
		};
		box.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			End(save: true);
		};
		box.Focus();
		box.CaretIndex = caret;
		void End(bool save)
		{
			if (!finished)
			{
				finished = true;
				_cancelEdit = null;
				string text2 = box.Text;
				if (save && text2.Trim().Length > 0 && text2.Trim() != item.Text)
				{
					Todos.Edit(item, text2);
					_input.Focus();
				}
				else
				{
					words.Children.Remove(underline);
					words.Children.Remove(box);
					words.Children.Insert(index, text);
					row.Background = background;
					_input.Focus();
				}
			}
		}
	}

	private void Hold()
	{
		if (!_held && IsOpen && IsMouseOver && !(_body.ActualHeight <= 0.0))
		{
			_held = true;
			double actualHeight = _body.ActualHeight;
			_body.BeginAnimation(FrameworkElement.HeightProperty, null);
			_body.Height = actualHeight;
		}
	}

	private void Release(bool instant = false)
	{
		if (!_held)
		{
			return;
		}
		_held = false;
		double actualHeight = _body.ActualHeight;
		_body.BeginAnimation(FrameworkElement.HeightProperty, null);
		_body.Height = double.NaN;
		if (instant || !Motion.On || !IsOpen)
		{
			return;
		}
		_body.Measure(new Size(_body.ActualWidth, double.PositiveInfinity));
		double height = _body.DesiredSize.Height;
		if (Math.Abs(height - actualHeight) < 1.0)
		{
			return;
		}
		Motion.To(_body, FrameworkElement.HeightProperty, height, 300.0, Motion.Smooth, () =>
		{
			if (!_held)
			{
				_body.BeginAnimation(FrameworkElement.HeightProperty, null);
				_body.Height = double.NaN;
			}
		}, actualHeight);
	}

	private void ShowUndo(string message)
	{
		_undoText.Text = message;
		_undoTimer.Stop();
		_undoTimer.Start();
		if (_undoBar.Visibility != Visibility.Visible || _undoHiding)
		{
			double num = ((_undoBar.Visibility == Visibility.Visible) ? _undoBar.ActualHeight : 0.0);
			_undoHiding = false;
			_undoBar.Visibility = Visibility.Visible;
			if (Motion.On && IsOpen)
			{
				Grow(_undoBar, num);
				return;
			}
			_undoBar.BeginAnimation(FrameworkElement.HeightProperty, null);
			_undoBar.BeginAnimation(UIElement.OpacityProperty, null);
			_undoBar.Height = double.NaN;
			_undoBar.Opacity = 1.0;
		}
	}

	private void HideUndo(bool instant = false)
	{
		_undoTimer.Stop();
		if (_undoBar.Visibility != Visibility.Visible)
		{
			return;
		}
		if (instant || !Motion.On || !IsOpen)
		{
			Gone();
			return;
		}
		_undoHiding = true;
		Motion.To(_undoBar, FrameworkElement.HeightProperty, 0.0, 220.0, Motion.Out, () =>
		{
			if (_undoHiding)
			{
				Gone();
			}
		}, _undoBar.ActualHeight);
		Motion.To(_undoBar, UIElement.OpacityProperty, 0.0, 150.0);
		void Gone()
		{
			_undoHiding = false;
			_undoBar.BeginAnimation(FrameworkElement.HeightProperty, null);
			_undoBar.BeginAnimation(UIElement.OpacityProperty, null);
			_undoBar.Height = double.NaN;
			_undoBar.Opacity = 1.0;
			_undoBar.Visibility = Visibility.Collapsed;
		}
	}

	private static string When(DateTime t, bool lower = false)
	{
		TimeSpan timeSpan = DateTime.Now - t;
		string text;
		if (timeSpan.TotalMinutes < 1.0)
		{
			text = "Just now";
		}
		else if (timeSpan.TotalMinutes < 60.0)
		{
			text = $"{(int)timeSpan.TotalMinutes} min ago";
		}
		else if (t.Date == DateTime.Today)
		{
			text = $"Today, {t:t}";
		}
		else if (t.Date == DateTime.Today.AddDays(-1.0))
		{
			text = $"Yesterday, {t:t}";
		}
		else
		{
			text = ((timeSpan.TotalDays < 6.0) ? $"{t:ddd}, {t:t}" : t.ToString("d MMM"));
		}
		if (!lower || (!text.StartsWith("Just") && !text.StartsWith("Today") && !text.StartsWith("Yesterday")))
		{
			return text;
		}
		return char.ToLowerInvariant(text[0]) + text.Substring(1);
	}

	private static Color WithAlpha(Color c, byte a)
	{
		return Color.FromArgb(a, c.R, c.G, c.B);
	}

	private static Border TextLink(string text, Action click, bool accent = false)
	{
		TextBlock textBlock = Ui.Label(text, 12.5, accent ? "AccentText" : "TextDim", accent);
		textBlock.IsHitTestVisible = false;
		Border border = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
			Child = textBlock,
			VerticalAlignment = VerticalAlignment.Center
		};
		return border.Press(click, 1.03, 0.95, border);
	}
}
