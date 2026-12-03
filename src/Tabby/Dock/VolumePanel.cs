using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class VolumePanel : Flyout
{
	private sealed class SessionRow
	{
		public required string Key { get; init; }

		public required Border Root { get; init; }

		public required Slider Slider { get; init; }

		public required TextBlock Percent { get; init; }

		public required TextBlock MuteGlyph { get; init; }

		public required Border MuteBtn { get; init; }

		public bool Muted { get; set; }

		public bool Updating { get; set; }

		public bool Dragging { get; set; }
	}

	private readonly Slider _slider;

	private readonly TextBlock _percent;

	private readonly TextBlock _device;

	private readonly TextBlock _muteGlyph;

	private readonly Border _mute;

	private readonly StackPanel _apps = new StackPanel();

	private readonly Border _appsToggle;

	private TextBlock _appsCount = null!;

	private TextBlock _appsChevron = null!;

	private readonly ScrollViewer _appsScroll;

	private readonly Border _appsClip;

	private bool _mixerOpen;

	private bool _mixerAnimating;

	private bool _refitQueued;

	private readonly Dictionary<string, SessionRow> _rows = new Dictionary<string, SessionRow>(StringComparer.OrdinalIgnoreCase);

	private readonly DispatcherTimer _sessionPoll = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(1L)
	};

	private IDisposable? _listen;

	private bool _updating;

	private bool _muted;

	private bool _readingSessions;

	public VolumePanel()
		: base(336.0)
	{
		Card.Padding = new Thickness(16.0, 14.0, 16.0, 10.0);
		StackPanel stackPanel = new StackPanel();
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
					Width = new GridLength(44.0)
				}
			}
		};
		_muteGlyph = Ui.Icon("\ue767", 16.0);
		_mute = new Border
		{
			Width = 40.0,
			Height = 40.0,
			CornerRadius = new CornerRadius(12.0),
			Child = _muteGlyph,
			BorderThickness = new Thickness(1.0),
			ToolTip = "Mute"
		}.Res(Border.BorderBrushProperty, "IslandEdge");
		_mute.Press(() =>
		{
			Audio.SetMute(!_muted);
		}, 1.06, 0.9, _mute);
		grid.Children.Add(_mute);
		_slider = Ui.Slider(0.0, 100.0, 50.0, (double v) =>
		{
			if (!_updating)
			{
				Audio.SetVolume((int)Math.Round(v));
			}
			_percent.Text = Math.Round(v) + "%";
		});
		AutomationProperties.SetName(_slider, "Volume");
		_slider.Margin = new Thickness(14.0, 0.0, 10.0, 0.0);
		Grid.SetColumn(_slider, 1);
		grid.Children.Add(_slider);
		_percent = Ui.Label("", 13.0, "Text", bold: true, display: true);
		_percent.HorizontalAlignment = HorizontalAlignment.Right;
		Grid.SetColumn(_percent, 2);
		grid.Children.Add(_percent);
		stackPanel.Children.Add(grid);
		_device = Ui.Label("", 12.0, "TextFaint");
		_device.Margin = new Thickness(2.0, 10.0, 0.0, 4.0);
		stackPanel.Children.Add(_device);
		_appsToggle = BuildMixerToggle();
		stackPanel.Children.Add(_appsToggle);
		_appsScroll = new ScrollViewer
		{
			Content = _apps,
			MaxHeight = 250.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		};
		_appsClip = new Border
		{
			Child = _appsScroll,
			ClipToBounds = true,
			Visibility = Visibility.Collapsed
		};
		stackPanel.Children.Add(_appsClip);
		_appsClip.SizeChanged += (_, _) => QueueRefitMixer();
		Border border = Ui.Divider();
		border.Margin = new Thickness(0.0, 6.0, 0.0, 4.0);
		stackPanel.Children.Add(border);
		stackPanel.Children.Add(Ui.Row("\ue713", "Sound settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:sound");
		}));
		Card.Child = stackPanel;
		Card.MouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			if (!IsMouseOverAppSlider(e.OriginalSource as DependencyObject))
			{
				_slider.Value = Math.Clamp(_slider.Value + (double)(Math.Sign(e.Delta) * 2), 0.0, 100.0);
			}
		};
		_sessionPoll.Tick += (_, _) =>
		{
			RefreshSessions();
		};
		Shown += () =>
		{
			_listen = Audio.Listen(() =>
			{
				Dispatcher.BeginInvoke(new Action(Read));
			});
			_sessionPoll.Start();
		};
		Dismissed += () =>
		{
			_listen?.Dispose();
			_listen = null;
			_sessionPoll.Stop();
		};
	}

	private static bool IsMouseOverAppSlider(DependencyObject? d)
	{
		while (d != null)
		{
			if (d is Slider slider && slider.Tag as string == "app")
			{
				return true;
			}
			d = VisualTreeHelper.GetParent(d);
		}
		return false;
	}

	private Border BuildMixerToggle()
	{
		TextBlock icon = Ui.Icon("\ue767", 13.0, "TextDim");
		icon.VerticalAlignment = VerticalAlignment.Center;
		TextBlock label = Ui.Label("APP MIXER", 11.0, "TextFaint", bold: true);
		label.VerticalAlignment = VerticalAlignment.Center;
		label.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		_appsCount = Ui.Label("", 11.0, "TextFaint");
		_appsCount.VerticalAlignment = VerticalAlignment.Center;
		_appsCount.HorizontalAlignment = HorizontalAlignment.Right;
		_appsCount.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
		_appsChevron = Ui.Icon("\ue70d", 10.0, "TextDim");
		_appsChevron.VerticalAlignment = VerticalAlignment.Center;
		Grid grid = new Grid();
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.ColumnDefinitions.Add(new ColumnDefinition());
		grid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		grid.Children.Add(icon);
		Grid.SetColumn(label, 1);
		grid.Children.Add(label);
		Grid.SetColumn(_appsCount, 2);
		grid.Children.Add(_appsCount);
		Grid.SetColumn(_appsChevron, 3);
		grid.Children.Add(_appsChevron);
		Border toggle = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(6.0, 5.0, 6.0, 5.0),
			Margin = new Thickness(-4.0, 6.0, -4.0, 0.0),
			Child = grid,
			ToolTip = "Per-app volume",
			Visibility = Visibility.Collapsed
		};
		toggle.Press(() =>
		{
			SetMixer(!_mixerOpen);
		}, 1.0, 0.98, toggle);
		return toggle;
	}

	private void SetMixer(bool open)
	{
		_mixerOpen = open;
		_appsChevron.Text = (open ? "\ue70e" : "\ue70d");
		bool any = _apps.Children.Count > 0;
		_appsToggle.Visibility = (any ? Visibility.Visible : Visibility.Collapsed);
		_appsCount.Text = (any ? _apps.Children.Count.ToString() : "");
		if (!any)
		{
			_appsClip.Visibility = Visibility.Collapsed;
			return;
		}
		_appsClip.BeginAnimation(FrameworkElement.HeightProperty, null);
		_appsScroll.BeginAnimation(UIElement.OpacityProperty, null);
		TranslateTransform move = Motion.Fx(_appsScroll).Move;
		move.BeginAnimation(TranslateTransform.YProperty, null);
		if (!Motion.On)
		{
			_appsClip.Height = double.NaN;
			_appsClip.Visibility = (open ? Visibility.Visible : Visibility.Collapsed);
			_appsScroll.Opacity = 1.0;
			move.Y = 0.0;
			RefitMixer();
			return;
		}
		if (open)
		{
			_appsClip.Visibility = Visibility.Visible;
			_appsClip.Height = 0.0;
			_appsScroll.Opacity = 1.0;
			move.Y = 0.0;
			RefitMixer();
			_appsScroll.Measure(new Size(300.0, double.PositiveInfinity));
			double target = Math.Ceiling(_appsScroll.DesiredSize.Height);
			if (target <= 0.0)
			{
				_appsClip.Height = double.NaN;
				RefitMixer();
				return;
			}
			_mixerAnimating = true;
			_appsScroll.Opacity = 0.0;
			move.Y = 6.0;
			Motion.To(_appsClip, FrameworkElement.HeightProperty, target, 300.0, Motion.Smooth, () =>
			{
				_mixerAnimating = false;
				_appsClip.BeginAnimation(FrameworkElement.HeightProperty, null);
				_appsClip.Height = double.NaN;
				RefitMixer();
			}, 0.0);
			Motion.To(_appsScroll, UIElement.OpacityProperty, 1.0, 220.0, Motion.Out, null, 0.0);
			Motion.To(move, TranslateTransform.YProperty, 0.0, 260.0, Motion.Out, null, 6.0);
			return;
		}
		double from = _appsClip.ActualHeight;
		if (from <= 0.0)
		{
			_appsClip.Visibility = Visibility.Collapsed;
			_appsClip.Height = double.NaN;
			_appsScroll.Opacity = 1.0;
			move.Y = 0.0;
			RefitMixer();
			return;
		}
		_mixerAnimating = true;
		Motion.To(_appsClip, FrameworkElement.HeightProperty, 0.0, 220.0, Motion.Smooth, () =>
		{
			_mixerAnimating = false;
			_appsClip.Visibility = Visibility.Collapsed;
			_appsClip.BeginAnimation(FrameworkElement.HeightProperty, null);
			_appsClip.Height = double.NaN;
			_appsScroll.Opacity = 1.0;
			move.Y = 0.0;
			RefitMixer();
		}, from);
		Motion.To(_appsScroll, UIElement.OpacityProperty, 0.0, 150.0, Motion.Out, null, 1.0);
		Motion.To(move, TranslateTransform.YProperty, 4.0, 180.0, Motion.Out, null, 0.0);
	}

	private void QueueRefitMixer()
	{
		if (_refitQueued)
		{
			return;
		}
		_refitQueued = true;
		Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)(() =>
		{
			_refitQueued = false;
			RefitMixer();
		}));
	}

	private void RefitMixer()
	{
		Refit();
	}

	protected override void OnOpening()
	{
		Read();
		RefreshSessions();
	}

	private void Read()
	{
		(int Volume, bool Muted, string Device) tuple = Audio.Read();
		int item = tuple.Volume;
		bool item2 = tuple.Muted;
		string item3 = tuple.Device;
		_updating = true;
		_slider.Value = item;
		_updating = false;
		_muted = item2;
		_percent.Text = item + "%";
		_device.Text = item3;
		_muteGlyph.Text = (item2 ? "\ue74f" : "\ue767");
		if (item2)
		{
			_mute.Res(Border.BackgroundProperty, "AccentSoft");
		}
		else
		{
			_mute.Background = Brushes.Transparent;
		}
	}

	private async void RefreshSessions()
	{
		if (_readingSessions)
		{
			return;
		}
		_readingSessions = true;
		try
		{
			List<Audio.AppSession> sessions = await Task.Run(Audio.ReadSessions);
			if (!IsOpen)
			{
				return;
			}
			bool any = sessions.Count > 0;
			_appsToggle.Visibility = (any ? Visibility.Visible : Visibility.Collapsed);
			_appsCount.Text = (any ? sessions.Count.ToString() : "");
			if (!_mixerAnimating)
			{
				_appsClip.Visibility = ((any && _mixerOpen) ? Visibility.Visible : Visibility.Collapsed);
			}
			HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			List<UIElement> ordered = new List<UIElement>(sessions.Count);
			foreach (Audio.AppSession s in sessions)
			{
				seen.Add(s.Key);
				if (!_rows.TryGetValue(s.Key, out SessionRow? row))
				{
					row = BuildSessionRow(s);
					_rows[s.Key] = row;
				}
				if (!row.Dragging)
				{
					row.Updating = true;
					row.Slider.Value = s.Volume;
					row.Updating = false;
					row.Percent.Text = s.Volume + "%";
					row.Muted = s.Muted;
					row.MuteGlyph.Text = (s.Muted ? "\ue74f" : "\ue767");
					if (s.Muted)
					{
						row.MuteBtn.Res(Border.BackgroundProperty, "AccentSoft");
					}
					else
					{
						row.MuteBtn.Background = Brushes.Transparent;
					}
				}
				ordered.Add(row.Root);
			}
			foreach (string dead in new List<string>(_rows.Keys))
			{
				if (!seen.Contains(dead))
				{
					_rows.Remove(dead);
				}
			}
			_apps.Children.Clear();
			foreach (UIElement el in ordered)
			{
				_apps.Children.Add(el);
			}
		}
		finally
		{
			_readingSessions = false;
		}
	}

	private SessionRow BuildSessionRow(Audio.AppSession s)
	{
		SessionRow row = null!;
		Grid top = new Grid
		{
			Margin = new Thickness(0.0, 0.0, 0.0, 2.0)
		};
		top.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = new GridLength(22.0)
		});
		top.ColumnDefinitions.Add(new ColumnDefinition());
		top.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		if (s.IsSystemSounds)
		{
			TextBlock sysIcon = Ui.Icon("\ue7f6", 13.0, "TextDim");
			sysIcon.HorizontalAlignment = HorizontalAlignment.Left;
			top.Children.Add(sysIcon);
		}
		else
		{
			Image icon = new Image
			{
				Width = 16.0,
				Height = 16.0,
				HorizontalAlignment = HorizontalAlignment.Left,
				VerticalAlignment = VerticalAlignment.Center
			};
			RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
			LoadAppIcon(icon, s.ExePath);
			top.Children.Add(icon);
		}
		TextBlock name = Ui.Label(s.Name, 12.0, "Text", bold: true);
		name.TextTrimming = TextTrimming.CharacterEllipsis;
		name.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(name, 1);
		top.Children.Add(name);
		TextBlock pct = Ui.Label(s.Volume + "%", 11.5, "TextDim");
		pct.VerticalAlignment = VerticalAlignment.Center;
		Grid.SetColumn(pct, 2);
		top.Children.Add(pct);

		Grid controls = new Grid();
		controls.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		controls.ColumnDefinitions.Add(new ColumnDefinition());

		TextBlock muteGlyph = Ui.Icon(s.Muted ? "\ue74f" : "\ue767", 12.5, "TextDim");
		Border muteBtn = new Border
		{
			Width = 28.0,
			Height = 28.0,
			CornerRadius = new CornerRadius(8.0),
			Child = muteGlyph,
			BorderThickness = new Thickness(1.0),
			ToolTip = Ui.Tip("Mute " + s.Name)
		}.Res(Border.BorderBrushProperty, "IslandEdge");
		muteBtn.Press(() =>
		{
			bool next = !row.Muted;
			row.Muted = next;
			muteGlyph.Text = (next ? "\ue74f" : "\ue767");
			if (next)
			{
				muteBtn.Res(Border.BackgroundProperty, "AccentSoft");
			}
			else
			{
				muteBtn.Background = Brushes.Transparent;
			}
			Audio.SetSessionMute(s.Key, next);
		}, 1.06, 0.9, muteBtn);
		controls.Children.Add(muteBtn);

		Slider slider = Ui.Slider(0.0, 100.0, s.Volume, (double v) =>
		{
			int val = (int)Math.Round(v);
			pct.Text = val + "%";
			if (!row.Updating)
			{
				Audio.SetSessionVolume(s.Key, val);
			}
		});
		slider.Tag = "app";
		slider.Margin = new Thickness(10.0, 0.0, 2.0, 0.0);
		slider.PreviewMouseLeftButtonDown += (_, _) => { row.Dragging = true; };
		slider.PreviewMouseLeftButtonUp += (_, _) => { row.Dragging = false; };
		slider.LostMouseCapture += (_, _) => { row.Dragging = false; };
		slider.MouseWheel += (_, e) =>
		{
			slider.Value = Math.Clamp(slider.Value + (double)(Math.Sign(e.Delta) * 2), 0.0, 100.0);
			e.Handled = true;
		};
		Grid.SetColumn(slider, 1);
		controls.Children.Add(slider);

		StackPanel stack = new StackPanel
		{
			Margin = new Thickness(10.0, 7.0, 10.0, 7.0),
			Children = { top, controls }
		};
		Border root = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(0.0, 2.0, 0.0, 2.0),
			Child = stack
		}.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");

		row = new SessionRow
		{
			Key = s.Key,
			Root = root,
			Slider = slider,
			Percent = pct,
			MuteGlyph = muteGlyph,
			MuteBtn = muteBtn,
			Muted = s.Muted
		};
		return row;
	}

	private static async void LoadAppIcon(Image target, string? path)
	{
		if (string.IsNullOrEmpty(path))
		{
			return;
		}
		ImageSource? src = await IconCache.Get(path);
		if (src != null)
		{
			target.Source = src;
		}
	}
}
