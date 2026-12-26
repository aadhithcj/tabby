using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Tabby.Dock;

public sealed class AppsIsland : Border
{
	private sealed class Row : StackPanel
	{
		protected override Geometry? GetLayoutClip(Size layoutSlotSize)
		{
			return null;
		}
	}

	private readonly DockSettings _s;

	private readonly Metrics _m;

	private readonly StackPanel _panel = new Row
	{
		Orientation = Orientation.Horizontal
	};

	private readonly List<AppEntry> _entries = new List<AppEntry>();

	private static readonly Dictionary<string, string> Names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

	private double? _room;

	private Border? _more;

	private TextBlock? _moreText;

	private List<AppButton> _group = new List<AppButton>();

	private int _dragFrom = -1;

	private int _dragTo;

	private int _min;

	private int _max;

	private int _pins;

	private double _slot;

	private (IReadOnlyList<WindowInfo> Windows, nint Foreground)? _pending;

	private AppButton? _pressed;

	private long _cycledAt;

	private const int RecentShown = 5;

	private static readonly Dictionary<nint, long> Closing = new Dictionary<nint, long>();

	public double Reach { get; }

	public double ReachUp { get; }

	public double FullWidth => (double)_entries.Count * _m.AppButton + Padding.Left + Padding.Right + BorderThickness.Left + BorderThickness.Right;

	public double MinRoom => 5.0 * _m.AppButton + Padding.Left + Padding.Right + BorderThickness.Left + BorderThickness.Right;

	public double? Room
	{
		get
		{
			return _room;
		}
		set
		{
			if (_room != value)
			{
				_room = value;
				ApplyRoom();
			}
		}
	}

	public AppsIsland(DockSettings s, Metrics m, double reach = 0.0, double reachUp = 0.0)
	{
		_s = s;
		_m = m;
		Reach = reach;
		ReachUp = reachUp;
		CornerRadius = new CornerRadius(m.Radius);
		BorderThickness = new Thickness(1.0);
		Padding = new Thickness(3.0, 0.0, 3.0, 0.0);
		Height = m.Island;
		this.Res(Border.BackgroundProperty, "Island").Res(Border.BorderBrushProperty, "IslandEdge");
		Child = _panel;
		Update(Array.Empty<WindowInfo>(), 0);
	}

	public static string KeyOf(WindowInfo w)
	{
		if (w.Path != null && !w.Path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
		{
			return w.Path.ToLowerInvariant();
		}
		return "hwnd:" + (IntPtr)w.Handle;
	}

	internal static string KeyOf(PinnedApp raw)
	{
		PinnedApp pinnedApp = raw;
		if (pinnedApp.Path == null)
		{
			// File Explorer is pinned through AppsFolder, but its windows are
			// ordinary explorer.exe windows. Key both the same so they share
			// the pinned button instead of showing a second icon.
			if (string.Equals(AumidOf(pinnedApp), "Microsoft.Windows.Explorer", StringComparison.OrdinalIgnoreCase))
			{
				return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe").ToLowerInvariant();
			}
			return "pin:" + pinnedApp.Launch.ToLowerInvariant();
		}
		return pinnedApp.Path.ToLowerInvariant();
	}

	private void AdoptMoved(Dictionary<string, List<WindowInfo>> groups)
	{
		List<PinnedApp> list = _s.Pinned.ToList();
		HashSet<string> pinKeys = list.Select(KeyOf).ToHashSet();
		foreach (PinnedApp item in list)
		{
			string key = KeyOf(item);
			object obj;
			if (item.Path == null)
			{
				string[] array = AumidOf(item)?.Split('!');
				if (array != null && array.Length == 2)
				{
					string text = array[0];
					obj = "\\windowsapps\\" + text.ToLowerInvariant() + "\\";
					goto IL_00ca;
				}
			}
			obj = null;
			goto IL_00ca;
			IL_00ca:
			string text2 = (string)obj;
			string text3 = ((item.Path != null) ? Stem(item.Path) : null);
			if (text2 == null && text3 == null)
			{
				continue;
			}
			foreach (string item2 in groups.Keys.Where((string k) => !pinKeys.Contains(k)).ToList())
			{
				string path = groups[item2][0].Path;
				if (path == null)
				{
					continue;
				}
				string text4 = Stem(path);
				if (!(text4 != text3) || (text2 != null && text4.Contains(text2)))
				{
					if (groups.TryGetValue(key, out List<WindowInfo> value))
					{
						value.AddRange(groups[item2]);
					}
					else
					{
						groups[key] = groups[item2];
					}
					groups.Remove(item2);
				}
			}
		}
	}

	internal static string? AumidOf(PinnedApp p)
	{
		string text = p.AppId;
		if (text == null)
		{
			if (!p.Launch.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase) || p.Launch.Length <= 17)
			{
				return null;
			}
			text = p.Launch.Substring(17);
		}
		return text;
	}

	internal static string Stem(string path)
	{
		return Regex.Replace(Regex.Replace(path.ToLowerInvariant(), "\\\\windowsapps\\\\([^_\\\\]+)_[^\\\\]*__([^\\\\]+)\\\\", "\\windowsapps\\$1_$2\\"), "\\\\[^\\\\]*\\d+\\.\\d+[^\\\\]*\\\\", "\\*\\");
	}

	private void ApplyRoom()
	{
		if (_more != null)
		{
			_panel.Children.Remove(_more);
		}
		int count = _entries.Count;
		double? room = _room;
		int num;
		if (room.HasValue)
		{
			double valueOrDefault = room.GetValueOrDefault();
			num = (int)Math.Floor((valueOrDefault - Padding.Left - Padding.Right - BorderThickness.Left - BorderThickness.Right) / _m.AppButton);
		}
		else
		{
			num = int.MaxValue;
		}
		int num2 = num;
		int num3 = ((count <= num2) ? count : Math.Max(1, num2 - 1));
		for (int i = 0; i < count; i++)
		{
			AppButton view = _entries[i].View;
			if (view != null)
			{
				view.Visibility = ((i >= num3) ? Visibility.Collapsed : Visibility.Visible);
			}
		}
		if (num3 < count)
		{
			if (_more == null)
			{
				_more = MoreButton();
			}
			_moreText.Text = "+" + (count - num3);
			_panel.Children.Add(_more);
		}
	}

	private Border MoreButton()
	{
		_moreText = Ui.DockLabel("", Math.Max(10.0, _m.Font), "Text", bold: true, display: true);
		_moreText.HorizontalAlignment = HorizontalAlignment.Center;
		_moreText.VerticalAlignment = VerticalAlignment.Center;
		Border child = new Border
		{
			Width = _m.Icon,
			Height = _m.Icon,
			CornerRadius = new CornerRadius(_m.Icon * 0.3),
			Child = _moreText,
			Margin = new Thickness(0.0, 0.0, 0.0, Math.Max(1.0, Math.Round(_m.Island * 0.09)))
		}.Res(Border.BackgroundProperty, "Row");
		Border more = new Border
		{
			Width = _m.AppButton,
			Background = Brushes.Transparent,
			Child = child
		};
		Access.Name(more, () => "More apps");
		more.ToolTip = Ui.Tip("More apps");
		return more.Press(() =>
		{
			ShowMore(more);
		}, 1.08, 0.9);
	}

	private void ShowMore(FrameworkElement anchor)
	{
		PreviewWindow.Instance.Dismiss();
		List<MenuEntry> list = _entries.Where((AppEntry e) =>
		{
			AppButton view = e.View;
			return view != null && view.Visibility == Visibility.Collapsed && !view.Leaving;
		}).Select((AppEntry e) =>
		{
			int count = e.Windows.Count;
			return new MenuEntry("", count switch
			{
				0 => e.Name, 
				1 => e.Name + " · open", 
				_ => $"{e.Name} · {count} windows", 
			}, () =>
			{
				Click(e);
			}, Danger: false, Check: false, IconCache.Get(e.Path ?? e.Launch, e.FirstWindow));
		}).ToList();
		if (list.Count > 0)
		{
			MenuFlyout.Show(anchor, list, "More apps");
		}
	}

	public void Update(IReadOnlyList<WindowInfo> windows, nint foreground)
	{
		if (_dragFrom >= 0 || _pressed != null)
		{
			_pending = (windows, foreground);
			return;
		}
		if (_more != null)
		{
			_panel.Children.Remove(_more);
		}
		if (Closing.Count > 0)
		{
			long now = Environment.TickCount64;
			foreach (nint item in (from c in Closing
				where now > c.Value || !Win32.IsWindow(c.Key)
				select c.Key).ToList())
			{
				Closing.Remove(item);
			}
			windows = windows.Where((WindowInfo w) => !Closing.ContainsKey(w.Handle)).ToList();
		}
		Dictionary<string, string> byId = _s.Pinned.Where((PinnedApp p) => AumidOf(p) != null).GroupBy((PinnedApp p) => AumidOf(p), StringComparer.OrdinalIgnoreCase).ToDictionary((IGrouping<string, PinnedApp> g) => g.Key, (IGrouping<string, PinnedApp> g) => KeyOf(g.First()), StringComparer.OrdinalIgnoreCase);
		Dictionary<string, List<WindowInfo>> groups = windows.GroupBy(Key).ToDictionary((IGrouping<string, WindowInfo> g) => g.Key, (IGrouping<string, WindowInfo> g) => g.ToList());
		AdoptMoved(groups);
		List<AppEntry> wanted = new List<AppEntry>();
		foreach (PinnedApp item2 in _s.Pinned.ToList())
		{
			string key = KeyOf(item2);
			AppEntry appEntry = _entries.FirstOrDefault((AppEntry e) => e.Key == key) ?? new AppEntry
			{
				Key = key
			};
			appEntry.Name = item2.Name;
			appEntry.Path = item2.Path;
			appEntry.Launch = item2.Launch;
			appEntry.Pinned = true;
			appEntry.Windows = (groups.Remove(key, out var value) ? value : new List<WindowInfo>());
			string text = appEntry.Windows.FirstOrDefault((WindowInfo w) => w.Path != null)?.Path;
			if (text != null)
			{
				PinnedApp pinnedApp = _s.Pinned.FirstOrDefault((PinnedApp p) => KeyOf(p) == key);
				if ((object)pinnedApp != null && PinRepair.IsBroken(pinnedApp, Catalog()))
				{
					PinnedApp pinnedApp2 = PinRepair.Find(pinnedApp, null, text);
					if ((object)pinnedApp2 != null && PinRepair.Replace(_s, pinnedApp, pinnedApp2))
					{
						appEntry.Launch = pinnedApp2.Launch;
						Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(DockWindow.PinChangedAll));
					}
				}
			}
			if (!wanted.Contains(appEntry))
			{
				wanted.Add(appEntry);
			}
		}
		foreach (AppEntry item3 in _entries.Where((AppEntry e) => !wanted.Contains(e) && groups.ContainsKey(e.Key)))
		{
			item3.Pinned = false;
			item3.Windows = groups[item3.Key];
			groups.Remove(item3.Key);
			wanted.Add(item3);
		}
		foreach (var (key2, list2) in groups.OrderBy((KeyValuePair<string, List<WindowInfo>> g) => windows.ToList().FindIndex((WindowInfo w) => Key(w) == g.Key)))
		{
			WindowInfo windowInfo = list2[0];
			wanted.Add(new AppEntry
			{
				Key = key2,
				Path = windowInfo.Path,
				Launch = windowInfo.Path,
				Name = NameOf(windowInfo),
				Windows = list2
			});
		}
		foreach (AppEntry item4 in _entries.Where((AppEntry e) => !wanted.Contains(e)).ToList())
		{
			AppButton view = item4.View;
			if (view != null)
			{
				view.AnimateOut(() =>
				{
					_panel.Children.Remove(view);
				});
			}
		}
		_entries.Clear();
		_entries.AddRange(wanted);
		int num = 0;
		foreach (AppEntry entry in _entries)
		{
			bool flag = entry.View == null;
			AppEntry appEntry2 = entry;
			if (appEntry2.View == null)
			{
				AppButton appButton = (appEntry2.View = new AppButton(entry, _m, this));
			}
			AppButton view2 = entry.View;
			int num2 = _panel.Children.IndexOf(view2);
			for (; num < _panel.Children.Count && _panel.Children[num] is AppButton { Leaving: not false }; num++)
			{
			}
			if (num2 != num)
			{
				if (num2 >= 0)
				{
					_panel.Children.RemoveAt(num2);
				}
				_panel.Children.Insert(Math.Min(num, _panel.Children.Count), view2);
			}
			num++;
			view2.Refresh(entry.Windows.Any((WindowInfo w) => w.Handle == foreground || Win32.IsForeground(w.Handle)));
			if (flag && IsLoaded)
			{
				view2.AnimateIn();
			}
		}
		ApplyRoom();
		string Key(WindowInfo w)
		{
			if (w.AppId == null || !byId.TryGetValue(w.AppId, out var value2))
			{
				return KeyOf(w);
			}
			return value2;
		}
	}

	private static string NameOf(WindowInfo w)
	{
		if (w.Path == null || w.Path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
		{
			return w.Title;
		}
		return ProgramName(w.Path);
	}

	public static string ProgramName(string exe)
	{
		if (Names.TryGetValue(exe, out string value))
		{
			return value;
		}
		string text = "";
		try
		{
			text = FileVersionInfo.GetVersionInfo(exe).FileDescription?.Trim() ?? "";
		}
		catch (Exception)
		{
		}
		if (text.Length == 0)
		{
			text = Path.GetFileNameWithoutExtension(exe);
		}
		return Names[exe] = text;
	}

	internal void PressStarted(AppButton b)
	{
		_pressed = b;
	}

	internal void PressEnded(AppButton b)
	{
		if (_pressed != b)
		{
			return;
		}
		_pressed = null;
		if (_dragFrom < 0)
		{
			(IReadOnlyList<WindowInfo>, nint)? pending = _pending;
			if (pending.HasValue)
			{
				(IReadOnlyList<WindowInfo>, nint) valueOrDefault = pending.GetValueOrDefault();
				IReadOnlyList<WindowInfo> item = valueOrDefault.Item1;
				nint item2 = valueOrDefault.Item2;
				_pending = null;
				Update(item, item2);
			}
		}
	}

	internal void BeginDrag(AppButton b)
	{
		_group = (from v in _panel.Children.OfType<AppButton>()
			where !v.Leaving && v.Visibility == Visibility.Visible
			select v).ToList();
		_dragFrom = (_dragTo = _group.IndexOf(b));
		_pins = Enumerable.Count(_group, (AppButton v) => v.Entry.Pinned);
		if (!b.Entry.Pinned)
		{
			if (b.Entry.Path != null)
			{
				int max = _group.Count - 1;
				_min = 0;
				_max = max;
			}
			else
			{
				int max = _pins;
				int max2 = _group.Count - 1;
				_min = max;
				_max = max2;
			}
		}
		else
		{
			int max2 = Math.Max(0, _pins - 1);
			_min = 0;
			_max = max2;
		}
		_slot = Math.Max(1.0, b.ActualWidth);
	}

	private double ShiftOf(int i, int target)
	{
		if (i <= _dragFrom || i > target)
		{
			if (i >= _dragFrom || i < target)
			{
				return 0.0;
			}
			return _slot;
		}
		return 0.0 - _slot;
	}

	internal void DragTo(AppButton b, double dx)
	{
		if (_dragFrom < 0)
		{
			return;
		}
		double num = _slot * 0.35;
		dx = Math.Clamp(dx, (double)(_min - _dragFrom) * _slot - num, (double)(_max - _dragFrom) * _slot + num);
		TranslateTransform item = Motion.Fx(b).Move;
		item.BeginAnimation(TranslateTransform.XProperty, null);
		item.X = dx;
		int num2 = Math.Clamp(_dragFrom + (int)Math.Round(dx / _slot), _min, _max);
		if (num2 == _dragTo)
		{
			return;
		}
		_dragTo = num2;
		for (int i = 0; i < _group.Count; i++)
		{
			if (i != _dragFrom)
			{
				Motion.To(Motion.Fx(_group[i]).Move, TranslateTransform.XProperty, ShiftOf(i, num2), 420.0, Motion.Spring);
			}
		}
	}

	internal void DropDragged(AppButton b)
	{
		if (_dragFrom < 0)
		{
			return;
		}
		int dragFrom = _dragFrom;
		int dragTo = _dragTo;
		TranslateTransform item = Motion.Fx(b).Move;
		double num = item.X;
		if (dragFrom != dragTo)
		{
			for (int i = 0; i < _group.Count; i++)
			{
				if (i != dragFrom)
				{
					TranslateTransform item2 = Motion.Fx(_group[i]).Move;
					Motion.To(from: item2.X - ShiftOf(i, dragTo), target: item2, property: TranslateTransform.XProperty, to: 0.0, ms: 360.0, ease: Motion.Spring);
				}
			}
			_panel.Children.Remove(b);
			_panel.Children.Insert(_panel.Children.IndexOf(_group[dragTo]) + ((dragFrom < dragTo) ? 1 : 0), b);
			num -= (double)(dragTo - dragFrom) * _slot;
			AppEntry entry = b.Entry;
			int num2;
			if (!entry.Pinned)
			{
				num2 = ((dragTo < _pins) ? 1 : 0);
				if (num2 != 0)
				{
					entry.Pinned = true;
					_s.Pinned.Add(new PinnedApp(entry.Name, entry.Launch ?? entry.Path, entry.Path));
				}
			}
			else
			{
				num2 = 0;
			}
			SaveOrder(entry.Pinned);
			if (num2 != 0)
			{
				b.Refresh(entry.Windows.Any((WindowInfo w) => w.Handle == Win32.ForegroundRoot() || Win32.IsForeground(w.Handle)));
				b.Hop();
			}
		}
		Motion.To(item, TranslateTransform.XProperty, 0.0, 560.0, Motion.Spring, null, num);
		_dragFrom = -1;
		_group = new List<AppButton>();
		(IReadOnlyList<WindowInfo>, nint)? pending = _pending;
		if (pending.HasValue)
		{
			(IReadOnlyList<WindowInfo>, nint) valueOrDefault = pending.GetValueOrDefault();
			IReadOnlyList<WindowInfo> item3 = valueOrDefault.Item1;
			nint item4 = valueOrDefault.Item2;
			_pending = null;
			Update(item3, item4);
		}
	}

	private void SaveOrder(bool pins)
	{
		List<AppEntry> order = (from v in _panel.Children.OfType<AppButton>()
			where !v.Leaving
			select v.Entry).ToList();
		_entries.Sort((AppEntry a, AppEntry b) => order.IndexOf(a).CompareTo(order.IndexOf(b)));
		if (!pins)
		{
			return;
		}
		List<PinnedApp> saved = (from e in order
			where e.Pinned
			select _s.Pinned.FirstOrDefault((PinnedApp p) => KeyOf(p) == e.Key)).OfType<PinnedApp>().ToList();
		saved.AddRange(_s.Pinned.Where((PinnedApp p) => !saved.Contains(p)));
		_s.Pinned = saved;
		_s.Save();
	}

	public void Click(AppEntry entry)
	{
		if (entry.Windows.Count == 0)
		{
			Launch(entry);
			return;
		}
		nint here = DockWindow.Of(this)?.Display.Handle ?? 0;
		WindowInfo windowInfo = entry.Windows.FirstOrDefault((WindowInfo windowInfo2) => Win32.IsInFront(windowInfo2.Handle));
		if ((object)windowInfo == null)
		{
			WindowInfo w = entry.Windows.FirstOrDefault(Here) ?? entry.Windows[0];
			Note(entry, Here(w) ? "activate (this screen)" : "activate (another screen)");
			Activate(w);
			return;
		}
		if (entry.Windows.Count == 1)
		{
			Note(entry, Here(windowInfo) ? "minimize" : "minimize (another screen)");
			Win32.ShowWindowAsync(windowInfo.Handle, 6);
			return;
		}
		List<WindowInfo> list = entry.Windows.OrderBy((WindowInfo w2) => (!Here(w2)) ? 1 : 0).ThenBy((Func<WindowInfo, long>)((WindowInfo windowInfo2) => windowInfo2.Handle)).ToList();
		Note(entry, "next window");
		Activate(list[(list.IndexOf(windowInfo) + 1) % list.Count]);
		bool Here(WindowInfo windowInfo2)
		{
			if (here != 0)
			{
				return Win32.MonitorFromWindow(windowInfo2.Handle, 2u) == here;
			}
			return true;
		}
	}

	public void MinimizeAll(AppEntry entry)
	{
		if (entry.Windows.Count == 0)
		{
			return;
		}
		Note(entry, "double-tap minimize all");
		foreach (WindowInfo w in entry.Windows)
		{
			if (Win32.IsWindow(w.Handle))
			{
				Win32.ShowWindowAsync(w.Handle, 6);
			}
		}
	}

	public void Cycle(AppEntry entry, int by)
	{
		if (entry.Windows.Count == 0)
		{
			return;
		}
		long tickCount = Environment.TickCount64;
		if (tickCount - _cycledAt >= 130)
		{
			_cycledAt = tickCount;
			List<WindowInfo> list = PreviewWindow.Ordered(entry.Name, entry.Windows);
			int num = list.FindIndex((WindowInfo w) => Win32.IsInFront(w.Handle));
			if (num < 0 || list.Count != 1)
			{
				WindowInfo windowInfo = list[(num >= 0) ? ((num + by + list.Count) % list.Count) : ((by <= 0) ? (list.Count - 1) : 0)];
				Note(entry, (by > 0) ? "wheel: next window" : "wheel: window before");
				Activate(windowInfo);
				PreviewWindow.Instance.Mark(windowInfo.Handle);
			}
		}
	}

	private void Note(AppEntry entry, string what)
	{
		ScreensLog.Note(DockWindow.Of(this), $"click {entry.Name} ({entry.Windows.Count} windows): {what}");
	}

	public static void Activate(WindowInfo w)
	{
		Attention.Clear(w.Handle);
		Win32.Activation value = Win32.Activate(w.Handle);
		ScreensLog.Note(null, $"activate '{Short(w.Title)}' ({Win32.ClassName(w.Handle)}): {value}");
		DispatcherTimer check = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(250L)
		};
		check.Tick += (object? _, EventArgs _) =>
		{
			check.Stop();
			nint handle = w.Handle;
			if (Win32.IsWindow(handle) && !Win32.IsIconic(handle))
			{
				if (!Win32.IsForeground(handle))
				{
					ScreensLog.Note(null, "  not in front after 250 ms (in front: " + Win32.ClassName(Win32.GetForegroundWindow()) + "): once more");
					Win32.Activate(handle);
				}
				else
				{
					nint? num = Win32.CoveredBy(handle);
					if (num.HasValue)
					{
						nint valueOrDefault = num.GetValueOrDefault();
						ScreensLog.Note(null, $"  in front but behind {Win32.ClassName(valueOrDefault)} '{Short(Win32.Title(valueOrDefault))}': raised");
						Win32.Raise(handle);
					}
				}
			}
		};
		check.Start();
	}

	private static string Short(string s)
	{
		if (s.Length <= 40)
		{
			return s;
		}
		return s.Substring(0, 40) + "…";
	}

	private void MoveHere(AppEntry entry)
	{
		DockWindow dock = DockWindow.Of(this);
		if (dock == null)
		{
			return;
		}
		WindowInfo w = entry.Windows.FirstOrDefault((WindowInfo x) => Win32.MonitorFromWindow(x.Handle, 2u) != dock.Display.Handle);
		if ((object)w == null)
		{
			return;
		}
		Win32.Rect from = Win32.DisplayOf(Win32.MonitorFromWindow(w.Handle, 2u)).Work;
		Win32.Rect to = dock.Display.Work;
		Win32.Rect primary = Win32.PrimaryMonitor().Work;
		nint h = w.Handle;
		Task.Run(() =>
		{
			Win32.WindowPlacement placement = new Win32.WindowPlacement
			{
				Length = Marshal.SizeOf<Win32.WindowPlacement>()
			};
			if (Win32.GetWindowPlacement(h, ref placement))
			{
				Win32.Rect normalPosition = placement.NormalPosition;
				int num = Math.Min(normalPosition.Width, to.Width);
				int num2 = Math.Min(normalPosition.Height, to.Height);
				int num3 = to.Left + Math.Clamp(normalPosition.Left + primary.Left - from.Left, 0, Math.Max(0, to.Width - num));
				int num4 = to.Top + Math.Clamp(normalPosition.Top + primary.Top - from.Top, 0, Math.Max(0, to.Height - num2));
				placement.NormalPosition = new Win32.Rect
				{
					Left = num3 - primary.Left,
					Top = num4 - primary.Top,
					Right = num3 - primary.Left + num,
					Bottom = num4 - primary.Top + num2
				};
				if (placement.ShowCmd == 2)
				{
					placement.ShowCmd = 1;
				}
				Win32.SetWindowPlacement(h, ref placement);
			}
		}).ContinueWith((Task _) => Dispatcher.BeginInvoke((Action)(() =>
		{
			Activate(w);
		})));
	}

	private static IReadOnlyList<AppItem>? Catalog()
	{
		Task<IReadOnlyList<AppItem>> async = AppCatalog.GetAsync();
		if (async == null || !async.IsCompletedSuccessfully)
		{
			return null;
		}
		return async.Result;
	}

	public void Launch(AppEntry entry)
	{
		string text = entry.Launch ?? entry.Path;
		if (text == null)
		{
			return;
		}
		if (entry.Pinned)
		{
			PinnedApp pinnedApp = _s.Pinned.FirstOrDefault((PinnedApp p) => KeyOf(p) == entry.Key);
			if ((object)pinnedApp != null && PinRepair.IsBroken(pinnedApp, Catalog()))
			{
				PinnedApp pinnedApp2 = PinRepair.Find(pinnedApp, Catalog());
				if ((object)pinnedApp2 != null && PinRepair.Replace(_s, pinnedApp, pinnedApp2))
				{
					text = pinnedApp2.Launch;
					Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(DockWindow.PinChangedAll));
				}
				else
				{
					AppButton view = entry.View;
					if (view != null)
					{
						MenuFlyout.Show(view, new _003C_003Ez__ReadOnlySingleElementList<MenuEntry>(new MenuEntry("\ue77a", "Unpin from dock", () =>
						{
							SetPinned(entry, pin: false);
						})), entry.Name + " can't be found");
						return;
					}
				}
			}
		}
		entry.View?.Hop();
		WindowTracker.ExpectFocus(entry.Path ?? text);
		_s.RecordLaunch(text);
		AppCatalog.Launch(text, DockWindow.Of(this)?.Display.Handle ?? 0);
	}

	public void ShowMenu(AppEntry entry, FrameworkElement anchor, ImageSource? icon)
	{
		List<MenuEntry> list = new List<MenuEntry>();
		bool flag = entry.Launch != null || entry.Path != null;
		if (flag)
		{
			AddFiles(entry, list, () =>
			{
				ShowMenu(entry, anchor, icon);
			});
		}
		if (entry.Pinned)
		{
			list.Add(new MenuEntry("\ue77a", "Unpin from dock", () =>
			{
				SetPinned(entry, pin: false);
			}));
		}
		else if (entry.Path != null)
		{
			list.Add(new MenuEntry("\ue718", "Pin to dock", () =>
			{
				SetPinned(entry, pin: true);
			}));
		}
		if (DockWindow.All.Count > 1)
		{
			DockWindow dock = DockWindow.Of(this);
			if (dock != null && entry.Windows.Any((WindowInfo w) => Win32.MonitorFromWindow(w.Handle, 2u) != dock.Display.Handle))
			{
				list.Add(new MenuEntry("\ue7f4", "Move to this screen", () =>
				{
					MoveHere(entry);
				}));
			}
		}
		if (entry.Windows.Count > 0)
		{
			list.Add(null);
			list.Add(new MenuEntry("\ue71a", "End task", () =>
			{
				EndTask(entry);
			}, Danger: true));
			list.Add(new MenuEntry("\ue8bb", (entry.Windows.Count > 1) ? $"Close all {entry.Windows.Count} windows" : "Close window", () =>
			{
				Close(entry.Windows);
			}, Danger: true));
		}
		if (list.Count > 0 && (object)list[0] == null)
		{
			list.RemoveAt(0);
		}
		FrameworkElement anchor2 = anchor;
		string name = entry.Name;
		ImageSource? icon2 = icon;
		Action headerAct = (flag ? ((Action)(() =>
		{
			Launch(entry);
		})) : null);
		MenuFlyout.Show(anchor2, list, name, icon2, null, headerAct);
	}

	private void AddFiles(AppEntry entry, List<MenuEntry?> items, Action reopen)
	{
		List<string> pinned = PinnedFiles(entry).Where(Exists).ToList();
		List<string> source = new List<string>();
		try
		{
			source = JumpLists.Read(JumpIds(entry), 5 + pinned.Count).Recent;
		}
		catch (Exception ex)
		{
			App.Log(ex);
		}
		source = source.Where((string r) => !pinned.Contains(r, StringComparer.OrdinalIgnoreCase)).Take(5).ToList();
		if (pinned.Count > 0)
		{
			items.Add(MenuEntry.Header("Pinned"));
			foreach (string file in pinned)
			{
				items.Add(FileRow(entry, file, "\ue77a", "Unpin from this list", () =>
				{
					UnpinFile(entry, file);
					reopen();
				}));
			}
		}
		if (source.Count > 0)
		{
			items.Add(MenuEntry.Header("Recent", _s.RecentFilesOpen, () =>
			{
				_s.RecentFilesOpen = !_s.RecentFilesOpen;
				_s.Save();
			}));
			foreach (string file2 in source)
			{
				items.Add(FileRow(entry, file2, "\ue718", "Pin to this list", () =>
				{
					PinFiles(entry, new _003C_003Ez__ReadOnlySingleElementList<string>(file2));
					reopen();
				}));
			}
		}
		items.Add(new MenuEntry("\ue8e5", "Pin a file…", () =>
		{
			PickFiles(entry, reopen);
		}));
		items.Add(null);
	}

	private MenuEntry FileRow(AppEntry entry, string file, string sideGlyph, string sideTip, Action side)
	{
		string text = Path.GetFileName(file.TrimEnd('\\'));
		if (text.Length == 0)
		{
			text = file;
		}
		return new MenuEntry(Directory.Exists(file) ? "\ue8b7" : "\ue8a5", text, () =>
		{
			OpenFile(entry, file);
		}, Danger: false, Check: false, IconCache.Get(file), sideGlyph, side, sideTip, file);
	}

	private static bool Exists(string path)
	{
		if (!File.Exists(path))
		{
			return Directory.Exists(path);
		}
		return true;
	}

	private List<string> PinnedFiles(AppEntry entry)
	{
		if (!_s.AppFiles.TryGetValue(entry.Key, out List<string> value))
		{
			return new List<string>();
		}
		return value;
	}

	public void OpenFiles(AppEntry entry, IEnumerable<string> files)
	{
		bool hopped = false;
		foreach (string file in files)
		{
			if (!Exists(file))
			{
				continue;
			}
			OpenFile(entry, file, hop: !hopped);
			hopped = true;
		}
	}

	public int PinFiles(AppEntry entry, IEnumerable<string> files)
	{
		if (!_s.AppFiles.TryGetValue(entry.Key, out List<string> value))
		{
			value = (_s.AppFiles[entry.Key] = new List<string>());
		}
		int num = 0;
		foreach (string file in files)
		{
			if (Exists(file) && !value.Contains(file, StringComparer.OrdinalIgnoreCase))
			{
				value.Add(file);
				num++;
			}
		}
		if (value.Count == 0)
		{
			_s.AppFiles.Remove(entry.Key);
		}
		if (num > 0)
		{
			_s.Save();
		}
		return num;
	}

	private void UnpinFile(AppEntry entry, string file)
	{
		if (_s.AppFiles.TryGetValue(entry.Key, out List<string> value))
		{
			value.RemoveAll((string f) => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));
			if (value.Count == 0)
			{
				_s.AppFiles.Remove(entry.Key);
			}
			_s.Save();
		}
	}

	private void PickFiles(AppEntry entry, Action reopen)
	{
		OpenFileDialog openFileDialog = new OpenFileDialog
		{
			Title = "Pin files to " + entry.Name,
			Multiselect = true,
			InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Personal)
		};
		if (openFileDialog.ShowDialog() == true && PinFiles(entry, openFileDialog.FileNames) > 0)
		{
			reopen();
		}
	}

	private void OpenFile(AppEntry entry, string file, bool hop = true)
	{
		if (!Exists(file))
		{
			return;
		}
		if (hop)
		{
			entry.View?.Hop();
		}
		string exe = entry.Path;
		if (exe == null || !File.Exists(exe) || Directory.Exists(file) || Path.GetFileName(exe).Equals("explorer.exe", StringComparison.OrdinalIgnoreCase))
		{
			SystemState.Open(file);
			return;
		}
		Task.Run(() =>
		{
			try
			{
				Process.Start(new ProcessStartInfo(exe, "\"" + file + "\"")
				{
					UseShellExecute = true,
					WorkingDirectory = (Path.GetDirectoryName(file) ?? "")
				});
			}
			catch (Exception)
			{
				SystemState.Open(file);
			}
		});
	}

	private IEnumerable<string> JumpIds(AppEntry entry)
	{
		List<string> list = new List<string>();
		if (_s.AppIds.TryGetValue(entry.Key, out string value))
		{
			list.Add(value);
		}
		foreach (WindowInfo window in entry.Windows)
		{
			list.Add(window.AppId);
		}
		list.Add(_s.Pinned.FirstOrDefault((PinnedApp p) => KeyOf(p) == entry.Key)?.AppId);
		string? launch = entry.Launch;
		if (launch != null && launch.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase))
		{
			list.Add(entry.Launch.Substring("shell:AppsFolder\\".Length));
		}
		list.AddRange(CatalogIds(entry.Path));
		string text = entry.Windows.Select((WindowInfo w) => w.AppId).FirstOrDefault((string id) => !string.IsNullOrWhiteSpace(id));
		if (text != null && value != text)
		{
			_s.AppIds[entry.Key] = text;
			_s.Save();
		}
		return JumpLists.IdsFor(entry.Path, list);
	}

	internal static IEnumerable<string> CatalogIds(string? exe)
	{
		if (exe == null)
		{
			return Array.Empty<string>();
		}
		Task<IReadOnlyList<AppItem>> async = AppCatalog.GetAsync();
		if (!async.IsCompletedSuccessfully)
		{
			return Array.Empty<string>();
		}
		return from a in async.Result
			where string.Equals(a.Path, exe, StringComparison.OrdinalIgnoreCase) && a.Launch.StartsWith("shell:AppsFolder\\", StringComparison.OrdinalIgnoreCase)
			select a.Launch.Substring("shell:AppsFolder\\".Length);
	}

	public static void Close(IEnumerable<WindowInfo> windows)
	{
		long value = Environment.TickCount64 + 2500;
		foreach (WindowInfo item in windows.ToList())
		{
			if (Win32.PostMessage(item.Handle, 16, 0, 0))
			{
				Closing[item.Handle] = value;
			}
		}
		Hide();
	}

	private static void Hide()
	{
		DockWindow.PinChangedAll();
		DispatcherTimer check = new DispatcherTimer
		{
			Interval = TimeSpan.FromMilliseconds(2600L)
		};
		check.Tick += (object? _, EventArgs _) =>
		{
			check.Stop();
			DockWindow.PinChangedAll();
		};
		check.Start();
	}

	private static void EndTask(AppEntry entry)
	{
		HashSet<uint> hashSet = new HashSet<uint>();
		List<nint> list = new List<nint>();
		foreach (WindowInfo window in entry.Windows)
		{
			Win32.GetWindowThreadProcessId(window.Handle, out var pid);
			string? path = window.Path;
			if (path != null && path.EndsWith("ApplicationFrameHost.exe", StringComparison.OrdinalIgnoreCase))
			{
				uint host = pid;
				uint inner = 0u;
				Win32.EnumChildWindows(window.Handle, (nint child, nint _) =>
				{
					Win32.GetWindowThreadProcessId(child, out var pid2);
					if (pid2 != host)
					{
						inner = pid2;
						return false;
					}
					return true;
				}, 0);
				if (inner == 0)
				{
					continue;
				}
				pid = inner;
			}
			if (pid != 0 && pid != Environment.ProcessId)
			{
				hashSet.Add(pid);
				list.Add(window.Handle);
			}
		}
		foreach (uint item in hashSet)
		{
			try
			{
				using Process process = Process.GetProcessById((int)item);
				process.Kill();
			}
			catch (Exception)
			{
			}
		}
		long value = Environment.TickCount64 + 2500;
		foreach (nint item2 in list)
		{
			Closing[item2] = value;
		}
		Hide();
	}

	public void SetPinned(AppEntry entry, bool pin)
	{
		if (pin)
		{
			_s.Pinned.Add(new PinnedApp(entry.Name, entry.Path ?? entry.Launch, entry.Path));
		}
		else
		{
			_s.Pinned.RemoveAll((PinnedApp p) => KeyOf(p) == entry.Key);
		}
		_s.Save();
		DockWindow.PinChangedAll();
	}

	public static void Pin(AppItem app)
	{
		DockSettings dockSettings = DockWindow.Current?.Settings;
		if (dockSettings != null && !dockSettings.Pinned.Any((PinnedApp p) => p.Launch == app.Launch || (p.Path != null && p.Path == app.Path)))
		{
			dockSettings.Pinned.Add(new PinnedApp(app.Name, app.Launch, app.Path));
			dockSettings.Save();
			DockWindow.PinChangedAll();
		}
	}
}
