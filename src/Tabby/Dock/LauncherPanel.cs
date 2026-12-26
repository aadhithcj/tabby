using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class LauncherPanel : Flyout
{
	private enum View
	{
		Home,
		All,
		Search
	}

	private const int Columns = 6;

	private const int RecentPerRow = 2;

	private const int MinRecentRows = 3;

	private const double TileWidth = 96.0;

	private const double TileHeight = 88.0;

	private const double HeaderHeight = 32.0;

	private const double RowHeight = 42.0;

	private const double BodyHeight = 412.0;

	private bool _opening;

	private string? _homeKey;

	private readonly List<Border> _homeItems = new List<Border>();

	private readonly TextBox _search;

	private readonly TextBlock _hint;

	private readonly StackPanel _home = new StackPanel();

	private readonly WrapPanel _grid = new WrapPanel
	{
		Width = 576.0
	};

	private readonly ScrollViewer _scroll;

	private readonly TextBlock _gridTitle;

	private readonly TextBlock _empty;

	private readonly Border _insideChip;

	private readonly TextBlock _insideText;

	private readonly Dictionary<Border, (TextBlock Tag, string Text)> _tags = new Dictionary<Border, (TextBlock, string)>();

	private readonly Dictionary<string, Border> _tiles = new Dictionary<string, Border>(StringComparer.OrdinalIgnoreCase);

	private readonly List<Border> _shown = new List<Border>();

	private readonly Dictionary<Border, AppItem> _apps = new Dictionary<Border, AppItem>();

	private readonly Dictionary<Border, Action> _actions = new Dictionary<Border, Action>();

	private readonly Dictionary<Border, FileHit> _files = new Dictionary<Border, FileHit>();

	private readonly Dictionary<Border, string> _keys = new Dictionary<Border, string>();

	private CancellationTokenSource? _fileSearch;

	private string? _fileQuery;

	private string? _hitsQuery;

	private IReadOnlyList<FileHit>? _hits = Array.Empty<FileHit>();

	private bool _moved;

	private FrameworkElement _results;

	private readonly Grid _previewHost = new Grid
	{
		Visibility = Visibility.Collapsed
	};

	private FileHit? _previewing;

	private readonly Grid _footerMain = new Grid();

	private readonly Grid _footerPower = new Grid();

	private IReadOnlyList<AppItem> _all = Array.Empty<AppItem>();

	private List<(AppItem App, string[] Words)> _settingsPages = new List<(AppItem, string[])>();

	private View _view;

	private int _selected = -1;

	private bool _loading;

	private static DockSettings Settings => DockWindow.Current.Settings;

	public LauncherPanel()
		: base(606.0)
	{
		SmoothOpen = true;
		Card.Padding = new Thickness(14.0, 14.0, 14.0, 10.0);
		StackPanel stackPanel = new StackPanel();
		Border border = new Border
		{
			CornerRadius = new CornerRadius(14.0),
			Height = 48.0,
			Padding = new Thickness(16.0, 0.0, 14.0, 0.0),
			BorderThickness = new Thickness(1.0)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		Grid grid = new Grid
		{
			ColumnDefinitions = 
			{
				new ColumnDefinition
				{
					Width = new GridLength(30.0)
				},
				new ColumnDefinition()
			}
		};
		TextBlock textBlock = Ui.Icon("\ue721", 16.0, "TextDim");
		textBlock.HorizontalAlignment = HorizontalAlignment.Left;
		grid.Children.Add(textBlock);
		_hint = Ui.Label("Search apps, files and settings", 16.0, "TextFaint");
		_hint.IsHitTestVisible = false;
		Grid.SetColumn(_hint, 1);
		grid.Children.Add(_hint);
		_search = new TextBox
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		_search.SetResourceReference(FrameworkElement.StyleProperty, "Search");
		_search.FontSize = Ui.T(17.0);
		_search.FontWeight = Ui.PanelRegular;
		Grid.SetColumn(_search, 1);
		grid.Children.Add(_search);
		border.Child = grid;
		border.Margin = new Thickness(0.0, 0.0, 0.0, 6.0);
		stackPanel.Children.Add(border);
		Grid grid2 = new Grid
		{
			Height = 412.0
		};
		grid2.Children.Add(_home);
		DockPanel dockPanel = new DockPanel
		{
			LastChildFill = true
		};
		Grid grid3 = new Grid
		{
			Height = 32.0
		};
		grid3.ColumnDefinitions.Add(new ColumnDefinition());
		grid3.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		_gridTitle = Header("All apps");
		_gridTitle.VerticalAlignment = VerticalAlignment.Center;
		(_insideChip, _insideText) = Chip("\ue721", ToggleInside);
		_insideChip.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		_insideChip.Visibility = Visibility.Collapsed;
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(_gridTitle);
		stackPanel2.Children.Add(_insideChip);
		grid3.Children.Add(stackPanel2);
		Border element = TextLink("Back", "\ue76b", leading: true, () =>
		{
			SetView(View.Home);
		});
		Grid.SetColumn(element, 1);
		grid3.Children.Add(element);
		DockPanel.SetDock(grid3, System.Windows.Controls.Dock.Top);
		dockPanel.Children.Add(grid3);
		_empty = Ui.Label("No apps match that.", 13.0, "TextFaint");
		_empty.Margin = new Thickness(6.0, 4.0, 0.0, 16.0);
		_empty.Visibility = Visibility.Collapsed;
		DockPanel.SetDock(_empty, System.Windows.Controls.Dock.Top);
		dockPanel.Children.Add(_empty);
		_scroll = new ScrollViewer
		{
			Content = _grid,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
			Margin = new Thickness(0.0, 0.0, -8.0, 0.0),
			Padding = new Thickness(0.0, 0.0, 8.0, 0.0)
		};
		dockPanel.Children.Add(_scroll);
		grid2.Children.Add(dockPanel);
		_results = dockPanel;
		grid2.Children.Add(_previewHost);
		stackPanel.Children.Add(grid2);
		Border border2 = Ui.Divider();
		border2.Margin = new Thickness(0.0, 8.0, 0.0, 8.0);
		stackPanel.Children.Add(border2);
		stackPanel.Children.Add(BuildFooter());
		Card.Child = stackPanel;
		_search.TextChanged += (object _, TextChangedEventArgs _) =>
		{
			Filter();
		};
		PreviewKeyDown += OnKey;
		Gone += Reset;
		Load();
	}

	private void Reset()
	{
		_opening = true;
		_fileSearch?.Cancel();
		_fileQuery = (_hitsQuery = null);
		_hits = Array.Empty<FileHit>();
		CloseMenu();
		ClosePreview();
		try
		{
			_view = View.Home;
			if (_search.Text.Length > 0)
			{
				_search.Text = "";
			}
			else
			{
				Filter();
			}
			_footerPower.Visibility = Visibility.Collapsed;
			_footerMain.Visibility = Visibility.Visible;
			_footerMain.Opacity = 1.0;
		}
		finally
		{
			_opening = false;
		}
	}

	private async void Load()
	{
		if (!_loading && _all.Count <= 0)
		{
			_loading = true;
			_all = await AppCatalog.GetAsync();
			string gear = _all.FirstOrDefault((AppItem a) => a.Launch.Contains("immersivecontrolpanel", StringComparison.OrdinalIgnoreCase))?.Launch;
			_settingsPages = (from p in WindowsSettings.Pages
				where gear == null || p.Uri != "ms-settings:"
				select (new AppItem(p.Name, p.Uri, gear), Words: p.Words)).ToList();
			_loading = false;
			Filter();
		}
	}

	private Border TileFor(AppItem app)
	{
		if (_tiles.TryGetValue(app.Launch, out Border value))
		{
			Detach(value);
			return value;
		}
		double num = Math.Round(Ui.T(11.5) * 2.75);
		double num2 = Math.Max(0.0, num - 32.0);
		Image icon = new Image
		{
			Width = 36.0,
			Height = 36.0,
			Margin = new Thickness(0.0, Math.Max(4.0, 11.0 - num2), 0.0, Math.Max(3.0, 7.0 - num2 / 2.0)),
			Opacity = 0.0
		};
		RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
		TextBlock element = new TextBlock
		{
			Text = app.Name,
			FontSize = Ui.T(11.5),
			FontWeight = Ui.PanelRegular,
			FontFamily = Ui.Body,
			TextWrapping = TextWrapping.Wrap,
			TextAlignment = TextAlignment.Center,
			TextTrimming = TextTrimming.CharacterEllipsis,
			MaxHeight = num,
			Margin = new Thickness(6.0, 0.0, 6.0, 0.0)
		}.Res(TextBlock.ForegroundProperty, "Text");
		StackPanel stackPanel = new StackPanel
		{
			IsHitTestVisible = false
		};
		stackPanel.Children.Add(icon);
		stackPanel.Children.Add(element);
		Border pin = PinButton(app, out TextBlock pinGlyph);
		pin.HorizontalAlignment = HorizontalAlignment.Right;
		pin.VerticalAlignment = VerticalAlignment.Top;
		pin.Margin = new Thickness(0.0, 3.0, 3.0, 0.0);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			IsHitTestVisible = false
		};
		Grid grid = new Grid();
		grid.Children.Add(border);
		grid.Children.Add(stackPanel);
		grid.Children.Add(pin);
		Border tile = new Border
		{
			Width = 92.0,
			Height = 84.0,
			Margin = new Thickness(2.0),
			CornerRadius = new CornerRadius(12.0),
			Child = grid
		};
		tile.Press(() =>
		{
			Launch(app);
		}, 1.04, 0.95, null, () =>
		{
			TileMenu(app, tile, icon.Source);
		});
		Ui.Spotlight(tile, border);
		tile.MouseEnter += (object _, MouseEventArgs _) =>
		{
			ShowPin(app, pin, pinGlyph);
			Motion.Fade(pin, 1.0, 140.0);
		};
		tile.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Fade(pin, 0.0, 180.0);
		};
		tile.Loaded += (object _, RoutedEventArgs _) =>
		{
			LoadIcon(icon, app);
		};
		_tiles[app.Launch] = tile;
		_apps[tile] = app;
		return tile;
	}

	private Border PinButton(AppItem app, out TextBlock glyph)
	{
		glyph = Ui.Icon("\ue718", 11.0, "TextDim");
		Border border = new Border
		{
			Width = 24.0,
			Height = 24.0,
			CornerRadius = new CornerRadius(8.0),
			Child = glyph,
			Opacity = 0.0
		};
		Access.Name(border, () => (IsPinned(app) ? "Unpin " : "Pin ") + app.Name);
		return border.Press(() =>
		{
			TogglePin(app);
		}, 1.12, 0.86, border);
	}

	private static void ShowPin(AppItem app, Border pin, TextBlock glyph)
	{
		bool flag = IsPinned(app);
		glyph.Text = (flag ? "\ue77a" : "\ue718");
		pin.ToolTip = Ui.Tip(flag ? "Unpin from Tabby" : "Pin to Tabby");
	}

	private static async void LoadIcon(Image icon, AppItem app)
	{
		if (icon.Source != null)
		{
			return;
		}
		Task<ImageSource> task = IconCache.Get(app.Path ?? app.Launch);
		if (task.IsCompletedSuccessfully)
		{
			ImageSource result = task.Result;
			if (result != null)
			{
				icon.Source = result;
				icon.Opacity = 1.0;
				return;
			}
		}
		ImageSource imageSource = await task;
		if (imageSource == null)
		{
			imageSource = await IconCache.Get(app.Launch);
		}
		icon.Source = imageSource;
		Motion.Fade(icon, 1.0, 180.0);
	}

	private static void Detach(FrameworkElement e)
	{
		if (e.Parent is Panel panel)
		{
			panel.Children.Remove(e);
		}
	}

	private async void TileMenu(AppItem app, Border anchor, ImageSource? icon)
	{
		bool flag = IsPinned(app);
		bool setting = app.Launch.StartsWith("ms-settings:", StringComparison.OrdinalIgnoreCase);
		AppUninstall.Target? uninstall = setting ? null : await Task.Run(() => AppUninstall.Find(app));
		if (!IsOpen)
		{
			return;
		}
		string? exe = (!setting && app.Path != null && File.Exists(app.Path)) ? app.Path : null;
		List<(string, string, string, Action)> items = new List<(string, string, string, Action)>
		{
			("\ue768", "Open", null, () =>
			{
				Launch(app);
			})
		};
		if (exe != null)
		{
			items.Add(("\ue7ef", "Run as administrator", null, () =>
			{
				RunAsAdmin(app, exe);
			}));
		}
		items.Add((flag ? "\ue77a" : "\ue718", flag ? "Unpin from Tabby" : "Pin to Tabby", null, () =>
		{
			TogglePin(app);
		}));
		if (!setting)
		{
			items.Add(("\ue840", "Pin to dock", null, () =>
			{
				AppsIsland.Pin(app);
			}));
		}
		if (exe != null)
		{
			items.Add(("\ue838", "Open file location", null, () =>
			{
				Dismiss();
				SystemState.ShowInFolder(exe);
			}));
		}
		if (uninstall != null)
		{
			items.Add(("", "Uninstall", null, () =>
			{
				Uninstall(uninstall);
			}));
		}
		InlineMenu(anchor, items);
	}

	private async void Uninstall(AppUninstall.Target target)
	{
		Dismiss();
		if (target.PackageFullName != null && MessageBox.Show("Uninstall " + target.Name + "?\n\nThe app and its data on this PC will be removed.", "Uninstall", MessageBoxButton.OKCancel, MessageBoxImage.None, MessageBoxResult.Cancel) != MessageBoxResult.OK)
		{
			return;
		}
		string? problem = await AppUninstall.Run(target);
		if (problem != null)
		{
			Notify.Show("Couldn't uninstall " + target.Name, problem, "uninstall");
		}
		else if (target.PackageFullName != null)
		{
			Notify.Show(target.Name + " uninstalled", "It's been removed from this PC.", "uninstall");
			AppCatalog.Refresh();
			_all = Array.Empty<AppItem>();
		}
	}

	private void RunAsAdmin(AppItem app, string exe)
	{
		Dismiss();
		Settings.RecordLaunch(app.Launch);
		try
		{
			Process.Start(new ProcessStartInfo(exe)
			{
				UseShellExecute = true,
				Verb = "runas",
				WorkingDirectory = System.IO.Path.GetDirectoryName(exe) ?? ""
			});
		}
		catch (Win32Exception)
		{
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
	}

	private static bool IsPinned(AppItem app)
	{
		return Settings.LauncherPins.Contains(app.Launch, StringComparer.OrdinalIgnoreCase);
	}

	private void TogglePin(AppItem app)
	{
		bool flag = IsPinned(app);
		Settings.LauncherPins.RemoveAll((string p) => string.Equals(p, app.Launch, StringComparison.OrdinalIgnoreCase));
		if (!flag)
		{
			Settings.LauncherPins.Add(app.Launch);
		}
		Settings.Save();
		if (_view == View.Home)
		{
			_shown.Clear();
			_selected = -1;
			BuildHome();
		}
	}

	private void SetView(View view)
	{
		_view = view;
		switch (view)
		{
		case View.Home:
			_search.Text = "";
			Filter();
			break;
		case View.All:
			Filter(forceAll: true);
			break;
		}
		_search.Focus();
	}

	private void Filter(bool forceAll = false, bool refresh = false)
	{
		string q = _search.Text.Trim();
		_hint.Visibility = ((q.Length != 0) ? Visibility.Collapsed : Visibility.Visible);
		string keep = ((refresh && _moved && _selected >= 0 && _selected < _shown.Count) ? _keys.GetValueOrDefault(_shown[_selected]) : null);
		if (!refresh)
		{
			_moved = false;
		}
		_shown.Clear();
		_selected = -1;
		if (q.Length < 2 || !Settings.SearchFiles)
		{
			_fileSearch?.Cancel();
			_fileQuery = null;
		}
		if (!refresh)
		{
			ClosePreview();
		}
		CloseMenu();
		if (q.Length > 0)
		{
			_view = View.Search;
		}
		else if (forceAll)
		{
			_view = View.All;
		}
		else if (_view == View.Search)
		{
			_view = View.Home;
		}
		bool flag = _view == View.Home;
		_home.Visibility = ((!flag) ? Visibility.Collapsed : Visibility.Visible);
		((FrameworkElement)_scroll.Parent).Visibility = (flag ? Visibility.Collapsed : (((object)_previewing != null) ? Visibility.Hidden : Visibility.Visible));
		if (flag)
		{
			BuildHome();
			if (_opening)
			{
				Settle(_home);
			}
			else
			{
				Reveal(_home);
			}
			return;
		}
		_homeKey = null;
		_grid.Children.Clear();
		_actions.Clear();
		_files.Clear();
		_keys.Clear();
		_tags.Clear();
		if (_view == View.Search)
		{
			IEnumerable<(AppItem a, int score, int page)> first = _all.Select((AppItem a) => (a: a, score: Score(a.Name, q), page: 0));
			IEnumerable<(AppItem, int, int)> second = _settingsPages.Select(((AppItem App, string[] Words) s) => (a: s.App, score: Math.Min(Score(s.App.Name, q), s.Words.Min((string w) => Score(w, q)) + 1), page: 1));
			string inside = QuickCommands.Inside(q);
			List<(AppItem, int, int)> list = first.Concat(second).Where(((AppItem a, int score, int page) x) => x.score < 9 && inside == null).OrderBy(((AppItem a, int score, int page) x) => x.score)
				.ThenBy(((AppItem a, int score, int page) x) => x.page)
				.ThenByDescending(((AppItem a, int score, int page) x) => Frecency(x.a))
				.ThenBy(((AppItem a, int score, int page) x) => x.a.Name.Length)
				.ToList();
			if (Settings.SearchFiles && q.Length >= 2 && q != _fileQuery && (inside == null || inside.Length >= 2) && !NotForFiles(q))
			{
				StartFiles(q);
			}
			List<(Border, int)> list2 = ((inside == null) ? QuickRows(q) : InsideRows(q));
			int num = 0;
			foreach (var item in list)
			{
				while (num < list2.Count && list2[num].Item2 < item.Item2)
				{
					AddRow(list2[num++].Item1);
				}
				AddTile(item.Item1);
			}
			while (num < list2.Count)
			{
				AddRow(list2[num++].Item1);
			}
		}
		else
		{
			foreach (AppItem item2 in _all)
			{
				AddTile(item2);
			}
		}
		_gridTitle.Text = ((_view == View.Search) ? "Best matches" : "All apps");
		string text = QuickCommands.Inside(q);
		bool flag2 = _view == View.Search && Settings.SearchFiles && (text != null || (q.Length >= 3 && !NotForFiles(q)));
		_insideChip.Visibility = ((!flag2) ? Visibility.Collapsed : Visibility.Visible);
		_insideText.Text = ((text == null) ? "Search inside files" : "File names");
		_insideChip.ToolTip = Ui.Tip((text == null) ? "Look for these words in your documents (Tab)" : "Back to searching names (Tab)");
		_empty.Visibility = ((_shown.Count != 0 || _all.Count <= 0) ? Visibility.Collapsed : Visibility.Visible);
		TextBlock empty = _empty;
		string text2;
		if (_view != View.Search)
		{
			text2 = "No apps found.";
		}
		else if (QuickCommands.Inside(q) == null)
		{
			text2 = "Nothing matches that.";
		}
		else if (Settings.SearchFiles)
		{
			if (QuickCommands.Inside(q) == "")
			{
				text2 = "Type the words to look for inside your files.";
			}
			else
			{
				text2 = ((_hitsQuery == q) ? "No file has those words in it." : "Looking inside your files…");
			}
		}
		else
		{
			text2 = "File search is off (Customize › Behavior).";
		}
		empty.Text = text2;
		int num2 = ((keep == null) ? (-1) : _shown.FindIndex((Border b) => _keys.GetValueOrDefault(b) == keep));
		if (num2 >= 0)
		{
			Select(num2);
			return;
		}
		_scroll.ScrollToTop();
		Select((_view != View.Search || _shown.Count <= 0) ? (-1) : 0);
		void AddRow(Border row)
		{
			_grid.Children.Add(row);
			_shown.Add(row);
		}
		void AddTile(AppItem app)
		{
			Border border = TileFor(app);
			border.Background = Brushes.Transparent;
			_grid.Children.Add(border);
			_shown.Add(border);
			_keys[border] = app.Launch;
		}
	}

	private async void StartFiles(string q)
	{
		_fileSearch?.Cancel();
		CancellationTokenSource cts = (_fileSearch = new CancellationTokenSource());
		_fileQuery = q;
		bool everywhere = Settings.SearchEverywhere;
		try
		{
			await Task.Delay(40, cts.Token);
			long started = Environment.TickCount64;
			string inside = QuickCommands.Inside(q);
			IReadOnlyList<FileHit> readOnlyList = await Task.Run(() => FileSearch.Find(inside ?? q, everywhere, cts.Token, inside != null), cts.Token);
			Perf.Note($"file search '{q}': {((readOnlyList == null) ? "no index" : (readOnlyList.Count + " hits"))} in {Environment.TickCount64 - started} ms");
			if (!cts.IsCancellationRequested && _view == View.Search && !(_search.Text.Trim() != q))
			{
				_hits = readOnlyList;
				_hitsQuery = q;
				Filter(forceAll: false, refresh: true);
			}
		}
		catch (OperationCanceledException)
		{
		}
		catch (Exception ex2)
		{
			App.Log(ex2);
		}
	}

	private List<(Border Row, int Score)> QuickRows(string q)
	{
		List<(Border, int)> list = new List<(Border, int)>();
		if (QuickMath.TryEval(q, out var value))
		{
			string text = QuickMath.Show(value);
			string copied = QuickMath.Copy(value);
			list.Add((ResultRow("\ue8ef", null, "= " + text, q.Trim(), "Enter copies", (TextBlock _) =>
			{
				try
				{
					Clipboard.SetText(copied);
				}
				catch (Exception ex)
				{
					App.Log(ex);
				}
				Dismiss();
			}), -2));
		}
		if (TryBang(q, out var bangSite, out var bangUrl))
		{
			list.Add((ResultRow("\ue774", null, "Search " + bangSite + ": " + q.Substring(q.IndexOf(' ') + 1).Trim(), bangUrl, "Web", (TextBlock _) =>
			{
				WindowTracker.ExpectFocus();
				Dismiss();
				SystemState.Open(bangUrl, Dock?.Display.Handle ?? 0);
			}), -2));
		}
		else if (TryUrl(q, out var directUrl))
		{
			list.Add((ResultRow("\ue774", null, "Open " + directUrl, "Web address", "Web", (TextBlock _) =>
			{
				WindowTracker.ExpectFocus();
				Dismiss();
				SystemState.Open(directUrl, Dock?.Display.Handle ?? 0);
			}), -2));
		}
		string todo = QuickCommands.TodoText(q);
		if (todo != null)
		{
			TodoParsed todoParsed = TodoParse.Parse(todo);
			list.Add((ResultRow("\ue73e", null, "Add to-do: " + todoParsed.Text, TodoDetail(todoParsed), "Enter adds", (TextBlock _) =>
			{
				Todos.Add(todo);
				Dismiss();
			}), -2));
		}
		if (q.Length < 2)
		{
			return list;
		}
		foreach (QuickCommands.Command c in QuickCommands.All(() =>
		{
			Dismiss(instant: true);
			DockWindow dock = Dock;
			dock?.OpenCustomize(dock);
		}, () =>
		{
			Dismiss(instant: true);
			Dock?.OpenTodo();
		}))
		{
			if (c.Confirm && q.Length < 3)
			{
				continue;
			}
			int num = c.Words.Append(c.Name).Min((string name) => Score(name, q));
			if (num <= 2)
			{
				list.Add((ResultRow(c.Glyph, null, c.Name, c.Detail, "Command", (TextBlock tag) =>
				{
					RunCommand(c, tag);
				}), num));
			}
		}
		List<(WindowInfo, int)> list2 = new List<(WindowInfo, int)>();
		foreach (WindowInfo openWindow in DockWindow.OpenWindows)
		{
			if (string.IsNullOrWhiteSpace(openWindow.Title))
			{
				continue;
			}
			Win32.GetWindowThreadProcessId(openWindow.Handle, out var pid);
			if (pid != Environment.ProcessId)
			{
				int num2 = Score(openWindow.Title, q);
				if (num2 <= 1 || (num2 == 3 && q.Length >= 4))
				{
					list2.Add((openWindow, num2 + 1));
				}
			}
		}
		foreach (var item2 in list2.OrderBy(((WindowInfo W, int Score) x) => x.Score).Take(4))
		{
			WindowInfo w = item2.Item1;
			int item = item2.Item2;
			string path = w.Path;
			string text2 = ((path != null) ? AppsIsland.ProgramName(path) : null);
			string detail;
			if (w.Minimized)
			{
				detail = ((text2 == null) ? "Minimized" : (text2 + " · minimized"));
			}
			else
			{
				detail = text2;
			}
			list.Add((ResultRow("", () => IconCache.Get(w.Path, w.Handle), w.Title, detail, "Switch", (TextBlock _) =>
			{
				Dismiss(instant: false, handBack: false);
				AppsIsland.Activate(w);
			}), item));
		}
		if (Settings.SearchFiles && !NotForFiles(q))
		{
			AddFileRows(list, q);
		}
		return list.OrderBy(((Border Row, int Score) x) => x.Score).ToList();
	}

	private void AddFileRows(List<(Border Row, int Score)> rows, string q)
	{
		if (_hitsQuery == null || !q.StartsWith(_hitsQuery, StringComparison.OrdinalIgnoreCase))
		{
			return;
		}
		IReadOnlyList<FileHit> hits = _hits;
		if (hits == null)
		{
			return;
		}
		foreach (var (h, item) in (from fileHit in hits
			where FileSearch.Fits(fileHit.Name, q)
			select (Hit: fileHit, Score: FileScore(fileHit, q)) into x
			orderby x.Score, FileFrecency(x.Hit) descending, x.Hit.Modified descending
			select x).Take(8))
		{
			rows.Add((FileRow(h), item));
		}
	}

	private void ToggleInside()
	{
		string text = _search.Text.Trim();
		string text2 = QuickCommands.Inside(text);
		_search.Text = ((text2 == null) ? ("in: " + text) : text2);
		_search.CaretIndex = _search.Text.Length;
		_search.Focus();
	}

	private static (Border Chip, TextBlock Text) Chip(string glyph, Action click)
	{
		TextBlock element = new TextBlock
		{
			Text = glyph,
			FontFamily = Ui.Icons,
			FontSize = 10.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(0.0, 1.0, 6.0, 0.0)
		}.Res(TextBlock.ForegroundProperty, "Accent");
		TextBlock textBlock = Ui.Label("", 11.5, "TextDim");
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			IsHitTestVisible = false
		};
		stackPanel.Children.Add(element);
		stackPanel.Children.Add(textBlock);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(11.0),
			Height = 22.0,
			Padding = new Thickness(9.0, 0.0, 11.0, 0.0),
			BorderThickness = new Thickness(1.0),
			VerticalAlignment = VerticalAlignment.Center,
			Child = stackPanel
		}.Res(Border.BorderBrushProperty, "IslandEdge");
		border.Press(click, 1.03, 0.95, border);
		return (Chip: border, Text: textBlock);
	}

	private static bool NotForFiles(string q)
	{
		if (!QuickMath.TryEval(q, out var _))
		{
			return QuickCommands.TodoText(q) != null;
		}
		return true;
	}

	private List<(Border Row, int Score)> InsideRows(string q)
	{
		List<(Border, int)> list = new List<(Border, int)>();
		if (Settings.SearchFiles && _hitsQuery != null)
		{
			IReadOnlyList<FileHit> hits = _hits;
			if (hits != null)
			{
				if (!q.StartsWith(_hitsQuery, StringComparison.OrdinalIgnoreCase) || QuickCommands.Inside(_hitsQuery) == null)
				{
					return list;
				}
				{
					foreach (FileHit item in hits.Take(9))
					{
						list.Add((FileRow(item), 1));
					}
					return list;
				}
			}
		}
		return list;
	}

	private static int FileScore(FileHit h, string q)
	{
		int num = Math.Min(Score(h.Name, q), Score(Path.GetFileNameWithoutExtension(h.Name), q));
		return ((num == 9) ? 3 : num) + 1;
	}

	private static double FileFrecency(FileHit h)
	{
		if (!Settings.FileUsage.TryGetValue(h.Path, out AppUsage value))
		{
			return 0.0;
		}
		return (double)value.Count / (1.0 + (DateTime.Now - value.Last).TotalDays / 7.0);
	}

	private Border FileRow(FileHit h)
	{
		string hint;
		if (h.Modified == DateTime.MinValue)
		{
			hint = (h.Folder ? "Folder" : "");
		}
		else
		{
			hint = Ago(h.Modified);
		}
		Border border = ResultRow("", () => IconCache.ForFile(h.Path, h.Folder), h.Name, FileSearch.Where(h.Path), hint, (TextBlock _) =>
		{
			OpenFile(h);
		}, (Border r) =>
		{
			FileMenu(h, r);
		});
		border.ToolTip = Ui.Tip(h.Path);
		ToolTipService.SetInitialShowDelay(border, 900);
		_files[border] = h;
		_keys[border] = h.Path;
		if (border.Tag is TextBlock textBlock)
		{
			_tags[border] = (textBlock, textBlock.Text);
		}
		Draggable(border, h);
		return border;
	}

	private void Draggable(Border row, FileHit h)
	{
		Point? start = null;
		row.PreviewMouseLeftButtonDown += (object _, MouseButtonEventArgs e) =>
		{
			start = e.GetPosition(row);
		};
		row.PreviewMouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			start = null;
		};
		row.PreviewMouseMove += (object _, MouseEventArgs e) =>
		{
			if (start.HasValue)
			{
				Point valueOrDefault = start.GetValueOrDefault();
				if (e.LeftButton == MouseButtonState.Pressed)
				{
					Point position = e.GetPosition(row);
					if (!(Math.Abs(position.X - valueOrDefault.X) < SystemParameters.MinimumHorizontalDragDistance) || !(Math.Abs(position.Y - valueOrDefault.Y) < SystemParameters.MinimumVerticalDragDistance))
					{
						start = null;
						Motion.Scale(row, 1.0);
						DataObject dataObject = new DataObject();
						dataObject.SetData(DataFormats.FileDrop, new string[1] { h.Path });
						dataObject.SetData(DataFormats.UnicodeText, h.Path);
						DragDropEffects dragDropEffects;
						try
						{
							dragDropEffects = DragDrop.DoDragDrop(row, dataObject, DragDropEffects.Copy | DragDropEffects.Link);
						}
						catch (Exception ex)
						{
							App.Log(ex);
							return;
						}
						if (dragDropEffects != DragDropEffects.None)
						{
							Settings.RecordFile(h.Path);
							Dismiss(instant: false, handBack: false);
						}
					}
				}
			}
		};
	}

	private void ShowPreview(FileHit h, bool step = false)
	{
		_previewing = h;
		Grid grid = new Grid
		{
			Height = 32.0
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		TextBlock textBlock = Header(h.Name);
		textBlock.TextTrimming = TextTrimming.CharacterEllipsis;
		textBlock.VerticalAlignment = VerticalAlignment.Center;
		grid.Children.Add(textBlock);
		Border element = TextLink("Back", "\ue72b", leading: true, ClosePreview);
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		Border element2 = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(1.0),
			Padding = new Thickness(6.0),
			Margin = new Thickness(2.0, 0.0, 2.0, 0.0),
			Child = QuickLook.Content(h)
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
		TextBlock textBlock2 = Ui.Label(FileSearch.Where(h.Path), 11.5, "TextFaint");
		textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
		textBlock2.Margin = new Thickness(6.0, 8.0, 6.0, 0.0);
		FillFacts(textBlock2, h);
		TextBlock textBlock3 = Ui.Label("Enter opens · Ctrl+Enter shows in folder · ↑↓ next · Space closes", 11.0, "TextFaint");
		textBlock3.Margin = new Thickness(6.0, 3.0, 6.0, 0.0);
		DockPanel dockPanel = new DockPanel
		{
			LastChildFill = true
		};
		DockPanel.SetDock(grid, System.Windows.Controls.Dock.Top);
		dockPanel.Children.Add(grid);
		DockPanel.SetDock(textBlock3, System.Windows.Controls.Dock.Bottom);
		dockPanel.Children.Add(textBlock3);
		DockPanel.SetDock(textBlock2, System.Windows.Controls.Dock.Bottom);
		dockPanel.Children.Add(textBlock2);
		dockPanel.Children.Add(element2);
		_previewHost.Children.Clear();
		_previewHost.Children.Add(dockPanel);
		_previewHost.Visibility = Visibility.Visible;
		_results.Visibility = Visibility.Hidden;
		if (step)
		{
			Settle(_previewHost);
		}
		else
		{
			Reveal(_previewHost);
		}
	}

	private async Task FillFacts(TextBlock facts, FileHit h)
	{
		string text = await QuickLook.FactsAsync(h);
		if ((object)_previewing == h && text.Length > 0)
		{
			facts.Text = FileSearch.Where(h.Path) + " · " + text;
		}
	}

	private void ClosePreview()
	{
		if ((object)_previewing != null)
		{
			_previewing = null;
			_previewHost.Children.Clear();
			_previewHost.Visibility = Visibility.Collapsed;
			_results.Visibility = ((_view == View.Home) ? Visibility.Collapsed : Visibility.Visible);
			_search.Focus();
		}
	}

	private void StepPreview(int dir)
	{
		List<Border> list = _shown.Where(_files.ContainsKey).ToList();
		if (list.Count != 0 && (object)_previewing != null)
		{
			int num = list.FindIndex((Border b) => _files[b].Path == _previewing.Path);
			int num2 = ((num >= 0) ? Math.Clamp(num + dir, 0, list.Count - 1) : 0);
			if (num2 != num)
			{
				Select(_shown.IndexOf(list[num2]));
				ShowPreview(_files[list[num2]], step: true);
			}
		}
	}

	protected override bool OnEscape()
	{
		if (PanelMenu.IsOpen)
		{
			CloseMenu();
			return true;
		}
		if ((object)_previewing == null)
		{
			return false;
		}
		ClosePreview();
		return true;
	}

	private void OpenFile(FileHit h)
	{
		WindowTracker.ExpectFocus(h.Path);
		Dismiss();
		Settings.RecordFile(h.Path);
		SystemState.Open(h.Path, Dock?.Display.Handle ?? 0);
	}

	private void ShowFile(FileHit h)
	{
		Dismiss();
		Settings.RecordFile(h.Path);
		SystemState.ShowInFolder(h.Path);
	}

	private void FileMenu(FileHit h, Border anchor)
	{
		int at = _shown.IndexOf(anchor);
		if (at >= 0)
		{
			_moved = true;
		}
		InlineMenu(anchor, new _003C_003Ez__ReadOnlyArray<(string, string, string, Action)>(new (string, string, string, Action)[5]
		{
			("\ue768", "Open", "Enter", () =>
			{
				OpenFile(h);
			}),
			("\ue890", "Preview", "Space", () =>
			{
				if (at >= 0)
				{
					Select(at);
				}
				ShowPreview(h);
			}),
			("\ue838", "Show in folder", "Ctrl+Enter", () =>
			{
				ShowFile(h);
			}),
			("\ue8c8", "Copy path", null, () =>
			{
				try
				{
					Clipboard.SetText(h.Path);
				}
				catch (Exception ex)
				{
					App.Log(ex);
				}
				Dismiss();
			}),
			("\ue718", "Pin to dock", null, () =>
			{
				App.PinPaths(new _003C_003Ez__ReadOnlySingleElementList<string>(h.Path));
			})
		}));
	}

	private void InlineMenu(Border anchor, IEnumerable<(string Glyph, string Text, string? Keys, Action Act)> items)
	{
		CloseMenu();
		int num = _shown.IndexOf(anchor);
		if (num >= 0)
		{
			Select(num);
		}
		PanelMenu.Show(anchor, items, () =>
		{
			Dispatcher.BeginInvoke((Action)(() =>
			{
				if (Flyout.Open == this && IsOpen && IsActive && (object)_previewing == null)
				{
					_search.Focus();
				}
			}), DispatcherPriority.Input);
		});
	}

	private static void CloseMenu()
	{
		PanelMenu.Close();
	}

	private void RunCommand(QuickCommands.Command c, TextBlock tag)
	{
		if (c.Confirm)
		{
			object tag2 = tag.Tag;
			if (!(tag2 is bool) || !(bool)tag2)
			{
				tag.Tag = true;
				tag.Text = "Press again to " + c.Name.ToLowerInvariant();
				tag.Res(TextBlock.ForegroundProperty, "Accent");
				return;
			}
		}
		Dismiss(instant: true);
		c.Run();
	}

	private static string? TodoDetail(TodoParsed p)
	{
		CultureInfo currentCulture = CultureInfo.CurrentCulture;
		List<string> list = new List<string>();
		DateTime? due = p.Due;
		if (due.HasValue)
		{
			DateTime valueOrDefault = due.GetValueOrDefault();
			string text;
			if (valueOrDefault.Date == DateTime.Today)
			{
				text = "Today";
			}
			else
			{
				text = ((valueOrDefault.Date == DateTime.Today.AddDays(1.0)) ? "Tomorrow" : valueOrDefault.ToString("ddd d MMM", currentCulture));
			}
			list.Add(p.HasTime ? (text + " " + valueOrDefault.ToString("t", currentCulture)) : text);
		}
		if (p.Important)
		{
			list.Add("important");
		}
		if (p.Repeat != null)
		{
			list.Add("repeats");
		}
		if (list.Count != 0)
		{
			return string.Join(" · ", list);
		}
		return null;
	}

	private Border ResultRow(string glyph, Func<Task<ImageSource?>>? image, string title, string? detail, string hint, Action<TextBlock> act, Action<Border>? menu = null)
	{
		FrameworkElement frameworkElement;
		if (image == null)
		{
			TextBlock textBlock = Ui.Icon(glyph, 15.0, "TextDim");
			textBlock.Width = 24.0;
			textBlock.TextAlignment = TextAlignment.Center;
			textBlock.VerticalAlignment = VerticalAlignment.Center;
			frameworkElement = textBlock;
		}
		else
		{
			Image img = new Image
			{
				Width = 24.0,
				Height = 24.0,
				Opacity = 0.0,
				VerticalAlignment = VerticalAlignment.Center
			};
			RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
			img.Loaded += async (object _, RoutedEventArgs _) =>
			{
				if (img.Source == null)
				{
					try
					{
						Image image2 = img;
						image2.Source = await image();
					}
					catch (Exception)
					{
					}
					Motion.Fade(img, 1.0, 180.0);
				}
			};
			frameworkElement = img;
		}
		frameworkElement.IsHitTestVisible = false;
		TextBlock textBlock2 = Ui.Label(title);
		textBlock2.TextTrimming = TextTrimming.CharacterEllipsis;
		textBlock2.MaxWidth = 330.0;
		textBlock2.Margin = new Thickness(11.0, 0.0, 10.0, 0.0);
		textBlock2.VerticalAlignment = VerticalAlignment.Center;
		DockPanel dockPanel = new DockPanel
		{
			LastChildFill = true,
			IsHitTestVisible = false
		};
		DockPanel.SetDock(textBlock2, System.Windows.Controls.Dock.Left);
		dockPanel.Children.Add(textBlock2);
		TextBlock textBlock3 = Ui.Label(detail ?? "", 11.5, "TextFaint");
		textBlock3.TextTrimming = TextTrimming.CharacterEllipsis;
		textBlock3.VerticalAlignment = VerticalAlignment.Center;
		dockPanel.Children.Add(textBlock3);
		TextBlock tag = Ui.Label(hint, 11.0, "TextFaint");
		tag.Margin = new Thickness(8.0, 0.0, 6.0, 0.0);
		tag.VerticalAlignment = VerticalAlignment.Center;
		tag.IsHitTestVisible = false;
		Grid grid = new Grid
		{
			Margin = new Thickness(9.0, 0.0, 5.0, 0.0)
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
		grid.Children.Add(frameworkElement);
		Grid.SetColumn(dockPanel, 1);
		grid.Children.Add(dockPanel);
		Grid.SetColumn(tag, 2);
		grid.Children.Add(tag);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			IsHitTestVisible = false
		};
		Grid grid2 = new Grid();
		grid2.Children.Add(border);
		grid2.Children.Add(grid);
		Border row = new Border
		{
			Width = 572.0,
			Height = 40.0,
			Margin = new Thickness(2.0, 1.0, 2.0, 1.0),
			CornerRadius = new CornerRadius(10.0),
			Child = grid2,
			Background = Brushes.Transparent
		};
		Access.Name(row, () => title);
		row.Press(() =>
		{
			act(tag);
		}, 1.0, 0.98, null, (menu == null) ? null : ((Action)(() =>
		{
			menu(row);
		})));
		Ui.Spotlight(row, border);
		_actions[row] = () =>
		{
			act(tag);
		};
		_keys[row] = title;
		row.Tag = tag;
		return row;
	}

	private void BuildHome()
	{
		if (_all.Count == 0)
		{
			_homeKey = null;
			_home.Children.Clear();
			_home.Children.Add(Header("Loading apps…"));
			return;
		}
		Dictionary<string, AppItem> byLaunch = _all.GroupBy((AppItem a) => a.Launch, StringComparer.OrdinalIgnoreCase).ToDictionary((IGrouping<string, AppItem> g) => g.Key, (IGrouping<string, AppItem> g) => g.First(), StringComparer.OrdinalIgnoreCase);
		Dictionary<string, AppItem> byPath = _all.Where((AppItem a) => a.Path != null).GroupBy((AppItem a) => a.Path, StringComparer.OrdinalIgnoreCase).ToDictionary((IGrouping<string, AppItem> g) => g.Key, (IGrouping<string, AppItem> g) => g.First(), StringComparer.OrdinalIgnoreCase);
		Dictionary<string, AppItem> byName = _all.GroupBy((AppItem a) => a.Name, StringComparer.OrdinalIgnoreCase).ToDictionary((IGrouping<string, AppItem> g) => g.Key, (IGrouping<string, AppItem> g) => g.First(), StringComparer.OrdinalIgnoreCase);
		List<AppItem> pinned = Settings.LauncherPins.Select(Find).OfType<AppItem>().Distinct()
			.Take(12)
			.ToList();
		double num = ((pinned.Count == 0) ? 58.0 : (Math.Ceiling((double)pinned.Count / 6.0) * 88.0));
		int num2 = Math.Max(3, (int)((348.0 - num - 6.0) / 42.0));
		List<(AppItem, DateTime)> list = (from u in Settings.Usage
			orderby u.Value.Last descending
			select (App: Find(u.Key), When: u.Value.Last) into x
			where (object)x.App != null && !pinned.Contains(x.App)
			select x).DistinctBy(((AppItem App, DateTime When) x) => x.App.Launch, StringComparer.OrdinalIgnoreCase).Take(num2 * 2).ToList();
		string text = string.Join("|", pinned.Select((AppItem p) => p.Launch)) + "#" + string.Join("|", list.Select(((AppItem App, DateTime When) r) => r.App.Launch + Ago(r.When))) + "#" + num2;
		if (text == _homeKey)
		{
			_shown.Clear();
			_shown.AddRange(_homeItems);
			{
				foreach (Border homeItem in _homeItems)
				{
					homeItem.Background = Brushes.Transparent;
				}
				return;
			}
		}
		_homeKey = text;
		foreach (Panel item in _home.Children.OfType<Panel>().ToList())
		{
			foreach (WrapPanel item2 in item.Children.OfType<WrapPanel>())
			{
				item2.Children.Clear();
			}
		}
		foreach (Border item3 in _homeItems.Where((Border i) => !_tiles.ContainsValue(i)))
		{
			_apps.Remove(item3);
		}
		_home.Children.Clear();
		AddPinned(pinned);
		AddRecent(list);
		_homeItems.Clear();
		_homeItems.AddRange(_shown);
		AppItem? ByProgram(string exe)
		{
			string text2 = AppsIsland.ProgramName(exe);
			if (text2.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
			{
				string text3 = text2;
				text2 = text3.Substring(0, text3.Length - 4);
			}
			return byName.GetValueOrDefault(text2) ?? byName.GetValueOrDefault(Path.GetFileNameWithoutExtension(exe));
		}
		AppItem? Find(string key)
		{
			if (!key.StartsWith("name:", StringComparison.Ordinal))
			{
				if (!byLaunch.TryGetValue(key, out var value))
				{
					if (!byPath.TryGetValue(key, out var value2))
					{
						if (!key.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !Path.IsPathFullyQualified(key))
						{
							return null;
						}
						return ByProgram(key);
					}
					return value2;
				}
				return value;
			}
			return byName.GetValueOrDefault(key.Substring(5));
		}
	}

	private void AddPinned(List<AppItem> apps)
	{
		StackPanel stackPanel = new StackPanel();
		Grid grid = new Grid
		{
			Height = 32.0
		};
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(Header("Pinned"));
		Border element = TextLink("All apps", "\ue76c", leading: false, () =>
		{
			SetView(View.All);
		});
		Grid.SetColumn(element, 1);
		grid.Children.Add(element);
		stackPanel.Children.Add(grid);
		if (apps.Count == 0)
		{
			Border border = new Border
			{
				CornerRadius = new CornerRadius(12.0),
				BorderThickness = new Thickness(1.0),
				Height = 54.0,
				Margin = new Thickness(2.0, 0.0, 2.0, 4.0),
				Child = Ui.Label("Hover any app and tap the pin to keep it here.", 12.0, "TextFaint")
			}.Res(Border.BorderBrushProperty, "IslandEdge");
			((TextBlock)border.Child).HorizontalAlignment = HorizontalAlignment.Center;
			stackPanel.Children.Add(border);
		}
		WrapPanel wrapPanel = new WrapPanel
		{
			Width = 576.0
		};
		foreach (AppItem app in apps)
		{
			Border border2 = TileFor(app);
			border2.Background = Brushes.Transparent;
			wrapPanel.Children.Add(border2);
			_shown.Add(border2);
		}
		stackPanel.Children.Add(wrapPanel);
		_home.Children.Add(stackPanel);
	}

	private void AddRecent(List<(AppItem? App, DateTime When)> apps)
	{
		StackPanel stackPanel = new StackPanel
		{
			Margin = new Thickness(0.0, 6.0, 0.0, 0.0)
		};
		Grid grid = new Grid
		{
			Height = 32.0
		};
		grid.Children.Add(Header("Recent"));
		stackPanel.Children.Add(grid);
		if (apps.Count == 0)
		{
			TextBlock textBlock = Ui.Label("The apps you open show up here.", 12.0, "TextFaint");
			textBlock.Margin = new Thickness(8.0, 4.0, 0.0, 0.0);
			stackPanel.Children.Add(textBlock);
		}
		UniformGrid uniformGrid = new UniformGrid
		{
			Columns = 2
		};
		foreach (var app in apps)
		{
			AppItem item = app.App;
			DateTime item2 = app.When;
			Border border = RecentRow(item, item2);
			uniformGrid.Children.Add(border);
			_shown.Add(border);
		}
		stackPanel.Children.Add(uniformGrid);
		_home.Children.Add(stackPanel);
	}

	private Border RecentRow(AppItem app, DateTime when)
	{
		Image icon = new Image
		{
			Width = 24.0,
			Height = 24.0,
			Opacity = 0.0,
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		};
		RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
		TextBlock textBlock = Ui.Label(app.Name);
		textBlock.Margin = new Thickness(11.0, 0.0, 6.0, 0.0);
		textBlock.IsHitTestVisible = false;
		TextBlock ago = Ui.Label(Ago(when), 11.0, "TextFaint");
		ago.HorizontalAlignment = HorizontalAlignment.Right;
		ago.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		ago.IsHitTestVisible = false;
		Border pin = PinButton(app, out TextBlock pinGlyph);
		pin.HorizontalAlignment = HorizontalAlignment.Right;
		pin.VerticalAlignment = VerticalAlignment.Center;
		Grid grid = new Grid
		{
			MinWidth = 26.0
		};
		grid.Children.Add(ago);
		grid.Children.Add(pin);
		Grid grid2 = new Grid
		{
			Margin = new Thickness(9.0, 0.0, 5.0, 0.0)
		};
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.ColumnDefinitions.Add(new ColumnDefinition());
		grid2.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid2.Children.Add(icon);
		Grid.SetColumn(textBlock, 1);
		grid2.Children.Add(textBlock);
		Grid.SetColumn(grid, 2);
		grid2.Children.Add(grid);
		Border border = new Border
		{
			CornerRadius = new CornerRadius(10.0),
			IsHitTestVisible = false
		};
		Grid grid3 = new Grid();
		grid3.Children.Add(border);
		grid3.Children.Add(grid2);
		Border row = new Border
		{
			Height = 40.0,
			Margin = new Thickness(2.0, 1.0, 2.0, 1.0),
			CornerRadius = new CornerRadius(10.0),
			Child = grid3,
			ToolTip = Ui.Tip(app.Name)
		};
		ToolTipService.SetInitialShowDelay(row, 900);
		row.Press(() =>
		{
			Launch(app);
		}, 1.0, 0.97, null, () =>
		{
			TileMenu(app, row, icon.Source);
		});
		Ui.Spotlight(row, border);
		row.MouseEnter += (object _, MouseEventArgs _) =>
		{
			ShowPin(app, pin, pinGlyph);
			Motion.Fade(pin, 1.0, 140.0);
			Motion.Fade(ago, 0.0, 120.0);
		};
		row.MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Fade(pin, 0.0, 180.0);
			Motion.Fade(ago, 1.0, 200.0);
		};
		row.Loaded += (object _, RoutedEventArgs _) =>
		{
			LoadIcon(icon, app);
		};
		_apps[row] = app;
		return row;
	}

	private static string Ago(DateTime when)
	{
		TimeSpan timeSpan = DateTime.Now - when;
		if (timeSpan.TotalMinutes < 1.0)
		{
			return "Just now";
		}
		if (timeSpan.TotalHours < 1.0)
		{
			return $"{(int)timeSpan.TotalMinutes} min";
		}
		if (when.Date == DateTime.Today)
		{
			return $"{(int)timeSpan.TotalHours} h";
		}
		if (when.Date == DateTime.Today.AddDays(-1.0))
		{
			return "Yesterday";
		}
		if (timeSpan.TotalDays < 7.0)
		{
			return $"{(int)Math.Ceiling(timeSpan.TotalDays)} days";
		}
		return when.ToString("d MMM", CultureInfo.CurrentCulture);
	}

	private static TextBlock Header(string text)
	{
		TextBlock textBlock = Ui.Label(text, 12.0, "TextDim", bold: true);
		textBlock.Margin = new Thickness(6.0, 0.0, 0.0, 0.0);
		return textBlock;
	}

	private static Border TextLink(string text, string glyph, bool leading, Action click)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			IsHitTestVisible = false
		};
		TextBlock element = new TextBlock
		{
			Text = glyph,
			FontFamily = Ui.Icons,
			FontSize = 9.0,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = (leading ? new Thickness(0.0, 1.0, 6.0, 0.0) : new Thickness(6.0, 1.0, 0.0, 0.0))
		}.Gray().Res(TextBlock.ForegroundProperty, "TextDim");
		TextBlock element2 = Ui.Label(text, 12.0, "TextDim");
		if (leading)
		{
			stackPanel.Children.Add(element);
			stackPanel.Children.Add(element2);
		}
		else
		{
			stackPanel.Children.Add(element2);
			stackPanel.Children.Add(element);
		}
		Border border = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(10.0, 5.0, 10.0, 5.0),
			Child = stackPanel,
			VerticalAlignment = VerticalAlignment.Center
		};
		return border.Press(click, 1.03, 0.95, border);
	}

	private static void Reveal(FrameworkElement e)
	{
		Motion.To(Motion.Fx(e).Move, TranslateTransform.YProperty, 0.0, 160.0, Motion.Out, null, 4.0);
		Motion.To(e, UIElement.OpacityProperty, 1.0, 140.0, Motion.Out, null, 0.0);
	}

	private static void Settle(FrameworkElement e)
	{
		TranslateTransform item = Motion.Fx(e).Move;
		item.BeginAnimation(TranslateTransform.YProperty, null);
		item.Y = 0.0;
		e.BeginAnimation(UIElement.OpacityProperty, null);
		e.Opacity = 1.0;
	}

	private static double Frecency(AppItem app)
	{
		double num = 0.0;
		string[] array = new string[2] { app.Launch, app.Path };
		foreach (string text in array)
		{
			if (text != null && Settings.Usage.TryGetValue(text, out AppUsage value))
			{
				double totalDays = (DateTime.Now - value.Last).TotalDays;
				num += (double)value.Count / (1.0 + totalDays / 7.0);
			}
		}
		return num;
	}

	private static bool TryBang(string q, out string site, out string url)
	{
		site = "";
		url = "";
		string trimmed = q.Trim();
		int sp = trimmed.IndexOf(' ');
		if (sp <= 0)
		{
			return false;
		}
		string key = trimmed.Substring(0, sp).ToLowerInvariant();
		string rest = trimmed.Substring(sp + 1).Trim();
		if (rest.Length == 0)
		{
			return false;
		}
		(string Name, string Base)? hit = key switch
		{
			"yt" or "youtube" => ("YouTube", "https://www.youtube.com/results?search_query="),
			"gh" or "github" => ("GitHub", "https://github.com/search?q="),
			"wiki" or "w" => ("Wikipedia", "https://en.wikipedia.org/w/index.php?search="),
			"maps" => ("Google Maps", "https://www.google.com/maps/search/"),
			"so" => ("Stack Overflow", "https://stackoverflow.com/search?q="),
			_ => null
		};
		if (!hit.HasValue)
		{
			return false;
		}
		site = hit.Value.Name;
		url = hit.Value.Base + Uri.EscapeDataString(rest);
		return true;
	}

	private static bool TryUrl(string q, out string url)
	{
		url = "";
		string trimmed = q.Trim();
		if (trimmed.Length < 4 || trimmed.Any(char.IsWhiteSpace))
		{
			return false;
		}
		if (trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
		{
			if (trimmed.Length > 10)
			{
				url = trimmed;
				return true;
			}
			return false;
		}
		int slash = trimmed.IndexOf('/');
		string host = (slash >= 0) ? trimmed.Substring(0, slash) : trimmed;
		int dot = host.LastIndexOf('.');
		if (dot <= 0 || dot >= host.Length - 2 || host.StartsWith('.'))
		{
			return false;
		}
		string tld = host.Substring(dot + 1).ToLowerInvariant();
		bool knownTld = tld is "com" or "org" or "net" or "io" or "dev" or "app" or "ai" or "gg" or "co" or "uk" or "de" or "edu" or "gov" or "me" or "tv" or "xyz" or "rs" or "pl" or "in";
		if (!knownTld)
		{
			return false;
		}
		url = "https://" + trimmed;
		return true;
	}

	private static string Fold(string text)
	{
		string norm = text.Normalize(NormalizationForm.FormD);
		StringBuilder sb = new StringBuilder(norm.Length);
		foreach (char ch in norm)
		{
			UnicodeCategory uc = CharUnicodeInfo.GetUnicodeCategory(ch);
			if (uc == UnicodeCategory.NonSpacingMark)
			{
				continue;
			}
			char c = char.ToLowerInvariant(ch);
			sb.Append(c switch
			{
				'ł' => 'l',
				'ø' => 'o',
				'ß' => 's',
				_ => c
			});
		}
		return sb.ToString();
	}

	private static bool IsWordStart(string orig, string low, int i)
	{
		if (i == 0 || !char.IsLetterOrDigit(low[i - 1]))
		{
			return true;
		}
		if (i < orig.Length && char.IsUpper(orig[i]) && char.IsLower(orig[i - 1]))
		{
			return true;
		}
		return char.IsDigit(low[i]) && !char.IsDigit(low[i - 1]);
	}

	private static int Score(string name, string q)
	{
		string low = Fold(name);
		string query = Fold(q.Trim());
		if (query.Length == 0)
		{
			return 9;
		}
		if (low.StartsWith(query, StringComparison.Ordinal))
		{
			return 0;
		}
		StringBuilder initials = new StringBuilder();
		for (int i = 0; i < low.Length; i++)
		{
			if (char.IsLetterOrDigit(low[i]) && IsWordStart(name, low, i))
			{
				initials.Append(low[i]);
			}
		}
		for (int i = 0; i < low.Length; i++)
		{
			if (IsWordStart(name, low, i) && low.AsSpan(i).StartsWith(query.AsSpan(), StringComparison.Ordinal))
			{
				return 1;
			}
		}
		if (query.Length >= 2 && initials.ToString().StartsWith(query, StringComparison.Ordinal))
		{
			return 2;
		}
		if (low.Contains(query, StringComparison.Ordinal))
		{
			return 3;
		}
		if (query.Length >= 3)
		{
			for (int s = 0; s < low.Length; s++)
			{
				if (low[s] != query[0] || !IsWordStart(name, low, s))
				{
					continue;
				}
				int at = s;
				int gaps = 0;
				bool matched = true;
				for (int qi = 1; qi < query.Length; qi++)
				{
					int next = low.IndexOf(query[qi], at + 1);
					if (next < 0)
					{
						matched = false;
						break;
					}
					gaps += next - (at + 1);
					at = next;
				}
				if (matched && gaps <= query.Length)
				{
					return 4;
				}
			}
		}
		return 9;
	}

	private void Select(int index)
	{
		if (_selected >= 0 && _selected < _shown.Count)
		{
			_shown[_selected].Background = Brushes.Transparent;
			if (_tags.TryGetValue(_shown[_selected], out (TextBlock, string) value))
			{
				value.Item1.Text = value.Item2;
				value.Item1.Res(TextBlock.ForegroundProperty, "TextFaint");
			}
		}
		_selected = index;
		if (index >= 0 && index < _shown.Count)
		{
			_shown[index].Res(Border.BackgroundProperty, "AccentSoft");
			if (_tags.TryGetValue(_shown[index], out (TextBlock, string) value2))
			{
				value2.Item1.Text = "Space preview  ·  Enter open";
				value2.Item1.Res(TextBlock.ForegroundProperty, "TextDim");
			}
			_shown[index].BringIntoView();
		}
	}

	private int Next(Key key)
	{
		if (_selected < 0)
		{
			return 0;
		}
		if ((key == Key.Left || key == Key.Right) ? true : false)
		{
			return Math.Clamp(_selected + ((key == Key.Right) ? 1 : (-1)), 0, _shown.Count - 1);
		}
		Point point = Center(_shown[_selected]);
		int num = ((key == Key.Down) ? 1 : (-1));
		int result = _selected;
		double num2 = double.MaxValue;
		double num3 = double.MaxValue;
		for (int i = 0; i < _shown.Count; i++)
		{
			if (_shown[i].IsVisible)
			{
				Point point2 = Center(_shown[i]);
				double num4 = (point2.Y - point.Y) * (double)num;
				double num5 = Math.Abs(point2.X - point.X);
				if (!(num4 < 8.0) && (num4 < num2 - 8.0 || (Math.Abs(num4 - num2) <= 8.0 && num5 < num3)))
				{
					result = i;
					num2 = num4;
					num3 = num5;
				}
			}
		}
		return result;
		Point Center(Border b)
		{
			return b.TranslatePoint(new Point(b.ActualWidth / 2.0, b.ActualHeight / 2.0), Card);
		}
	}

	private void OnKey(object sender, KeyEventArgs e)
	{
		FileHit previewing = _previewing;
		if ((object)previewing != null)
		{
			switch (e.Key)
			{
			case Key.Space:
				ClosePreview();
				e.Handled = true;
				break;
			case Key.Right:
			case Key.Down:
				StepPreview(1);
				e.Handled = true;
				break;
			case Key.Left:
			case Key.Up:
				StepPreview(-1);
				e.Handled = true;
				break;
			case Key.Return:
				if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
				{
					ShowFile(previewing);
				}
				else
				{
					OpenFile(previewing);
				}
				e.Handled = true;
				break;
			}
			return;
		}
		if (PanelMenu.IsOpen)
		{
			CloseMenu();
		}
		if (e.Key == Key.Tab && _insideChip.Visibility == Visibility.Visible)
		{
			ToggleInside();
			e.Handled = true;
			return;
		}
		if (e.Key == Key.Space && (_moved || _selected > 0) && _selected >= 0 && _selected < _shown.Count && _files.TryGetValue(_shown[_selected], out FileHit value))
		{
			ShowPreview(value);
			e.Handled = true;
			return;
		}
		Key key = e.Key;
		bool flag = (uint)(key - 23) <= 3u;
		if (flag && _shown.Count > 0)
		{
			key = e.Key;
			flag = ((key == Key.Left || key == Key.Right) ? true : false);
			if (!flag || _search.Text.Length <= 0 || _selected >= 0)
			{
				Select(Next(e.Key));
				_moved = true;
				e.Handled = true;
			}
		}
		else if (e.Key == Key.Return && _shown.Count > 0)
		{
			Border key2 = _shown[Math.Max(0, _selected)];
			AppItem value3;
			Action value4;
			if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control) && _files.TryGetValue(key2, out FileHit value2))
			{
				ShowFile(value2);
			}
			else if (_apps.TryGetValue(key2, out value3))
			{
				Launch(value3);
			}
			else if (_actions.TryGetValue(key2, out value4))
			{
				value4();
			}
			e.Handled = true;
		}
		else if (e.Key == Key.Back && _search.Text.Length == 0 && _view == View.All)
		{
			SetView(View.Home);
			e.Handled = true;
		}
	}

	private void Launch(AppItem app)
	{
		WindowTracker.ExpectFocus(app.Path ?? app.Launch);
		Dismiss();
		Settings.RecordLaunch(app.Launch);
		AppCatalog.Launch(app.Launch, Dock?.Display.Handle ?? 0);
	}

	private FrameworkElement BuildFooter()
	{
		Grid grid = new Grid();
		_footerMain.ColumnDefinitions.Add(new ColumnDefinition());
		_footerMain.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0)
		};
		string userName = Environment.UserName;
		Border border = new Border
		{
			Width = 30.0,
			Height = 30.0,
			CornerRadius = new CornerRadius(15.0),
			Child = Ui.Label(userName.Substring(0, 1).ToUpperInvariant(), 13.0, "Text", bold: true)
		}.Res(Border.BackgroundProperty, "Logo");
		((TextBlock)border.Child).HorizontalAlignment = HorizontalAlignment.Center;
		stackPanel.Children.Add(border);
		TextBlock textBlock = Ui.Label(userName);
		textBlock.Margin = new Thickness(10.0, 0.0, 0.0, 0.0);
		stackPanel.Children.Add(textBlock);
		_footerMain.Children.Add(stackPanel);
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal
		};
		stackPanel2.Children.Add(IconButton("\ue771", "Customize", () =>
		{
			Dismiss(instant: true);
			DockWindow dock = Dock;
			dock?.OpenCustomize(dock);
		}));
		stackPanel2.Children.Add(IconButton("\ue713", "Settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:");
		}));
		stackPanel2.Children.Add(IconButton("\ue72e", "Lock", () =>
		{
			Dismiss();
			SystemState.Lock();
		}));
		stackPanel2.Children.Add(IconButton("\ue7e8", "Power", () =>
		{
			SwapFooter(power: true);
		}));
		Grid.SetColumn(stackPanel2, 1);
		_footerMain.Children.Add(stackPanel2);
		grid.Children.Add(_footerMain);
		StackPanel stackPanel3 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			HorizontalAlignment = HorizontalAlignment.Right
		};
		stackPanel3.Children.Add(IconButton("\ue72b", "Back", () =>
		{
			SwapFooter(power: false);
		}));
		stackPanel3.Children.Add(PowerPill("\uf3b1", "Sign out", SystemState.SignOut));
		stackPanel3.Children.Add(PowerPill("\ue708", "Sleep", SystemState.Sleep));
		stackPanel3.Children.Add(PowerPill("\ue777", "Restart", SystemState.Restart));
		stackPanel3.Children.Add(PowerPill("\ue7e8", "Shut down", SystemState.ShutDown));
		_footerPower.Children.Add(stackPanel3);
		_footerPower.Visibility = Visibility.Collapsed;
		grid.Children.Add(_footerPower);
		return grid;
	}

	private void SwapFooter(bool power)
	{
		Grid grid = (power ? _footerPower : _footerMain);
		(power ? _footerMain : _footerPower).Visibility = Visibility.Collapsed;
		grid.Visibility = Visibility.Visible;
		Motion.To(Motion.Fx(grid).Move, TranslateTransform.XProperty, 0.0, 180.0, Motion.Out, null, power ? 16 : (-16));
		Motion.To(grid, UIElement.OpacityProperty, 1.0, 160.0, Motion.Out, null, 0.0);
	}

	private static Border IconButton(string glyph, string tip, Action click)
	{
		Border border = new Border
		{
			Width = 36.0,
			Height = 36.0,
			CornerRadius = new CornerRadius(10.0),
			Margin = new Thickness(2.0, 0.0, 0.0, 0.0),
			Child = Ui.Icon(glyph, 15.0, "TextDim"),
			ToolTip = Ui.Tip(tip)
		};
		return border.Press(click, 1.06, 0.92, border);
	}

	private Border PowerPill(string glyph, string text, Action act)
	{
		StackPanel stackPanel = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			IsHitTestVisible = false
		};
		stackPanel.Children.Add(Ui.Icon(glyph, 13.0, "TextDim"));
		TextBlock textBlock = Ui.Label(text, 12.5);
		textBlock.Margin = new Thickness(7.0, 0.0, 0.0, 0.0);
		stackPanel.Children.Add(textBlock);
		Border border = new Border
		{
			Height = 36.0,
			CornerRadius = new CornerRadius(10.0),
			Padding = new Thickness(12.0, 0.0, 12.0, 0.0),
			Margin = new Thickness(4.0, 0.0, 0.0, 0.0),
			Child = stackPanel,
			BorderThickness = new Thickness(1.0)
		}.Res(Border.BorderBrushProperty, "IslandEdge");
		return border.Press(() =>
		{
			Dismiss(instant: true);
			act();
		}, 1.04, 0.94, border);
	}

	protected override void OnOpening()
	{
		Reset();
		Load();
		Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)(() =>
		{
			if (IsOpen)
			{
				_search.Focus();
				Keyboard.Focus(_search);
			}
		}));
	}
}
