using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public sealed class CustomizePanel : Flyout
{
	private sealed record WidgetSpec(string Id, string Glyph, string Title, string Blurb, bool On, Action<bool> Set, FrameworkElement[] Settings);

	internal sealed record DockStyle(string Name, string Tagline, bool? Minimal, string Layout, string Size, bool Bold);

	private sealed class GradientBar : Grid
	{
		private readonly Border _track;

		private readonly Border _knob;

		private readonly Action<double, bool> _changed;

		private double _value;

		public GradientBar(Brush track, double value, Action<double, bool> changed)
		{
			_changed = changed;
			_value = Math.Clamp(value, 0.0, 1.0);
			Width = 170.0;
			Height = 22.0;
			Background = Brushes.Transparent;
			Cursor = Cursors.Hand;
			_track = new Border
			{
				Height = 10.0,
				CornerRadius = new CornerRadius(5.0),
				VerticalAlignment = VerticalAlignment.Center,
				Background = track,
				Margin = new Thickness(7.0, 0.0, 7.0, 0.0),
				BorderThickness = new Thickness(1.0),
				BorderBrush = new SolidColorBrush(Color.FromArgb(40, byte.MaxValue, byte.MaxValue, byte.MaxValue))
			};
			_knob = new Border
			{
				Width = 16.0,
				Height = 16.0,
				CornerRadius = new CornerRadius(8.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Center,
				BorderThickness = new Thickness(2.5),
				BorderBrush = Brushes.White,
				Background = new SolidColorBrush(Color.FromArgb(60, 0, 0, 0)),
				IsHitTestVisible = false,
				Effect = new DropShadowEffect
				{
					BlurRadius = 6.0,
					ShadowDepth = 1.0,
					Opacity = 0.5
				}
			};
			Children.Add(_track);
			Children.Add(_knob);
			SizeChanged += (object _, SizeChangedEventArgs _) =>
			{
				Place();
			};
			MouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
			{
				CaptureMouse();
				Drag(e, done: false);
				e.Handled = true;
			};
			MouseMove += (object _, MouseEventArgs e) =>
			{
				if (IsMouseCaptured)
				{
					Drag(e, done: false);
				}
			};
			MouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
			{
				if (IsMouseCaptured)
				{
					Drag(e, done: true);
					ReleaseMouseCapture();
					e.Handled = true;
				}
			};
		}

		public void Set(double value)
		{
			_value = Math.Clamp(value, 0.0, 1.0);
			Place();
		}

		public void SetTrack(Brush brush)
		{
			_track.Background = brush;
		}

		private void Drag(MouseEventArgs e, bool done)
		{
			double num = Math.Max(1.0, ActualWidth - 14.0);
			_value = Math.Clamp((e.GetPosition(this).X - 7.0) / num, 0.0, 1.0);
			Place();
			_changed(_value, done);
		}

		private void Place()
		{
			_knob.Margin = new Thickness(Math.Round(_value * Math.Max(0.0, ActualWidth - 14.0) - 1.0), 0.0, 0.0, 0.0);
		}
	}

	private sealed record Find(string Name, string? Hint = null, string? Words = null, string Kind = "row");

	private sealed record Spot(Find Find, FrameworkElement Target, string Tab, string? Section, Action? Before = null);

	private sealed record Hit(Spot Spot, double Score, int At, int Length);

	private sealed class GlowRing : Adorner
	{
		private readonly Brush _fill;

		private readonly Pen _edge;

		public GlowRing(UIElement target, Color accent)
			: base(target)
		{
			IsHitTestVisible = false;
			Opacity = 0.0;
			_fill = new SolidColorBrush(Color.FromArgb(30, accent.R, accent.G, accent.B));
			_fill.Freeze();
			_edge = new Pen(new SolidColorBrush(accent), 1.5);
			_edge.Freeze();
			Effect = new DropShadowEffect
			{
				Color = accent,
				BlurRadius = 16.0,
				ShadowDepth = 0.0,
				Opacity = 0.7
			};
		}

		protected override void OnRender(DrawingContext dc)
		{
			Rect rectangle = new Rect(AdornedElement.RenderSize);
			rectangle.Inflate(6.0, 2.0);
			dc.DrawRoundedRectangle(_fill, _edge, rectangle, 12.0, 12.0);
		}
	}

	private readonly DockWindow _dock;

	private readonly DockSettings _s;

	private readonly List<(ThemePreset Preset, Border Card)> _themeCards = new List<(ThemePreset, Border)>();

	private readonly List<(string Hex, Border Ring)> _accentRings = new List<(string, Border)>();

	private readonly List<(string Name, Border Card, Border Chip)> _lookCards = new List<(string, Border, Border)>();

	private readonly ScrollViewer _scroll = new ScrollViewer
	{
		VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
		Focusable = true,
		FocusVisualStyle = null
	};

	private readonly ContentControl _page = new ContentControl();

	private readonly Dictionary<string, StackPanel> _pages = new Dictionary<string, StackPanel>();

	private static readonly string[] Tabs;

	private FrameworkElement? _textSection;

	private string _seen = "";

	private TextBlock? _dockStatus;



	private string _updateKey = "";

	private static string? _widgetOpenId;

	public static readonly HashSet<string> WidgetCards;

	private static string? _showWidget;

	private Grid? _tileGrid;

	private readonly List<(Border Tile, WidgetSpec Spec)> _tiles = new List<(Border, WidgetSpec)>();

	private Border? _pressTile;

	private Point _tilePressAt;

	private Vector _tileShift;

	private bool _tileDragging;

	private int _tileFrom;

	private int _tileTo;

	private Point[] _tilePos = Array.Empty<Point>();

	internal static readonly DockStyle[] Styles;

	private readonly List<(DockStyle Style, Border Card)> _styleCards = new List<(DockStyle, Border)>();

	private (DockLayout Layout, bool Bold)? _styleUndo;

	private readonly Dictionary<string, (Border Item, TextBlock Icon, TextBlock Label)> _navItems = new Dictionary<string, (Border, TextBlock, TextBlock)>();

	private TextBlock? _pageTitle;

	private TextBlock? _pageSub;

	private StackPanel? _headWrap;

	private string? _screenPick;

	private string? _flash;

	private PresetUndo? _presetUndo;

	private string? _appliedName;

	private (DockPreset Preset, bool Everywhere)? _confirm;

	private (DockPreset Preset, int Index)? _deleted;

	private int _undoGen;

	private string? _editing;

	private string? _actionsFor;

	private string? _conflict;

	private string? _pendingName;

	private static string? _copiedCode;

	private const double UndoSeconds = 9.0;

	private DateTime _undoUntil;

	private DispatcherTimer? _undoTimer;

	private Border? _banner;

	private Border? _customSwatch;

	private FrameworkElement? _customPicker;

	private Slider? _tint;

	private const double FindNarrow = 128.0;

	private Border? _find;

	private TextBox? _findBox;

	private TextBlock? _findHint;

	private Border? _findClear;

	private Grid? _head;

	private FrameworkElement? _headTitle;

	private FrameworkElement? _headUpdate;

	private bool _searching;

	private double _scrollBefore;

	private readonly StackPanel _results = new StackPanel
	{
		Margin = new Thickness(20.0, 12.0, 16.0, 18.0)
	};

	private readonly List<(Border Row, Border Chip, TextBlock Glyph)> _hitRows = new List<(Border, Border, TextBlock)>();

	private List<Hit> _hits = new List<Hit>();

	private int _sel;

	private readonly Dictionary<FrameworkElement, Action> _unfold = new Dictionary<FrameworkElement, Action>();

	private static readonly string[] Tries;

	private static readonly Dictionary<string, string> Synonyms;

	private string _tab
	{
		get
		{
			return _s.CustomizeTab;
		}
		set
		{
			_s.CustomizeTab = value;
		}
	}

	private IDockLayout L => _dock.L;

	private IDockLayout E => _dock.EditLayout();

	private List<string> _moreOpen => _s.CustomizeMore;

	private double BarShare => Math.Clamp((L.BarWidth <= 0.0) ? 100.0 : L.BarWidth, 40.0, 100.0) / 100.0;

	public static bool StartSavingNext { get; set; }

	public CustomizePanel(DockWindow dock)
		: base(420.0)
	{
		_dock = dock;
		_s = dock.Settings;
		Card.Padding = new Thickness(0.0);
		FitHeight();
		Ui.SmoothScroll(_scroll);
		_scroll.Content = _page;
		HookSearchKeys();
		Build();
	}

	private void Build()
	{
		_themeCards.Clear();
		_accentRings.Clear();
		_lookCards.Clear();
		_styleCards.Clear();
		_pages.Clear();
		_unfold.Clear();
		_navItems.Clear();
		_page.Content = null;
		(_scroll.Parent as Panel)?.Children.Remove(_scroll);
		double maxW = Math.Max(560.0, (double)_dock.Display.Work.Width / Math.Max(0.5, _dock.Display.Scale) - 48.0);
		Card.Width = Math.Min(Math.Round(716.0 * Math.Max(1.0, Ui.PanelText)), maxW);

		Grid shell = new Grid();
		shell.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(198.0)
		});
		shell.ColumnDefinitions.Add(new ColumnDefinition());

		// Left navigation rail
		Border sidebar = new Border
		{
			CornerRadius = new CornerRadius(19.0, 0.0, 0.0, 19.0),
			BorderThickness = new Thickness(0.0, 0.0, 1.0, 0.0),
			Padding = new Thickness(12.0, 16.0, 12.0, 12.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "Divider");

		Grid railGrid = new Grid();
		railGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		railGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });
		railGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

		StackPanel railTop = new StackPanel();
		StackPanel brandRow = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(4.0, 0.0, 4.0, 12.0)
		};
		Logo brandLogo = new Logo(20.0);
		brandLogo.Margin = new Thickness(0.0, 0.0, 9.0, 0.0);
		brandRow.Children.Add(brandLogo);
		StackPanel brandText = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		brandText.Children.Add(Ui.Label("Tabby", 14.5, "Text", bold: true, display: true));
		string ver = Updater.Short(Updater.DockVersion);
		brandText.Children.Add(Ui.Label(string.IsNullOrWhiteSpace(ver) ? "Settings" : ("Settings · v" + ver), 11.0, "TextFaint"));
		brandRow.Children.Add(brandText);
		railTop.Children.Add(brandRow);

		if (Updater.Ready)
		{
			Border upd = Pill(UpdateLabel(), Updater.Install, small: true);
			upd.Res(Border.BackgroundProperty, "Accent");
			upd.HorizontalAlignment = HorizontalAlignment.Stretch;
			upd.Margin = new Thickness(0.0, 0.0, 0.0, 10.0);
			if (upd.Child is TextBlock tbUpd)
			{
				tbUpd.Foreground = Brushes.Black;
				tbUpd.FontWeight = FontWeights.SemiBold;
			}
			upd.ToolTip = Ui.Tip("Update", UpdateWhat());
			railTop.Children.Add(upd);
		}

		Border searchBar = FindBar();
		(searchBar.Parent as Panel)?.Children.Remove(searchBar);
		railTop.Children.Add(searchBar);
		railGrid.Children.Add(railTop);

		StackPanel navStack = new StackPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 8.0)
		};
		string[] tabs = Tabs;
		foreach (string tId in tabs)
		{
			navStack.Children.Add(NavButton(tId));
		}
		Grid.SetRow(navStack, 1);
		railGrid.Children.Add(navStack);

		StackPanel railFoot = new StackPanel();
		Border footDiv = Ui.Divider();
		footDiv.Margin = new Thickness(2.0, 4.0, 2.0, 8.0);
		railFoot.Children.Add(footDiv);
		Grid footRow = new Grid();
		footRow.ColumnDefinitions.Add(new ColumnDefinition());
		footRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		Border reloadBtn = RailAction("\ue72c", "Reload", () =>
		{
			Dismiss(instant: true);
			App.Reload();
		}, "Reload the dock");
		reloadBtn.HorizontalAlignment = HorizontalAlignment.Left;
		footRow.Children.Add(reloadBtn);
		Border quitBtn = RailAction("\ue7e8", "Quit", App.Quit, "Close Tabby Taskbar", danger: true);
		Grid.SetColumn(quitBtn, 1);
		footRow.Children.Add(quitBtn);
		railFoot.Children.Add(footRow);
		Grid.SetRow(railFoot, 2);
		railGrid.Children.Add(railFoot);

		sidebar.Child = railGrid;
		shell.Children.Add(sidebar);

		// Right workspace pane
		Grid workspace = new Grid();
		workspace.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
		workspace.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1.0, GridUnitType.Star) });

		StackPanel headWrap = (_headWrap = new StackPanel());
		StackPanel titleStack = new StackPanel
		{
			Margin = new Thickness(22.0, 18.0, 20.0, 12.0)
		};
		_pageTitle = Ui.Label("", 19.0, "Text", bold: true, display: true);
		_pageSub = Ui.Label("", 12.0, "TextFaint");
		_pageSub.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
		_pageSub.TextTrimming = TextTrimming.CharacterEllipsis;
		titleStack.Children.Add(_pageTitle);
		titleStack.Children.Add(_pageSub);
		headWrap.Children.Add(titleStack);

		Border banner = PresetBanner();
		if (banner != null)
		{
			banner.Margin = new Thickness(22.0, 0.0, 18.0, 10.0);
			headWrap.Children.Add(banner);
		}
		Border headDiv = Ui.Divider();
		headDiv.Margin = new Thickness(22.0, 0.0, 18.0, 0.0);
		headWrap.Children.Add(headDiv);
		workspace.Children.Add(headWrap);

		Grid.SetRow(_scroll, 1);
		workspace.Children.Add(_scroll);
		Grid.SetColumn(workspace, 1);
		shell.Children.Add(workspace);

		string[] sizes = new string[3] { "Small", "Medium", "Large" };
		Action action = () =>
		{
			E.Minimal = false;
			Save(rebuild: true);
		};
		(Border, Action) tuple = Stepper(() => Metrics.For(L).Icon, 12.0, 40.0, (double v) =>
		{
			E.IconPx = v;
			Save(rebuild: true);
		});
		Border item = tuple.Item1;
		Action iconRefresh = tuple.Item2;
		tuple = Stepper(() => Metrics.For(L).Font, 9.0, 18.0, (double v) =>
		{
			E.FontPx = v;
			Save(rebuild: true);
		});
		Border item2 = tuple.Item1;
		Action textRefresh = tuple.Item2;
		Action barRefresh = () =>
		{
		};
		tuple = Stepper(() => Math.Round(Metrics.For(L).Island), 26.0, 80.0, (double v) =>
		{
			E.IslandPx = v;
			Save(rebuild: true);
			barRefresh();
			iconRefresh();
		});
		Border item3 = tuple.Item1;
		Action islandRefresh = tuple.Item2;
		(Border View, Action Refresh) tuple2 = Stepper(() => Math.Round(Metrics.For(L).Bar), 28.0, 100.0, (double v) =>
		{
			E.BarPx = v;
			Save(rebuild: true);
		});
		Border item4 = tuple2.View;
		Action item5 = tuple2.Refresh;
		barRefresh = item5;

		StackPanel lookPage = Page("Look");
		lookPage.Children.Add(Ui.Section("THEMES"));
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 3,
			Margin = new Thickness(-3.0, 0.0, -3.0, 4.0)
		};
		uniformGrid.Children.Add(LookCard(null));
		Look[] list = Looks.List;
		foreach (Look look in list)
		{
			uniformGrid.Children.Add(Spotted(LookCard(look), look.Name, "A theme", "theme"));
		}
		lookPage.Children.Add(uniformGrid);
		PaintLooks();
		lookPage.Children.Add(GroupCard(
			Line("Island style", Ui.Segmented(new string[2] { "Glass", "Minimal" }, L.Minimal ? "Minimal" : "Glass", (string v) =>
			{
				E.Minimal = v == "Minimal";
				Save(rebuild: true);
				StaySoon();
			}), "Minimal hides island cards and separates groups with thin lines")));

		lookPage.Children.Add(Ui.Section("ACCENT & GLASS"));
		WrapPanel accentWrap = new WrapPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 6.0)
		};
		string[] accents = ThemeManager.Accents;
		foreach (string hex in accents)
		{
			accentWrap.Children.Add(AccentDot(hex));
		}
		lookPage.Children.Add(GroupCard(
			Line("Accent color", accentWrap, "Highlights active toggles and selections", stacked: true)));

		UniformGrid uniformGrid2 = new UniformGrid
		{
			Columns = 3,
			Margin = new Thickness(-3.0, 8.0, -3.0, 0.0)
		};
		ThemePreset[] presets = ThemeManager.Presets;
		foreach (ThemePreset themePreset in presets)
		{
			uniformGrid2.Children.Add(Spotted(ThemeCard(themePreset), themePreset.Name, "Glass color"));
		}
		uniformGrid2.Children.Add(ThemeCard(ThemeManager.Custom(_s.CustomColor)));
		lookPage.Children.Add(uniformGrid2);
		lookPage.Children.Add(_customPicker = CustomPicker());

		lookPage.Children.Add(_textSection = Ui.Section("TYPOGRAPHY"));
		lookPage.Children.Add(GroupCard(
			Line("Panel text", Ui.Segmented(new string[4] { "Small", "Default", "Large", "Larger" }, PanelTextName(_s.PanelText), (string v) =>
			{
				DockSettings s = _s;
				s.PanelText = v switch
				{
					"Small" => 0.92,
					"Large" => 1.1,
					"Larger" => 1.2,
					_ => 1.0,
				};
				Save();
				Flyout.ForgetAllBut(this);
				Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Rescale));
			}), "Customize, to-do, tray and flyouts"),
			Line("Dock text", item2, "Clock, water and to-do labels"),
			Line("Bold dock text", Ui.Switch(_s.BoldText, (bool v) =>
			{
				_s.BoldText = v;
				Save(rebuild: true);
			}), "Stronger weight on dock labels"),
			Line("Bold panel text", Ui.Switch(_s.PanelBold, (bool v) =>
			{
				_s.PanelBold = v;
				Save();
				Flyout.ForgetAllBut(this);
				Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Rescale));
			}), "Stronger weight inside panels"),
			Line("Icon weight", Ui.Segmented(new string[5] { "Thin", "Regular", "Medium", "Bold", "Heavy" }, _s.IconWeight, (string v) =>
			{
				_s.IconWeight = v;
				Flyout.ForgetAllBut(this);
				Save(rebuild: true);
			}), "Stroke thickness for icons and rings", stacked: true)));

		StackPanel lookMore = More(lookPage, "Look");
		Slider tintSlider = (_tint = Ui.Slider(0.0, 1.0, _s.Tint, (double v) =>
		{
			_s.Tint = v;
			Edited();
			Save();
		}));
		tintSlider.Width = 170.0;
		lookMore.Children.Add(GroupCard(
			Line("Blur behind the dock", Ui.Switch(_s.Blur, (bool v) =>
			{
				_s.Blur = v;
				Edited();
				Save(rebuild: true);
			}), "Translucent frosted glass surface"),
			Line("Tint strength", tintSlider, "How strongly the theme tint shows through"),
			Line("Colorful toggles", Ui.Switch(_s.ColorfulToggles, (bool v) =>
			{
				_s.ColorfulToggles = v;
				Edited();
				Save();
			}), "Give each quick toggle its own color"),
			Needs(!L.Minimal, "Island colors show in the Glass style", "Use Glass", action,
				Line("Tabby button color", TintPicker("logo")),
				Line("Apps color", TintPicker("apps"))),
			Line("Hover light", Ui.Segmented(new string[2] { "Sheen", "Spotlight" }, (_s.HoverLight == "Spotlight") ? "Spotlight" : "Sheen", (string v) =>
			{
				_s.HoverLight = v;
				Ui.HoverLight = v;
				_s.Save();
			}), "Sheen glow or cursor-tracking spotlight")));
		PaintSelection();

		BuildPresetsTab(Page("Presets"));

		StackPanel dockPage = Page("Dock");
		BuildStyles(dockPage);
		bool floating = L.Layout == "Floating";
		dockPage.Children.Add(Ui.Section("SHAPE"));
		dockPage.Children.Add(Pictures(new _003C_003Ez__ReadOnlyArray<(string, string, string, Func<FrameworkElement>)>(new (string, string, string, Func<FrameworkElement>)[2]
		{
			("Floating", "Floating", "A pill in the middle, air around it", () => DockArt(full: false)),
			("Full", "Full width", "A bar along the bottom edge", () => DockArt(full: true, 12.5, 5.5, L.AppAlign, BarShare))
		}), floating ? "Floating" : "Full", (string v) =>
		{
			E.Layout = v;
			Save(rebuild: true);
			StaySoon();
		}));
		if (!floating)
		{
			dockPage.Children.Add(GroupCard(WidthLine()));
			dockPage.Children.Add(Ui.Section("APPS ON THE BAR"));
			UIElementCollection children = dockPage.Children;
			IReadOnlyList<(string, string, string, Func<FrameworkElement>)> options = new _003C_003Ez__ReadOnlyArray<(string, string, string, Func<FrameworkElement>)>(new (string, string, string, Func<FrameworkElement>)[3]
			{
				("Left", "Spread", "Apps left, widgets right", () => DockArt(full: true, 12.5, 5.5, "Left", BarShare)),
				("Center", "Centered", "Apps in the middle", () => DockArt(full: true, 12.5, 5.5, "Center", BarShare)),
				("Grouped", "Together", "Everything in the middle", () => DockArt(full: true, 12.5, 5.5, "Grouped", BarShare))
			});
			string appAlign = L.AppAlign;
			string current = (appAlign == "Center") ? "Center" : ((!(appAlign == "Grouped")) ? "Left" : "Grouped");
			children.Add(Pictures(options, current, (string v) =>
			{
				E.AppAlign = v;
				Save(rebuild: true);
				StaySoon();
			}));
		}
		dockPage.Children.Add(Ui.Section("DOCK SIZE"));
		dockPage.Children.Add(Pictures(new _003C_003Ez__ReadOnlyArray<(string, string, string, Func<FrameworkElement>)>(new (string, string, string, Func<FrameworkElement>)[3]
		{
			("S", "Small", null, () => DockArt(!floating, 10.0, 4.5, L.AppAlign, BarShare)),
			("M", "Medium", null, () => DockArt(!floating, 12.5, 5.5, L.AppAlign, BarShare)),
			("L", "Large", null, () => DockArt(!floating, 15.0, 6.5, L.AppAlign, BarShare))
		}), (L.BarPx > 0.0 || L.IslandPx > 0.0) ? "" : L.Size, (string v) =>
		{
			E.Size = v;
			E.BarPx = 0.0;
			E.IslandPx = 0.0;
			Save(rebuild: true);
			iconRefresh();
			textRefresh();
			islandRefresh();
			barRefresh();
			StaySoon();
		}));
		dockPage.Children.Add(Ui.Section("ICON SIZE"));
		dockPage.Children.Add(Pictures(new _003C_003Ez__ReadOnlyArray<(string, string, string, Func<FrameworkElement>)>(new (string, string, string, Func<FrameworkElement>)[3]
		{
			("S", "Small", null, () => DockArt(!floating, 13.5, 4.0, L.AppAlign, BarShare)),
			("M", "Medium", null, () => DockArt(!floating, 13.5, 5.5, L.AppAlign, BarShare)),
			("L", "Large", null, () => DockArt(!floating, 13.5, 7.0, L.AppAlign, BarShare))
		}), (L.IconPx > 0.0) ? "" : L.IconSize, (string v) =>
		{
			E.IconSize = v;
			E.IconPx = 0.0;
			Save(rebuild: true);
			iconRefresh();
			StaySoon();
		}));
		bool flag = !_dock.IsMain || Enumerable.Count(Win32.Displays(), (Win32.Display d) => !d.Primary) > 0;
		if (flag)
		{
			BuildScreens(dockPage);
		}
		StackPanel dockMore = More(dockPage, "Dock");
		Border item6 = Stepper(() => Math.Clamp(L.FloatGap, 0.0, 40.0), 0.0, 40.0, (double v) =>
		{
			E.FloatGap = v;
			Save(rebuild: true);
		}).View;
		dockMore.Children.Add(GroupCard(
			Needs(floating, "Only for the floating dock", "Use Floating", () =>
			{
				E.Layout = "Floating";
				Save(rebuild: true);
			}, Line("Floating gap", item6, "Space under the floating dock, in pixels")),
			floating
				? Needs(false, "Only for the full-width dock", "Use Full width", () =>
				{
					E.Layout = "Full";
					Save(rebuild: true);
				}, WidthLine())
				: null,
			Line("Dock height", item4, "The glass bar height in pixels"),
			Line("Island height", item3, "Each group on the dock, in pixels"),
			Line("Exact icon size", item, "In pixels — type a number or scroll")));
		if (!flag)
		{
			BuildScreens(dockMore);
		}

		BuildWidgets(Page("Widgets"), sizes, Name, action);
		BuildAutomation(Page("Automation"));

		StackPanel behaviorPage = Page("Behavior");
		behaviorPage.Children.Add(Ui.Section("STARTUP & TASKBAR"));
		behaviorPage.Children.Add(GroupCard(
			Line("Start with Windows", Ui.Switch(_s.StartWithWindows, (bool v) =>
			{
				_s.StartWithWindows = v;
				SystemState.SetStartWithWindows(v);
				Save();
			}), "Launch Tabby automatically as soon as you sign in"),
			Line("Windows key opens Tabby search", Ui.Switch(_s.WinKeyOpensV, (bool v) =>
			{
				_s.WinKeyOpensV = v;
				WinKey.Set(v);
				Save();
			}), "Tap Windows alone for search; Start remains on Ctrl+Win"),
			Line("Keep the taskbar hidden after quitting", Ui.Switch(_s.HideWindowsTaskbar, (bool v) =>
			{
				_s.HideWindowsTaskbar = v;
				Save();
			}), "Off: the native Windows taskbar returns when you quit"),
			Line("Animations", Ui.Switch(_s.Animations, (bool v) =>
			{
				_s.Animations = v;
				Save(rebuild: true);
			}), "Smooth open/close motion across the dock and flyouts"),
			Line("Motion style", Ui.Segmented(new string[2] { "Springy", "Calm" }, _s.MotionStyle, (string v) =>
			{
				_s.MotionStyle = v;
				ThemeManager.Apply(_s);
				Save();
			}), "Calm removes overshoot bounce while keeping smooth easing"),
			Line("Motion speed", Ui.Segmented(new string[3] { "Relaxed", "Normal", "Snappy" }, _s.MotionSpeed, (string v) =>
			{
				_s.MotionSpeed = v;
				ThemeManager.Apply(_s);
				Save();
			}), "Scales dock, panel and icon animation speed")));

		behaviorPage.Children.Add(GroupCard(
			Spotted(Ui.Row("\ue946", "Show the welcome again", () =>
			{
				Dismiss(instant: true);
				Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(_dock.OpenWelcome));
			}, "Style, widgets and startup choices"), "Show the welcome again", "A style, your widgets, how it starts", "welcome intro setup first run", "row"),
			Spotted(Ui.Row("\ue7be", "Take the quick tour", () =>
			{
				Dismiss(instant: true);
				Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
				{
					Tour.Start(_dock);
				}));
			}, "Four short steps on the dock"), "Take the quick tour", "Four short steps on the dock itself", "tour guide help how to learn tutorial tips", "row")));

		behaviorPage.Children.Add(Ui.Section("SEARCH"));
		behaviorPage.Children.Add(GroupCard(
			Line("Find files and folders", Ui.Switch(_s.SearchFiles, (bool v) =>
			{
				_s.SearchFiles = v;
				Save();
			}), "Queries the local Windows search index as you type"),
			Line("Everywhere Windows indexes", Ui.Switch(_s.SearchEverywhere, (bool v) =>
			{
				_s.SearchEverywhere = v;
				Save();
			}), "Off: only Desktop, Documents, Downloads, Pictures and OneDrive")));

		StackPanel behaviorMore = More(behaviorPage, "Behavior");
		behaviorMore.Children.Add(GroupCard(
			Line("Draw panels on the graphics card", Ui.Switch(_s.GpuPanels, (bool v) =>
			{
				_s.GpuPanels = (Flyout.Gpu = v);
				Save();
				Flyout.ForgetAllBut(this);
			}), "Hardware-accelerated menus and large panels"),
			Spotted(Ui.Row("\ue8c8", "Copy screen report", () =>
			{
				try
				{
					Clipboard.SetText(ScreensLog.Report());
				}
				catch (Exception ex)
				{
					App.Log(ex);
				}
			}, "Screens, scales and dock positions for diagnostics"), "Copy screen report", "Screens, scales and dock positions, for a bug report", null, "row")));

		BuildUpdates(behaviorPage);

		behaviorPage.Children.Add(Ui.Section("BACKUP"));
		behaviorPage.Children.Add(GroupCard(
			Spotted(Ui.Row("", "Back up settings", BackUpSettings, "Looks, pins, widgets, rules and presets in one file"), "Back up settings", "Save everything to one file you can restore later", "backup export save settings file move computer", "row"),
			Spotted(Ui.Row("", "Restore from backup", RestoreSettings, "Replaces your current settings and reloads the dock"), "Restore from backup", "Load settings from a backup file", "restore import load settings file backup", "row")));

		behaviorPage.Children.Add(Ui.Section("SESSION"));
		behaviorPage.Children.Add(GroupCard(
			Spotted(Ui.Row("\ue72c", "Reload dock", () =>
			{
				Dismiss(instant: true);
				App.Reload();
			}, "Restart the dock cleanly"), "Reload dock", "Starts the dock fresh if something looks off", "restart refresh reset", "row"),
			Spotted(Ui.Row("\ue7e8", "Quit Tabby Taskbar", App.Quit, "Closes Tabby until opened again", null, "Danger"), "Quit Tabby Taskbar", "Closes Tabby until you start it again", "exit close", "row")));

		Card.Child = shell;
		if (_searching)
		{
			PaintNav("");
			UpdatePageHeader("Search settings", "Matches across every category");
			ShowResults();
			Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
			{
				if (_searching)
				{
					TextBox findBox = _findBox;
					if (findBox != null)
					{
						findBox.Focus();
						findBox.CaretIndex = findBox.Text.Length;
					}
				}
			}));
		}
		else
		{
			ShowTab(_tab, animate: false);
		}
		_seen = Snapshot();
		static string Name(string size)
		{
			if (size == "S")
			{
				return "Small";
			}
			if (size == "L")
			{
				return "Large";
			}
			return "Medium";
		}
	}

	private Border NavButton(string tabId)
	{
		string title = TabDisplayTitle(tabId);
		TextBlock icon = Ui.Icon(TabGlyph(tabId), 13.5, "TextDim");
		icon.VerticalAlignment = VerticalAlignment.Center;
		icon.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
		TextBlock label = Ui.Label(title, 12.5, "TextDim");
		label.VerticalAlignment = VerticalAlignment.Center;
		label.TextTrimming = TextTrimming.CharacterEllipsis;
		StackPanel row = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		row.Children.Add(icon);
		row.Children.Add(label);
		Border item = new Border
		{
			Height = 36.0,
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(10.0, 0.0, 10.0, 0.0),
			Margin = new Thickness(0.0, 1.5, 0.0, 1.5),
			BorderThickness = new Thickness(1.0),
			BorderBrush = Brushes.Transparent,
			Background = Brushes.Transparent,
			Child = row
		};
		item.Press(() =>
		{
			if (_searching)
			{
				EndSearch(animate: true, tabId);
			}
			else
			{
				ShowTab(tabId);
			}
		}, 1.0, 0.98, item);
		_navItems[tabId] = (item, icon, label);
		return item;
	}

	private void PaintNav(string? activeTab)
	{
		foreach (KeyValuePair<string, (Border Item, TextBlock Icon, TextBlock Label)> kv in _navItems)
		{
			bool on = string.Equals(kv.Key, activeTab, StringComparison.Ordinal);
			(Border item, TextBlock icon, TextBlock label) = kv.Value;
			if (on)
			{
				item.Res(Border.BackgroundProperty, "AccentSoft").Res(Border.BorderBrushProperty, "Accent");
				icon.Res(TextBlock.ForegroundProperty, "AccentText");
				label.Res(TextBlock.ForegroundProperty, "Text");
				label.FontWeight = Ui.PanelStrong;
			}
			else
			{
				item.Background = Brushes.Transparent;
				item.BorderBrush = Brushes.Transparent;
				icon.Res(TextBlock.ForegroundProperty, "TextDim");
				label.Res(TextBlock.ForegroundProperty, "TextDim");
				label.FontWeight = Ui.PanelRegular;
			}
		}
	}

	private static Border RailAction(string glyph, string text, Action click, string tip, bool danger = false)
	{
		TextBlock icon = Ui.Icon(glyph, 12.0, danger ? "Danger" : "TextDim");
		icon.VerticalAlignment = VerticalAlignment.Center;
		icon.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		TextBlock label = Ui.Label(text, 11.5, danger ? "Danger" : "TextDim", bold: true);
		label.VerticalAlignment = VerticalAlignment.Center;
		StackPanel row = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		row.Children.Add(icon);
		row.Children.Add(label);
		Border btn = new Border
		{
			Height = 30.0,
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(8.0, 0.0, 8.0, 0.0),
			Child = row,
			ToolTip = Ui.Tip(text, tip)
		};
		return btn.Press(click, 1.03, 0.95, btn);
	}

	private static string TabDisplayTitle(string tab)
	{
		return tab switch
		{
			"Look" => "Appearance",
			"Dock" => "Dock Layout",
			"Widgets" => "Widgets",
			"Automation" => "Automation",
			"Presets" => "Presets",
			"Behavior" => "System",
			_ => tab,
		};
	}

	private static (string Title, string Sub) PageMeta(string tab)
	{
		return tab switch
		{
			"Look" => ("Appearance", "Themes, accent palette, glass surface, and typography"),
			"Dock" => ("Dock Layout", "Position, proportions, and multi-display behavior"),
			"Widgets" => ("Widgets", "Toggle dock islands, customize colors, or drag to reorder"),
			"Automation" => ("Automation", "Switch Silent, Balanced, or Turbo automatically by app"),
			"Presets" => ("Presets", "Save, restore, and share full dock configurations"),
			"Behavior" => ("System", "Startup behavior, Windows search, updates, and diagnostics"),
			_ => (tab, ""),
		};
	}

	private void UpdatePageHeader(string title, string sub)
	{
		if (_pageTitle != null)
		{
			_pageTitle.Text = title;
		}
		if (_pageSub != null)
		{
			_pageSub.Text = sub;
		}
	}

	private static Border GroupCard(params FrameworkElement?[] items)
	{
		StackPanel stack = new StackPanel();
		bool any = false;
		foreach (FrameworkElement? el in items)
		{
			if (el == null)
			{
				continue;
			}
			if (any)
			{
				Border div = Ui.Divider();
				div.Margin = new Thickness(2.0, 2.0, 0.0, 2.0);
				stack.Children.Add(div);
			}
			stack.Children.Add(el);
			any = true;
		}
		return new Border
		{
			CornerRadius = new CornerRadius(13.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(13.0, 4.0, 13.0, 4.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 4.0),
			Child = stack
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
	}

	private void Rescale()
	{
		Build();
		Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
		{
			Refit();
			_textSection?.BringIntoView(new Rect(0.0, 0.0, 10.0, 320.0));
		}));
	}

	private string Snapshot()
	{
		try
		{
			if (!(JsonSerializer.SerializeToNode(_s) is JsonObject jsonObject))
			{
				return "";
			}
			string[] array = new string[15]
			{
				"Usage", "LastDrink", "WaterCount", "WaterDay", "FocusPhase", "FocusEnds", "FocusPausedLeft", "FocusLength", "FocusTask", "FocusDoneToday",
				"FocusDay", "AppIds", "CustomizeTab", "CustomizeMore", "TaskbarRestoreState"
			};
			foreach (string propertyName in array)
			{
				jsonObject.Remove(propertyName);
			}
			return jsonObject.ToJsonString();
		}
		catch (Exception)
		{
			return "";
		}
	}

	private static string UpdateKey()
	{
		return string.Concat(Updater.Checking.ToString(), string.Concat(Updater.Apps.Select((AppUpdate a) => a.State)));
	}

	static CustomizePanel()
	{
		Tabs = new string[6] { "Look", "Presets", "Dock", "Widgets", "Automation", "Behavior" };
		WidgetCards = new HashSet<string> { "todo", "media", "focus", "weather", "stats", "water", "battery", "toggles", "tray", "clock", "gear" };
		Styles = new DockStyle[3]
		{
			new DockStyle("Minimal", "Icons only, crisp lines", true, "Floating", "M", Bold: false),
			new DockStyle("Glass", "Floating frosted islands", false, "Floating", "M", Bold: false),
			new DockStyle("Edge", "Full-width taskbar, bold type", null, "Full", "L", Bold: true)
		};
		Tries = new string[8] { "Width", "Accent", "Panel text", "Blur", "Start with Windows", "Weather", "Icon size", "Screens" };
		Synonyms = new Dictionary<string, string>
		{
			["transparent"] = "tint|blur|glass",
			["transparency"] = "tint|blur|glass",
			["opacity"] = "tint|blur",
			["translucent"] = "blur|tint",
			["color"] = "accent|themes|glass|island color",
			["colour"] = "accent|themes|glass|island color",
			["dark"] = "themes",
			["light"] = "themes|hover light",
			["mode"] = "themes",
			["wallpaper"] = "themes",
			["theme"] = "themes",
			["font"] = "text",
			["letters"] = "text",
			["readable"] = "text",
			["bigger"] = "text|large",
			["startup"] = "start with windows",
			["boot"] = "start with windows",
			["login"] = "start with windows",
			["autostart"] = "start with windows",
			["monitor"] = "screen",
			["display"] = "screen",
			["second"] = "screen",
			["multiple"] = "screen",
			["taskbar"] = "dock|taskbar",
			["bar"] = "dock|full width",
			["wide"] = "width",
			["narrow"] = "width",
			["stretch"] = "width|full width",
			["span"] = "width",
			["length"] = "width",
			["tall"] = "height",
			["thick"] = "height",
			["thin"] = "icon weight|height",
			["margin"] = "gap",
			["space"] = "gap",
			["padding"] = "gap",
			["distance"] = "gap",
			["pill"] = "floating",
			["round"] = "floating",
			["corner"] = "floating",
			["edge"] = "full width",
			["bottom"] = "full width|floating",
			["time"] = "clock",
			["date"] = "clock",
			["calendar"] = "clock",
			["music"] = "now playing",
			["spotify"] = "now playing",
			["song"] = "now playing",
			["media"] = "now playing",
			["player"] = "now playing",
			["pomodoro"] = "focus",
			["timer"] = "focus",
			["concentrate"] = "focus",
			["task"] = "to-do",
			["todo"] = "to-do",
			["reminder"] = "to-do|remind",
			["list"] = "to-do",
			["drink"] = "water",
			["hydration"] = "water",
			["wifi"] = "quick toggles",
			["bluetooth"] = "quick toggles",
			["volume"] = "quick toggles",
			["sound"] = "quick toggles",
			["brightness"] = "quick toggles",
			["notification"] = "tray",
			["systray"] = "tray",
			["background"] = "tray",
			["power"] = "battery",
			["charge"] = "battery",
			["rain"] = "weather",
			["temperature"] = "weather",
			["forecast"] = "weather",
			["celsius"] = "units",
			["fahrenheit"] = "units",
			["location"] = "weather",
			["animation"] = "animations",
			["motion"] = "animations",
			["effects"] = "animations",
			["gpu"] = "graphics card",
			["graphics"] = "graphics card",
			["performance"] = "graphics card",
			["lag"] = "graphics card|animations",
			["slow"] = "graphics card|animations",
			["restart"] = "reload dock",
			["refresh"] = "reload dock",
			["reset"] = "reload dock",
			["fix"] = "reload dock",
			["broken"] = "reload dock",
			["exit"] = "quit",
			["close"] = "quit",
			["stop"] = "quit",
			["win"] = "windows key",
			["keyboard"] = "windows key",
			["shortcut"] = "windows key",
			["hotkey"] = "windows key",
			["folder"] = "folders|find files",
			["index"] = "everywhere windows indexes",
			["version"] = "update",
			["upgrade"] = "update",
			["save"] = "preset",
			["profile"] = "preset",
			["backup"] = "preset",
			["glow"] = "hover light",
			["hover"] = "hover light",
			["shine"] = "hover light",
			["weight"] = "icon weight|bold",
			["heavy"] = "icon weight|bold",
			["big"] = "size|large",
			["small"] = "size|small",
			["scale"] = "size|text",
			["zoom"] = "size|text",
			["hide"] = "hidden|only while playing",
			["autohide"] = "hidden",
			["explorer"] = "tabby explorer|folders",
			["bug"] = "screen report",
			["report"] = "screen report",
			["apps"] = "apps on the bar|which windows",
			["style"] = "start here|island style",
			["minimal"] = "island style",
			["icon"] = "icon size|icon weight",
			["widget"] = "on the dock"
		};
		Updater.Changed += () =>
		{
			if (Flyout.Open is CustomizePanel customizePanel)
			{
				customizePanel.OnUpdateChanged();
			}
		};
	}

	private void OnUpdateChanged()
	{
		if (UpdateKey() != _updateKey)
		{
			StayRebuild();
			return;
		}
		if (_dockStatus != null)
		{
			_dockStatus.Text = UpdateStatus(Updater.Dock);
		}
	}

	private static string UpdateLabel()
	{
		string readyText = Updater.ReadyText;
		if (readyText == null || readyText.Length <= 0)
		{
			return "Update now";
		}
		return "Update to " + readyText;
	}

	private static string UpdateWhat()
	{
		List<string> list = new List<string>();
		if (Updater.Dock.Ready)
		{
			list.Add("Tabby Taskbar " + Updater.Dock.Offer.Version + " (the dock restarts in a blink)");
		}
		return string.Join(" · ", list) + ". Nothing is lost.";
	}

	private string UpdateStatus(AppUpdate app)
	{
		if (Updater.FromStore)
		{
			return "Updates come from the Microsoft Store.";
		}
		if (app.Installed == null)
		{
			return "Not installed on this PC.";
		}
		switch (app.State)
		{
		case Updater.Phase.Checking:
			return Updater.Checking ? "Checking…" : "Installing…";
		case Updater.Phase.Downloading:
			return $"Getting the new version · {app.Progress:P0}";
		case Updater.Phase.Ready:
			return "A new version is ready.";
		case Updater.Phase.Failed:
			return app.Problem ?? "Couldn't check.";
		default:
		{
			DateTime? lastCheck = Updater.LastCheck;
			string result;
			if (lastCheck.HasValue)
			{
				DateTime valueOrDefault = lastCheck.GetValueOrDefault();
				result = $"Up to date · checked {valueOrDefault:t}";
			}
			else
			{
				result = "Checked a minute after start, then every few hours.";
			}
			return result;
		}
		}
	}

	private void BuildUpdates(StackPanel page)
	{
		_updateKey = UpdateKey();
		page.Children.Add(Ui.Section("UPDATES"));
		FrameworkElement? whatsNew = null;
		if ((object)ReleaseNotes.For(ReleaseNotes.Current) != null)
		{
			whatsNew = Ui.Row("\ue735", "What's new in " + ReleaseNotes.Current, () =>
			{
				Dismiss(instant: true);
				WhatsNewWindow.Open(null, _dock);
			}, "The highlights of this version", null, "AccentText");
		}
		if (Updater.FromStore)
		{
			page.Children.Add(GroupCard(whatsNew, Note("Updates come from the Microsoft Store.")));
			return;
		}
		FrameworkElement frameworkElement = (Updater.Ready ? Pill(UpdateLabel(), Updater.Install, small: true) : Pill(Updater.Checking ? "Checking…" : "Check now", () =>
		{
			Updater.Check(_s, manual: true);
		}, small: true));
		if (Updater.Ready)
		{
			frameworkElement.ToolTip = Ui.Tip("Update", UpdateWhat());
		}
		else
		{
			frameworkElement.ToolTip = Ui.Tip("Check now", "Compares with the update folder; a different version there is installed right away");
		}
		string root = Updater.Root();
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		Border border = Pill("Change", PickUpdateFolder, small: true);
		border.Res(Border.BackgroundProperty, "Row");
		border.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		stackPanel.Children.Add(border);
		stackPanel.Children.Add(Pill((root == null) ? "Choose" : "Open", () =>
		{
			if (root == null)
			{
				PickUpdateFolder();
			}
			else
			{
				OpenUpdateFolder(root);
			}
		}, small: true));
		page.Children.Add(GroupCard(
			whatsNew,
			Line("Tabby Taskbar " + Updater.Short(Updater.DockVersion), frameworkElement, UpdateStatus(Updater.Dock)),
			Line("Updates from", stackPanel, root ?? "No update folder configured")));
		_dockStatus = null;
	}

	private void OpenUpdateFolder(string root)
	{
		Task.Run(() => Directory.Exists(root)).ContinueWith((Task<bool> t) => Dispatcher.BeginInvoke((Action)(() =>
		{
			if (t.Result)
			{
				Dismiss(instant: true);
				SystemState.Open(root);
			}
			else if (_dockStatus != null)
			{
				_dockStatus.Text = "Can't reach " + root + " from this PC.";
			}
		})));
	}

	private void PickUpdateFolder()
	{
		string text = Updater.Root();
		OpenFolderDialog openFolderDialog = new OpenFolderDialog
		{
			Title = "Where new versions of Tabby come from",
			InitialDirectory = ((text != null && Directory.Exists(text)) ? text : "")
		};
		if (openFolderDialog.ShowDialog() == true)
		{
			Updater.SetRoot(openFolderDialog.FolderName);
			Updater.Check(_s);
			StayRebuild();
		}
	}

	public static void ShowWidgetNext(string id)
	{
		_showWidget = id;
		_widgetOpenId = id;
	}

	private void PointAt(Border card)
	{
		if (card.IsLoaded)
		{
			Go();
			return;
		}
		RoutedEventHandler once = null;
		once = (object _, RoutedEventArgs _) =>
		{
			card.Loaded -= once;
			Go();
		};
		card.Loaded += once;
		void Go()
		{
			Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
			{
				card.BringIntoView(new Rect(0.0, 0.0, card.ActualWidth, Math.Min(card.ActualHeight, 220.0)));
				card.Res(Border.BorderBrushProperty, "Accent");
				Motion.Scale(card, 1.03, 140.0, Motion.Out);
				Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
				{
					Motion.Scale(card, 1.0, 520.0, Motion.Bouncy);
				}));
			}));
		}
	}

	private void BuildWidgets(StackPanel page, string[] sizes, Func<string, string> name, Action useGlass)
	{
		Dictionary<string, WidgetSpec> specs = new Dictionary<string, WidgetSpec>();
		Add("todo", "\ue9d5", "To-do", "Tasks, dates, reminders", L.ShowTodo, (bool v) =>
		{
			E.ShowTodo = v;
			Save(rebuild: true);
		}, new FrameworkElement[4]
		{
			Line("Island size", Ui.Segmented(sizes, name(L.TodoSize), (string v) =>
			{
				E.TodoSize = v.Substring(0, 1);
				Save(rebuild: true);
			}), "Wider shows more of your next task"),
			Line("Show next task", Ui.Switch(L.TodoShowNext, (bool v) =>
			{
				E.TodoShowNext = v;
				Save(rebuild: true);
			}), "Under the count: the task to do now"),
			Color("todo"),
			OpenRow("\ue9d5", "Open the list", () =>
			{
				_dock.OpenTodo();
			}, "Ctrl+Alt+T", "Type “call mom tomorrow 5pm”, “gym every monday”, or “!” for important. Right-click a task for more.")
		});
		Add("media", "\uec4f", "Now playing", "Song and controls", L.ShowMedia, (bool v) =>
		{
			E.ShowMedia = v;
			Save(rebuild: true);
		}, new FrameworkElement[2]
		{
			Line("Only while playing", Ui.Switch(_s.MediaOnlyWhilePlaying, (bool v) =>
			{
				_s.MediaOnlyWhilePlaying = v;
				Save(rebuild: true);
			}), "Hidden when nothing plays"),
			Color("media")
		});
		Add("focus", "\ue916", "Focus timer", "Sessions and breaks", L.ShowFocus, (bool v) =>
		{
			E.ShowFocus = v;
			Save(rebuild: true);
		}, new FrameworkElement[3]
		{
			Line("Focus", Ui.Segmented(new string[4] { "15", "25", "45", "60" }, _s.FocusMinutes.ToString(CultureInfo.InvariantCulture), (string v) =>
			{
				_s.FocusMinutes = int.Parse(v, CultureInfo.InvariantCulture);
				Save(rebuild: true);
			}), "Minutes per session"),
			Line("Break", Ui.Segmented(new string[3] { "5", "10", "15" }, _s.BreakMinutes.ToString(CultureInfo.InvariantCulture), (string v) =>
			{
				_s.BreakMinutes = int.Parse(v, CultureInfo.InvariantCulture);
				Save(rebuild: true);
			}), "Minutes, after each session"),
			Color("focus")
		});
		Add("weather", "\ue706", "Weather", "Now and the week", L.ShowWeather, (bool v) =>
		{
			E.ShowWeather = v;
			Save(rebuild: true);
		}, new FrameworkElement[3]
		{
			PlaceLine(),
			Line("Units", Ui.Segmented(new string[2] { "°C", "°F" }, (_s.WeatherUnits == "F") ? "°F" : "°C", (string v) =>
			{
				Weather.SetUnits((v == "°F") ? "F" : "C");
			})),
			Color("weather")
		});
		Add("water", "drop", "Water", "Glasses and reminders", L.ShowWater, (bool v) =>
		{
			E.ShowWater = v;
			Save(rebuild: true);
		}, new FrameworkElement[3]
		{
			Line("Daily goal", Ui.Segmented(new string[4] { "6", "8", "10", "12" }, _s.WaterGoal.ToString(CultureInfo.InvariantCulture), (string v) =>
			{
				_s.WaterGoal = int.Parse(v, CultureInfo.InvariantCulture);
				Save(rebuild: true);
			})),
			Line("Remind me", Ui.Segmented(new string[4] { "Off", "30m", "45m", "60m" }, (_s.WaterReminderMinutes == 0) ? "Off" : (_s.WaterReminderMinutes + "m"), (string v) =>
			{
				_s.WaterReminderMinutes = ((!(v == "Off")) ? int.Parse(v.TrimEnd('m'), CultureInfo.InvariantCulture) : 0);
				Save(rebuild: true);
			})),
			Color("water")
		});
		if (SystemState.Battery().HasBattery)
		{
			Add("battery", "\ue83f", "Battery", "Charge at a glance", L.ShowBattery, (bool v) =>
			{
				E.ShowBattery = v;
				Save(rebuild: true);
			}, new FrameworkElement[1] { Color("battery") });
		}
		List<FrameworkElement> toggleSettings = new List<FrameworkElement> { Color("toggles") };
		foreach (ToggleDef def in TogglesIsland.All)
		{
			ToggleDef itemDef = def;
			toggleSettings.Add(Line(itemDef.Name, Ui.Switch(_s.Toggles.Contains(itemDef.Id), (bool on) =>
			{
				_s.Toggles.Remove(itemDef.Id);
				_s.TogglesMore.Remove(itemDef.Id);
				if (on)
				{
					_s.Toggles.Add(itemDef.Id);
				}
				_s.Save();
				DockWindow.SyncTogglesAll();
			})));
		}
		toggleSettings.Add(OpenRow("\ue9e9", "Reorder toggles", () =>
		{
			_dock.Toggles?.OpenEditor();
		}, null, "Drag to change their order on the dock"));
		Add("toggles", "\ue701", "Quick toggles", "Wi-Fi, Ethernet, sound and more", L.ShowToggles, (bool v) =>
		{
			E.ShowToggles = v;
			Save(rebuild: true);
		}, toggleSettings.ToArray());
		Add("tray", "\ue8a9", "Tray", "Background apps", L.ShowTray, (bool v) =>
		{
			E.ShowTray = v;
			_s.Save();
			_dock.SetTray(v);
		}, new FrameworkElement[1] { Color("tray") });
		Add("stats", "\ue9d9", "Performance", "CPU, GPU, RAM, disk and battery", L.ShowStats, (bool v) =>
		{
			E.ShowStats = v;
			Save(rebuild: true);
		}, new FrameworkElement[2]
		{
			Line("Top processes", Ui.Switch(_s.StatsShowProcesses, (bool v) =>
			{
				_s.StatsShowProcesses = v;
				_s.Save();
			}), "Show top apps in Performance panel"),
			Color("stats")
		});
		Add("clock", "\ue121", "Clock", "Time and calendar", L.ShowClock, (bool v) =>
		{
			E.ShowClock = v;
			Save(rebuild: true);
		}, new FrameworkElement[1] { Color("clock") });
		Add("gear", "\ue713", "Customize", "This panel, from the dock", L.ShowGear, (bool v) =>
		{
			E.ShowGear = v;
			Save(rebuild: true);
		}, Array.Empty<FrameworkElement>());
		List<string> list = DockWindow.WidgetOrder(L).Where(specs.ContainsKey).ToList();
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(Ui.Section("ON THE DOCK"));
		TextBlock textBlock = Ui.Label($"{Enumerable.Count(list, (string id) => specs[id].On)} of {list.Count} on", 11.5, "TextFaint");
		textBlock.VerticalAlignment = VerticalAlignment.Bottom;
		textBlock.Margin = new Thickness(0.0, 0.0, 6.0, 8.0);
		Grid.SetColumn(textBlock, 1);
		grid.Children.Add(textBlock);
		page.Children.Add(grid);
		_tiles.Clear();
		foreach (string item2 in list)
		{
			_tiles.Add((Tile(specs[item2]), specs[item2]));
		}
		string open = _widgetOpenId;
		if (open != null && !_tiles.Any(((Border Tile, WidgetSpec Spec) t) => t.Spec.Id == open && t.Spec.Settings.Length != 0))
		{
			_widgetOpenId = null;
		}
		_tileGrid = new Grid
		{
			Margin = new Thickness(-4.0, 0.0, -4.0, 0.0)
		};
		_tileGrid.ColumnDefinitions.Add(new ColumnDefinition());
		_tileGrid.ColumnDefinitions.Add(new ColumnDefinition());
		LayTiles();
		page.Children.Add(_tileGrid);
		page.Children.Add(Note("Click a tile for its settings. Drag one to move that widget on the dock."));
		string wanted = _showWidget;
		if (wanted != null)
		{
			Border item = _tiles.FirstOrDefault(((Border Tile, WidgetSpec Spec) t) => t.Spec.Id == wanted).Tile;
			if (item != null)
			{
				_showWidget = null;
				PointAt(item);
			}
		}
		void Add(string id, string glyph, string title, string blurb, bool on, Action<bool> set, params FrameworkElement[] settings)
		{
			specs[id] = new WidgetSpec(id, glyph, title, blurb, on, set, settings);
		}
		FrameworkElement Color(string id)
		{
			return Needs(!L.Minimal, "Island colors show in the Glass style", "Use Glass", useGlass, Line("Island color", TintPicker(id)));
		}
	}

	private void LayTiles(bool animate = false)
	{
		Grid tileGrid = _tileGrid;
		if (tileGrid == null)
		{
			return;
		}
		tileGrid.Children.Clear();
		tileGrid.RowDefinitions.Clear();
		int num = _tiles.FindIndex(((Border Tile, WidgetSpec Spec) t) => t.Spec.Id == _widgetOpenId);
		int num2 = 0;
		for (int num3 = 0; num3 < _tiles.Count; num3 += 2)
		{
			tileGrid.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			for (int num4 = 0; num4 < 2 && num3 + num4 < _tiles.Count; num4++)
			{
				Border item = _tiles[num3 + num4].Tile;
				Grid.SetRow(item, num2);
				Grid.SetColumn(item, num4);
				tileGrid.Children.Add(item);
				if (num3 + num4 == num)
				{
					item.Res(Border.BorderBrushProperty, "Accent");
				}
				else
				{
					item.Res(Border.BorderBrushProperty, "IslandEdge");
				}
			}
			num2++;
			if (num >= num3 && num < num3 + 2)
			{
				tileGrid.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
				FrameworkElement frameworkElement = SettingsBox(_tiles[num].Spec, num % 2);
				Grid.SetRow(frameworkElement, num2);
				Grid.SetColumnSpan(frameworkElement, 2);
				tileGrid.Children.Add(frameworkElement);
				num2++;
				if (animate && Motion.On)
				{
					Motion.To(frameworkElement, UIElement.OpacityProperty, 1.0, 200.0, Motion.Out, null, 0.0);
					Motion.To(Motion.Fx(frameworkElement).Move, TranslateTransform.YProperty, 0.0, 380.0, Motion.Spring, null, -8.0);
				}
			}
		}
	}

	private static FrameworkElement SettingsBox(WidgetSpec w, int column)
	{
		StackPanel stackPanel = new StackPanel();
		FrameworkElement[] settings = w.Settings;
		foreach (FrameworkElement frameworkElement in settings)
		{
			if (frameworkElement.Parent is Panel panel)
			{
				panel.Children.Remove(frameworkElement);
			}
			stackPanel.Children.Add(frameworkElement);
		}
		Border element = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			Padding = new Thickness(12.0, 6.0, 10.0, 6.0),
			BorderThickness = new Thickness(1.0),
			Child = stackPanel,
			Tag = "settings"
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "Accent");
		System.Windows.Shapes.Path element2 = new System.Windows.Shapes.Path
		{
			Data = Geometry.Parse("M0,8 L8,0 L16,8"),
			Width = 16.0,
			Height = 8.0,
			StrokeThickness = 1.0,
			Margin = new Thickness(0.0, 0.0, 0.0, -1.0)
		}.Res(Shape.FillProperty, "Field").Res(Shape.StrokeProperty, "Accent");
		Grid grid = new Grid
		{
			IsHitTestVisible = false
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		Grid.SetColumn(element2, column);
		grid.Children.Add(element2);
		Panel.SetZIndex(grid, 1);
		Grid grid2 = new Grid
		{
			Margin = new Thickness(4.0, 0.0, 4.0, 8.0)
		};
		grid2.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid2.RowDefinitions.Add(new RowDefinition
		{
			Height = GridLength.Auto
		});
		grid2.Children.Add(grid);
		Grid.SetRow(element, 1);
		grid2.Children.Add(element);
		return new Border
		{
			Child = grid2
		};
	}

	private Border Tile(WidgetSpec w)
	{
		bool on = w.On;
		Border art = new Border
		{
			Height = 78.0,
			CornerRadius = new CornerRadius(11.0),
			BorderThickness = new Thickness(1.0),
			Child = WidgetArt(w.Id, w.Glyph),
			Opacity = (on ? 1.0 : 0.32)
		};
		if (_s.IslandTints.TryGetValue(w.Id, out string value) && value.Length > 0 && !L.Minimal)
		{
			Color c = ThemeManager.Hex(value);
			art.Background = new LinearGradientBrush(ThemeManager.WithAlpha(c, 0.34), ThemeManager.WithAlpha(c, 0.14), 90.0);
			art.BorderBrush = new LinearGradientBrush(ThemeManager.WithAlpha(ThemeManager.Lighten(c, 0.35), 0.5), ThemeManager.WithAlpha(c, 0.12), 90.0);
		}
		else
		{
			art.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
		}
		art.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			art.Clip = new RectangleGeometry(new Rect(e.NewSize), 11.0, 11.0);
		};
		Grid grid = new Grid();
		grid.Children.Add(art);
		if (w.Settings.Length != 0)
		{
			TextBlock textBlock = Ui.Icon("\ue712", 11.0, "TextFaint");
			textBlock.HorizontalAlignment = HorizontalAlignment.Right;
			textBlock.VerticalAlignment = VerticalAlignment.Top;
			textBlock.Margin = new Thickness(0.0, 6.0, 9.0, 0.0);
			textBlock.IsHitTestVisible = false;
			grid.Children.Add(textBlock);
		}
		TextBlock textBlock2 = Ui.Label(w.Title, 13.0, "Text", bold: true);
		textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
		TextBlock textBlock3 = Ui.Label(w.Blurb, 11.0, "TextFaint");
		textBlock3.TextTrimming = TextTrimming.CharacterEllipsis;
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(3.0, 0.0, 6.0, 0.0)
		};
		stackPanel.Children.Add(textBlock2);
		stackPanel.Children.Add(textBlock3);
		ToggleButton toggle = Ui.Switch(on, (bool v) =>
		{
			on = v;
			Motion.Fade(art, v ? 1.0 : 0.32, 220.0);
			w.Set(v);
			if (v && Motion.On)
			{
				Motion.Scale(art, 1.05, 140.0, Motion.Out);
				Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
				{
					Motion.Scale(art, 1.0, 520.0, Motion.Bouncy);
				}));
			}
		});
		AutomationProperties.SetName(toggle, "Show " + w.Title);
		Grid grid2 = new Grid
		{
			Margin = new Thickness(0.0, 8.0, 0.0, 1.0)
		};
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.Children.Add(stackPanel);
		Grid.SetColumn(toggle, 1);
		grid2.Children.Add(toggle);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(grid);
		stackPanel2.Children.Add(grid2);
		Border tile = new Border
		{
			CornerRadius = new CornerRadius(16.0),
			Padding = new Thickness(7.0),
			Margin = new Thickness(4.0, 0.0, 4.0, 8.0),
			BorderThickness = new Thickness(1.0),
			Child = stackPanel2,
			Tag = w.Id,
			Cursor = Cursors.Hand
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		tile.MouseEnter += (object _, MouseEventArgs _) =>
		{
			if (!_tileDragging && _widgetOpenId != w.Id)
			{
				tile.Res(Border.BorderBrushProperty, "TextFaint");
			}
		};
		tile.MouseLeave += (object _, MouseEventArgs _) =>
		{
			if (!_tileDragging && _widgetOpenId != w.Id)
			{
				tile.Res(Border.BorderBrushProperty, "IslandEdge");
			}
		};
		Motion.Fx(tile);
		TileDraggable(tile, toggle, () =>
		{
			if (w.Settings.Length == 0)
			{
				toggle.IsChecked = toggle.IsChecked != true;
			}
			else
			{
				_widgetOpenId = ((_widgetOpenId == w.Id) ? null : w.Id);
				LayTiles(animate: true);
				if (_widgetOpenId != null)
				{
					Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
					{
						tile.BringIntoView(new Rect(0.0, 0.0, tile.ActualWidth, tile.ActualHeight + 220.0));
					}));
				}
			}
		});
		Access.Button(tile, () =>
		{
			if (w.Settings.Length != 0)
			{
				_widgetOpenId = ((_widgetOpenId == w.Id) ? null : w.Id);
				LayTiles();
			}
			else
			{
				toggle.IsChecked = toggle.IsChecked != true;
			}
		});
		Access.Name(tile, () =>
		{
			string title = w.Title;
			string text = (on ? "on" : "off");
			string text2 = ((w.Settings.Length == 0) ? "" : ((_widgetOpenId == w.Id) ? ", settings open" : ", has settings"));
			return title + ", " + text + text2;
		});
		return tile;
	}

	private FrameworkElement WidgetArt(string id, string glyph)
	{
		switch (id)
		{
		case "todo":
		{
			StackPanel stackPanel4 = new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center
			};
			(bool, double)[] array2 = new (bool, double)[3]
			{
				(true, 30.0),
				(false, 40.0),
				(false, 24.0)
			};
			for (int j = 0; j < array2.Length; j++)
			{
				(bool, double) tuple = array2[j];
				bool item = tuple.Item1;
				double item2 = tuple.Item2;
				StackPanel stackPanel5 = new StackPanel
				{
					Orientation = Orientation.Horizontal,
					Margin = new Thickness(0.0, 2.5, 0.0, 2.5)
				};
				Border border2 = new Border
				{
					Width = 11.0,
					Height = 11.0,
					CornerRadius = new CornerRadius(5.5),
					BorderThickness = new Thickness(1.4),
					Margin = new Thickness(0.0, 0.0, 6.0, 0.0)
				}.Res(Border.BorderBrushProperty, "Accent");
				if (item)
				{
					border2.Res(Border.BackgroundProperty, "Accent");
					System.Windows.Shapes.Path child = new System.Windows.Shapes.Path
					{
						Data = Geometry.Parse("M0,3 L2.4,5.4 L6.6,0.8"),
						Stretch = Stretch.Uniform,
						Width = 6.0,
						Height = 5.0,
						StrokeThickness = 1.4,
						StrokeEndLineCap = PenLineCap.Round,
						StrokeStartLineCap = PenLineCap.Round,
						HorizontalAlignment = HorizontalAlignment.Center,
						VerticalAlignment = VerticalAlignment.Center
					}.Res(Shape.StrokeProperty, "AccentText");
					border2.Child = child;
				}
				stackPanel5.Children.Add(border2);
				stackPanel5.Children.Add(new Border
				{
					Width = item2,
					Height = 4.0,
					CornerRadius = new CornerRadius(2.0),
					VerticalAlignment = VerticalAlignment.Center,
					Opacity = (item ? 0.45 : 1.0)
				}.Res(Border.BackgroundProperty, item ? "TextFaint" : "TextDim"));
				stackPanel4.Children.Add(stackPanel5);
			}
			int openCount = Todos.OpenCount;
			return Pair(stackPanel4, (openCount == 0) ? Lines("All done", "nothing left today", 17.0) : Lines(openCount.ToString(CultureInfo.CurrentCulture), (openCount == 1) ? "task to do" : "tasks to do", 26.0));
		}
		case "media":
		{
			MediaNow now = Media.Now;
			Border border = new Border
			{
				Width = 46.0,
				Height = 46.0,
				CornerRadius = new CornerRadius(9.0)
			}.Res(Border.BackgroundProperty, "AccentSoft");
			ImageSource imageSource = now?.Art;
			if (imageSource != null)
			{
				border.Background = new ImageBrush(imageSource)
				{
					Stretch = Stretch.UniformToFill
				};
			}
			else
			{
				TextBlock textBlock4 = Ui.Icon("\uec4f", 18.0, "AccentText");
				textBlock4.HorizontalAlignment = HorizontalAlignment.Center;
				textBlock4.VerticalAlignment = VerticalAlignment.Center;
				border.Child = textBlock4;
			}
			StackPanel stackPanel2 = new StackPanel
			{
				MaxWidth = 90.0
			};
			string text = now?.Title;
			TextBlock textBlock5 = Small((text != null && text.Length > 0) ? text : "Your music", "Text");
			textBlock5.FontWeight = FontWeights.SemiBold;
			stackPanel2.Children.Add(textBlock5);
			UIElementCollection children = stackPanel2.Children;
			string text2 = now?.Artist;
			children.Add(Small((text2 != null && text2.Length > 0) ? text2 : "Any player"));
			StackPanel stackPanel3 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Margin = new Thickness(0.0, 4.0, 0.0, 0.0)
			};
			string[] array = new string[3]
			{
				"\ue892",
				((object)now != null && now.Playing) ? "\ue769" : "\ue768",
				"\ue893"
			};
			for (int j = 0; j < array.Length; j++)
			{
				TextBlock textBlock6 = Ui.Icon(array[j], 11.0);
				textBlock6.Margin = new Thickness(0.0, 0.0, 9.0, 0.0);
				stackPanel3.Children.Add(textBlock6);
			}
			stackPanel2.Children.Add(stackPanel3);
			return Pair(border, stackPanel2);
		}
		case "focus":
		{
			Grid grid = new Grid
			{
				Width = 50.0,
				Height = 50.0,
				Children = 
				{
					(UIElement)new Ellipse
					{
						StrokeThickness = 4.0
					}.Res(Shape.StrokeProperty, "Row"),
					(UIElement)new System.Windows.Shapes.Path
					{
						Data = Geometry.Parse("M25,2 A23,23 0 1 1 2,25"),
						StrokeThickness = 4.0,
						StrokeStartLineCap = PenLineCap.Round,
						StrokeEndLineCap = PenLineCap.Round
					}.Res(Shape.StrokeProperty, "Accent")
				}
			};
			TextBlock textBlock8 = Big(_s.FocusMinutes.ToString(CultureInfo.CurrentCulture), 15.0);
			textBlock8.HorizontalAlignment = HorizontalAlignment.Center;
			grid.Children.Add(textBlock8);
			return Pair(grid, Lines($"{_s.FocusMinutes}:00", $"then {_s.BreakMinutes} min break", 18.0));
		}
		case "weather":
		{
			WeatherNow now2 = Weather.Now;
			FrameworkElement left = WeatherArt.Icon(((object)now2 != null) ? Weather.Kind(now2.Code) : "partly", now2?.Day ?? true, 40.0);
			string big = (((object)now2 != null) ? Weather.Deg(now2.Temp) : "--°");
			string small;
			if ((object)now2 != null)
			{
				small = Weather.Describe(now2.Code);
			}
			else
			{
				small = (Weather.HasPlace ? _s.WeatherPlace : "Pick your city");
			}
			return Pair(left, Lines(big, small, 24.0));
		}
		case "water":
		{
			double num = ((_s.WaterGoal > 0) ? Math.Clamp((double)_s.WaterCount / (double)_s.WaterGoal, 0.0, 1.0) : 0.0);
			Geometry data = Geometry.Parse("M12,0 C12,0 0,14.4 0,21.2 C0,28 5.4,32 12,32 C18.6,32 24,28 24,21.2 C24,14.4 12,0 12,0 Z");
			Grid grid2 = new Grid
			{
				Width = 26.0,
				Height = 34.0,
				Children = { (UIElement)new System.Windows.Shapes.Path
				{
					Data = data,
					Stretch = Stretch.Fill,
					StrokeThickness = 1.5
				}.Res(Shape.StrokeProperty, "Accent") }
			};
			System.Windows.Shapes.Path path = new System.Windows.Shapes.Path
			{
				Data = data,
				Stretch = Stretch.Fill
			}.Res(Shape.FillProperty, "Accent");
			path.Clip = new RectangleGeometry(new Rect(0.0, 34.0 * (1.0 - num), 26.0, 34.0 * num + 1.0));
			grid2.Children.Add(path);
			return Pair(grid2, Lines($"{_s.WaterCount}/{_s.WaterGoal}", "glasses today"));
		}
		case "battery":
		{
			(bool HasBattery, int Percent, bool Charging) tuple3 = SystemState.Battery();
			int item5 = tuple3.Percent;
			bool item6 = tuple3.Charging;
			Border border3 = new Border
			{
				Width = 46.0,
				Height = 22.0,
				CornerRadius = new CornerRadius(5.0),
				BorderThickness = new Thickness(2.0),
				Padding = new Thickness(2.5)
			}.Res(Border.BorderBrushProperty, "TextDim");
			border3.Child = new Border
			{
				Width = Math.Max(3.0, (double)(37 * item5) / 100.0),
				HorizontalAlignment = HorizontalAlignment.Left,
				CornerRadius = new CornerRadius(2.0)
			}.Res(Border.BackgroundProperty, (item5 <= 20) ? "Danger" : "Accent");
			return Pair(new StackPanel
			{
				Orientation = Orientation.Horizontal,
				Children = 
				{
					(UIElement)border3,
					(UIElement)new Border
					{
						Width = 3.0,
						Height = 8.0,
						CornerRadius = new CornerRadius(0.0, 1.5, 1.5, 0.0),
						Margin = new Thickness(1.0, 0.0, 0.0, 0.0),
						VerticalAlignment = VerticalAlignment.Center
					}.Res(Border.BackgroundProperty, "TextDim")
				}
			}, Lines(item5 + "%", item6 ? "Charging" : "On battery"));
		}
		case "toggles":
		{
			StackPanel stackPanel6 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			(string, bool)[] array3 = new (string, bool)[4]
			{
				("\ue701", true),
				("\ue702", false),
				("\ue767", true),
				("\ue708", false)
			};
			for (int j = 0; j < array3.Length; j++)
			{
				(string, bool) tuple2 = array3[j];
				string item3 = tuple2.Item1;
				bool item4 = tuple2.Item2;
				TextBlock textBlock7 = Ui.Icon(item3, 13.0, item4 ? "Accent" : "TextDim");
				textBlock7.HorizontalAlignment = HorizontalAlignment.Center;
				textBlock7.VerticalAlignment = VerticalAlignment.Center;
				stackPanel6.Children.Add(new Border
				{
					Width = 32.0,
					Height = 32.0,
					CornerRadius = new CornerRadius(16.0),
					BorderThickness = new Thickness(1.5),
					Margin = new Thickness(3.0, 0.0, 3.0, 0.0),
					Child = textBlock7
				}.Res(Border.BorderBrushProperty, item4 ? "Accent" : "IslandEdge"));
			}
			return stackPanel6;
		}
		case "tray":
		{
			UniformGrid uniformGrid = new UniformGrid
			{
				Columns = 4,
				Rows = 2,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			int i = 0;
			foreach (TrayIcon item7 in TrayHost.Icons.Take(8))
			{
				if (item7.Image != null)
				{
					uniformGrid.Children.Add(new Image
					{
						Source = item7.Image,
						Width = 16.0,
						Height = 16.0,
						Margin = new Thickness(5.0)
					});
					i++;
				}
			}
			for (; i < 8; i++)
			{
				uniformGrid.Children.Add(new Border
				{
					Width = 14.0,
					Height = 14.0,
					CornerRadius = new CornerRadius(4.0),
					Margin = new Thickness(6.0)
				}.Res(Border.BackgroundProperty, "Row"));
			}
			return uniformGrid;
		}
		case "stats":
		{
			SystemStats.Snapshot snap = SystemStats.Read();
			TextBlock icon = Ui.Icon("\ue9d9", 26.0, "Accent");
			return Pair(icon, Lines($"CPU {snap.CpuPercent:0}%", $"RAM {snap.RamPercent:0}%", 20.0));
		}
		case "clock":
		{
			StackPanel stackPanel = new StackPanel
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			TextBlock textBlock2 = Big(DateTime.Now.ToString("h:mm tt", CultureInfo.InvariantCulture), 22.0);
			TextBlock textBlock3 = Small(DateTime.Now.ToString("dddd, d MMM", CultureInfo.CurrentCulture));
			HorizontalAlignment horizontalAlignment = (textBlock3.HorizontalAlignment = HorizontalAlignment.Center);
			textBlock2.HorizontalAlignment = horizontalAlignment;
			stackPanel.Children.Add(textBlock2);
			stackPanel.Children.Add(textBlock3);
			return stackPanel;
		}
		default:
		{
			TextBlock textBlock = Ui.Icon(glyph, 28.0);
			textBlock.HorizontalAlignment = HorizontalAlignment.Center;
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			return textBlock;
		}
		}
		static TextBlock Big(string t, double size = 22.0, string brush = "Text")
		{
			TextBlock textBlock9 = Ui.Label(t, size, brush, bold: true, display: true);
			textBlock9.VerticalAlignment = VerticalAlignment.Center;
			return textBlock9;
		}
		static StackPanel Lines(string t, string t2, double size = 22.0)
		{
			return new StackPanel
			{
				VerticalAlignment = VerticalAlignment.Center,
				Children = 
				{
					(UIElement)Big(t, size),
					(UIElement)Small(t2)
				}
			};
		}
		static StackPanel Pair(FrameworkElement frameworkElement, FrameworkElement right)
		{
			StackPanel stackPanel7 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center
			};
			frameworkElement.Margin = new Thickness(0.0, 0.0, 10.0, 0.0);
			frameworkElement.VerticalAlignment = VerticalAlignment.Center;
			right.VerticalAlignment = VerticalAlignment.Center;
			stackPanel7.Children.Add(frameworkElement);
			stackPanel7.Children.Add(right);
			return stackPanel7;
		}
		static TextBlock Small(string t, string brush = "TextDim")
		{
			TextBlock textBlock9 = Ui.Label(t, 10.5, brush);
			textBlock9.TextTrimming = TextTrimming.CharacterEllipsis;
			return textBlock9;
		}
	}

	private void TileDraggable(Border tile, FrameworkElement toggle, Action click)
	{
		tile.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			if (!toggle.IsMouseOver && _tileGrid != null)
			{
				_pressTile = tile;
				_tilePressAt = e.GetPosition(_tileGrid);
			}
		};
		tile.MouseMove += (object _, MouseEventArgs e) =>
		{
			if (_pressTile == tile && _tileGrid != null)
			{
				if (e.LeftButton != MouseButtonState.Pressed)
				{
					if (_tileDragging)
					{
						DropTile();
					}
					_pressTile = null;
				}
				else
				{
					Vector d = e.GetPosition(_tileGrid) - _tilePressAt;
					if (!_tileDragging && d.Length > 6.0)
					{
						StartTileDrag(tile);
					}
					if (_tileDragging)
					{
						TileDragTo(d);
					}
				}
			}
		};
		tile.PreviewMouseLeftButtonUp += (object _, MouseButtonEventArgs e) =>
		{
			if (_tileDragging)
			{
				e.Handled = true;
				DropTile();
			}
			else if (_pressTile == tile && !toggle.IsMouseOver)
			{
				click();
			}
			_pressTile = null;
		};
		tile.LostMouseCapture += (object _, MouseEventArgs _) =>
		{
			if (_tileDragging)
			{
				DropTile();
			}
		};
	}

	private void StartTileDrag(Border tile)
	{
		_tileFrom = (_tileTo = _tiles.FindIndex(((Border Tile, WidgetSpec Spec) t) => t.Tile == tile));
		if (_tileFrom < 0 || _tiles.Count < 2 || _tileGrid == null)
		{
			_pressTile = null;
			return;
		}
		Point point = tile.TranslatePoint(default, _tileGrid);
		if (_widgetOpenId != null)
		{
			_widgetOpenId = null;
			LayTiles();
			_tileGrid.UpdateLayout();
		}
		_tileShift = point - tile.TranslatePoint(default, _tileGrid);
		_tilePos = _tiles.Select(((Border Tile, WidgetSpec Spec) t) => t.Tile.TranslatePoint(default, _tileGrid)).ToArray();
		_tileDragging = true;
		tile.CaptureMouse();
		Panel.SetZIndex(tile, 10);
		tile.Res(Border.BorderBrushProperty, "Accent");
		tile.Cursor = Cursors.SizeAll;
		Motion.Scale(tile, 1.05, 260.0, Motion.Spring);
	}

	private void TileDragTo(Vector d)
	{
		int count = _tiles.Count;
		Border item = _tiles[_tileFrom].Tile;
		Vector vector = d + _tileShift;
		TranslateTransform item2 = Motion.Fx(item).Move;
		item2.BeginAnimation(TranslateTransform.XProperty, null);
		item2.BeginAnimation(TranslateTransform.YProperty, null);
		item2.X = vector.X;
		item2.Y = vector.Y;
		Vector vector2 = new Vector(item.ActualWidth / 2.0, item.ActualHeight / 2.0);
		Point point = _tilePos[_tileFrom] + vector + vector2;
		int num = 0;
		double num2 = double.MaxValue;
		for (int i = 0; i < count; i++)
		{
			double length = (point - (_tilePos[i] + vector2)).Length;
			if (length < num2)
			{
				num2 = length;
				num = i;
			}
		}
		if (num == _tileTo)
		{
			return;
		}
		_tileTo = num;
		for (int j = 0; j < count; j++)
		{
			if (j != _tileFrom)
			{
				int num3;
				if (_tileFrom < num && j > _tileFrom && j <= num)
				{
					num3 = j - 1;
				}
				else
				{
					num3 = ((_tileFrom > num && j >= num && j < _tileFrom) ? (j + 1) : j);
				}
				Vector vector3 = _tilePos[num3] - _tilePos[j];
				TranslateTransform item3 = Motion.Fx(_tiles[j].Tile).Move;
				Motion.To(item3, TranslateTransform.XProperty, vector3.X, 320.0, Motion.Spring);
				Motion.To(item3, TranslateTransform.YProperty, vector3.Y, 320.0, Motion.Spring);
			}
		}
	}

	private void DropTile()
	{
		if (!_tileDragging)
		{
			return;
		}
		_tileDragging = false;
		_pressTile = null;
		int from = _tileFrom;
		int to = _tileTo;
		Border tile = _tiles[from].Tile;
		tile.ReleaseMouseCapture();
		tile.Cursor = Cursors.Hand;
		tile.Res(Border.BorderBrushProperty, "IslandEdge");
		Motion.Scale(tile, 1.0, 260.0, Motion.Spring);
		Vector vector = _tilePos[to] - _tilePos[from];
		TranslateTransform item = Motion.Fx(tile).Move;
		Motion.To(item, TranslateTransform.XProperty, vector.X, 200.0, Motion.Out);
		Motion.To(item, TranslateTransform.YProperty, vector.Y, 200.0, Motion.Out, () =>
		{
			Panel.SetZIndex(tile, 0);
			foreach (var tile2 in _tiles)
			{
				TranslateTransform item2 = Motion.Fx(tile2.Tile).Move;
				item2.BeginAnimation(TranslateTransform.XProperty, null);
				item2.BeginAnimation(TranslateTransform.YProperty, null);
				double x = (item2.Y = 0.0);
				item2.X = x;
			}
			if (from != to)
			{
				(Border, WidgetSpec) item3 = _tiles[from];
				_tiles.RemoveAt(from);
				_tiles.Insert(to, item3);
				LayTiles();
				List<string> ids = _tiles.Select(((Border Tile, WidgetSpec Spec) t) => t.Spec.Id).ToList();
				List<string> list = DockWindow.WidgetOrder(L);
				foreach (string item4 in list.Where((string item4) => !ids.Contains(item4)).ToList())
				{
					int num2 = list.IndexOf(item4);
					ids.Insert((num2 > 0) ? (ids.IndexOf(list[num2 - 1]) + 1) : 0, item4);
				}
				E.WidgetOrder = ids;
				Save(rebuild: true);
			}
		});
	}

	private void BuildAutomation(StackPanel page)
	{
		page.Children.Add(Ui.Section("POWER RULES"));
		page.Children.Add(GroupCard(Spotted(Line("Automatic power modes", Ui.Switch(_s.PowerRulesEnabled, (bool v) =>
		{
			_s.PowerRulesEnabled = v;
			Save();
			PowerRules.Sync();
		}), "Switch Silent / Balanced / Turbo when apps open, on low battery, or on a schedule (routes through G-Helper if running)"), "Automatic power modes", "Automatic Silent, Balanced, or Turbo per app, battery level or time of day", "automation power mode rules ghelper game turbo silent balanced battery saver low schedule time night", "line")));

		StackPanel list = new StackPanel();
		StackPanel pickerHost = new StackPanel();
		bool picking = false;

		void AddRule(string name, string proc)
		{
			string norm = PowerRules.NormalizeProcess(proc);
			if (norm.Length == 0)
			{
				return;
			}
			_s.PowerRules ??= new List<PowerRule>();
			if (_s.PowerRules.Any(r => PowerRules.IsAppRule(r) && string.Equals(PowerRules.NormalizeProcess(r.Process), norm, StringComparison.OrdinalIgnoreCase)))
			{
				picking = false;
				RenderPicker();
				return;
			}
			_s.PowerRules.Add(new PowerRule
			{
				Name = (string.IsNullOrWhiteSpace(name) ? norm : name.Trim()),
				Process = norm,
				OnOpen = "Turbo",
				OnClose = "Balanced",
				Enabled = true
			});
			Save();
			PowerRules.Sync();
			picking = false;
			RenderRules();
			RenderPicker();
			Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Refit));
		}

		void AddCondition(PowerRule rule)
		{
			_s.PowerRules ??= new List<PowerRule>();
			_s.PowerRules.Add(rule);
			Save();
			PowerRules.Sync();
			RenderRules();
			Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Refit));
		}

		FrameworkElement TimeBox(string value, Action<string> set)
		{
			TextBox box = new TextBox
			{
				Text = value,
				Width = 58.0,
				TextAlignment = TextAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0.0),
				FontSize = Ui.T(12.0),
				FontFamily = Ui.Body,
				Padding = new Thickness(4.0, 4.0, 4.0, 4.0),
				ToolTip = Ui.Tip("24-hour time, like 23:00")
			};
			box.SetResourceReference(Control.ForegroundProperty, "Text");
			box.SetResourceReference(TextBoxBase.CaretBrushProperty, "Text");
			string last = value;
			void Commit()
			{
				if (PowerRules.TryParseTime(box.Text, out TimeSpan t))
				{
					last = $"{t.Hours:00}:{t.Minutes:00}";
					box.Text = last;
					set(last);
				}
				else
				{
					box.Text = last;
				}
			}
			box.LostKeyboardFocus += (_, _) => Commit();
			box.KeyDown += (_, e) =>
			{
				if (e.Key == Key.Return)
				{
					e.Handled = true;
					Commit();
				}
			};
			return new Border
			{
				CornerRadius = new CornerRadius(8.0),
				BorderThickness = new Thickness(1.0),
				Child = box
			}.Res(Border.BackgroundProperty, "Row").Res(Border.BorderBrushProperty, "IslandEdge");
		}

		void RenderRules()
		{
			list.Children.Clear();
			List<PowerRule> rules = _s.PowerRules ??= new List<PowerRule>();
			if (rules.Count == 0)
			{
				list.Children.Add(PanelParts.Note("No power rules yet. Add an app, a battery level or a schedule below."));
				return;
			}
			foreach (PowerRule rule in rules.ToList())
			{
				PowerRule item = rule;
				StackPanel inner = new StackPanel
				{
					Margin = new Thickness(8.0, 6.0, 6.0, 8.0)
				};
				Grid head = new Grid
				{
					Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
				};
				head.ColumnDefinitions.Add(new ColumnDefinition());
				head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
				head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

				StackPanel titleStack = new StackPanel
				{
					VerticalAlignment = VerticalAlignment.Center
				};
				string titleText = (string.IsNullOrWhiteSpace(item.Name) ? item.Process : item.Name);
				TextBlock title = Ui.Label(titleText, 13.0, "Text", bold: true);
				title.TextTrimming = TextTrimming.CharacterEllipsis;
				titleStack.Children.Add(title);
				TextBlock procLabel = Ui.Label(PowerRules.Describe(item), 11.0, "TextFaint");
				procLabel.TextTrimming = TextTrimming.CharacterEllipsis;
				titleStack.Children.Add(procLabel);
				head.Children.Add(titleStack);

				FrameworkElement sw = Ui.Switch(item.Enabled, (bool on) =>
				{
					item.Enabled = on;
					Save();
					PowerRules.Sync();
				});
				sw.VerticalAlignment = VerticalAlignment.Center;
				sw.Margin = new Thickness(8.0, 0.0, 8.0, 0.0);
				Grid.SetColumn(sw, 1);
				head.Children.Add(sw);

				Border removeBtn = new Border
				{
					Width = 26.0,
					Height = 26.0,
					CornerRadius = new CornerRadius(13.0),
					VerticalAlignment = VerticalAlignment.Center,
					Child = Ui.Icon("\ue711", 10.0, "TextFaint"),
					ToolTip = Ui.Tip("Remove rule")
				};
				removeBtn.Press(() =>
				{
					_s.PowerRules.Remove(item);
					Save();
					PowerRules.Sync();
					RenderRules();
					Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Refit));
				}, 1.06, 0.9, removeBtn);
				Grid.SetColumn(removeBtn, 2);
				head.Children.Add(removeBtn);
				inner.Children.Add(head);

				if (item.Trigger == "Battery")
				{
					Grid levelRow = new Grid { Margin = new Thickness(0.0, 2.0, 0.0, 4.0) };
					levelRow.ColumnDefinitions.Add(new ColumnDefinition());
					levelRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
					TextBlock levelLbl = Ui.Label("Battery below", 11.5, "TextDim");
					levelLbl.VerticalAlignment = VerticalAlignment.Center;
					levelRow.Children.Add(levelLbl);
					Border levelSeg = Ui.Segmented(new string[5] { "10%", "15%", "20%", "30%", "50%" }, item.BatteryBelow + "%", (string level) =>
					{
						item.BatteryBelow = int.Parse(level.TrimEnd('%'), CultureInfo.InvariantCulture);
						procLabel.Text = PowerRules.Describe(item);
						Save();
						PowerRules.Sync();
					});
					Grid.SetColumn(levelSeg, 1);
					levelRow.Children.Add(levelSeg);
					inner.Children.Add(levelRow);
				}
				else if (item.Trigger == "Time")
				{
					Grid timeRow = new Grid { Margin = new Thickness(0.0, 2.0, 0.0, 4.0) };
					timeRow.ColumnDefinitions.Add(new ColumnDefinition());
					timeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
					TextBlock timeLbl = Ui.Label("Between", 11.5, "TextDim");
					timeLbl.VerticalAlignment = VerticalAlignment.Center;
					timeRow.Children.Add(timeLbl);
					StackPanel times = new StackPanel { Orientation = Orientation.Horizontal };
					times.Children.Add(TimeBox(item.From, (string v) =>
					{
						item.From = v;
						procLabel.Text = PowerRules.Describe(item);
						Save();
						PowerRules.Sync();
					}));
					TextBlock dash = Ui.Label("to", 11.5, "TextFaint");
					dash.VerticalAlignment = VerticalAlignment.Center;
					dash.Margin = new Thickness(8.0, 0.0, 8.0, 0.0);
					times.Children.Add(dash);
					times.Children.Add(TimeBox(item.To, (string v) =>
					{
						item.To = v;
						procLabel.Text = PowerRules.Describe(item);
						Save();
						PowerRules.Sync();
					}));
					Grid.SetColumn(times, 1);
					timeRow.Children.Add(times);
					inner.Children.Add(timeRow);
				}

				(string startText, string endText) = item.Trigger switch
				{
					"Battery" => ("While low", "Charging or above"),
					"Time" => ("During", "After"),
					_ => ("When opened", "When closed")
				};
				Grid openRow = new Grid { Margin = new Thickness(0.0, 2.0, 0.0, 4.0) };
				openRow.ColumnDefinitions.Add(new ColumnDefinition());
				openRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
				TextBlock openLbl = Ui.Label(startText, 11.5, "TextDim");
				openLbl.VerticalAlignment = VerticalAlignment.Center;
				openRow.Children.Add(openLbl);
				Border openSeg = Ui.Segmented(new string[3] { "Silent", "Balanced", "Turbo" }, item.OnOpen, (string mode) =>
				{
					item.OnOpen = mode;
					Save();
					PowerRules.Sync();
				});
				Grid.SetColumn(openSeg, 1);
				openRow.Children.Add(openSeg);
				inner.Children.Add(openRow);

				Grid closeRow = new Grid();
				closeRow.ColumnDefinitions.Add(new ColumnDefinition());
				closeRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
				TextBlock closeLbl = Ui.Label(endText, 11.5, "TextDim");
				closeLbl.VerticalAlignment = VerticalAlignment.Center;
				closeRow.Children.Add(closeLbl);
				Border closeSeg = Ui.Segmented(new string[3] { "Silent", "Balanced", "Turbo" }, item.OnClose, (string mode) =>
				{
					item.OnClose = mode;
					Save();
					PowerRules.Sync();
				});
				Grid.SetColumn(closeSeg, 1);
				closeRow.Children.Add(closeSeg);
				inner.Children.Add(closeRow);

				list.Children.Add(PanelParts.Card(inner));
			}
		}

		async void RenderPicker()
		{
			pickerHost.Children.Clear();
			if (!picking)
			{
				Border addBtn = Ui.Row("\ue710", "Add power rule", () =>
				{
					picking = true;
					RenderPicker();
				}, "Pick an app or type .exe name", Ui.Label("Choose", 11.5, "AccentText", bold: true));
				addBtn.Margin = new Thickness(-8.0, 2.0, -4.0, 0.0);
				pickerHost.Children.Add(addBtn);
				Border batteryBtn = Ui.Row("", "Add battery rule", () => AddCondition(new PowerRule
				{
					Name = "Low battery",
					Trigger = "Battery",
					BatteryBelow = 20,
					OnOpen = "Silent",
					OnClose = "Balanced"
				}), "Save power when the battery runs low");
				batteryBtn.Margin = new Thickness(-8.0, 2.0, -4.0, 0.0);
				pickerHost.Children.Add(batteryBtn);
				Border timeBtn = Ui.Row("", "Add schedule rule", () => AddCondition(new PowerRule
				{
					Name = "Night",
					Trigger = "Time",
					From = "23:00",
					To = "07:00",
					OnOpen = "Silent",
					OnClose = "Balanced"
				}), "Switch modes at set times every day");
				timeBtn.Margin = new Thickness(-8.0, 2.0, -4.0, 0.0);
				pickerHost.Children.Add(timeBtn);
				return;
			}

			StackPanel box = new StackPanel
			{
				Margin = new Thickness(8.0, 8.0, 8.0, 8.0)
			};
			Grid inputRow = new Grid
			{
				Margin = new Thickness(0.0, 0.0, 0.0, 8.0)
			};
			inputRow.ColumnDefinitions.Add(new ColumnDefinition());
			inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
			inputRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

			TextBox query = new TextBox
			{
				VerticalAlignment = VerticalAlignment.Center,
				Background = Brushes.Transparent,
				BorderThickness = new Thickness(0.0),
				FontSize = Ui.T(12.5),
				FontFamily = Ui.Body,
				Padding = new Thickness(8.0, 5.0, 8.0, 5.0)
			};
			query.SetResourceReference(Control.ForegroundProperty, "Text");
			query.SetResourceReference(TextBoxBase.CaretBrushProperty, "Text");

			Border field = new Border
			{
				CornerRadius = new CornerRadius(9.0),
				BorderThickness = new Thickness(1.0),
				Child = query
			}.Res(Border.BackgroundProperty, "Row").Res(Border.BorderBrushProperty, "IslandEdge");
			inputRow.Children.Add(field);

			Border confirm = Pill("Add", () => AddRule(query.Text, query.Text), small: true);
			confirm.Height = 28.0;
			confirm.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
			Grid.SetColumn(confirm, 1);
			inputRow.Children.Add(confirm);

			Border cancel = new Border
			{
				Width = 28.0,
				Height = 28.0,
				CornerRadius = new CornerRadius(9.0),
				Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
				Child = Ui.Icon("\ue711", 10.0, "TextFaint"),
				ToolTip = Ui.Tip("Cancel")
			};
			cancel.Press(() =>
			{
				picking = false;
				RenderPicker();
				Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(Refit));
			}, 1.05, 0.9, cancel);
			Grid.SetColumn(cancel, 2);
			inputRow.Children.Add(cancel);
			box.Children.Add(inputRow);

			StackPanel candidatesPanel = new StackPanel();
			candidatesPanel.Children.Add(Ui.Label("Loading apps…", 11.5, "TextFaint"));
			ScrollViewer scroll = Ui.SmoothScroll(new ScrollViewer
			{
				MaxHeight = 165.0,
				VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
				Content = candidatesPanel
			});
			box.Children.Add(scroll);
			pickerHost.Children.Add(PanelParts.Card(box));
			Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
			{
				Refit();
				query.Focus();
			}));

			List<AppCandidate> candidates = await PowerRules.CandidatesAsync();
			void Filter()
			{
				candidatesPanel.Children.Clear();
				string q = query.Text.Trim();
				List<AppCandidate> filtered = (q.Length == 0
					? candidates
					: candidates.Where(c => c.Name.Contains(q, StringComparison.OrdinalIgnoreCase) || c.Process.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList());
				if (filtered.Count == 0)
				{
					TextBlock hint = Ui.Label(q.Length > 0 ? $"Press Add to create rule for \"{PowerRules.NormalizeProcess(q)}.exe\"" : "No apps found", 11.5, "TextFaint");
					hint.Margin = new Thickness(4.0, 4.0, 4.0, 4.0);
					hint.TextWrapping = TextWrapping.Wrap;
					candidatesPanel.Children.Add(hint);
					return;
				}
				foreach (AppCandidate c in filtered.Take(30))
				{
					AppCandidate pick = c;
					Border row = Ui.Row(pick.Running ? "\ue768" : "\ue71d", pick.Name, () => AddRule(pick.Name, pick.Process), pick.Process + ".exe", pick.Running ? Ui.Label("Running", 10.5, "AccentText", bold: true) : null);
					candidatesPanel.Children.Add(row);
				}
			}
			query.TextChanged += (_, _) => Filter();
			query.KeyDown += (_, e) =>
			{
				if (e.Key == Key.Return)
				{
					e.Handled = true;
					AddRule(query.Text, query.Text);
				}
			};
			Filter();
		}

		RenderRules();
		RenderPicker();
		page.Children.Add(list);
		page.Children.Add(pickerHost);
	}

	private void BackUpSettings()
	{
		Dismiss(instant: true);
		SaveFileDialog dialog = new SaveFileDialog
		{
			Title = "Back up Tabby settings",
			FileName = SettingsBackup.DefaultFileName(),
			DefaultExt = SettingsBackup.Extension,
			Filter = "Tabby backup (*" + SettingsBackup.Extension + ")|*" + SettingsBackup.Extension,
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Personal)
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		try
		{
			SettingsBackup.Export(_s, dialog.FileName);
			Notify.Show("Settings backed up", System.IO.Path.GetFileName(dialog.FileName), "backup");
		}
		catch (Exception ex)
		{
			App.Log(ex);
			Notify.Show("Backup failed", ex.Message, "backup");
		}
	}

	private void RestoreSettings()
	{
		Dismiss(instant: true);
		OpenFileDialog dialog = new OpenFileDialog
		{
			Title = "Restore Tabby settings",
			Filter = "Tabby backup (*" + SettingsBackup.Extension + ")|*" + SettingsBackup.Extension + "|All files (*.*)|*.*",
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Personal)
		};
		if (dialog.ShowDialog() != true)
		{
			return;
		}
		string? problem;
		try
		{
			problem = SettingsBackup.Stage(dialog.FileName);
		}
		catch (Exception ex)
		{
			App.Log(ex);
			problem = ex.Message;
		}
		if (problem != null)
		{
			Notify.Show("Couldn't restore settings", problem, "backup");
			return;
		}
		App.Reload();
	}

	private Border OpenRow(string glyph, string title, Action open, string? trailing, string? tip)
	{
		Border border = Ui.Row(glyph, title, () =>
		{
			Dismiss(instant: true);
			open();
		}, null, (trailing == null) ? null : Ui.Label(trailing, 11.5, "TextFaint"));
		border.Margin = new Thickness(-8.0, 2.0, -4.0, 0.0);
		if (tip != null)
		{
			border.ToolTip = Ui.Tip(title, tip);
		}
		return border;
	}

	private FrameworkElement PlaceLine()
	{
		StackPanel host = new StackPanel();
		Show(picking: false);
		return host;
		void Show(bool picking)
		{
			host.Children.Clear();
			if (picking)
			{
				host.Children.Add(new PlacePicker(() =>
				{
					Show(picking: false);
				})
				{
					Margin = new Thickness(2.0, 4.0, 0.0, 6.0)
				});
			}
			else
			{
				Border control = Pill(Weather.HasPlace ? "Change" : "Choose", () =>
				{
					Show(picking: true);
				}, small: true);
				host.Children.Add(Line(Weather.HasPlace ? _s.WeatherPlace : "No place yet", control, Weather.HasPlace ? null : "Search your city or use your location"));
			}
		}
	}

	private StackPanel More(StackPanel page, string tab)
	{
		bool open = _moreOpen.Contains(tab);
		StackPanel body = new StackPanel
		{
			Visibility = ((!open) ? Visibility.Collapsed : Visibility.Visible)
		};
		TextBlock chevron = Ui.Icon(open ? "\ue70e" : "\ue70d", 10.5, "TextDim");
		chevron.VerticalAlignment = VerticalAlignment.Center;
		TextBlock label = Ui.Label(open ? "Hide advanced options" : "Advanced options", 12.0, "TextDim", bold: true);
		label.VerticalAlignment = VerticalAlignment.Center;
		Grid row = new Grid();
		row.ColumnDefinitions.Add(new ColumnDefinition());
		row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		row.Children.Add(label);
		Grid.SetColumn(chevron, 1);
		row.Children.Add(chevron);
		Border button = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(13.0, 8.0, 13.0, 8.0),
			Margin = new Thickness(0.0, 14.0, 0.0, 4.0),
			Child = row
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		button.Press(() =>
		{
			Set(!open, reveal: true);
		}, 1.0, 0.985, button);
		_unfold[body] = () =>
		{
			if (!open)
			{
				Set(to: true, reveal: false);
			}
		};
		page.Children.Add(button);
		page.Children.Add(body);
		return body;
		void Set(bool to, bool reveal)
		{
			open = to;
			if (open)
			{
				if (!_moreOpen.Contains(tab))
				{
					_moreOpen.Add(tab);
				}
			}
			else
			{
				_moreOpen.Remove(tab);
			}
			body.Visibility = ((!open) ? Visibility.Collapsed : Visibility.Visible);
			chevron.Text = (open ? "\ue70e" : "\ue70d");
			label.Text = (open ? "Hide advanced options" : "Advanced options");
			if (open)
			{
				if (Motion.On)
				{
					Motion.To(body, UIElement.OpacityProperty, 1.0, 160.0, Motion.Out, null, 0.0);
					Motion.To(Motion.Fx(body).Move, TranslateTransform.YProperty, 0.0, 200.0, Motion.Out, null, 5.0);
				}
				if (reveal)
				{
					Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
					{
						button.BringIntoView(new Rect(0.0, 0.0, 10.0, 160.0));
					}));
				}
			}
		}
	}

	private FrameworkElement Needs(bool ok, string reason, string fixLabel, Action fix, params FrameworkElement[] lines)
	{
		StackPanel stackPanel = new StackPanel();
		foreach (FrameworkElement element in lines)
		{
			stackPanel.Children.Add(element);
		}
		if (ok)
		{
			return stackPanel;
		}
		stackPanel.Opacity = 0.35;
		stackPanel.IsHitTestVisible = false;
		Grid grid = new Grid
		{
			Margin = new Thickness(2.0, 0.0, 0.0, 6.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock textBlock = Ui.Icon("\ue946", 11.0, "TextDim");
		textBlock.Margin = new Thickness(0.0, 1.0, 7.0, 0.0);
		stackPanel2.Children.Add(textBlock);
		TextBlock textBlock2 = Ui.Label(reason, 12.0, "TextDim");
		textBlock2.TextWrapping = TextWrapping.Wrap;
		stackPanel2.Children.Add(textBlock2);
		grid.Children.Add(stackPanel2);
		Border element2 = Pill(fixLabel, () =>
		{
			fix();
			StaySoon();
		}, small: true);
		Grid.SetColumn(element2, 1);
		grid.Children.Add(element2);
		return new StackPanel
		{
			Children = 
			{
				(UIElement)stackPanel,
				(UIElement)grid
			}
		};
	}

	private void StaySoon()
	{
		Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(StayRebuild));
	}

	private bool Wearing(DockStyle st)
	{
		bool? minimal = st.Minimal;
		if (minimal.HasValue)
		{
			bool valueOrDefault = minimal == true;
			if (L.Minimal != valueOrDefault)
			{
				goto IL_00cc;
			}
		}
		if (L.Layout == st.Layout && L.Size == st.Size && L.IconSize == st.Size && (!st.Bold || _s.BoldText) && L.BarPx == 0.0 && L.IslandPx == 0.0)
		{
			return L.IconPx == 0.0;
		}
		goto IL_00cc;
		IL_00cc:
		return false;
	}

	private void BuildStyles(StackPanel page)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock textBlock = Ui.Section("START HERE");
		textBlock.Margin = new Thickness(4.0, 4.0, 0.0, 8.0);
		grid.Children.Add(textBlock);
		(DockLayout, bool)? styleUndo = _styleUndo;
		if (styleUndo.HasValue)
		{
			(DockLayout Layout, bool Bold) undo = styleUndo.GetValueOrDefault();
			Border border = Pill("Undo", () =>
			{
				_styleUndo = null;
				_s.BoldText = undo.Bold;
				TakeLayout(undo.Layout);
			}, small: true);
			border.Margin = new Thickness(0.0, 0.0, 8.0, 4.0);
			border.ToolTip = Ui.Tip("Undo", null, "Back to how the dock was before");
			Grid.SetColumn(border, 1);
			grid.Children.Add(border);
		}
		page.Children.Add(grid);
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 3,
			Margin = new Thickness(-3.0, 0.0, -3.0, 0.0)
		};
		DockStyle[] styles = Styles;
		foreach (DockStyle dockStyle in styles)
		{
			uniformGrid.Children.Add(Spotted(StyleCard(dockStyle), dockStyle.Name, dockStyle.Tagline, "style"));
		}
		page.Children.Add(uniformGrid);
	}

	internal static Grid StyleArt(DockStyle st, bool minimalNow, double height = 46.0)
	{
		Grid art = new Grid
		{
			Height = height
		};
		art.Children.Add(new Border
		{
			CornerRadius = new CornerRadius(10.0)
		}.Res(Border.BackgroundProperty, "Field"));
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		double num = ((st.Size == "L") ? 13 : 10);
		bool flag = st.Minimal ?? minimalNow;
		double[] array = new double[4] { 10.0, 26.0, 14.0, 12.0 };
		foreach (double num2 in array)
		{
			if (flag)
			{
				if (stackPanel.Children.Count > 0)
				{
					stackPanel.Children.Add(new Border
					{
						Width = 1.0,
						Height = num * 0.8,
						Margin = new Thickness(3.0, 0.0, 3.0, 0.0)
					}.Res(Border.BackgroundProperty, "TextFaint"));
				}
				stackPanel.Children.Add(new Border
				{
					Width = num2 * 0.7,
					Height = 4.0,
					CornerRadius = new CornerRadius(2.0)
				}.Res(Border.BackgroundProperty, "TextDim"));
			}
			else
			{
				stackPanel.Children.Add(new Border
				{
					Width = num2,
					Height = num,
					CornerRadius = new CornerRadius(3.5),
					Margin = new Thickness(1.5, 0.0, 1.5, 0.0)
				}.Res(Border.BackgroundProperty, "AccentSoft"));
			}
		}
		Border element = new Border
		{
			Child = stackPanel,
			CornerRadius = new CornerRadius((!(st.Layout == "Full")) ? 6 : 0),
			Padding = new Thickness((st.Layout == "Full") ? 12 : 5, 4.0, (st.Layout == "Full") ? 12 : 5, 4.0),
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness((!(st.Layout == "Full")) ? 14 : 0, 0.0, (!(st.Layout == "Full")) ? 14 : 0, (!(st.Layout == "Full")) ? 6 : 0),
			HorizontalAlignment = ((!(st.Layout == "Full")) ? HorizontalAlignment.Center : HorizontalAlignment.Stretch),
			BorderThickness = new Thickness(1.0)
		}.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
		art.Children.Add(element);
		art.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			art.Clip = new RectangleGeometry(new Rect(e.NewSize), 10.0, 10.0);
		};
		return art;
	}

	private Border StyleCard(DockStyle st)
	{
		Grid element = StyleArt(st, L.Minimal);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(4.0, 6.0, 3.0, 2.0)
		};
		stackPanel.Children.Add(Ui.Label(st.Name, 12.5, "Text", bold: true));
		TextBlock textBlock = Ui.Label(st.Tagline, 10.5, "TextFaint");
		textBlock.TextWrapping = TextWrapping.Wrap;
		stackPanel.Children.Add(textBlock);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(element);
		stackPanel2.Children.Add(stackPanel);
		Border border = new Border
		{
			Padding = new Thickness(3.0),
			Margin = new Thickness(3.0, 0.0, 3.0, 4.0),
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(2.0),
			Child = stackPanel2
		};
		if (Wearing(st))
		{
			border.Res(Border.BorderBrushProperty, "Accent");
		}
		else
		{
			border.BorderBrush = Brushes.Transparent;
		}
		border.Press(() =>
		{
			if (!Wearing(st))
			{
				(DockLayout, bool) valueOrDefault = _styleUndo.GetValueOrDefault();
				if (!_styleUndo.HasValue)
				{
					valueOrDefault = (DockLayout.From(_dock.L), _s.BoldText);
					_styleUndo = valueOrDefault;
				}
				bool? minimal = st.Minimal;
				if (minimal.HasValue)
				{
					bool valueOrDefault2 = minimal == true;
					E.Minimal = valueOrDefault2;
				}
				E.Layout = st.Layout;
				E.Size = st.Size;
				E.IconSize = st.Size;
				E.BarPx = 0.0;
				E.IslandPx = 0.0;
				E.IconPx = 0.0;
				if (st.Bold)
				{
					_s.BoldText = true;
				}
				Save(rebuild: true);
				StaySoon();
			}
		}, 1.03, 0.96);
		_styleCards.Add((st, border));
		return border;
	}

	private static FrameworkElement Pictures(IReadOnlyList<(string Value, string Name, string? Sub, Func<FrameworkElement> Art)> options, string current, Action<string> pick)
	{
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = options.Count,
			Margin = new Thickness(-3.0, 0.0, -3.0, 0.0)
		};
		List<Border> cards = new List<Border>();
		foreach (var option in options)
		{
			string value = option.Value;
			string name = option.Name;
			string item = option.Sub;
			Func<FrameworkElement> item2 = option.Art;
			Grid pic = new Grid
			{
				Height = 46.0,
				Tag = item2
			};
			pic.Children.Add(new Border
			{
				CornerRadius = new CornerRadius(10.0)
			}.Res(Border.BackgroundProperty, "Field"));
			pic.Children.Add(item2());
			pic.SizeChanged += (object _, SizeChangedEventArgs e) =>
			{
				pic.Clip = new RectangleGeometry(new Rect(e.NewSize), 10.0, 10.0);
			};
			StackPanel stackPanel = new StackPanel
			{
				Margin = new Thickness(4.0, 6.0, 3.0, 2.0)
			};
			stackPanel.Children.Add(Ui.Label(name, 12.5, "Text", bold: true));
			if (item != null)
			{
				TextBlock textBlock = Ui.Label(item, 10.5, "TextFaint");
				textBlock.TextWrapping = TextWrapping.Wrap;
				stackPanel.Children.Add(textBlock);
			}
			StackPanel stackPanel2 = new StackPanel();
			stackPanel2.Children.Add(pic);
			stackPanel2.Children.Add(stackPanel);
			Border card = new Border
			{
				Padding = new Thickness(3.0),
				Margin = new Thickness(3.0, 0.0, 3.0, 4.0),
				CornerRadius = new CornerRadius(14.0),
				BorderThickness = new Thickness(2.0),
				Child = stackPanel2,
				Background = Brushes.Transparent,
				Tag = new Find(name, item, null, "choice")
			};
			if (value == current)
			{
				card.Res(Border.BorderBrushProperty, "Accent");
			}
			else
			{
				card.BorderBrush = Brushes.Transparent;
			}
			card.MouseEnter += (object _, MouseEventArgs _) =>
			{
				if (value != current)
				{
					card.Res(Border.BorderBrushProperty, "IslandEdge");
				}
			};
			card.MouseLeave += (object _, MouseEventArgs _) =>
			{
				if (value != current)
				{
					card.BorderBrush = Brushes.Transparent;
				}
			};
			card.Press(() =>
			{
				if (!(value == current))
				{
					current = value;
					foreach (Border item3 in cards)
					{
						item3.BorderBrush = Brushes.Transparent;
					}
					card.Res(Border.BorderBrushProperty, "Accent");
					pick(value);
				}
			}, 1.03, 0.96);
			Access.Name(card, () => (!(value == current)) ? name : (name + ", selected"));
			cards.Add(card);
			uniformGrid.Children.Add(card);
		}
		return uniformGrid;
	}

	private static FrameworkElement DockArt(bool full, double bar = 12.5, double icon = 5.5, string arrange = "Left", double share = 1.0)
	{
		StackPanel stackPanel = Group(new FrameworkElement[1] { Block(icon, "Accent") });
		StackPanel stackPanel2 = Group(new FrameworkElement[3]
		{
			Block(icon, "TextDim"),
			Block(icon, "TextDim"),
			Block(icon, "TextDim")
		});
		StackPanel stackPanel3 = Group(new FrameworkElement[2]
		{
			Block(icon * 1.7, "AccentSoft"),
			Block(icon * 1.3, "AccentSoft")
		});
		stackPanel2.Margin = new Thickness(3.0, 0.0, 3.0, 0.0);
		FrameworkElement child;
		if (!full || arrange == "Grouped")
		{
			StackPanel stackPanel4 = Group(new FrameworkElement[3] { stackPanel, stackPanel2, stackPanel3 });
			stackPanel4.HorizontalAlignment = HorizontalAlignment.Center;
			child = stackPanel4;
		}
		else
		{
			Grid grid = new Grid
			{
				ColumnDefinitions = 
				{
					new ColumnDefinition
					{
						Width = GridLength.Auto
					},
					new ColumnDefinition(),
					new ColumnDefinition
					{
						Width = GridLength.Auto
					}
				},
				Children = { (UIElement)stackPanel }
			};
			stackPanel2.HorizontalAlignment = ((arrange == "Center") ? HorizontalAlignment.Center : HorizontalAlignment.Left);
			Grid.SetColumn(stackPanel2, 1);
			grid.Children.Add(stackPanel2);
			Grid.SetColumn(stackPanel3, 2);
			grid.Children.Add(stackPanel3);
			child = grid;
		}
		bool flag = full && share >= 1.0;
		Border glass = new Border
		{
			Child = child,
			Height = bar,
			Padding = new Thickness(4.0, 0.0, 4.0, 0.0),
			BorderThickness = new Thickness(1.0),
			CornerRadius = new CornerRadius(flag ? 0.0 : (bar / 2.6)),
			VerticalAlignment = VerticalAlignment.Bottom,
			HorizontalAlignment = ((!(full & flag)) ? HorizontalAlignment.Center : HorizontalAlignment.Stretch),
			Margin = (flag ? new Thickness(-1.0, 0.0, -1.0, -1.0) : new Thickness(0.0, 0.0, 0.0, full ? 1 : 6))
		}.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
		Grid host = new Grid();
		host.Children.Add(glass);
		if (full && !flag)
		{
			host.SizeChanged += (object _, SizeChangedEventArgs e) =>
			{
				glass.BeginAnimation(FrameworkElement.WidthProperty, null);
				glass.Width = Math.Round(e.NewSize.Width * share);
			};
			host.Tag = (Func<double, bool>)((double next) =>
			{
				if (next >= 1.0 || host.ActualWidth <= 0.0)
				{
					return false;
				}
				share = next;
				Motion.To(glass, FrameworkElement.WidthProperty, Math.Round(host.ActualWidth * next), 420.0, Motion.Spring);
				return true;
			});
		}
		return host;
		Border Block(double w, string brush)
		{
			return new Border
			{
				Width = w,
				Height = icon,
				CornerRadius = new CornerRadius(Math.Min(2.5, icon / 2.6)),
				Margin = new Thickness(1.1, 0.0, 1.1, 0.0)
			}.Res(Border.BackgroundProperty, brush);
		}
		static StackPanel Group(params FrameworkElement[] items)
		{
			StackPanel stackPanel5 = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				VerticalAlignment = VerticalAlignment.Center
			};
			foreach (FrameworkElement element in items)
			{
				stackPanel5.Children.Add(element);
			}
			return stackPanel5;
		}
	}

	private FrameworkElement WidthLine()
	{
		double num = Math.Round(BarShare * 100.0);
		TextBlock value = Ui.Label(Say(num), 12.0, "TextDim");
		value.MinWidth = 78.0;
		value.TextAlignment = TextAlignment.Right;
		value.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		Slider slider = Ui.Slider(40.0, 100.0, num, (double v) =>
		{
			v = Math.Round(v / 5.0) * 5.0;
			value.Text = Say(v);
			if (!(Math.Abs(v - Math.Round(BarShare * 100.0)) < 0.5))
			{
				E.BarWidth = v;
				Save(rebuild: true);
				RedrawPictures();
			}
		});
		slider.Width = 150.0;
		slider.SmallChange = 5.0;
		slider.LargeChange = 10.0;
		slider.TickFrequency = 5.0;
		slider.IsSnapToTickEnabled = true;
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(value);
		stackPanel.Children.Add(slider);
		return Line("Width", stackPanel, "How much of the screen the bar spans. Narrower: centered, with rounded ends");
		static string Say(double v)
		{
			if (!(v >= 100.0))
			{
				return $"{v:0} %";
			}
			return "Edge to edge";
		}
	}

	private void RedrawPictures()
	{
		double share;
		if (_pages.TryGetValue("Dock", out StackPanel value))
		{
			share = BarShare;
			Walk(value);
		}
		void Walk(DependencyObject d)
		{
			if (d is Grid { Tag: Func<FrameworkElement> tag, Children: { Count: >1 } } grid)
			{
				if (!(grid.Children[1] is FrameworkElement { Tag: Func<double, bool> tag2 }) || !tag2(share))
				{
					grid.Children.RemoveAt(1);
					grid.Children.Insert(1, tag());
				}
				return;
			}
			foreach (DependencyObject item in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())
			{
				Walk(item);
			}
		}
	}

	private StackPanel Page(string tab)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(22.0, 10.0, 18.0, 18.0)
		};
		_pages[tab] = stackPanel;
		return stackPanel;
	}

	private void ShowTab(string tab)
	{
		ShowTab(tab, animate: true);
	}

	private void ShowTab(string tab, bool animate)
	{
		if (!_pages.TryGetValue(tab, out StackPanel value) && !_pages.TryGetValue(tab = "Look", out value))
		{
			return;
		}
		_tab = tab;
		PaintNav(tab);
		var (title, sub) = PageMeta(tab);
		UpdatePageHeader(title, sub);
		if (_page.Content != value)
		{
			_page.Content = value;
			_scroll.ScrollToVerticalOffset(0.0);
			if (animate && Motion.On)
			{
				Motion.To(value, UIElement.OpacityProperty, 1.0, 150.0, Motion.Out, null, 0.0);
				Motion.To(Motion.Fx(value).Move, TranslateTransform.YProperty, 0.0, 190.0, Motion.Out, null, 5.0);
			}
		}
	}

	private static string PanelTextName(double f)
	{
		if (!(f < 0.96))
		{
			if (!(f > 1.15))
			{
				if (!(f > 1.04))
				{
					return "Default";
				}
				return "Large";
			}
			return "Larger";
		}
		return "Small";
	}

	private void Edited()
	{
		if (_s.Look.Length != 0 && !_s.LookEdited)
		{
			_s.LookEdited = true;
			PaintLooks();
		}
	}

	public void ShowCurrent()
	{
		double verticalOffset = _scroll.VerticalOffset;
		Build();
		_scroll.ScrollToVerticalOffset(verticalOffset);
	}

	private void PickLook(Look? look)
	{
		if ((object)look == null)
		{
			if (_s.Look.Length == 0)
			{
				return;
			}
			Looks.Restore(_s);
		}
		else
		{
			if (_s.Look == look.Name && !_s.LookEdited)
			{
				return;
			}
			Looks.Apply(_s, look);
		}
		double verticalOffset = _scroll.VerticalOffset;
		Save(rebuild: true);
		Build();
		_scroll.ScrollToVerticalOffset(verticalOffset);
		foreach (var lookCard in _lookCards)
		{
			var (text, card, _) = lookCard;
			if (text == (look?.Name ?? ""))
			{
				Motion.Scale(card, 1.05, 140.0, Motion.Out);
				Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
				{
					Motion.Scale(card, 1.0, 560.0, Motion.Bouncy);
				}));
			}
		}
	}

	private void PaintLooks()
	{
		foreach (var lookCard in _lookCards)
		{
			string item = lookCard.Name;
			Border item2 = lookCard.Card;
			Border item3 = lookCard.Chip;
			bool flag = item == _s.Look;
			if (flag)
			{
				item2.Res(Border.BorderBrushProperty, "Accent");
			}
			else
			{
				item2.BorderBrush = Brushes.Transparent;
			}
			item3.Visibility = ((!flag || !_s.LookEdited || item.Length <= 0) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private Border LookCard(Look? look)
	{
		Grid art = new Grid
		{
			Height = 60.0
		};
		art.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			art.Clip = new RectangleGeometry(new Rect(e.NewSize), 11.0, 11.0);
		};
		art.Children.Add(((object)look != null) ? Scenes.Fill(look.Name) : YoursArt());
		art.Children.Add(new Border
		{
			Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(130, 0, 0, 0), 90.0),
			IsHitTestVisible = false
		});
		FrameworkElement frameworkElement = MiniDock(look);
		frameworkElement.LayoutTransform = new ScaleTransform(0.6, 0.6);
		frameworkElement.Margin = new Thickness(0.0, 0.0, 0.0, 3.0);
		art.Children.Add(frameworkElement);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(7.0),
			Padding = new Thickness(7.0, 2.0, 7.0, 2.0),
			Margin = new Thickness(0.0, 6.0, 6.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)),
			Child = Ui.Label("Edited", 10.5),
			ToolTip = Ui.Tip("Changed by you", "Click the card to reset it to the theme")
		};
		art.Children.Add(border);
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(4.0, 6.0, 3.0, 2.0)
		};
		stackPanel.Children.Add(Ui.Label(look?.Name ?? "Yours", 12.5, "Text", bold: true));
		TextBlock textBlock = Ui.Label(look?.Tagline ?? "Your own colors", 10.5, "TextFaint");
		textBlock.TextWrapping = TextWrapping.Wrap;
		stackPanel.Children.Add(textBlock);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(art);
		stackPanel2.Children.Add(stackPanel);
		Border border2 = new Border
		{
			Padding = new Thickness(3.0),
			Margin = new Thickness(3.0, 0.0, 3.0, 4.0),
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(2.0),
			Child = stackPanel2
		};
		border2.Press(() =>
		{
			PickLook(look);
		}, 1.03, 0.96);
		_lookCards.Add((look?.Name ?? "", border2, border));
		return border2;
	}

	private Border YoursArt()
	{
		var (glass, accentHex, _) = YoursLook();
		return GlassArt(glass, accentHex);
	}

	private static Border GlassArt(ThemePreset glass, string accentHex)
	{
		Color c = ThemeManager.Hex(glass.Top);
		Color endColor = ThemeManager.Hex(glass.Bottom);
		Color c2 = ThemeManager.Hex(accentHex);
		Border border = new Border
		{
			Background = new LinearGradientBrush(ThemeManager.Lighten(c, 0.12), endColor, new Point(0.0, 0.0), new Point(1.0, 1.0))
		};
		RadialGradientBrush radialGradientBrush = new RadialGradientBrush
		{
			Center = new Point(0.25, 0.1),
			GradientOrigin = new Point(0.25, 0.1),
			RadiusX = 0.9,
			RadiusY = 0.9
		};
		radialGradientBrush.GradientStops.Add(new GradientStop(ThemeManager.WithAlpha(c2, 0.55), 0.0));
		radialGradientBrush.GradientStops.Add(new GradientStop(ThemeManager.WithAlpha(c2, 0.0), 1.0));
		border.Child = new Border
		{
			Background = radialGradientBrush
		};
		return border;
	}

	private (ThemePreset Glass, string Accent, Dictionary<string, string> Islands) YoursLook()
	{
		if (_s.Look.Length == 0)
		{
			return (Glass: ThemeManager.GlassFor(_s.Theme, _s.CustomColor), Accent: _s.Accent, Islands: _s.IslandTints);
		}
		SavedLook savedLook = _s.Yours ?? new SavedLook();
		return (Glass: ThemeManager.GlassFor(savedLook.Theme, savedLook.CustomColor), Accent: savedLook.Accent, Islands: savedLook.Islands);
	}

	private FrameworkElement MiniDock(Look? look)
	{
		ThemePreset glass;
		string accentHex;
		Dictionary<string, string> islands;
		if ((object)look == null)
		{
			(glass, accentHex, islands) = YoursLook();
		}
		else
		{
			ThemePreset glass2 = look.Glass;
			string accent = look.Accent;
			Dictionary<string, string> islands2 = look.Islands;
			islands = islands2;
			accentHex = accent;
			glass = glass2;
		}
		return MiniDock(glass, accentHex, islands, look?.Spark, look?.Water);
	}

	private static FrameworkElement MiniDock(ThemePreset glass, string accentHex, Dictionary<string, string> islands, string? spark, string[]? water, bool full = false, bool minimal = false)
	{
		Color c = ThemeManager.Hex(glass.Top);
		Color c2 = ThemeManager.Hex(glass.Bottom);
		Color color = ThemeManager.Hex(accentHex);
		StackPanel row = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center
		};
		Island("logo", 17.0, new Logo(11.0, "Text", (spark != null) ? ThemeManager.Hex(spark) : Logo.Red));
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		int[] array = new int[3] { 0, 1, 2 };
		for (int i = 0; i < array.Length; i++)
		{
			_ = array[i];
			stackPanel.Children.Add(new Border
			{
				Width = 6.0,
				Height = 6.0,
				CornerRadius = new CornerRadius(2.0),
				Margin = new Thickness(1.5, 0.0, 1.5, 0.0),
				Background = new SolidColorBrush(Color.FromArgb(200, byte.MaxValue, byte.MaxValue, byte.MaxValue))
			});
		}
		Island("apps", 34.0, stackPanel);
		Island("todo", 18.0);
		string[] array2 = water ?? Looks.DefaultWater;
		Island("water", 20.0, new Border
		{
			Height = 8.0,
			VerticalAlignment = VerticalAlignment.Bottom,
			CornerRadius = new CornerRadius(0.0, 0.0, 4.0, 4.0),
			Background = new SolidColorBrush(ThemeManager.WithAlpha(ThemeManager.Hex(array2[2]), 0.85))
		});
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		array = new int[3] { 0, 1, 2 };
		for (int i = 0; i < array.Length; i++)
		{
			_ = array[i];
			stackPanel2.Children.Add(new Ellipse
			{
				Width = 6.0,
				Height = 6.0,
				Margin = new Thickness(1.0, 0.0, 1.0, 0.0),
				StrokeThickness = 1.2,
				Stroke = new SolidColorBrush(color)
			});
		}
		Island("toggles", 26.0, stackPanel2);
		Island("clock", 20.0, new Border
		{
			Width = 10.0,
			Height = 2.5,
			CornerRadius = new CornerRadius(1.0),
			Background = new SolidColorBrush(Color.FromArgb(220, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		});
		return new Border
		{
			Child = row,
			Padding = new Thickness(3.0),
			CornerRadius = new CornerRadius((!full) ? 8 : 0),
			BorderThickness = new Thickness(full ? 0.0 : 0.8),
			HorizontalAlignment = ((!full) ? HorizontalAlignment.Center : HorizontalAlignment.Stretch),
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(0.0, 0.0, 0.0, (!full) ? 7 : 0),
			Background = new LinearGradientBrush(ThemeManager.WithAlpha(ThemeManager.Lighten(c, 0.06), 0.92), ThemeManager.WithAlpha(c2, 0.96), 90.0),
			BorderBrush = new SolidColorBrush(Color.FromArgb(60, byte.MaxValue, byte.MaxValue, byte.MaxValue)),
			IsHitTestVisible = false
		};
		Border Island(string id, double w, UIElement? child = null)
		{
			if (minimal && row.Children.Count > 0)
			{
				row.Children.Add(new Border
				{
					Width = 1.0,
					Height = 10.0,
					Margin = new Thickness(3.0, 0.0, 0.0, 0.0),
					VerticalAlignment = VerticalAlignment.Center,
					Background = new SolidColorBrush(Color.FromArgb(90, byte.MaxValue, byte.MaxValue, byte.MaxValue))
				});
			}
			Border border = new Border
			{
				Width = w,
				Height = 16.0,
				CornerRadius = new CornerRadius(5.0),
				Margin = new Thickness((row.Children.Count != 0) ? 3 : 0, 0.0, 0.0, 0.0),
				Child = child
			};
			Border border2 = border;
			Brush background;
			if (minimal)
			{
				background = Brushes.Transparent;
			}
			else
			{
				background = ((islands.TryGetValue(id, out string value) && value.Length > 0) ? ((Brush)new LinearGradientBrush(ThemeManager.WithAlpha(ThemeManager.Hex(value), 0.62), ThemeManager.WithAlpha(ThemeManager.Hex(value), 0.36), 90.0)) : ((Brush)new SolidColorBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue))));
			}
			border2.Background = background;
			row.Children.Add(border);
			return border;
		}
	}

	private void Save(bool rebuild = false)
	{
		_s.Save();
		_seen = Snapshot();
		ThemeManager.Apply(_s);
		if (rebuild)
		{
			DockWindow.RebuildAll();
		}
		else
		{
			DockWindow.RecolorAll();
		}
		PaintSelection();
	}

	private StackPanel TintPicker(string id)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		List<(string Hex, Border Ring)> rings = new List<(string, Border)>();
		string[] islandColors = ThemeManager.IslandColors;
		foreach (string text in islandColors)
		{
			FrameworkElement child = ((text.Length == 0) ? ((FrameworkElement)new Border
			{
				Width = 14.0,
				Height = 14.0,
				CornerRadius = new CornerRadius(7.0),
				BorderThickness = new Thickness(1.5)
			}.Res(Border.BorderBrushProperty, "TextFaint")) : ((FrameworkElement)new Ellipse
			{
				Width = 14.0,
				Height = 14.0,
				Fill = new SolidColorBrush(ThemeManager.Hex(text))
			}));
			Border border = new Border
			{
				Width = 22.0,
				Height = 22.0,
				CornerRadius = new CornerRadius(11.0),
				BorderThickness = new Thickness(1.5),
				Child = child,
				Margin = new Thickness(1.0, 0.0, 1.0, 0.0),
				ToolTip = ((text.Length == 0) ? Ui.Tip("Default glass") : null)
			};
			string value = text;
			border.Press(() =>
			{
				if (value.Length == 0)
				{
					_s.IslandTints.Remove(id);
				}
				else
				{
					_s.IslandTints[id] = value;
				}
				Edited();
				_s.Save();
				DockWindow.RetintAll();
				Paint();
			}, 1.15, 0.85);
			rings.Add((text, border));
			stackPanel.Children.Add(border);
		}
		Paint();
		return stackPanel;
		void Paint()
		{
			string text2 = (_s.IslandTints.TryGetValue(id, out string value2) ? value2 : "");
			foreach (var (text3, border2) in rings)
			{
				if (text3 == text2)
				{
					border2.Res(Border.BorderBrushProperty, "Text");
				}
				else
				{
					border2.BorderBrush = Brushes.Transparent;
				}
			}
		}
	}

	private static (Border View, Action Refresh) Stepper(Func<double> current, double min, double max, Action<double> set)
	{
		TextBox box = new TextBox
		{
			Width = 42.0,
			TextAlignment = TextAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			FontSize = Ui.T(13.0),
			FontFamily = Ui.Body
		};
		box.SetResourceReference(Control.ForegroundProperty, "Text");
		box.SetResourceReference(TextBoxBase.CaretBrushProperty, "Text");
		box.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				if (TryRead(out var v))
				{
					Commit(v);
				}
				else
				{
					Refresh();
				}
				box.SelectAll();
				e.Handled = true;
			}
		};
		box.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			if (TryRead(out var v))
			{
				Commit(v);
			}
			else
			{
				Refresh();
			}
		};
		box.GotKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			box.Dispatcher.BeginInvoke(new Action(box.SelectAll));
		};
		box.PreviewMouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			if (box.IsKeyboardFocusWithin)
			{
				Commit((TryRead(out var v) ? v : current()) + (double)Math.Sign(e.Delta));
				e.Handled = true;
			}
		};
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel.Children.Add(Step("\ue738", -1));
		stackPanel.Children.Add(box);
		stackPanel.Children.Add(Step("\ue710", 1));
		Border item = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(2.0),
			Child = stackPanel
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		Refresh();
		return (View: item, Refresh: Refresh);
		void Commit(double v)
		{
			v = Math.Round(Math.Clamp(v, min, max) * 2.0) / 2.0;
			if (Math.Abs(v - current()) > 0.01)
			{
				set(v);
			}
			Refresh();
		}
		void Refresh()
		{
			box.Text = current().ToString("0.#", CultureInfo.InvariantCulture);
		}
		Border Step(string glyph, int dir)
		{
			Border border = new Border
			{
				Width = 28.0,
				Height = 28.0,
				CornerRadius = new CornerRadius(8.0),
				Child = Ui.Icon(glyph, 10.0, "TextDim")
			};
			AutomationProperties.SetName(border, (dir < 0) ? "Smaller" : "Larger");
			return border.Press(() =>
			{
				Commit((TryRead(out var v) ? v : current()) + (double)dir);
			}, 1.08, 0.88, border);
		}
		bool TryRead(out double v)
		{
			return double.TryParse(box.Text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out v);
		}
	}

	private void BuildScreens(StackPanel page)
	{
		page.Children.Add(Ui.Section("SCREENS"));
		if (!_dock.IsMain)
		{
			page.Children.Add(Note("You're changing the dock on " + _dock.DockName + ". Open Customize from another dock to change that one."));
			page.Children.Add(Ui.Row("\ue8c8", "Use the main dock's setup", () =>
			{
				TakeLayout(DockLayout.From(_s));
			}, "Copies it here, then change anything you like"));
		}
		List<Win32.Display> list = Win32.Displays();
		List<Win32.Display> list2 = list.Where((Win32.Display d) => !d.Primary).ToList();
		if (list2.Count == 0)
		{
			page.Children.Add(Note("One screen now. Another one you plug in gets its own dock."));
			return;
		}
		if (_screenPick == null || list2.All((Win32.Display d) => d.Id != _screenPick))
		{
			_screenPick = list2[0].Id;
		}
		page.Children.Add(ScreenMap(list, Mode));
		Win32.Display display = list2.First((Win32.Display d) => d.Id == _screenPick);
		string id = display.Id;
		Grid grid = new Grid
		{
			Margin = new Thickness(2.0, 10.0, 0.0, 6.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(Ui.Label(DockWindow.ScreenLabel(display), 13.0, "Text", bold: true));
		stackPanel.Children.Add(Ui.Label($"{display.Bounds.Width} × {display.Bounds.Height} · {display.Scale * 100.0:0}%", 11.0, "TextFaint"));
		grid.Children.Add(stackPanel);
		Border border = Pill("Identify", ScreenBadge.ShowAll, small: true);
		border.ToolTip = Ui.Tip("Identify screens", null, "Shows each screen's name on it");
		border.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		page.Children.Add(grid);
		string text = Mode(id) switch
		{
			"Minimal" => "Minimal", 
			"Custom" => "Custom", 
			"Off" => "Off", 
			_ => "Main", 
		};
		page.Children.Add(Pictures(new _003C_003Ez__ReadOnlyArray<(string, string, string, Func<FrameworkElement>)>(new (string, string, string, Func<FrameworkElement>)[4]
		{
			("Main", "Same as main", "Copies the main dock, always", () => ScreenArt("Main")),
			("Minimal", "Simple", "Tabby, apps and clock", () => ScreenArt("Minimal")),
			("Custom", "Its own", "Set up on its own", () => ScreenArt("Custom")),
			("Off", "No dock", _s.OffScreenTaskbar ? "Windows taskbar there" : "Nothing there", () => ScreenArt("Off"))
		}), text, (string v) =>
		{
			ScreenDock screenDock3;
			if (!_s.Screens.TryGetValue(id, out ScreenDock value))
			{
				ScreenDock screenDock = (_s.Screens[id] = new ScreenDock());
				screenDock3 = screenDock;
			}
			else
			{
				screenDock3 = value;
			}
			ScreenDock screenDock4 = screenDock3;
			screenDock4.Mode = v;
			if (v == "Custom")
			{
				ScreenDock screenDock = screenDock4;
				if (screenDock.Layout == null)
				{
					DockLayout dockLayout = (screenDock.Layout = DockLayout.From(_s));
				}
			}
			_s.Save();
			DockWindow.SyncScreens();
			DockWindow.RebuildAll();
			StaySoon();
		}));
		if (text == "Custom")
		{
			DockWindow other = DockWindow.All.FirstOrDefault((DockWindow x) => x.ScreenId == id);
			if (other != null && other != _dock)
			{
				page.Children.Add(Ui.Row("\ue70f", "Set up this screen's dock", () =>
				{
					other.OpenCustomizeHere("Dock");
				}, "Opens Customize on " + other.DockName));
			}
		}
		if (text == "Off")
		{
			page.Children.Add(Line("On a screen with no dock", Ui.Segmented(new string[2] { "Windows taskbar", "Nothing" }, _s.OffScreenTaskbar ? "Windows taskbar" : "Nothing", (string v) =>
			{
				_s.OffScreenTaskbar = v == "Windows taskbar";
				_s.Save();
				DockWindow.SyncScreens();
				StaySoon();
			}), "Windows' own taskbar (it shows when the mouse reaches the screen's bottom edge), or no taskbar at all", inline: false, stacked: true));
		}
		page.Children.Add(Ui.Section("WHICH WINDOWS EACH DOCK SHOWS"));
		UIElementCollection children = page.Children;
		IReadOnlyList<(string, string, string, Func<FrameworkElement>)> options = new _003C_003Ez__ReadOnlyArray<(string, string, string, Func<FrameworkElement>)>(new (string, string, string, Func<FrameworkElement>)[3]
		{
			("All", "All, everywhere", "Every dock, every window", () => WindowsArt("All")),
			("MainAll", "Main has all", "Others: their screen's", () => WindowsArt("MainAll")),
			("Own", "Each its own", "Only that screen's windows", () => WindowsArt("Own"))
		});
		string appsOn = _s.AppsOn;
		string current;
		if (appsOn == "All")
		{
			current = "All";
		}
		else
		{
			current = ((!(appsOn == "MainAll")) ? "Own" : "MainAll");
		}
		children.Add(Pictures(options, current, (string v) =>
		{
			_s.AppsOn = v;
			_s.Save();
			DockWindow.SyncScreens();
		}));
		string Mode(string key)
		{
			return _s.Screens.GetValueOrDefault(key)?.Mode ?? "Main";
		}
	}

	private FrameworkElement ScreenMap(List<Win32.Display> all, Func<string, string> mode)
	{
		int num = all.Min((Win32.Display d) => d.Bounds.Left);
		int num2 = all.Min((Win32.Display d) => d.Bounds.Top);
		int num3 = all.Max((Win32.Display d) => d.Bounds.Right);
		int num4 = all.Max((Win32.Display d) => d.Bounds.Bottom);
		double num5 = Math.Min(340.0 / (double)Math.Max(1, num3 - num), 118.0 / (double)Math.Max(1, num4 - num2));
		Canvas canvas = new Canvas
		{
			Width = Math.Round((double)(num3 - num) * num5),
			Height = Math.Round((double)(num4 - num2) * num5),
			HorizontalAlignment = HorizontalAlignment.Center
		};
		int num6 = 0;
		foreach (Win32.Display item in all)
		{
			num6++;
			bool primary = item.Primary;
			bool flag = item.Id == _screenPick;
			string text = (primary ? "Main" : mode(item.Id));
			double num7 = Math.Max(24.0, (double)item.Bounds.Width * num5 - 4.0);
			double num8 = Math.Max(18.0, (double)item.Bounds.Height * num5 - 4.0);
			Grid grid = new Grid();
			StackPanel stackPanel = new StackPanel
			{
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 0.0, 6.0)
			};
			TextBlock textBlock = Ui.Label(primary ? "Main" : num6.ToString(CultureInfo.InvariantCulture), primary ? 11.5 : 14.0, (flag | primary) ? "Text" : "TextDim", bold: true);
			textBlock.HorizontalAlignment = HorizontalAlignment.Center;
			stackPanel.Children.Add(textBlock);
			if (num8 > 40.0 && !primary)
			{
				TextBlock textBlock2 = Ui.Label(text switch
				{
					"Minimal" => "Simple", 
					"Custom" => "Its own", 
					"Off" => "No dock", 
					_ => "Same", 
				}, 10.0, "TextFaint");
				textBlock2.HorizontalAlignment = HorizontalAlignment.Center;
				stackPanel.Children.Add(textBlock2);
			}
			grid.Children.Add(stackPanel);
			if (text != "Off" || _s.OffScreenTaskbar)
			{
				Border border = new Border();
				border.Height = ((text == "Off") ? 3 : 5);
				border.CornerRadius = new CornerRadius(2.0);
				border.VerticalAlignment = VerticalAlignment.Bottom;
				border.Margin = new Thickness(0.0, 0.0, 0.0, 3.0);
				Border border2 = border;
				double num9 = num7;
				double num10;
				if (text == "Minimal")
				{
					num10 = 0.32;
				}
				else
				{
					num10 = ((!(text == "Off")) ? 0.55 : 0.9);
				}
				border2.Width = Math.Max(10.0, num9 * num10);
				border.HorizontalAlignment = HorizontalAlignment.Center;
				Border e = border;
				Border border3 = Ui.Res(key: (text == "Off") ? "TextFaint" : ((!(text == "Custom")) ? "Accent" : "Text"), e: e, property: Border.BackgroundProperty);
				if (text == "Minimal")
				{
					border3.Opacity = 0.7;
				}
				grid.Children.Add(border3);
			}
			Border screen = new Border
			{
				Width = num7,
				Height = num8,
				CornerRadius = new CornerRadius(6.0),
				BorderThickness = new Thickness((!flag) ? 1 : 2),
				Child = grid,
				Cursor = (primary ? null : Cursors.Hand)
			}.Res(Border.BackgroundProperty, flag ? "AccentSoft" : "Field").Res(Border.BorderBrushProperty, flag ? "Accent" : "IslandEdge");
			Canvas.SetLeft(screen, Math.Round((double)(item.Bounds.Left - num) * num5) + 2.0);
			Canvas.SetTop(screen, Math.Round((double)(item.Bounds.Top - num2) * num5) + 2.0);
			canvas.Children.Add(screen);
			string label = DockWindow.ScreenLabel(item);
			screen.ToolTip = Ui.Tip(label, primary ? "The main dock: Customize changes it" : null);
			if (primary)
			{
				continue;
			}
			string id = item.Id;
			screen.MouseEnter += (object _, MouseEventArgs _) =>
			{
				if (id != _screenPick)
				{
					screen.Res(Border.BorderBrushProperty, "TextFaint");
				}
			};
			screen.MouseLeave += (object _, MouseEventArgs _) =>
			{
				if (id != _screenPick)
				{
					screen.Res(Border.BorderBrushProperty, "IslandEdge");
				}
			};
			screen.Press(() =>
			{
				if (!(id == _screenPick))
				{
					_screenPick = id;
					StayRebuild();
				}
			}, 1.04, 0.96);
			Access.Name(screen, () => (!(id == _screenPick)) ? ("Pick " + label) : (label + ", picked"));
		}
		return new Border
		{
			Child = canvas,
			Padding = new Thickness(0.0, 2.0, 0.0, 2.0)
		};
	}

	private FrameworkElement ScreenArt(string mode)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(10.0, 6.0, 10.0, 0.0)
		};
		Border element = new Border
		{
			CornerRadius = new CornerRadius(5.0, 5.0, 0.0, 0.0),
			BorderThickness = new Thickness(1.0, 1.0, 1.0, 0.0)
		}.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
		grid.Children.Add(element);
		if (mode == "Off")
		{
			if (_s.OffScreenTaskbar)
			{
				grid.Children.Add(new Border
				{
					Height = 4.0,
					VerticalAlignment = VerticalAlignment.Bottom,
					Margin = new Thickness(1.0, 0.0, 1.0, 0.0)
				}.Res(Border.BackgroundProperty, "TextFaint"));
			}
			else
			{
				TextBlock textBlock = Ui.Icon("\ue711", 11.0, "TextFaint");
				textBlock.HorizontalAlignment = HorizontalAlignment.Center;
				textBlock.VerticalAlignment = VerticalAlignment.Center;
				grid.Children.Add(textBlock);
			}
			return grid;
		}
		int num = ((mode == "Minimal") ? 2 : 3);
		int num2 = ((!(mode == "Minimal")) ? 2 : 0);
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center
		};
		string key = ((mode == "Custom") ? "Text" : "Accent");
		stackPanel.Children.Add(new Border
		{
			Width = 4.0,
			Height = 4.0,
			CornerRadius = new CornerRadius(1.5),
			Margin = new Thickness(1.0, 0.0, 2.0, 0.0)
		}.Res(Border.BackgroundProperty, key));
		for (int i = 0; i < num; i++)
		{
			stackPanel.Children.Add(new Border
			{
				Width = 4.0,
				Height = 4.0,
				CornerRadius = new CornerRadius(1.5),
				Margin = new Thickness(1.0, 0.0, 1.0, 0.0)
			}.Res(Border.BackgroundProperty, "TextDim"));
		}
		for (int j = 0; j < num2; j++)
		{
			stackPanel.Children.Add(new Border
			{
				Width = 6.0,
				Height = 4.0,
				CornerRadius = new CornerRadius(1.5),
				Margin = new Thickness(1.0, 0.0, 1.0, 0.0)
			}.Res(Border.BackgroundProperty, (mode == "Custom") ? "TextDim" : "AccentSoft"));
		}
		if (mode == "Minimal")
		{
			stackPanel.Children.Add(new Border
			{
				Width = 5.0,
				Height = 4.0,
				CornerRadius = new CornerRadius(1.5),
				Margin = new Thickness(2.0, 0.0, 1.0, 0.0)
			}.Res(Border.BackgroundProperty, "TextDim"));
		}
		Border element2 = new Border
		{
			Height = 9.0,
			Padding = new Thickness(3.0, 0.0, 3.0, 0.0),
			CornerRadius = new CornerRadius(4.0),
			VerticalAlignment = VerticalAlignment.Bottom,
			HorizontalAlignment = HorizontalAlignment.Center,
			Margin = new Thickness(0.0, 0.0, 0.0, 3.0),
			BorderThickness = new Thickness((mode == "Custom") ? 1 : 0),
			Child = stackPanel
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "Text");
		grid.Children.Add(element2);
		return grid;
	}

	private static FrameworkElement WindowsArt(string mode)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(6.0, 6.0, 6.0, 0.0),
			ColumnDefinitions = 
			{
				new ColumnDefinition(),
				new ColumnDefinition
				{
					Width = new GridLength(4.0)
				},
				new ColumnDefinition()
			},
			Children = { (UIElement)Screen(main: true) }
		};
		FrameworkElement element = Screen(main: false);
		Grid.SetColumn(element, 2);
		grid.Children.Add(element);
		return grid;
		FrameworkElement Screen(bool main)
		{
			Grid grid2 = new Grid
			{
				Children = { (UIElement)new Border
				{
					CornerRadius = new CornerRadius(4.0, 4.0, 0.0, 0.0),
					BorderThickness = new Thickness(1.0, 1.0, 1.0, 0.0)
				}.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, main ? "Accent" : "IslandEdge") }
			};
			bool flag = true;
			bool flag2 = mode == "All" || ((mode == "MainAll") & main);
			if (!main)
			{
				flag = true;
				flag2 = mode == "All";
			}
			StackPanel row = new StackPanel
			{
				Orientation = Orientation.Horizontal,
				HorizontalAlignment = HorizontalAlignment.Center
			};
			if (main)
			{
				if (flag)
				{
					Dots("Accent");
				}
				if (flag2)
				{
					Dots("TextDim");
				}
			}
			else
			{
				if (flag2)
				{
					Dots("Accent");
				}
				if (flag)
				{
					Dots("TextDim");
				}
			}
			grid2.Children.Add(new Border
			{
				Height = 8.0,
				Padding = new Thickness(3.0, 0.0, 3.0, 0.0),
				CornerRadius = new CornerRadius(3.0),
				VerticalAlignment = VerticalAlignment.Bottom,
				HorizontalAlignment = HorizontalAlignment.Center,
				Margin = new Thickness(0.0, 0.0, 0.0, 3.0),
				Child = row
			}.Res(Border.BackgroundProperty, "Field"));
			return grid2;
			void Dots(string brush)
			{
				for (int i = 0; i < 2; i++)
				{
					row.Children.Add(new Border
					{
						Width = 4.0,
						Height = 4.0,
						CornerRadius = new CornerRadius(2.0),
						Margin = new Thickness(1.0, 0.0, 1.0, 0.0)
					}.Res(Border.BackgroundProperty, brush));
				}
			}
		}
	}

	private static string SizeName(string size)
	{
		if (!(size == "S"))
		{
			if (size == "L")
			{
				return "Large";
			}
			return "Medium";
		}
		return "Small";
	}

	private void TakeLayout(DockLayout layout)
	{
		if (_dock.IsMain)
		{
			layout.CopyTo(_s);
		}
		else
		{
			ScreenDock screenDock3;
			if (!_s.Screens.TryGetValue(_dock.ScreenId, out ScreenDock value))
			{
				ScreenDock screenDock = (_s.Screens[_dock.ScreenId] = new ScreenDock());
				screenDock3 = screenDock;
			}
			else
			{
				screenDock3 = value;
			}
			screenDock3.Mode = "Custom";
			screenDock3.Layout = layout;
		}
		Save(rebuild: true);
		Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(StayRebuild));
	}

	private void StayRebuild()
	{
		double verticalOffset = _scroll.VerticalOffset;
		Build();
		_scroll.ScrollToVerticalOffset(verticalOffset);
	}

	private static string Json(object o)
	{
		return JsonSerializer.Serialize(o);
	}

	private static TextBlock Note(string text)
	{
		TextBlock textBlock = Ui.Label(text, 11.5, "TextFaint");
		textBlock.TextWrapping = TextWrapping.Wrap;
		textBlock.Margin = new Thickness(4.0, -2.0, 8.0, 6.0);
		return textBlock;
	}

	private void FitHeight()
	{
		Win32.Display display = _dock.Display;
		double scale = Math.Max(0.5, display.Scale);
		int barTop = ((_dock.Placed.Height > 0) ? _dock.BarTopPx : display.Work.Bottom);
		double availDip = Math.Max(280.0, (double)(barTop - display.Bounds.Top) / scale - CardGap - 16.0);
		Card.MaxHeight = availDip;
		double headH = 128.0;
		if (_headWrap != null)
		{
			double w = ((!double.IsNaN(Card.Width) && Card.Width > 220.0) ? (Card.Width - 198.0) : 500.0);
			_headWrap.Measure(new Size(w, double.PositiveInfinity));
			if (_headWrap.DesiredSize.Height > 0.0)
			{
				headH = _headWrap.DesiredSize.Height;
			}
		}
		_scroll.Height = Math.Min(500.0, Math.Max(200.0, availDip - headH - 4.0));
	}

	protected override void OnOpening()
	{
		FitHeight();
		TakeRequest();
	}

	public bool IsFor(DockWindow dock)
	{
		return _dock == dock;
	}

	public void ShowFromOutside()
	{
		TakeRequest();
	}

	private void TakeRequest()
	{
		EndSearch(animate: false);
		int num;
		if (_editing == null && _actionsFor == null && _conflict == null)
		{
			(DockPreset, bool)? confirm = _confirm;
			if (!confirm.HasValue && _showWidget == null)
			{
				num = ((_updateKey != UpdateKey()) ? 1 : 0);
				goto IL_004a;
			}
		}
		num = 1;
		goto IL_004a;
		IL_004a:
		bool flag = (byte)num != 0;
		_editing = (_actionsFor = (_conflict = (_pendingName = null)));
		_confirm = null;
		if (StartSavingNext)
		{
			StartSavingNext = false;
			_tab = "Presets";
			_editing = "";
			flag = true;
		}
		StackPanel value;
		if (flag)
		{
			Build();
			FitHeight();
		}
		else if (Snapshot() != _seen)
		{
			StayRebuild();
		}
		else if (_pages.TryGetValue(_tab, out value) && _page.Content != value)
		{
			ShowTab(_tab, IsOpen);
		}
	}

	protected override bool OnEscape()
	{
		if (_searching)
		{
			TextBox findBox = _findBox;
			if (findBox != null)
			{
				string text = findBox.Text;
				if (text != null && text.Length > 0)
				{
					findBox.Clear();
					goto IL_0035;
				}
			}
			EndSearch();
			goto IL_0035;
		}
		if (_editing == null && _actionsFor == null)
		{
			(DockPreset, bool)? confirm = _confirm;
			if (!confirm.HasValue)
			{
				return false;
			}
		}
		_editing = (_actionsFor = (_conflict = (_pendingName = null)));
		_confirm = null;
		StayRebuild();
		return true;
		IL_0035:
		return true;
	}

	private void BuildPresetsTab(StackPanel page)
	{
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock textBlock = Ui.Section("YOUR PRESETS");
		textBlock.Margin = new Thickness(4.0, 4.0, 0.0, 4.0);
		grid.Children.Add(textBlock);
		page.Children.Add(grid);
		page.Children.Add(Note(_dock.IsMain ? "Your whole dock saved under a name: colors, layout, sizes, widgets and text. Click one to switch." : ("On " + _dock.DockName + " a preset sets this screen's layout. Colors and text are shared by every screen: ⋯ → Apply to every screen.")));
		(DockPreset, int)? deleted = _deleted;
		if (deleted.HasValue)
		{
			(DockPreset Preset, int Index) gone = deleted.GetValueOrDefault();
			page.Children.Add(UndoBar("Deleted “" + gone.Preset.Name + "”", () =>
			{
				_deleted = null;
				_flash = DockPresets.Restore(_s, gone).Name;
				StayRebuild();
			}));
		}
		Grid grid2 = new Grid
		{
			Margin = new Thickness(-3.0, 6.0, -3.0, 0.0)
		};
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		List<FrameworkElement> list = new List<FrameworkElement> { (_editing == "") ? SaveEditor(null) : SaveCard() };
		foreach (DockPreset item2 in _s.Presets.ToList())
		{
			List<FrameworkElement> list2 = list;
			FrameworkElement item;
			if (_editing == item2.Name)
			{
				item = SaveEditor(item2);
			}
			else
			{
				item = ((_actionsFor == item2.Name) ? PresetActions(item2) : Spotted(PresetCard(item2), item2.Name, "Your preset", "preset"));
			}
			list2.Add(item);
		}
		for (int num = 0; num < list.Count; num++)
		{
			if (num % 2 == 0)
			{
				grid2.RowDefinitions.Add(new RowDefinition
				{
					Height = GridLength.Auto
				});
			}
			Grid.SetRow(list[num], num / 2);
			Grid.SetColumn(list[num], num % 2);
			grid2.Children.Add(list[num]);
		}
		page.Children.Add(grid2);
		string text = null;
		try
		{
			if (Clipboard.ContainsText())
			{
				text = Clipboard.GetText();
			}
		}
		catch (Exception)
		{
		}
		if (text != _copiedCode)
		{
			DockPreset shared = DockPresets.Import(text);
			if ((object)shared != null)
			{
				page.Children.Add(Ui.Row("\ue77f", "Paste preset “" + shared.Name + "”", () =>
				{
					DockPreset dockPreset = shared with
					{
						Name = DockPresets.UniqueName(_s, shared.Name)
					};
					_s.Presets.Add(dockPreset);
					_s.Save();
					try
					{
						Clipboard.Clear();
					}
					catch (Exception)
					{
					}
					_flash = dockPreset.Name;
					StayRebuild();
				}, "From a preset code on the clipboard"));
			}
		}
		page.Children.Add(Note("Tip: right-click the dock to switch presets without opening Customize."));
	}

	private void ApplyPresetHere(DockPreset p, bool shared, bool everywhere = false)
	{
		_actionsFor = null;
		if (!_s.Presets.Any((DockPreset x) => DockPresets.InUse(_dock, x)))
		{
			_confirm = (p, everywhere);
			StayRebuild();
		}
		else
		{
			ApplyNow(p, shared, everywhere);
		}
	}

	private void StartUndoClock()
	{
		_undoUntil = DateTime.UtcNow.AddSeconds(9.0);
		if (_undoTimer == null)
		{
			_undoTimer = new DispatcherTimer();
		}
		_undoTimer.Stop();
		_undoTimer.Interval = TimeSpan.FromSeconds(9.0);
		_undoTimer.Tick -= UndoTick;
		_undoTimer.Tick += UndoTick;
		_undoTimer.Start();
	}

	private void UndoTick(object? sender, EventArgs e)
	{
		_undoTimer.Stop();
		if ((object)_presetUndo == null)
		{
			return;
		}
		(DockPreset, bool)? confirm = _confirm;
		if (confirm.HasValue)
		{
			return;
		}
		Border banner = _banner;
		if (banner != null && banner.IsMouseOver)
		{
			_undoUntil = DateTime.UtcNow.AddSeconds(2.0);
			_undoTimer.Interval = TimeSpan.FromSeconds(2L);
			_undoTimer.Start();
			return;
		}
		_presetUndo = null;
		Border gone = _banner;
		if (gone != null)
		{
			Motion.Fade(gone, 0.0, 260.0, () =>
			{
				gone.Visibility = Visibility.Collapsed;
			});
		}
	}

	private FrameworkElement UndoRing()
	{
		double num = Math.Max(0.0, (_undoUntil - DateTime.UtcNow).TotalSeconds);
		double num2 = Math.PI * 11.0;
		Ellipse ellipse = new Ellipse();
		ellipse.Width = 24.0;
		ellipse.Height = 24.0;
		ellipse.StrokeThickness = 2.0;
		ellipse.StrokeDashArray = new DoubleCollection { num2, num2 };
		ellipse.StrokeDashCap = PenLineCap.Round;
		ellipse.RenderTransformOrigin = new Point(0.5, 0.5);
		ellipse.RenderTransform = new RotateTransform(-90.0);
		ellipse.IsHitTestVisible = false;
		ellipse.SetResourceReference(Shape.StrokeProperty, "Accent");
		ellipse.StrokeDashOffset = num2 * (1.0 - num / 9.0);
		ellipse.BeginAnimation(Shape.StrokeDashOffsetProperty, new DoubleAnimation(num2, TimeSpan.FromSeconds(num)));
		return ellipse;
	}

	private void ApplyNow(DockPreset p, bool shared, bool everywhere)
	{
		_confirm = null;
		StartUndoClock();
		_presetUndo = (everywhere ? DockPresets.ApplyEverywhere(p) : DockPresets.Apply(_dock, p, shared));
		_appliedName = p.Name;
		_flash = p.Name;
		StayRebuild();
	}

	private Border? PresetBanner()
	{
		(DockPreset, bool)? confirm = _confirm;
		if (!confirm.HasValue && (object)_presetUndo == null)
		{
			return _banner = null;
		}
		StackPanel stackPanel = new StackPanel();
		WrapPanel buttons = new WrapPanel
		{
			Margin = new Thickness(0.0, 9.0, 0.0, 0.0)
		};
		confirm = _confirm;
		if (confirm.HasValue)
		{
			(DockPreset Preset, bool Everywhere) c = confirm.GetValueOrDefault();
			stackPanel.Children.Add(Ui.Label("This dock isn't saved as a preset", 13.5, "Text", bold: true));
			TextBlock textBlock = Ui.Label("Switching to “" + c.Preset.Name + "” replaces it. Save it first to keep it.", 12.0, "TextDim");
			textBlock.TextWrapping = TextWrapping.Wrap;
			textBlock.Margin = new Thickness(0.0, 2.0, 0.0, 0.0);
			stackPanel.Children.Add(textBlock);
			bool shared = _dock.IsMain || c.Everywhere;
			Button("Save, then switch", () =>
			{
				DockPresets.Save(_dock, DockPresets.UniqueName(_s, DockPresets.SuggestName(_dock)));
				ApplyNow(c.Preset, shared, c.Everywhere);
			}, main: true);
			Button("Switch anyway", () =>
			{
				ApplyNow(c.Preset, shared, c.Everywhere);
			});
			Button("Cancel", () =>
			{
				_confirm = null;
				StayRebuild();
			});
		}
		else
		{
			PresetUndo undo = _presetUndo;
			Grid grid = new Grid();
			grid.ColumnDefinitions.Add(new ColumnDefinition());
			grid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			TextBlock textBlock2 = Ui.Label("Now using “" + _appliedName + "”", 13.5, "Text", bold: true);
			textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
			textBlock2.VerticalAlignment = VerticalAlignment.Center;
			grid.Children.Add(textBlock2);
			FrameworkElement element = UndoRing();
			TextBlock textBlock3 = Ui.Icon("\ue711", 9.0, "TextDim");
			textBlock3.HorizontalAlignment = HorizontalAlignment.Center;
			textBlock3.VerticalAlignment = VerticalAlignment.Center;
			Grid grid2 = new Grid();
			grid2.Children.Add(element);
			grid2.Children.Add(textBlock3);
			Border border = new Border
			{
				Width = 26.0,
				Height = 26.0,
				CornerRadius = new CornerRadius(13.0),
				Child = grid2,
				Background = Brushes.Transparent,
				ToolTip = Ui.Tip("Keep it")
			};
			border.Press(() =>
			{
				_presetUndo = null;
				StayRebuild();
			}, 1.08, 0.9, border);
			AutomationProperties.SetName(border, "Keep it");
			Grid.SetColumn(border, 1);
			grid.Children.Add(border);
			stackPanel.Children.Add(grid);
			Button("Undo", () =>
			{
				_presetUndo = null;
				DockPresets.Undo(_s, undo);
				StayRebuild();
			}, main: true);
			TextBlock textBlock4 = Ui.Label("Back to how the dock was", 11.5, "TextFaint");
			textBlock4.VerticalAlignment = VerticalAlignment.Center;
			buttons.Children.Add(textBlock4);
		}
		stackPanel.Children.Add(buttons);
		Border border2 = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(1.5),
			Padding = new Thickness(14.0, 11.0, 10.0, 12.0),
			Margin = new Thickness(0.0, 6.0, 8.0, 8.0),
			Child = stackPanel
		}.Res(Border.BackgroundProperty, "AccentSoft").Res(Border.BorderBrushProperty, "Accent");
		if (Motion.On && _banner == null)
		{
			Motion.To(border2, UIElement.OpacityProperty, 1.0, 220.0, Motion.Out, null, 0.0);
		}
		return _banner = border2;
		void Button(string text, Action act, bool main = false)
		{
			Border border3 = Pill(text, act);
			border3.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
			border3.Res(Border.BackgroundProperty, main ? "Accent" : "Row");
			if (main && border3.Child is TextBlock textBlock5)
			{
				textBlock5.Foreground = Brushes.Black;
				textBlock5.FontWeight = FontWeights.SemiBold;
			}
			buttons.Children.Add(border3);
		}
	}

	private static string Summary(DockPreset p)
	{
		DockLayout layout = p.Layout;
		string value;
		if (p.Colors == null)
		{
			value = "";
		}
		else
		{
			value = ((p.LookName.Length > 0) ? (" · " + p.LookName + (p.LookEdited ? " (edited)" : "")) : " · Your colors");
		}
		return $"{((layout.Layout == "Floating") ? "Floating" : "Full width")} · {(layout.Minimal ? "Minimal" : "Glass")} · {SizeName(layout.Size)}{value}";
	}

	private Border PresetCard(DockPreset p)
	{
		bool inUse = DockPresets.InUse(_dock, p);
		Grid grid = PresetArt(p);
		if (inUse)
		{
			grid.Children.Add(Chip("In use"));
		}
		TextBlock textBlock = Ui.Label(p.Name, 12.5, "Text", bold: true);
		textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		string name = p.Name;
		DateTime? saved = p.Saved;
		object status;
		if (saved.HasValue)
		{
			DateTime valueOrDefault = saved.GetValueOrDefault();
			status = $"Saved {valueOrDefault:g}";
		}
		else
		{
			status = null;
		}
		textBlock.ToolTip = Ui.Tip(name, (string?)status);
		Border border = new Border
		{
			Width = 26.0,
			Height = 22.0,
			CornerRadius = new CornerRadius(7.0),
			Child = Ui.Icon("\ue712", 11.0, "TextDim"),
			ToolTip = Ui.Tip("More"),
			Background = Brushes.Transparent
		};
		border.Press(() =>
		{
			_actionsFor = p.Name;
			_editing = null;
			StayRebuild();
		}, 1.08, 0.9, border);
		AutomationProperties.SetName(border, "More for " + p.Name);
		Grid grid2 = new Grid();
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.Children.Add(textBlock);
		Grid.SetColumn(border, 1);
		grid2.Children.Add(border);
		TextBlock textBlock2 = Ui.Label(Summary(p), 10.5, "TextFaint");
		textBlock2.TextWrapping = TextWrapping.Wrap;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(4.0, 6.0, 3.0, 2.0)
		};
		stackPanel.Children.Add(grid2);
		stackPanel.Children.Add(textBlock2);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(grid);
		stackPanel2.Children.Add(stackPanel);
		Border border2 = new Border
		{
			Padding = new Thickness(3.0),
			Margin = new Thickness(3.0, 0.0, 3.0, 6.0),
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(2.0),
			Child = stackPanel2
		};
		if (inUse)
		{
			border2.Res(Border.BorderBrushProperty, "Accent");
		}
		else
		{
			border2.BorderBrush = Brushes.Transparent;
		}
		border2.Press(() =>
		{
			if (!inUse)
			{
				ApplyPresetHere(p, _dock.IsMain);
			}
		}, 1.03, 0.96, null, () =>
		{
			_actionsFor = p.Name;
			_editing = null;
			StayRebuild();
		});
		Access.Name(border2, () => (!inUse) ? ("Apply preset " + p.Name) : (p.Name + ", in use"));
		Flash(border2, p.Name);
		return border2;
	}

	private void Flash(FrameworkElement card, string name)
	{
		if (name != _flash)
		{
			return;
		}
		_flash = null;
		Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
		{
			card.BringIntoView();
			Motion.Scale(card, 1.05, 140.0, Motion.Out);
			Dispatcher.BeginInvoke(DispatcherPriority.Background, (Action)(() =>
			{
				Motion.Scale(card, 1.0, 560.0, Motion.Bouncy);
			}));
		}));
	}

	private Border SaveCard()
	{
		TextBlock textBlock = Ui.Icon("\ue710", 18.0, "Accent");
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
		TextBlock textBlock2 = Ui.Label("Save this dock", 12.5, "Text", bold: true);
		textBlock2.HorizontalAlignment = HorizontalAlignment.Center;
		TextBlock textBlock3 = Ui.Label("Colors, layout, sizes, widgets and text", 10.5, "TextFaint");
		textBlock3.TextWrapping = TextWrapping.Wrap;
		textBlock3.TextAlignment = TextAlignment.Center;
		textBlock3.HorizontalAlignment = HorizontalAlignment.Center;
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(10.0, 12.0, 10.0, 12.0)
		};
		stackPanel.Children.Add(textBlock);
		stackPanel.Children.Add(textBlock2);
		stackPanel.Children.Add(textBlock3);
		Rectangle rectangle = new Rectangle
		{
			RadiusX = 12.0,
			RadiusY = 12.0,
			StrokeThickness = 1.5,
			StrokeDashArray = new DoubleCollection { 4.0, 3.0 },
			IsHitTestVisible = false
		};
		rectangle.SetResourceReference(Shape.StrokeProperty, "TextFaint");
		Grid grid = new Grid
		{
			MinHeight = 112.0,
			Background = Brushes.Transparent
		};
		grid.Children.Add(rectangle);
		grid.Children.Add(stackPanel);
		Border border = new Border
		{
			Padding = new Thickness(3.0),
			Margin = new Thickness(3.0, 0.0, 3.0, 6.0),
			CornerRadius = new CornerRadius(14.0),
			Child = grid
		};
		border.Press(() =>
		{
			_editing = "";
			_actionsFor = null;
			StayRebuild();
		}, 1.03, 0.96);
		Access.Name(border, () => "Save this dock as a preset");
		return border;
	}

	private Border SaveEditor(DockPreset? renaming)
	{
		TextBox box = new TextBox
		{
			Text = (_pendingName ?? renaming?.Name ?? DockPresets.SuggestName(_dock)),
			MaxLength = 40,
			VerticalAlignment = VerticalAlignment.Center,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			FontSize = Ui.T(13.0),
			FontFamily = Ui.Body,
			Padding = new Thickness(8.0, 0.0, 8.0, 0.0)
		};
		box.SetResourceReference(Control.ForegroundProperty, "Text");
		box.SetResourceReference(TextBoxBase.CaretBrushProperty, "Text");
		AutomationProperties.SetName(box, ((object)renaming == null) ? "New preset name" : "Preset name");
		Border element = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			BorderThickness = new Thickness(1.5),
			Height = 32.0,
			Child = box,
			Margin = new Thickness(0.0, 6.0, 0.0, 8.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "Accent");
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(8.0, 10.0, 8.0, 10.0)
		};
		stackPanel.Children.Add(Ui.Label(((object)renaming == null) ? "Save this dock as" : "Rename", 12.0, "TextDim"));
		stackPanel.Children.Add(element);
		string conflict = _conflict;
		if (conflict != null)
		{
			TextBlock textBlock = Ui.Label("“" + conflict + "” already exists.", 11.5);
			textBlock.TextWrapping = TextWrapping.Wrap;
			stackPanel.Children.Add(textBlock);
			WrapPanel wrapPanel = new WrapPanel
			{
				Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
			};
			wrapPanel.Children.Add(Pill("Replace", () =>
			{
				Commit(true);
			}, small: true));
			Border border = Pill("Keep both", () =>
			{
				Commit(false);
			}, small: true);
			border.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
			wrapPanel.Children.Add(border);
			stackPanel.Children.Add(wrapPanel);
		}
		else
		{
			WrapPanel wrapPanel2 = new WrapPanel();
			wrapPanel2.Children.Add(Pill(((object)renaming == null) ? "Save" : "Rename", () =>
			{
				Commit();
			}, small: true));
			Border border2 = Pill("Cancel", () =>
			{
				_editing = null;
				_conflict = null;
				_pendingName = null;
				StayRebuild();
			}, small: true);
			border2.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
			border2.Res(Border.BackgroundProperty, "Row");
			wrapPanel2.Children.Add(border2);
			stackPanel.Children.Add(wrapPanel2);
		}
		box.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				Commit();
				e.Handled = true;
			}
		};
		box.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			if (_conflict == null)
			{
				_pendingName = box.Text;
			}
		};
		box.Loaded += (object _, RoutedEventArgs _) =>
		{
			box.Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)(() =>
			{
				box.Focus();
				box.SelectAll();
			}));
		};
		return new Border
		{
			Padding = new Thickness(3.0),
			Margin = new Thickness(3.0, 0.0, 3.0, 6.0),
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(2.0),
			Child = stackPanel
		}.Res(Border.BorderBrushProperty, "Accent").Res(Border.BackgroundProperty, "Row");
		void Commit(bool? replace = null)
		{
			string text = DockPresets.Clean(box.Text);
			if (text.Length == 0)
			{
				box.Focus();
			}
			else
			{
				DockPreset dockPreset = DockPresets.Find(_s, text, renaming);
				if ((object)dockPreset != null && !replace.HasValue)
				{
					_conflict = dockPreset.Name;
					_pendingName = text;
					StayRebuild();
				}
				else
				{
					if ((object)dockPreset != null && replace == false)
					{
						text = DockPresets.UniqueName(_s, text, renaming);
						dockPreset = null;
					}
					if ((object)renaming == null)
					{
						DockPresets.Save(_dock, text, dockPreset);
					}
					else
					{
						DockPresets.Rename(_s, renaming, text, dockPreset);
					}
					Done(text);
				}
			}
		}
		void Done(string name)
		{
			_editing = null;
			_conflict = null;
			_pendingName = null;
			_flash = name;
			StayRebuild();
		}
	}

	private Border PresetActions(DockPreset p)
	{
		StackPanel list = new StackPanel
		{
			Margin = new Thickness(2.0, 4.0, 2.0, 4.0)
		};
		Grid grid = new Grid
		{
			Margin = new Thickness(8.0, 2.0, 2.0, 4.0)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock textBlock = Ui.Label(p.Name, 12.5, "Text", bold: true);
		textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		grid.Children.Add(textBlock);
		Border border = new Border
		{
			Width = 24.0,
			Height = 24.0,
			CornerRadius = new CornerRadius(7.0),
			Child = Ui.Icon("\ue711", 9.0, "TextDim"),
			ToolTip = Ui.Tip("Close"),
			Background = Brushes.Transparent
		};
		border.Press(() =>
		{
			_actionsFor = null;
			StayRebuild();
		}, 1.08, 0.9, border);
		AutomationProperties.SetName(border, "Close");
		Grid.SetColumn(border, 1);
		grid.Children.Add(border);
		list.Children.Add(grid);
		if (_dock.IsMain)
		{
			Add("\ue73e", "Apply", () =>
			{
				ApplyPresetHere(p, shared: true);
			});
		}
		else
		{
			Add("\ue73e", "Apply to this screen", () =>
			{
				ApplyPresetHere(p, shared: false);
			});
			Add("\ue7f4", "Apply to every screen", () =>
			{
				ApplyPresetHere(p, shared: true, everywhere: true);
			});
		}
		Add("\ue74e", "Update with this dock", () =>
		{
			_flash = DockPresets.Save(_dock, p.Name, p).Name;
			StayRebuild();
		});
		Add("\ue70f", "Rename", () =>
		{
			_editing = p.Name;
			_pendingName = null;
			StayRebuild();
		});
		Add("\ue8c8", "Duplicate", () =>
		{
			_flash = DockPresets.Duplicate(_s, p).Name;
			StayRebuild();
		});
		Add("\ue72d", "Copy code", () =>
		{
			try
			{
				Clipboard.SetText(_copiedCode = DockPresets.Export(p));
			}
			catch (Exception ex)
			{
				App.Log(ex);
			}
			StayRebuild();
		});
		Add("\ue74d", "Delete", () =>
		{
			_deleted = DockPresets.Delete(_s, p);
			StayRebuild();
		}, "Danger");
		Border border2 = new Border
		{
			Padding = new Thickness(3.0),
			Margin = new Thickness(3.0, 0.0, 3.0, 6.0),
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(2.0),
			Child = list
		}.Res(Border.BorderBrushProperty, "IslandEdge").Res(Border.BackgroundProperty, "Row");
		border2.ToolTip = null;
		return border2;
		void Add(string glyph, string text, Action act, string brush = "TextDim")
		{
			Border border3 = Ui.Row(glyph, text, () =>
			{
				_actionsFor = null;
				act();
			}, null, null, brush);
			if (border3.Child is Grid grid2)
			{
				grid2.Margin = new Thickness(6.0, 3.0, 6.0, 3.0);
			}
			list.Children.Add(border3);
		}
	}

	private FrameworkElement UndoBar(string text, Action undo)
	{
		Grid bar = new Grid
		{
			Margin = new Thickness(2.0, 4.0, 0.0, 6.0)
		};
		bar.ColumnDefinitions.Add(new ColumnDefinition());
		bar.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock textBlock = Ui.Label(text, 12.0, "TextDim");
		textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		bar.Children.Add(textBlock);
		Border border = Pill("Undo", undo, small: true);
		border.Margin = new Thickness(0.0, 0.0, 8.0, 0.0);
		Grid.SetColumn(border, 1);
		bar.Children.Add(border);
		int gen = ++_undoGen;
		DispatcherTimer timer = new DispatcherTimer
		{
			Interval = TimeSpan.FromSeconds(8L)
		};
		timer.Tick += (object? _, EventArgs _) =>
		{
			timer.Stop();
			if (gen == _undoGen)
			{
				_deleted = null;
				Motion.Fade(bar, 0.0, 200.0, () =>
				{
					bar.Visibility = Visibility.Collapsed;
				});
			}
		};
		timer.Start();
		return bar;
	}

	private static Border Chip(string text)
	{
		return new Border
		{
			CornerRadius = new CornerRadius(7.0),
			Padding = new Thickness(7.0, 2.0, 7.0, 2.0),
			Margin = new Thickness(0.0, 6.0, 6.0, 0.0),
			HorizontalAlignment = HorizontalAlignment.Right,
			VerticalAlignment = VerticalAlignment.Top,
			IsHitTestVisible = false,
			Background = new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)),
			Child = Ui.Label(text, 10.5)
		};
	}

	private Grid PresetArt(DockPreset p)
	{
		SavedLook savedLook = p.Colors ?? Looks.Snapshot(_s);
		Look look = Looks.Find(p.LookName);
		ThemePreset glass = ThemeManager.GlassFor(savedLook.Theme, savedLook.CustomColor);
		Grid art = new Grid
		{
			Height = 58.0
		};
		art.SizeChanged += (object _, SizeChangedEventArgs e) =>
		{
			art.Clip = new RectangleGeometry(new Rect(e.NewSize), 11.0, 11.0);
		};
		art.Children.Add(((object)look != null) ? Scenes.Fill(look.Name) : GlassArt(glass, savedLook.Accent));
		art.Children.Add(new Border
		{
			Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(130, 0, 0, 0), 90.0),
			IsHitTestVisible = false
		});
		FrameworkElement frameworkElement = MiniDock(glass, savedLook.Accent, savedLook.Islands, look?.Spark, look?.Water, p.Layout.Layout != "Floating", p.Layout.Minimal);
		frameworkElement.LayoutTransform = new ScaleTransform(0.6, 0.6);
		art.Children.Add(frameworkElement);
		return art;
	}

	private static Border Pill(string text, Action click, bool small = false)
	{
		TextBlock textBlock = Ui.Label(text, small ? 12.0 : 12.5);
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		return new Border
		{
			Height = (small ? 26 : 32),
			MinWidth = ((!small) ? 64 : 0),
			CornerRadius = new CornerRadius(small ? 8 : 10),
			Padding = new Thickness(small ? 10 : 12, 0.0, small ? 10 : 12, 0.0),
			Child = textBlock
		}.Res(Border.BackgroundProperty, "AccentSoft").Press(click, 1.03);
	}

	private static Grid Line(string label, FrameworkElement control, string? hint = null, bool inline = false, bool stacked = false)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 7.0, 0.0, 7.0),
			MinHeight = 30.0,
			Tag = new Find(label, hint)
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		TextBlock element = Ui.Label(label, 12.5, "Text", bold: false);
		element.TextTrimming = TextTrimming.CharacterEllipsis;
		stackPanel.Children.Add(element);
		if (!string.IsNullOrWhiteSpace(hint))
		{
			TextBlock textBlock = Ui.Label(hint, 11.0, "TextFaint");
			textBlock.TextWrapping = TextWrapping.Wrap;
			textBlock.Margin = new Thickness(0.0, 1.0, 12.0, 0.0);
			stackPanel.Children.Add(textBlock);
		}
		grid.Children.Add(stackPanel);
		control.VerticalAlignment = VerticalAlignment.Center;
		if (stacked)
		{
			grid.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			grid.RowDefinitions.Add(new RowDefinition
			{
				Height = GridLength.Auto
			});
			control.Margin = new Thickness(0.0, 8.0, 0.0, 0.0);
			control.HorizontalAlignment = HorizontalAlignment.Stretch;
			Grid.SetRow(control, 1);
			Grid.SetColumnSpan(control, 2);
		}
		else
		{
			Grid.SetColumn(control, 1);
		}
		grid.Children.Add(control);
		Label(control);
		return grid;
		void Label(DependencyObject d)
		{
			if ((d is ToggleButton || d is RangeBase || d is TextBoxBase) ? true : false)
			{
				if (string.IsNullOrEmpty(AutomationProperties.GetName(d)))
				{
					AutomationProperties.SetName(d, label);
				}
				return;
			}
			foreach (DependencyObject item in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())
			{
				Label(item);
			}
		}
	}

	private Border ThemeCard(ThemePreset preset)
	{
		Color color = ThemeManager.Hex(preset.Top);
		Color endColor = ThemeManager.Hex(preset.Bottom);
		Color color2 = ThemeManager.Hex(preset.Second);
		Grid grid = new Grid
		{
			Height = 40.0
		};
		Border border = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			Background = (preset.Diagonal ? new LinearGradientBrush(color, endColor, new Point(0.0, 0.0), new Point(1.0, 1.0)) : new LinearGradientBrush(Lift(color), endColor, 90.0))
		};
		grid.Children.Add(border);
		bool custom = preset.Name == "Custom";
		if (custom)
		{
			_customSwatch = border;
			grid.Children.Add(new Border
			{
				Width = 20.0,
				Height = 20.0,
				CornerRadius = new CornerRadius(10.0),
				Margin = new Thickness(0.0, 5.0, 5.0, 0.0),
				HorizontalAlignment = HorizontalAlignment.Right,
				VerticalAlignment = VerticalAlignment.Top,
				Background = new SolidColorBrush(Color.FromArgb(120, 0, 0, 0)),
				Child = Ui.Icon("\ue790", 10.0)
			});
		}
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Bottom,
			Margin = new Thickness(8.0, 0.0, 0.0, 8.0)
		};
		double[] array = new double[3] { 14.0, 34.0, 18.0 };
		foreach (double width in array)
		{
			stackPanel.Children.Add(new Border
			{
				Width = width,
				Height = 12.0,
				CornerRadius = new CornerRadius(4.0),
				Margin = new Thickness(0.0, 0.0, 4.0, 0.0),
				Background = new SolidColorBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue))
			});
		}
		stackPanel.Children.Add(new Ellipse
		{
			Width = 8.0,
			Height = 8.0,
			Fill = new SolidColorBrush(color2),
			VerticalAlignment = VerticalAlignment.Center
		});
		grid.Children.Add(stackPanel);
		StackPanel stackPanel2 = new StackPanel();
		stackPanel2.Children.Add(grid);
		TextBlock textBlock = Ui.Label(preset.Name, 12.0, "TextDim");
		textBlock.Margin = new Thickness(3.0, 6.0, 0.0, 0.0);
		stackPanel2.Children.Add(textBlock);
		Border border2 = new Border
		{
			Padding = new Thickness(4.0),
			Margin = new Thickness(3.0, 0.0, 3.0, 8.0),
			CornerRadius = new CornerRadius(14.0),
			BorderThickness = new Thickness(2.0),
			Child = stackPanel2
		};
		border2.Press(() =>
		{
			if (custom && _s.Theme != "Custom" && _s.Tint < 0.6 && _tint != null)
			{
				_tint.Value = 0.85;
			}
			_s.Theme = preset.Name;
			Edited();
			Save();
			if (custom)
			{
				Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
				{
					_customPicker?.BringIntoView();
				}));
			}
		}, 1.03, 0.96);
		if (custom)
		{
			border2.ToolTip = Ui.Tip("Custom", null, "Your own color for the dock");
		}
		_themeCards.Add((preset, border2));
		return border2;
	}

	private FrameworkElement CustomPicker()
	{
		Color c = ThemeManager.TryHex(_s.CustomColor) ?? ThemeManager.Hex("#2B3350");
		(double, double, double) tuple = ToHsv(c);
		double hue = tuple.Item1;
		double sat = tuple.Item2;
		double val = tuple.Item3;
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 0.0, 8.0, 4.0)
		};
		TextBox hexBox = new TextBox
		{
			Width = 76.0,
			VerticalAlignment = VerticalAlignment.Center,
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			FontSize = Ui.T(13.0),
			FontFamily = Ui.Body,
			Padding = new Thickness(8.0, 0.0, 8.0, 0.0),
			MaxLength = 7,
			Text = ThemeManager.ToHex(c)
		};
		hexBox.SetResourceReference(Control.ForegroundProperty, "Text");
		hexBox.SetResourceReference(TextBoxBase.CaretBrushProperty, "Text");
		GradientBar hueBar = null;
		GradientBar shadeBar = null;
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(2.0, 0.0, 0.0, 4.0)
		};
		string[] customSwatches = ThemeManager.CustomSwatches;
		foreach (string hex in customSwatches)
		{
			Color c2 = ThemeManager.Hex(hex);
			Border border = new Border
			{
				Width = 22.0,
				Height = 22.0,
				CornerRadius = new CornerRadius(11.0),
				Margin = new Thickness(0.0, 0.0, 6.0, 6.0),
				Background = new SolidColorBrush(c2),
				BorderThickness = new Thickness(1.0),
				BorderBrush = new SolidColorBrush(Color.FromArgb(50, byte.MaxValue, byte.MaxValue, byte.MaxValue))
			};
			border.Press(() =>
			{
				Use(c2, done: true);
			}, 1.15, 0.85);
			wrapPanel.Children.Add(border);
		}
		stackPanel.Children.Add(wrapPanel);
		LinearGradientBrush linearGradientBrush = new LinearGradientBrush
		{
			StartPoint = new Point(0.0, 0.0),
			EndPoint = new Point(1.0, 0.0)
		};
		for (int num = 0; num <= 6; num++)
		{
			linearGradientBrush.GradientStops.Add(new GradientStop(FromHsv(num * 60 % 360, 0.85, 0.9), (double)num / 6.0));
		}
		hueBar = new GradientBar(linearGradientBrush, hue / 360.0, (double x, bool done) =>
		{
			hue = x * 360.0;
			if (sat < 0.1)
			{
				sat = 0.6;
			}
			if (val < 0.12)
			{
				val = 0.35;
			}
			shadeBar?.Set(val);
			Use(FromHsv(hue, sat, val), done, fromBars: true);
		});
		shadeBar = new GradientBar(new LinearGradientBrush(Colors.Black, FromHsv(hue, sat, 1.0), 0.0), val, (double x, bool done) =>
		{
			val = x;
			Use(FromHsv(hue, sat, val), done, fromBars: true);
		});
		stackPanel.Children.Add(Line("Color", hueBar));
		stackPanel.Children.Add(Line("Brightness", shadeBar));
		hexBox.KeyDown += (object _, KeyEventArgs e) =>
		{
			if (e.Key == Key.Return)
			{
				CommitHex();
				hexBox.SelectAll();
				e.Handled = true;
			}
		};
		hexBox.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			CommitHex();
		};
		hexBox.GotKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			hexBox.Dispatcher.BeginInvoke(new Action(hexBox.SelectAll));
		};
		Border control = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			BorderThickness = new Thickness(1.0),
			Height = 32.0,
			Child = hexBox
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		stackPanel.Children.Add(Line("Hex code", control));
		return stackPanel;
		void CommitHex()
		{
			Color? color = ThemeManager.TryHex(hexBox.Text);
			if (color.HasValue)
			{
				Color valueOrDefault = color.GetValueOrDefault();
				Use(valueOrDefault, done: true);
			}
			hexBox.Text = _s.CustomColor;
		}
		void Use(Color c3, bool done, bool fromBars = false)
		{
			_s.CustomColor = ThemeManager.ToHex(c3);
			_s.Theme = "Custom";
			if (!hexBox.IsKeyboardFocusWithin)
			{
				hexBox.Text = _s.CustomColor;
			}
			if (!fromBars)
			{
				(hue, sat, val) = ToHsv(c3);
				hueBar?.Set(hue / 360.0);
				shadeBar?.Set(val);
			}
			shadeBar?.SetTrack(new LinearGradientBrush(Colors.Black, FromHsv(hue, Math.Max(sat, 0.0), 1.0), 0.0));
			ThemePreset themePreset = ThemeManager.Custom(_s.CustomColor);
			if (_customSwatch != null)
			{
				_customSwatch.Background = new LinearGradientBrush(Lift(ThemeManager.Hex(themePreset.Top)), ThemeManager.Hex(themePreset.Bottom), 90.0);
			}
			Edited();
			ThemeManager.Apply(_s);
			DockWindow.RecolorAll();
			PaintSelection();
			if (done)
			{
				_s.Save();
			}
		}
	}

	private static (double H, double S, double V) ToHsv(Color c)
	{
		double num = (double)(int)c.R / 255.0;
		double num2 = (double)(int)c.G / 255.0;
		double num3 = (double)(int)c.B / 255.0;
		double num4 = Math.Max(num, Math.Max(num2, num3));
		double num5 = Math.Min(num, Math.Min(num2, num3));
		double num6 = num4 - num5;
		double item;
		if (num6 == 0.0)
		{
			item = 0.0;
		}
		else if (num4 == num)
		{
			item = 60.0 * (((num2 - num3) / num6 + 6.0) % 6.0);
		}
		else
		{
			item = ((num4 == num2) ? (60.0 * ((num3 - num) / num6 + 2.0)) : (60.0 * ((num - num2) / num6 + 4.0)));
		}
		return (H: item, S: (num4 == 0.0) ? 0.0 : (num6 / num4), V: num4);
	}

	private static Color FromHsv(double h, double s, double v)
	{
		h = (h % 360.0 + 360.0) % 360.0;
		double num = v * s;
		double num2 = num * (1.0 - Math.Abs(h / 60.0 % 2.0 - 1.0));
		double num3 = v - num;
		var (num4, num5, num6) = ((h < 60.0) ? (num, num2, 0.0) : ((h < 120.0) ? (num2, num, 0.0) : ((h < 180.0) ? (0.0, num, num2) : ((h < 240.0) ? (0.0, num2, num) : ((!(h < 300.0)) ? (num, 0.0, num2) : (num2, 0.0, num))))));
		return Color.FromRgb(B(num4 + num3), B(num5 + num3), B(num6 + num3));
		static byte B(double f)
		{
			return (byte)Math.Round(Math.Clamp(f, 0.0, 1.0) * 255.0);
		}
	}

	private Border AccentDot(string hex)
	{
		Ellipse child = new Ellipse
		{
			Width = 22.0,
			Height = 22.0,
			Fill = new SolidColorBrush(ThemeManager.Hex(hex))
		};
		Border border = new Border
		{
			Width = 32.0,
			Height = 32.0,
			CornerRadius = new CornerRadius(16.0),
			BorderThickness = new Thickness(2.0),
			Margin = new Thickness(0.0, 0.0, 6.0, 0.0),
			Child = child
		};
		border.Press(() =>
		{
			_s.Accent = hex;
			Edited();
			Save();
		}, 1.12, 0.9);
		_accentRings.Add((hex, border));
		PaintSelection();
		return border;
	}

	private void PaintSelection()
	{
		foreach (var (themePreset, border) in _themeCards)
		{
			if (themePreset.Name == _s.Theme)
			{
				border.Res(Border.BorderBrushProperty, "Accent");
			}
			else
			{
				border.BorderBrush = Brushes.Transparent;
			}
		}
		foreach (var accentRing in _accentRings)
		{
			var (text, _) = accentRing;
			accentRing.Ring.BorderBrush = ((text == _s.Accent) ? Brushes.White : Brushes.Transparent);
		}
		if (_customPicker != null)
		{
			_customPicker.Visibility = ((!(_s.Theme == "Custom")) ? Visibility.Collapsed : Visibility.Visible);
		}
	}

	private static Color Lift(Color c)
	{
		return Color.FromRgb((byte)Math.Min(255, c.R + 14), (byte)Math.Min(255, c.G + 14), (byte)Math.Min(255, c.B + 14));
	}

	private static T Spotted<T>(T element, string name, string? hint = null, string? words = null, string kind = "card") where T : FrameworkElement
	{
		element.Tag = new Find(name, hint, words, kind);
		return element;
	}

	private void HookSearchKeys()
	{
		PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			if (_findBox != null && !(Keyboard.FocusedElement is TextBoxBase))
			{
				if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
				{
					BeginSearch();
					_findBox.SelectAll();
					e.Handled = true;
				}
				else if ((Keyboard.Modifiers & ~ModifierKeys.Shift) == 0)
				{
					bool flag;
					switch (e.Key)
					{
					case Key.D0:
					case Key.D1:
					case Key.D2:
					case Key.D3:
					case Key.D4:
					case Key.D5:
					case Key.D6:
					case Key.D7:
					case Key.D8:
					case Key.D9:
					case Key.A:
					case Key.B:
					case Key.C:
					case Key.D:
					case Key.E:
					case Key.F:
					case Key.G:
					case Key.H:
					case Key.I:
					case Key.J:
					case Key.K:
					case Key.L:
					case Key.M:
					case Key.N:
					case Key.O:
					case Key.P:
					case Key.Q:
					case Key.R:
					case Key.S:
					case Key.T:
					case Key.U:
					case Key.V:
					case Key.W:
					case Key.X:
					case Key.Y:
					case Key.Z:
					case Key.NumPad0:
					case Key.NumPad1:
					case Key.NumPad2:
					case Key.NumPad3:
					case Key.NumPad4:
					case Key.NumPad5:
					case Key.NumPad6:
					case Key.NumPad7:
					case Key.NumPad8:
					case Key.NumPad9:
						flag = true;
						break;
					default:
						flag = false;
						break;
					}
					if (flag)
					{
						BeginSearch();
					}
				}
			}
		};
	}

	private Grid Header(FrameworkElement title, FrameworkElement? update)
	{
		Grid grid = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 12.0)
		};
		Grid grid2 = grid;
		_head = grid;
		Grid grid3 = grid2;
		grid3.ColumnDefinitions.Add(new ColumnDefinition());
		grid3.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid3.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		title.VerticalAlignment = VerticalAlignment.Center;
		grid3.Children.Add(title);
		if (update != null)
		{
			Grid.SetColumn(update, 1);
			grid3.Children.Add(update);
		}
		Border element = new Border
		{
			Width = 136.0
		};
		Grid.SetColumn(element, 2);
		grid3.Children.Add(element);
		Border border = FindBar();
		(border.Parent as Panel)?.Children.Remove(border);
		Grid.SetColumnSpan(border, 3);
		grid3.Children.Add(border);
		_headTitle = title;
		_headUpdate = update;
		LayBar(_searching, animate: false);
		return grid3;
	}

	private Border FindBar()
	{
		if (_find != null)
		{
			return _find;
		}
		TextBlock textBlock = Ui.Icon("\ue721", 12.0, "TextDim");
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		textBlock.Margin = new Thickness(0.0, 1.0, 8.0, 0.0);
		TextBox box = (_findBox = new TextBox
		{
			Background = Brushes.Transparent,
			BorderThickness = new Thickness(0.0),
			Padding = new Thickness(0.0),
			FontSize = Ui.T(13.0),
			FontFamily = Ui.Body,
			VerticalAlignment = VerticalAlignment.Center
		});
		box.SetResourceReference(Control.ForegroundProperty, "Text");
		box.SetResourceReference(TextBoxBase.CaretBrushProperty, "Text");
		AutomationProperties.SetName(box, "Search settings");
		TextBlock hint = (_findHint = Ui.Label("Search settings…", 12.5, "TextFaint"));
		hint.IsHitTestVisible = false;
		hint.VerticalAlignment = VerticalAlignment.Center;
		hint.Margin = new Thickness(2.0, 0.0, 0.0, 0.0);
		hint.TextTrimming = TextTrimming.CharacterEllipsis;
		Grid grid = new Grid();
		grid.Children.Add(box);
		grid.Children.Add(hint);
		Border border = (_findClear = new Border
		{
			Width = 22.0,
			Height = 22.0,
			CornerRadius = new CornerRadius(11.0),
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			Child = Ui.Icon("\ue711", 9.0, "TextDim"),
			Visibility = Visibility.Collapsed
		});
		((TextBlock)border.Child).HorizontalAlignment = HorizontalAlignment.Center;
		((TextBlock)border.Child).VerticalAlignment = VerticalAlignment.Center;
		border.Press(() =>
		{
			if (box.Text.Length > 0)
			{
				box.Clear();
				box.Focus();
			}
			else
			{
				EndSearch();
			}
		}, 1.1, 0.85, border);
		Access.Name(border, () => (box.Text.Length <= 0) ? "Close the search" : "Clear the search");
		Grid grid2 = new Grid();
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.Children.Add(textBlock);
		Grid.SetColumn(grid, 1);
		grid2.Children.Add(grid);
		Grid.SetColumn(border, 2);
		grid2.Children.Add(border);
		Border bar = (_find = new Border
		{
			Height = 34.0,
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(10.0, 0.0, 5.0, 0.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(0.0, 0.0, 0.0, 6.0),
			Child = grid2,
			HorizontalAlignment = HorizontalAlignment.Stretch,
			VerticalAlignment = VerticalAlignment.Center,
			Cursor = Cursors.IBeam,
			ToolTip = Ui.Tip("Search settings", "Every setting on every tab (Ctrl+F)")
		}.Res(Border.BackgroundProperty, "Row").Res(Border.BorderBrushProperty, "IslandEdge"));
		ToolTipService.SetInitialShowDelay(bar, 700);
		bar.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs _) =>
		{
			if (!box.IsKeyboardFocused)
			{
				box.Dispatcher.BeginInvoke((Func<bool>)(() => box.Focus()));
			}
		};
		box.GotKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			bar.Res(Border.BorderBrushProperty, "Accent");
			BeginSearch();
		};
		box.LostKeyboardFocus += (object _, KeyboardFocusChangedEventArgs _) =>
		{
			bar.Res(Border.BorderBrushProperty, "IslandEdge");
		};
		box.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			hint.Visibility = ((box.Text.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
			if (!_searching)
			{
				if (box.Text.Length > 0)
				{
					BeginSearch();
				}
			}
			else
			{
				_sel = 0;
				ShowResults();
			}
		};
		box.PreviewKeyDown += (object _, KeyEventArgs e) =>
		{
			switch (e.Key)
			{
			case Key.Down:
				Move(1);
				e.Handled = true;
				break;
			case Key.Up:
				Move(-1);
				e.Handled = true;
				break;
			case Key.Return:
				if (_sel >= 0 && _sel < _hits.Count)
				{
					Go(_hits[_sel].Spot);
				}
				e.Handled = true;
				break;
			}
		};
		return bar;
	}

	private void LayBar(bool wide, bool animate)
	{
		if (_findClear != null)
		{
			_findClear.Visibility = (wide ? Visibility.Visible : Visibility.Collapsed);
		}
	}

	private void BeginSearch()
	{
		TextBox findBox = _findBox;
		if (findBox == null)
		{
			return;
		}
		if (!_searching)
		{
			_searching = true;
			_sel = 0;
			_scrollBefore = _scroll.VerticalOffset;
			LayBar(wide: true, animate: true);
			PaintNav("");
			UpdatePageHeader("Search settings", "Matches across every category");
			ShowResults();
		}
		if (!findBox.IsKeyboardFocused)
		{
			findBox.Focus();
		}
	}

	private void EndSearch(bool animate = true, string? tab = null)
	{
		if (!_searching)
		{
			return;
		}
		_searching = false;
		_hits = new List<Hit>();
		_hitRows.Clear();
		_findBox?.Clear();
		LayBar(wide: false, animate);
		TextBox? findBox = _findBox;
		if (findBox != null && findBox.IsKeyboardFocused)
		{
			_scroll.Focus();
		}
		_page.Content = null;
		ShowTab(tab ?? _tab, animate);
		if (tab == null)
		{
			_scroll.ScrollToVerticalOffset(_scrollBefore);
		}
	}

	private void ShowResults()
	{
		string text = (_findBox?.Text ?? "").Trim();
		_results.Children.Clear();
		_hitRows.Clear();
		if (text.Length == 0)
		{
			_hits = new List<Hit>();
			Suggest();
		}
		else
		{
			string[] tokens = text.ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries);
			_hits = Search(tokens, text.ToLowerInvariant());
			if (_hits.Count == 0)
			{
				Nothing(text);
			}
			else
			{
				Grid grid = new Grid
				{
					Margin = new Thickness(4.0, 2.0, 6.0, 6.0)
				};
				grid.Children.Add(Ui.Label((_hits.Count == 1) ? "1 setting" : $"{_hits.Count} settings", 11.0, "TextFaint"));
				TextBlock textBlock = Ui.Label("↑↓ to choose · Enter to go", 11.0, "TextFaint");
				textBlock.HorizontalAlignment = HorizontalAlignment.Right;
				grid.Children.Add(textBlock);
				_results.Children.Add(grid);
				for (int i = 0; i < _hits.Count; i++)
				{
					_results.Children.Add(ResultRow(_hits[i], i));
				}
			}
		}
		_sel = Math.Clamp(_sel, 0, Math.Max(0, _hits.Count - 1));
		PaintHit(_sel);
		if (_page.Content != _results)
		{
			_page.Content = _results;
			_scroll.ScrollToVerticalOffset(0.0);
			if (Motion.On)
			{
				Motion.To(_results, UIElement.OpacityProperty, 1.0, 180.0, Motion.Out, null, 0.0);
			}
		}
	}

	private static string TabGlyph(string tab)
	{
		return tab switch
		{
			"Look" => "\ue790", 
			"Presets" => "\ue728", 
			"Dock" => "\ue7f4", 
			"Widgets" => "\uf0e2", 
			"Automation" => "\ue945", 
			_ => "\ue713", 
		};
	}

	private Border ResultRow(Hit hit, int index)
	{
		Spot spot = hit.Spot;
		string name = spot.Find.Name;
		TextBlock textBlock = Ui.Icon(TabGlyph(spot.Tab), 13.0, "TextDim");
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		Border border = new Border
		{
			Width = 30.0,
			Height = 30.0,
			CornerRadius = new CornerRadius(9.0),
			Child = textBlock,
			Margin = new Thickness(0.0, 0.0, 10.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
		}.Res(Border.BackgroundProperty, "Field");
		TextBlock textBlock2 = new TextBlock
		{
			FontSize = Ui.T(13.0),
			FontFamily = Ui.Body,
			TextTrimming = TextTrimming.CharacterEllipsis
		}.Res(TextBlock.ForegroundProperty, "Text");
		if (hit.At >= 0 && hit.At + hit.Length <= name.Length)
		{
			textBlock2.Inlines.Add(new Run(name.Substring(0, hit.At)));
			Run run = new Run(name.Substring(hit.At, hit.Length))
			{
				FontWeight = FontWeights.SemiBold
			};
			run.SetResourceReference(TextElement.ForegroundProperty, "Accent");
			textBlock2.Inlines.Add(run);
			textBlock2.Inlines.Add(new Run(name.Substring(hit.At + hit.Length)));
		}
		else
		{
			textBlock2.Text = name;
		}
		string tabTitle = TabDisplayTitle(spot.Tab);
		string crumb = ((spot.Section == null || spot.Find.Kind == "section") ? tabTitle : (tabTitle + "  ›  " + spot.Section));
		TextBlock textBlock3 = Ui.Label(crumb, 11.0, "TextFaint");
		textBlock3.TextTrimming = TextTrimming.CharacterEllipsis;
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel.Children.Add(textBlock2);
		stackPanel.Children.Add(textBlock3);
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(border);
		Grid.SetColumn(stackPanel, 1);
		grid.Children.Add(stackPanel);
		FrameworkElement frameworkElement = Value(spot);
		if (frameworkElement != null)
		{
			frameworkElement.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
			frameworkElement.VerticalAlignment = VerticalAlignment.Center;
			Grid.SetColumn(frameworkElement, 2);
			grid.Children.Add(frameworkElement);
		}
		Border border2 = new Border
		{
			CornerRadius = new CornerRadius(11.0),
			Padding = new Thickness(8.0, 6.0, 10.0, 6.0),
			Margin = new Thickness(-4.0, 0.0, 0.0, 2.0),
			Child = grid,
			Background = Brushes.Transparent
		};
		border2.Press(() =>
		{
			Go(spot);
		}, 1.0, 0.985);
		border2.MouseEnter += (object _, MouseEventArgs _) =>
		{
			PaintHit(index);
		};
		Access.Name(border2, () => name + ", in " + crumb);
		_hitRows.Add((border2, border, textBlock));
		return border2;
	}

	private static FrameworkElement? Value(Spot spot)
	{
		FrameworkElement target = spot.Target;
		string kind = spot.Find.Kind;
		ToggleButton toggleButton;
		if (!(kind == "row"))
		{
			if (!(kind == "tile"))
			{
				goto IL_007b;
			}
			toggleButton = FirstToggle(target);
		}
		else
		{
			if (!(target is Grid { Children: { Count: >1 } } grid))
			{
				goto IL_007b;
			}
			toggleButton = grid.Children[1] as ToggleButton;
		}
		goto IL_007e;
		IL_007e:
		ToggleButton toggle = toggleButton;
		if (toggle != null)
		{
			if (!Usable(toggle))
			{
				return ValueTag((toggle.IsChecked == true) ? "On" : "Off");
			}
			ToggleButton toggleButton2 = Ui.Switch(toggle.IsChecked == true, (bool v) =>
			{
				if (toggle.IsChecked != v)
				{
					toggle.IsChecked = v;
				}
			});
			AutomationProperties.SetName(toggleButton2, spot.Find.Name);
			return toggleButton2;
		}
		if (spot.Find.Kind == "row" && target is Grid { Children: { Count: >1 } } grid2 && grid2.Children[1] is Border { Child: Panel child })
		{
			Border border2 = child.Children.OfType<Border>().FirstOrDefault((Border c) => c.Background is SolidColorBrush { Color: var color } && color.A > 0);
			if (border2 != null && border2.Child is TextBlock textBlock)
			{
				return ValueTag(textBlock.Text);
			}
		}
		if (spot.Find.Kind == "choice" && target is Border { BorderBrush: { } borderBrush } border3 && object.Equals(borderBrush, border3.TryFindResource("Accent")))
		{
			return ValueTag("Current", "\ue73e");
		}
		return null;
		IL_007b:
		toggleButton = null;
		goto IL_007e;
		static ToggleButton? FirstToggle(DependencyObject d)
		{
			foreach (DependencyObject item in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())
			{
				ToggleButton toggleButton3 = (item as ToggleButton) ?? FirstToggle(item);
				if (toggleButton3 != null)
				{
					return toggleButton3;
				}
			}
			return null;
		}
		static bool Usable(FrameworkElement e)
		{
			for (DependencyObject dependencyObject = e; dependencyObject != null; dependencyObject = LogicalTreeHelper.GetParent(dependencyObject))
			{
				if ((dependencyObject is UIElement uIElement && (!uIElement.IsHitTestVisible || !uIElement.IsEnabled)) ? true : false)
				{
					return false;
				}
			}
			return true;
		}
		static Border ValueTag(string text, string? glyph = null)
		{
			StackPanel stackPanel = new StackPanel
			{
				Orientation = Orientation.Horizontal
			};
			if (glyph != null)
			{
				TextBlock textBlock2 = Ui.Icon(glyph, 10.0, "Accent");
				textBlock2.VerticalAlignment = VerticalAlignment.Center;
				textBlock2.Margin = new Thickness(0.0, 0.0, 5.0, 0.0);
				stackPanel.Children.Add(textBlock2);
			}
			stackPanel.Children.Add(Ui.Label(text, 11.5, "TextDim"));
			return new Border
			{
				CornerRadius = new CornerRadius(8.0),
				Padding = new Thickness(8.0, 3.0, 8.0, 3.0),
				Child = stackPanel
			}.Res(Border.BackgroundProperty, "Field");
		}
	}

	private void PaintHit(int index)
	{
		_sel = index;
		for (int i = 0; i < _hitRows.Count; i++)
		{
			var (border, e, e2) = _hitRows[i];
			if (i == index)
			{
				border.Res(Border.BackgroundProperty, "Row");
				e.Res(Border.BackgroundProperty, "AccentSoft");
				e2.Res(TextBlock.ForegroundProperty, "Text");
			}
			else
			{
				border.Background = Brushes.Transparent;
				e.Res(Border.BackgroundProperty, "Field");
				e2.Res(TextBlock.ForegroundProperty, "TextDim");
			}
		}
	}

	private void Move(int by)
	{
		if (_hitRows.Count != 0)
		{
			PaintHit((_sel + by + _hitRows.Count) % _hitRows.Count);
			Border item = _hitRows[_sel].Row;
			item.BringIntoView(new Rect(0.0, -30.0, item.ActualWidth, item.ActualHeight + 60.0));
		}
	}

	private void Suggest()
	{
		_results.Children.Add(Ui.Section("TRY"));
		_results.Children.Add(Chips(Tries.Where((string t) => Search(t.ToLowerInvariant().Split(' '), t.ToLowerInvariant()).Count > 0)));
		TextBlock textBlock = Ui.Label("Every setting on every tab, by its name or the word you'd use for it. Typing anywhere in Customize starts a search.", 11.5, "TextFaint");
		textBlock.TextWrapping = TextWrapping.Wrap;
		textBlock.Margin = new Thickness(4.0, 12.0, 8.0, 0.0);
		_results.Children.Add(textBlock);
	}

	private void Nothing(string q)
	{
		TextBlock textBlock = Ui.Icon("\ue721", 26.0, "TextFaint");
		textBlock.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock.Margin = new Thickness(0.0, 28.0, 0.0, 10.0);
		_results.Children.Add(textBlock);
		TextBlock textBlock2 = Ui.Label("Nothing for “" + q + "”", 14.0, "Text", bold: true);
		textBlock2.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
		_results.Children.Add(textBlock2);
		TextBlock textBlock3 = Ui.Label("Try another word, like", 12.0, "TextDim");
		textBlock3.HorizontalAlignment = HorizontalAlignment.Center;
		textBlock3.Margin = new Thickness(0.0, 4.0, 0.0, 10.0);
		_results.Children.Add(textBlock3);
		WrapPanel wrapPanel = Chips(Tries.Where((string t) => Search(t.ToLowerInvariant().Split(' '), t.ToLowerInvariant()).Count > 0).Take(4));
		wrapPanel.HorizontalAlignment = HorizontalAlignment.Center;
		_results.Children.Add(wrapPanel);
	}

	private WrapPanel Chips(IEnumerable<string> words)
	{
		WrapPanel wrapPanel = new WrapPanel
		{
			Margin = new Thickness(2.0, 0.0, 0.0, 0.0)
		};
		foreach (string word in words)
		{
			Border border = Pill(word, () =>
			{
				TextBox findBox = _findBox;
				if (findBox != null)
				{
					findBox.Text = word;
					findBox.CaretIndex = word.Length;
					findBox.Focus();
				}
			}, small: true);
			border.Margin = new Thickness(0.0, 0.0, 6.0, 6.0);
			wrapPanel.Children.Add(border);
		}
		return wrapPanel;
	}

	private void Go(Spot spot)
	{
		EndSearch(animate: true, spot.Tab);
		spot.Before?.Invoke();
		for (DependencyObject dependencyObject = spot.Target; dependencyObject != null; dependencyObject = LogicalTreeHelper.GetParent(dependencyObject))
		{
			if (dependencyObject is FrameworkElement key && _unfold.TryGetValue(key, out Action value))
			{
				value();
			}
		}
		Dispatcher.BeginInvoke(DispatcherPriority.Loaded, (Action)(() =>
		{
			Reveal(spot.Target);
		}));
	}

	private void Reveal(FrameworkElement target)
	{
		_page.UpdateLayout();
		if (!target.IsVisible)
		{
			return;
		}
		double y;
		try
		{
			y = target.TransformToAncestor(_page).Transform(default).Y;
		}
		catch (InvalidOperationException)
		{
			return;
		}
		double to = Math.Clamp(y - Math.Max(24.0, (_scroll.ViewportHeight - target.ActualHeight) * 0.33), 0.0, _scroll.ScrollableHeight);
		double from = _scroll.VerticalOffset;
		if (!Motion.On || Math.Abs(to - from) < 2.0)
		{
			_scroll.ScrollToVerticalOffset(to);
			Glow(target);
			return;
		}
		Stopwatch clock = Stopwatch.StartNew();
		double ms = Math.Clamp(260.0 + Math.Abs(to - from) * 0.35, 280.0, 520.0);
		EventHandler tick = null;
		tick = (object? _, EventArgs _) =>
		{
			double num = Math.Min(1.0, clock.Elapsed.TotalMilliseconds / ms);
			double num2 = 1.0 - Math.Pow(1.0 - num, 4.0);
			_scroll.ScrollToVerticalOffset(from + (to - from) * num2);
			if (!(num < 1.0))
			{
				CompositionTarget.Rendering -= tick;
				Glow(target);
			}
		};
		CompositionTarget.Rendering += tick;
	}

	private static void Glow(FrameworkElement target)
	{
		AdornerLayer layer = AdornerLayer.GetAdornerLayer(target);
		if (layer != null)
		{
			Color accent = (target.TryFindResource("Accent") as SolidColorBrush)?.Color ?? Colors.White;
			GlowRing ring = new GlowRing(target, accent);
			layer.Add(ring);
			DoubleAnimationUsingKeyFrames doubleAnimationUsingKeyFrames = new DoubleAnimationUsingKeyFrames();
			doubleAnimationUsingKeyFrames.KeyFrames.Add(At(0.0, 0.0));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(At(1.0, 200.0));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(At(0.35, 560.0));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(At(1.0, 900.0));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(At(1.0, 1500.0));
			doubleAnimationUsingKeyFrames.KeyFrames.Add(At(0.0, 2100.0));
			doubleAnimationUsingKeyFrames.Completed += (object? _, EventArgs _) =>
			{
				layer.Remove(ring);
			};
			ring.BeginAnimation(UIElement.OpacityProperty, doubleAnimationUsingKeyFrames);
		}
		static EasingDoubleKeyFrame At(double v, double ms)
		{
			return new EasingDoubleKeyFrame(v, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ms)), new SineEase
			{
				EasingMode = EasingMode.EaseInOut
			});
		}
	}

	private List<Spot> Spots()
	{
		List<Spot> all = new List<Spot>();
		string[] tabs = Tabs;
		foreach (string tab in tabs)
		{
			string section;
			if (_pages.TryGetValue(tab, out StackPanel value))
			{
				section = null;
				Walk(value);
			}
			void AddTile(WidgetSpec w, Border tile)
			{
				all.Add(new Spot(new Find(w.Title, w.Blurb, "widget", "tile"), tile, tab, section));
				Action open = () =>
				{
					if (_widgetOpenId != w.Id)
					{
						_widgetOpenId = w.Id;
						LayTiles();
					}
				};
				FrameworkElement[] settings = w.Settings;
				foreach (FrameworkElement d in settings)
				{
					Inner(d);
				}
				void Inner(DependencyObject dependencyObject)
				{
					if (dependencyObject is FrameworkElement { Tag: Find tag } frameworkElement)
					{
						all.Add(new Spot(tag, frameworkElement, tab, w.Title, open));
						return;
					}
					foreach (DependencyObject item in LogicalTreeHelper.GetChildren(dependencyObject).OfType<DependencyObject>())
					{
						Inner(item);
					}
				}
			}
			void Walk(DependencyObject d)
			{
				FrameworkElement fe = d as FrameworkElement;
				if (fe != null)
				{
					if (fe is TextBlock textBlock && fe.Tag is string text && text == "section")
					{
						section = ((textBlock.Text.Length < 2) ? textBlock.Text : (textBlock.Text.Substring(0, 1) + textBlock.Text.Substring(1).ToLowerInvariant()));
						all.Add(new Spot(new Find(section, null, null, "section"), textBlock, tab, null));
						return;
					}
					if (fe.Tag is string text2 && text2 == "settings")
					{
						return;
					}
					if (_unfold.ContainsKey(fe))
					{
						section = "More options";
					}
					int num = _tiles.FindIndex(((Border Tile, WidgetSpec Spec) t) => t.Tile == fe);
					if (num >= 0)
					{
						AddTile(_tiles[num].Spec, _tiles[num].Tile);
						return;
					}
					if (fe.Tag is Find find)
					{
						all.Add(new Spot(find, fe, tab, section));
						return;
					}
				}
				foreach (DependencyObject item2 in LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>())
				{
					Walk(item2);
				}
			}
		}
		return all;
	}

	private List<Hit> Search(string[] tokens, string whole)
	{
		if (tokens.Length == 0)
		{
			return new List<Hit>();
		}
		List<Hit> list = new List<Hit>();
		foreach (Spot item in Spots())
		{
			Hit hit = Score(item, tokens, whole);
			if ((object)hit != null && hit.Score > 0.0)
			{
				list.Add(hit);
			}
		}
		return list.OrderByDescending((Hit h) => h.Score).Take(40).ToList();
	}

	private static Hit Score(Spot spot, string[] tokens, string whole)
	{
		string text = spot.Find.Name.ToLowerInvariant();
		string text2 = (spot.Find.Hint ?? "").ToLowerInvariant();
		string text3 = (spot.Tab + " " + TabDisplayTitle(spot.Tab) + " " + spot.Section).ToLowerInvariant();
		string text4 = (spot.Find.Words ?? "").ToLowerInvariant();
		double num = 0.0;
		foreach (string text5 in tokens)
		{
			double num2 = Math.Max(Math.Max(Field(text, text5, 10.0), Field(text2, text5, 4.0)), Math.Max(Field(text3, text5, 3.0), Field(text4, text5, 6.0)));
			if (num2 < 10.0)
			{
				foreach (string item in Means(text5))
				{
					num2 = Math.Max(num2, 0.75 * Math.Max(Field(text, item, 10.0), Field(text4, item, 6.0)));
				}
			}
			if (num2 <= 0.0 && text5.Length >= 3 && InOrder(text, text5))
			{
				num2 = 2.0;
			}
			if (num2 <= 0.0)
			{
				return new Hit(spot, 0.0, -1, 0);
			}
			num += num2;
		}
		if (text == whole)
		{
			num += 8.0;
		}
		else if (tokens.Length > 1 && text.Contains(whole, StringComparison.Ordinal))
		{
			num += 6.0;
		}
		double num3 = num;
		string kind = spot.Find.Kind;
		double num4;
		if (kind == "section")
		{
			num4 = 0.9;
		}
		else
		{
			num4 = ((!(kind == "card")) ? 1.0 : 0.85);
		}
		num = num3 * num4;
		int num5 = WordAt(text, whole);
		int length = whole.Length;
		if (num5 < 0)
		{
			num5 = WordAt(text, tokens[0]);
			length = tokens[0].Length;
		}
		return new Hit(spot, num, num5, (num5 >= 0) ? length : 0);
		static double Field(string text6, string t, double weight)
		{
			if (text6.Length == 0 || t.Length == 0)
			{
				return 0.0;
			}
			if (text6.StartsWith(t, StringComparison.Ordinal))
			{
				return weight * 1.2;
			}
			if (WordAt(text6, t) >= 0)
			{
				return weight;
			}
			if (t.Length < 3 || !text6.Contains(t, StringComparison.Ordinal))
			{
				return 0.0;
			}
			return weight * 0.55;
		}
		static bool InOrder(string text6, string t)
		{
			int num6 = 0;
			foreach (char c in text6)
			{
				if (num6 < t.Length && c == t[num6])
				{
					num6++;
				}
			}
			return num6 == t.Length;
		}
	}

	private static int WordAt(string text, string t)
	{
		if (t.Length == 0)
		{
			return -1;
		}
		int num = -1;
		for (int num2 = text.IndexOf(t, StringComparison.Ordinal); num2 >= 0; num2 = text.IndexOf(t, num2 + 1, StringComparison.Ordinal))
		{
			if (num2 == 0 || !char.IsLetterOrDigit(text[num2 - 1]))
			{
				return num2;
			}
			if (num < 0)
			{
				num = num2;
			}
		}
		if (t.Length < 3)
		{
			return -1;
		}
		return num;
	}

	private static IEnumerable<string> Means(string t)
	{
		if (t.Length < 2)
		{
			yield break;
		}
		foreach (var (text3, text4) in Synonyms)
		{
			if (text3 == t || (t.Length >= 3 && text3.StartsWith(t, StringComparison.Ordinal)))
			{
				string[] array = text4.Split('|');
				for (int i = 0; i < array.Length; i++)
				{
					yield return array[i];
				}
			}
		}
	}
}
