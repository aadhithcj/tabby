using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Tabby.Dock;

public sealed class TodoIsland : IslandButton, IDisposable
{
	public const string Hotkey = "Ctrl+Alt+T";

	private readonly TextBlock _count;

	private readonly TextBlock _unit;

	private readonly TextBlock _next;

	private readonly Border _glow;

	private readonly Border _track;

	private readonly Border _fill;

	private readonly double _trackWidth;

	private readonly Grid _wall = new Backdrop
	{
		IsHitTestVisible = false
	};

	private string _wallKey = "-";

	private readonly bool _showNext;

	private Brush _dotBrush = Brushes.White;

	private readonly Ellipse _dot;

	public TodoIsland(IDockLayout s, Metrics m)
		: base(m)
	{
		double island = m.Island;
		double num;
		if (DockWindow.Compacting)
		{
			num = 1.9;
		}
		else
		{
			string todoSize = s.TodoSize;
			num = ((todoSize == "S") ? 2.2 : ((!(todoSize == "L")) ? 3.6 : 5.0));
		}
		double num2 = (Width = Math.Round(island * num));
		_showNext = s.TodoShowNext && !DockWindow.Compacting;
		_glow = new Border
		{
			CornerRadius = new CornerRadius(Math.Max(0.0, m.Radius - 1.0)),
			IsHitTestVisible = false
		};
		Body.Children.Insert(0, _glow);
		double corner = Math.Max(0.0, m.Radius - 1.0);
		_wall.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			_wall.Clip = new RectangleGeometry(new Rect(e.NewSize), corner, corner);
		};
		Body.Children.Insert(0, _wall);
		double num4 = Math.Round(m.Island * 0.28);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			HorizontalAlignment = HorizontalAlignment.Center,
			IsHitTestVisible = false,
			Margin = new Thickness(num4 - 2.0, 0.0, num4 - 2.0, 3.0)
		};
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		_count = Ui.DockLabel("", m.Font + 1.5, "Text", bold: true, display: true);
		_unit = Ui.DockLabel("", m.Font - 2.5, "TextDim");
		_unit.VerticalAlignment = VerticalAlignment.Bottom;
		_unit.Margin = new Thickness(4.0, 0.0, 0.0, 1.5);
		stackPanel2.Children.Add(_count);
		stackPanel2.Children.Add(_unit);
		_next = Ui.DockLabel("", m.Font - 3.0, "TextDim");
		_next.TextAlignment = TextAlignment.Center;
		double num5 = Math.Max(4.0, Math.Round(m.Font * 0.36));
		_dot = new Ellipse
		{
			Width = num5,
			Height = num5,
			Margin = new Thickness(0.0, 1.0, 5.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			Visibility = Visibility.Collapsed
		};
		DockPanel dockPanel = new DockPanel
		{
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, -1.0, 0.0, 0.0),
			MaxWidth = num2 - num4 * 2.0 + 4.0
		};
		dockPanel.Children.Add(_dot);
		dockPanel.Children.Add(_next);
		stackPanel.Children.Add(stackPanel2);
		if (_showNext)
		{
			stackPanel.Children.Add(dockPanel);
		}
		Body.Children.Add(stackPanel);
		double num6 = Math.Round(m.Radius * 0.7);
		_trackWidth = num2 - 2.0 - num6 * 2.0;
		_fill = new Border
		{
			Height = 2.5,
			Width = 0.0,
			CornerRadius = new CornerRadius(1.25),
			HorizontalAlignment = HorizontalAlignment.Left
		};
		_track = new Border
		{
			Height = 2.5,
			CornerRadius = new CornerRadius(1.25),
			VerticalAlignment = VerticalAlignment.Bottom,
			IsHitTestVisible = false,
			Margin = new Thickness(num6, 0.0, num6, 5.0),
			Background = new SolidColorBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			Child = _fill
		};
		Body.Children.Add(_track);
		ToolTip = Ui.Tip("To-do", null, "Ctrl+Alt+T");
		Motion.Fx(_count, 0.5, 1.0);
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(_count, 1.1, 460.0, Motion.Bouncy);
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(_count, 1.0, 460.0, Motion.Spring);
		};
		Todos.Changed += Update;
		Recolor();
		Update();
	}

	public void Recolor()
	{
		DockSettings dockSettings = DockWindow.Current?.Settings;
		Color color = ((dockSettings != null && dockSettings.IslandTints.TryGetValue("todo", out string value) && value.Length > 0) ? ThemeManager.Hex(value) : Ui.AccentColor);
		Color color2 = ThemeManager.Lighten(color, 0.35);
		_glow.Background = Frozen(new LinearGradientBrush(new GradientStopCollection
		{
			new GradientStop(Color.FromArgb(86, color2.R, color2.G, color2.B), 0.0),
			new GradientStop(Color.FromArgb(34, color.R, color.G, color.B), 0.55),
			new GradientStop(Color.FromArgb(10, color.R, color.G, color.B), 1.0)
		}, new Point(0.0, 0.0), new Point(1.0, 1.0)));
		_fill.Background = Frozen(new LinearGradientBrush(color2, color, 0.0));
		_dotBrush = Frozen(new SolidColorBrush(color2));
		PaintWall();
		Update();
	}

	private void PaintWall()
	{
		bool flag = ThemeManager.MinimalFor(this);
		bool flag2 = DockWindow.Current?.Settings.TodoWallAdaptive ?? false;
		string text = TodoPanel.WallKey() + (flag ? "|min" : "") + (flag2 ? "|adapt" : "");
		if (text == _wallKey)
		{
			return;
		}
		_wallKey = text;
		_wall.Children.Clear();
		string text2 = DockWindow.Current?.Settings.TodoWallpaper ?? "";
		FrameworkElement frameworkElement = ((flag & flag2) ? null : TodoPanel.WallArt());
		if (flag && frameworkElement == null)
		{
			_glow.Visibility = Visibility.Collapsed;
			return;
		}
		_glow.Visibility = ((frameworkElement != null || !(text2 != "plain")) ? Visibility.Collapsed : Visibility.Visible);
		if (frameworkElement != null)
		{
			_wall.Children.Add(frameworkElement);
			if (!text2.StartsWith("color:"))
			{
				_wall.Children.Add(new Border
				{
					Background = Frozen(new LinearGradientBrush(new GradientStopCollection
					{
						new GradientStop(Color.FromArgb(170, 0, 0, 0), 0.0),
						new GradientStop(Color.FromArgb(110, 0, 0, 0), 0.6),
						new GradientStop(Color.FromArgb(40, 0, 0, 0), 1.0)
					}, new Point(0.0, 0.0), new Point(1.0, 0.0)))
				});
			}
		}
	}

	private static Brush Frozen(Brush b)
	{
		b.Freeze();
		return b;
	}

	private void Update()
	{
		int openCount = Todos.OpenCount;
		int count = Todos.Items.Count;
		TodoItem next = Todos.Next;
		if (openCount > 0)
		{
			_count.Text = openCount.ToString();
			_unit.Text = "to do";
			_next.Text = next.Text;
			DateTime? due = next.Due;
			ToolTip = Ui.Tip("To-do", (!due.HasValue) ? next.Text : string.Concat(str2: TodoParse.Describe(due.GetValueOrDefault(), next.HasTime), str0: next.Text, str1: " · "), "Ctrl+Alt+T");
			_dot.Fill = (next.Late ? ((Brush)Application.Current.Resources["Danger"]) : _dotBrush);
		}
		else
		{
			_count.Text = ((count > 0) ? "All done" : "To-do");
			_unit.Text = "";
			_next.Text = ((count > 0) ? "Nice work" : "Ctrl+Alt+T");
			ToolTip = Ui.Tip("To-do", null, "Ctrl+Alt+T");
		}
		_dot.Visibility = ((openCount <= 0) ? Visibility.Collapsed : Visibility.Visible);
		_track.Visibility = ((count <= 0) ? Visibility.Collapsed : Visibility.Visible);
		double to = ((count == 0) ? 0.0 : (_trackWidth * (double)(count - openCount) / (double)count));
		Motion.To(_fill, FrameworkElement.WidthProperty, to, 600.0, Motion.Calm);
	}

	protected override void OnClick()
	{
		DockWindow.Of(this)?.OpenTodo(this);
	}

	public void Dispose()
	{
		Todos.Changed -= Update;
	}
}
