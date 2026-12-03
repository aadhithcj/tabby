using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Tabby.Dock;

internal sealed class OcrOverlay : Window
{
	private static OcrOverlay? _activeSnip;

	private static OcrPreviewWindow? _activePreview;

	private readonly BitmapSource _shot;

	private readonly int _leftPx;

	private readonly int _topPx;

	private readonly int _widthPx;

	private readonly int _heightPx;

	private readonly Canvas _canvas;

	private readonly Path _scrim;

	private readonly Rectangle _selectionBox;

	private readonly Border _sizeBadge;

	private readonly TextBlock _sizeLabel;

	private readonly Border _hintPill;

	private Point _start;

	private Rect _selDip;

	private bool _dragging;

	private bool _processing;

	public static async void CaptureFromScreen()
	{
		if (_activeSnip != null)
		{
			_activeSnip.Activate();
			return;
		}
		if (_activePreview != null)
		{
			_activePreview.Close();
			_activePreview = null;
		}
		Flyout.Open?.Dismiss(instant: true);
		await Task.Delay(55);
		BitmapSource? shot = ScreenOcr.CaptureVirtualScreen(out int leftPx, out int topPx, out int widthPx, out int heightPx);
		if (shot == null)
		{
			return;
		}
		OcrOverlay overlay = new OcrOverlay(shot, leftPx, topPx, widthPx, heightPx);
		_activeSnip = overlay;
		overlay.Show();
		overlay.Activate();
	}

	private OcrOverlay(BitmapSource shot, int leftPx, int topPx, int widthPx, int heightPx)
	{
		_shot = shot;
		_leftPx = leftPx;
		_topPx = topPx;
		_widthPx = widthPx;
		_heightPx = heightPx;

		WindowStyle = WindowStyle.None;
		ResizeMode = ResizeMode.NoResize;
		ShowInTaskbar = false;
		Topmost = true;
		WindowStartupLocation = WindowStartupLocation.Manual;
		Background = Brushes.Black;
		Cursor = Cursors.Cross;

		Win32.Display primary = Win32.DisplayOf(Win32.PrimaryMonitorHandle());
		double scale = Math.Max(1.0, primary.Scale);
		Left = leftPx / scale;
		Top = topPx / scale;
		Width = widthPx / scale;
		Height = heightPx / scale;

		Grid root = new Grid();
		root.Children.Add(new Image
		{
			Source = _shot,
			Stretch = Stretch.Fill,
			IsHitTestVisible = false
		});

		_canvas = new Canvas
		{
			Background = Brushes.Transparent
		};
		_scrim = new Path
		{
			Fill = new SolidColorBrush(Color.FromArgb(128, 8, 10, 14)),
			IsHitTestVisible = false
		};
		_canvas.Children.Add(_scrim);

		_selectionBox = new Rectangle
		{
			Stroke = new SolidColorBrush(Color.FromRgb(74, 222, 128)),
			StrokeThickness = 1.8,
			Fill = Brushes.Transparent,
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false
		};
		_canvas.Children.Add(_selectionBox);

		_sizeLabel = Ui.Label("", 11.0, "Text", bold: true);
		_sizeBadge = new Border
		{
			CornerRadius = new CornerRadius(7.0),
			Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
			Background = new SolidColorBrush(Color.FromArgb(220, 18, 20, 26)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)),
			BorderThickness = new Thickness(1.0),
			Child = _sizeLabel,
			Visibility = Visibility.Collapsed,
			IsHitTestVisible = false
		};
		_canvas.Children.Add(_sizeBadge);

		TextBlock hintIcon = Ui.Icon("\ue8a7", 13.0, "AccentText");
		hintIcon.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		TextBlock hintText = Ui.Label("Drag across text to extract · Esc to cancel", 12.5, "Text", bold: true);
		StackPanel hintRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		hintRow.Children.Add(hintIcon);
		hintRow.Children.Add(hintText);
		_hintPill = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(14.0, 8.0, 14.0, 8.0),
			Background = new SolidColorBrush(Color.FromArgb(232, 18, 20, 26)),
			BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255)),
			BorderThickness = new Thickness(1.0),
			Child = hintRow,
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Top,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 28.0, 0.0, 0.0),
			Effect = Ui.Shadow(20.0)
		};

		root.Children.Add(_canvas);
		root.Children.Add(_hintPill);
		Content = root;

		SourceInitialized += (_, _) =>
		{
			nint hwnd = new WindowInteropHelper(this).Handle;
			Win32.SetWindowPos(hwnd, Win32.HwndTopmost, _leftPx, _topPx, _widthPx, _heightPx, 0x0010u);
		};
		Loaded += (_, _) => UpdateScrim(Rect.Empty);
		SizeChanged += (_, _) => UpdateScrim(_selDip);
		KeyDown += (_, e) =>
		{
			if (e.Key == Key.Escape)
			{
				Close();
			}
		};
		MouseRightButtonUp += (_, _) =>
		{
			if (!_processing)
			{
				Close();
			}
		};
		_canvas.MouseLeftButtonDown += OnDown;
		_canvas.MouseMove += OnMove;
		_canvas.MouseLeftButtonUp += OnUp;
		Closed += (_, _) =>
		{
			if (_activeSnip == this)
			{
				_activeSnip = null;
			}
		};
	}

	private void OnDown(object sender, MouseButtonEventArgs e)
	{
		if (_processing)
		{
			return;
		}
		_dragging = true;
		_start = e.GetPosition(_canvas);
		_selDip = new Rect(_start, new Size(0.0, 0.0));
		_canvas.CaptureMouse();
		UpdateSelectionVisual();
	}

	private void OnMove(object sender, MouseEventArgs e)
	{
		if (!_dragging || _processing)
		{
			return;
		}
		Point cur = e.GetPosition(_canvas);
		double x = Math.Min(_start.X, cur.X);
		double y = Math.Min(_start.Y, cur.Y);
		double w = Math.Abs(cur.X - _start.X);
		double h = Math.Abs(cur.Y - _start.Y);
		_selDip = new Rect(x, y, w, h);
		UpdateSelectionVisual();
	}

	private async void OnUp(object sender, MouseButtonEventArgs e)
	{
		if (!_dragging || _processing)
		{
			return;
		}
		_dragging = false;
		if (_canvas.IsMouseCaptured)
		{
			_canvas.ReleaseMouseCapture();
		}
		if (_selDip.Width < 8.0 || _selDip.Height < 8.0)
		{
			_selDip = Rect.Empty;
			UpdateSelectionVisual();
			return;
		}
		_processing = true;
		Cursor = Cursors.Wait;
		_sizeLabel.Text = "Reading text…";

		double sx = _shot.PixelWidth / Math.Max(1.0, _canvas.ActualWidth);
		double sy = _shot.PixelHeight / Math.Max(1.0, _canvas.ActualHeight);
		Int32Rect cropRect = new Int32Rect(
			(int)Math.Round(_selDip.X * sx),
			(int)Math.Round(_selDip.Y * sy),
			Math.Max(1, (int)Math.Round(_selDip.Width * sx)),
			Math.Max(1, (int)Math.Round(_selDip.Height * sy)));
		BitmapSource cropped = ScreenOcr.Crop(_shot, cropRect);
		string text = await ScreenOcr.RecognizeAsync(cropped);

		Close();
		OcrPreviewWindow preview = new OcrPreviewWindow(cropped, text);
		_activePreview = preview;
		preview.Closed += (_, _) =>
		{
			if (_activePreview == preview)
			{
				_activePreview = null;
			}
		};
		preview.Show();
		preview.Activate();
	}

	private void UpdateSelectionVisual()
	{
		UpdateScrim(_selDip);
		if (_selDip.IsEmpty || _selDip.Width < 2.0 || _selDip.Height < 2.0)
		{
			_selectionBox.Visibility = Visibility.Collapsed;
			_sizeBadge.Visibility = Visibility.Collapsed;
			return;
		}
		_selectionBox.Visibility = Visibility.Visible;
		_selectionBox.Width = _selDip.Width;
		_selectionBox.Height = _selDip.Height;
		Canvas.SetLeft(_selectionBox, _selDip.X);
		Canvas.SetTop(_selectionBox, _selDip.Y);

		double sx = _shot.PixelWidth / Math.Max(1.0, _canvas.ActualWidth);
		double sy = _shot.PixelHeight / Math.Max(1.0, _canvas.ActualHeight);
		int pxW = Math.Max(1, (int)Math.Round(_selDip.Width * sx));
		int pxH = Math.Max(1, (int)Math.Round(_selDip.Height * sy));
		_sizeLabel.Text = $"{pxW} × {pxH}";
		_sizeBadge.Visibility = Visibility.Visible;
		double bx = Math.Min(Math.Max(8.0, _selDip.X), Math.Max(8.0, _canvas.ActualWidth - 110.0));
		double by = (_selDip.Y >= 32.0) ? (_selDip.Y - 28.0) : Math.Min(_canvas.ActualHeight - 30.0, _selDip.Bottom + 6.0);
		Canvas.SetLeft(_sizeBadge, bx);
		Canvas.SetTop(_sizeBadge, by);
	}

	private void UpdateScrim(Rect cutout)
	{
		double w = _canvas.ActualWidth;
		double h = _canvas.ActualHeight;
		if (w <= 0.0 || h <= 0.0)
		{
			return;
		}
		RectangleGeometry outer = new RectangleGeometry(new Rect(0.0, 0.0, w, h));
		if (cutout.IsEmpty || cutout.Width < 1.0 || cutout.Height < 1.0)
		{
			_scrim.Data = outer;
		}
		else
		{
			_scrim.Data = new CombinedGeometry(GeometryCombineMode.Exclude, outer, new RectangleGeometry(cutout));
		}
	}

	private sealed class OcrPreviewWindow : Window
	{
		public OcrPreviewWindow(BitmapSource previewImage, string recognizedText)
		{
			bool hasText = !string.IsNullOrWhiteSpace(recognizedText);
			WindowStyle = WindowStyle.None;
			AllowsTransparency = true;
			Background = Brushes.Transparent;
			ResizeMode = ResizeMode.NoResize;
			SizeToContent = SizeToContent.Height;
			Width = 420.0;
			Topmost = true;
			ShowInTaskbar = false;

			Win32.Display disp = DockWindow.Current?.Display ?? Win32.DisplayOf(Win32.PrimaryMonitorHandle());
			double s = Math.Max(1.0, disp.Scale);
			double workW = disp.Work.Width / s;
			double workH = disp.Work.Height / s;
			Left = disp.Work.Left / s + (workW - Width) / 2.0;
			Top = disp.Work.Top / s + Math.Max(40.0, (workH - 360.0) / 2.0);

			Border card = new Border
			{
				CornerRadius = new CornerRadius(16.0),
				BorderThickness = new Thickness(1.0),
				Padding = new Thickness(16.0, 14.0, 16.0, 14.0),
				Margin = new Thickness(18.0),
				Effect = Ui.Shadow(28.0)
			}.Res(Border.BackgroundProperty, "Card").Res(Border.BorderBrushProperty, "IslandEdge");

			StackPanel stack = new StackPanel();

			TextBlock closeGlyph = Ui.Icon("\ue711", 11.0, "TextDim");
			Border closeBtn = new Border
			{
				Width = 26.0,
				Height = 26.0,
				CornerRadius = new CornerRadius(8.0),
				Child = closeGlyph,
				ToolTip = Ui.Tip("Close")
			};
			closeBtn.Press(Close, 1.08, 0.9, closeBtn);
			(Grid header, Border badge, TextBlock sub) = PanelParts.Header("\ue8a7", "Extracted text", closeBtn);
			PanelParts.PaintBadge(badge, hasText);
			int lineCount = hasText ? recognizedText.Split('\n').Length : 0;
			sub.Text = hasText ? $"{recognizedText.Length:N0} chars · {lineCount} {(lineCount == 1 ? "line" : "lines")}" : "No text detected in that region";
			stack.Children.Add(header);

			Border thumb = new Border
			{
				CornerRadius = new CornerRadius(10.0),
				BorderThickness = new Thickness(1.0),
				ClipToBounds = true,
				Margin = new Thickness(0.0, 4.0, 0.0, 10.0),
				MaxHeight = 82.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				Child = new Image
				{
					Source = previewImage,
					Stretch = Stretch.Uniform,
					MaxHeight = 80.0
				}
			}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
			stack.Children.Add(thumb);

			TextBox box = new TextBox
			{
				Text = hasText ? recognizedText : "",
				AcceptsReturn = true,
				TextWrapping = TextWrapping.Wrap,
				MinHeight = 88.0,
				MaxHeight = 220.0,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Padding = new Thickness(10.0, 8.0, 10.0, 8.0),
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0.0),
				FontSize = Ui.T(12.5),
				CaretBrush = Brushes.White
			};
			box.SetResourceReference(Control.ForegroundProperty, "Text");
			if (!hasText)
			{
				box.IsReadOnly = true;
				box.Text = "Try selecting a clearer or slightly larger region around the text.";
				box.SetResourceReference(Control.ForegroundProperty, "TextFaint");
			}
			Border boxWrap = new Border
			{
				CornerRadius = new CornerRadius(11.0),
				BorderThickness = new Thickness(1.0),
				Margin = new Thickness(0.0, 0.0, 0.0, 12.0),
				Child = box
			}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
			stack.Children.Add(boxWrap);

			Grid footer = new Grid();
			footer.ColumnDefinitions.Add(new ColumnDefinition());
			footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			footer.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			Border retake = ActionPill("Retake", () =>
			{
				Close();
				CaptureFromScreen();
			}, accent: false);
			retake.HorizontalAlignment = HorizontalAlignment.Left;
			footer.Children.Add(retake);

			Border cancel = ActionPill("Cancel", Close, accent: false);
			cancel.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			Grid.SetColumn(cancel, 1);
			footer.Children.Add(cancel);

			if (hasText)
			{
				Border copy = ActionPill("Copy text", CopyAndClose, accent: true);
				Grid.SetColumn(copy, 2);
				footer.Children.Add(copy);
			}
			stack.Children.Add(footer);

			card.Child = stack;
			Content = card;

			KeyDown += (_, e) =>
			{
				if (e.Key == Key.Escape)
				{
					Close();
					e.Handled = true;
				}
				else if (hasText && e.Key == Key.Enter && (Keyboard.Modifiers & ModifierKeys.Control) != 0)
				{
					CopyAndClose();
					e.Handled = true;
				}
			};
			Loaded += (_, _) =>
			{
				if (hasText)
				{
					box.Focus();
					box.SelectAll();
				}
			};

			void CopyAndClose()
			{
				string val = box.Text ?? "";
				if (val.Length > 0)
				{
					try
					{
						Clipboard.SetText(val);
					}
					catch (Exception ex)
					{
						App.Log(ex);
					}
				}
				Close();
			}
		}

		private static Border ActionPill(string label, Action click, bool accent)
		{
			TextBlock tb = Ui.Label(label, 12.0, accent ? "Text" : "TextDim", bold: accent);
			tb.HorizontalAlignment = HorizontalAlignment.Center;
			Border b = new Border
			{
				Height = 32.0,
				CornerRadius = new CornerRadius(9.0),
				Padding = new Thickness(14.0, 0.0, 14.0, 0.0),
				BorderThickness = new Thickness(1.0),
				Child = tb,
				VerticalAlignment = VerticalAlignment.Center
			};
			if (accent)
			{
				b.Res(Border.BackgroundProperty, "Accent");
				b.Res(Border.BorderBrushProperty, "Accent");
			}
			else
			{
				b.Res(Border.BackgroundProperty, "Field");
				b.Res(Border.BorderBrushProperty, "IslandEdge");
			}
			return b.Press(click, 1.03, 0.95, accent ? null : b);
		}
	}
}
