using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class StatsPanel : Flyout
{
	private readonly Border _badge;

	private readonly TextBlock _status;

	private readonly TextBlock _cpuVal;

	private readonly Border _cpuBar;

	private readonly TextBlock _gpuVal;

	private readonly TextBlock _gpuSub;

	private readonly Border _gpuBar;

	private readonly TextBlock _ramVal;

	private readonly Border _ramBar;

	private readonly TextBlock _netVal;

	private readonly TextBlock _diskTitle;

	private readonly TextBlock _diskVal;

	private readonly FrameworkElement _batSep;

	private readonly Grid _batRow;

	private readonly TextBlock _batVal;

	private readonly TextBlock _procHeader;

	private readonly ScrollViewer _procScroll;

	private readonly StackPanel _procs = new StackPanel();

	private readonly DispatcherTimer _tick = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(1L)
	};

	private bool _busy;

	private bool _showingProcs;

	public StatsPanel()
		: base(356.0)
	{
		Card.Padding = new Thickness(14.0, 14.0, 14.0, 10.0);
		StackPanel root = new StackPanel();
		Grid header;
		(header, _badge, _status) = PanelParts.Header("\ue9d9", "Performance");
		PanelParts.PaintBadge(_badge, on: true);
		root.Children.Add(header);
		root.Children.Add(MetricCard("CPU", out _cpuVal, out _cpuBar, "#4ADE80"));
		root.Children.Add(MetricCard("GPU", out _gpuVal, out _gpuBar, "#8B7CFF", out _gpuSub));
		root.Children.Add(MetricCard("Memory", out _ramVal, out _ramBar, "#5AA9FF"));

		StackPanel detailsStack = new StackPanel
		{
			Margin = new Thickness(10.0, 6.0, 10.0, 6.0)
		};
		detailsStack.Children.Add(DetailRow("Network", out _netVal, "↓ 0 B/s  ↑ 0 B/s"));
		detailsStack.Children.Add(DetailDivider());
		Grid diskRow = DetailRow("Disk", out _diskVal, "—");
		_diskTitle = (TextBlock)diskRow.Children[0];
		detailsStack.Children.Add(diskRow);
		_batSep = DetailDivider();
		_batRow = DetailRow("Battery", out _batVal, "—");
		detailsStack.Children.Add(_batSep);
		detailsStack.Children.Add(_batRow);
		root.Children.Add(PanelParts.Card(detailsStack));

		_procHeader = Ui.Label("TOP PROCESSES", 11.0, "TextFaint", bold: true);
		_procHeader.Margin = new Thickness(4.0, 10.0, 0.0, 6.0);
		root.Children.Add(_procHeader);
		_procScroll = Ui.SmoothScroll(new ScrollViewer
		{
			Content = _procs,
			MaxHeight = 200.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		});
		root.Children.Add(_procScroll);
		root.Children.Add(PanelParts.Link("Open Task Manager", () =>
		{
			Dismiss();
			SystemState.Open("taskmgr.exe");
		}));
		Card.Child = root;
		SyncProcessesVisibility(refit: false);
		_tick.Tick += (_, _) =>
		{
			Refresh();
		};
		Shown += () =>
		{
			_tick.Start();
		};
		Dismissed += () =>
		{
			_tick.Stop();
		};
	}

	protected override void OnOpening()
	{
		SyncProcessesVisibility(refit: false);
		Refresh();
	}

	private void SyncProcessesVisibility(bool refit)
	{
		bool want = DockWindow.Current?.Settings.StatsShowProcesses ?? false;
		if (_showingProcs == want && _procHeader.Visibility == (want ? Visibility.Visible : Visibility.Collapsed))
		{
			return;
		}
		_showingProcs = want;
		Visibility vis = want ? Visibility.Visible : Visibility.Collapsed;
		_procHeader.Visibility = vis;
		_procScroll.Visibility = vis;
		if (!want)
		{
			_procs.Children.Clear();
		}
		if (refit)
		{
			Refit();
		}
	}

	private static Grid DetailRow(string label, out TextBlock value, string initial)
	{
		Grid g = new Grid
		{
			Margin = new Thickness(0.0, 3.0, 0.0, 3.0)
		};
		g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
		g.ColumnDefinitions.Add(new ColumnDefinition());
		g.Children.Add(Ui.Label(label, 12.0, "TextDim", bold: true));
		value = Ui.Label(initial, 12.0, "Text");
		value.HorizontalAlignment = HorizontalAlignment.Right;
		value.TextTrimming = TextTrimming.CharacterEllipsis;
		value.Margin = new Thickness(8.0, 0.0, 0.0, 0.0);
		Grid.SetColumn(value, 1);
		g.Children.Add(value);
		return g;
	}

	private static Border DetailDivider()
	{
		return new Border
		{
			Height = 1.0,
			Margin = new Thickness(0.0, 3.0, 0.0, 3.0)
		}.Res(Border.BackgroundProperty, "Divider");
	}

	private static Border MetricCard(string title, out TextBlock value, out Border fill, string hex)
	{
		return MetricCard(title, out value, out fill, hex, out _);
	}

	private static Border MetricCard(string title, out TextBlock value, out Border fill, string hex, out TextBlock subLabel)
	{
		StackPanel stack = new StackPanel
		{
			Margin = new Thickness(10.0, 8.0, 10.0, 8.0)
		};
		Grid top = new Grid();
		top.ColumnDefinitions.Add(new ColumnDefinition());
		top.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		top.Children.Add(Ui.Label(title, 12.5, "TextDim", bold: true));
		value = Ui.Label("", 12.5, "Text", bold: true);
		Grid.SetColumn(value, 1);
		top.Children.Add(value);
		stack.Children.Add(top);
		Border track = new Border
		{
			Height = 6.0,
			CornerRadius = new CornerRadius(3.0),
			Margin = new Thickness(0.0, 7.0, 0.0, 2.0),
			ClipToBounds = true
		}.Res(Border.BackgroundProperty, "Divider");
		fill = new Border
		{
			Height = 6.0,
			CornerRadius = new CornerRadius(3.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			Width = 0.0,
			Background = new SolidColorBrush(ThemeManager.Hex(hex))
		};
		track.Child = fill;
		stack.Children.Add(track);
		subLabel = Ui.Label("", 11.0, "TextFaint");
		subLabel.Margin = new Thickness(0.0, 4.0, 0.0, 0.0);
		subLabel.TextTrimming = TextTrimming.CharacterEllipsis;
		subLabel.Visibility = Visibility.Collapsed;
		stack.Children.Add(subLabel);
		return PanelParts.Card(stack);
	}

	private async void Refresh()
	{
		if (_busy)
		{
			return;
		}
		_busy = true;
		try
		{
			bool showProcs = DockWindow.Current?.Settings.StatsShowProcesses ?? false;
			SyncProcessesVisibility(refit: IsOpen);
			var (s, procs) = await Task.Run(() => (
				SystemStats.Read(),
				showProcs ? SystemStats.TopProcesses(6) : new List<SystemStats.ProcInfo>()));
			if (!IsOpen)
			{
				return;
			}
			string up = (s.Uptime.TotalDays >= 1.0)
				? $"{(int)s.Uptime.TotalDays}d {s.Uptime.Hours}h {s.Uptime.Minutes}m"
				: $"{(int)s.Uptime.TotalHours}h {s.Uptime.Minutes}m";
			_status.Text = $"Up {up} · {Environment.ProcessorCount} threads";
			string cpuTempText = s.CpuTempC.HasValue ? $"{s.CpuTempC.Value:0}°C" : "—°C";
			_cpuVal.Text = $"{s.CpuPercent:0}%  ·  {cpuTempText}";
			UpdateBar(_cpuBar, s.CpuPercent);

			if (s.Gpu != null)
			{
				string gpuLoad = s.Gpu.LoadPercent.HasValue ? $"{s.Gpu.LoadPercent.Value:0}%" : "—";
				string gpuTemp = s.Gpu.TempC.HasValue ? $"{s.Gpu.TempC.Value:0}°C" : "—";
				string gpuFan = s.Gpu.FanPercent.HasValue ? $"{s.Gpu.FanPercent.Value:0}%" : "—";
				_gpuVal.Text = $"{gpuLoad}  ·  {gpuTemp}  ·  Fan {gpuFan}";
				string vram = (s.Gpu.VramUsedGb.HasValue && s.Gpu.VramTotalGb.HasValue)
					? $" · VRAM {s.Gpu.VramUsedGb.Value:0.1} / {s.Gpu.VramTotalGb.Value:0.0} GB"
					: "";
				_gpuSub.Text = s.Gpu.Name + vram;
				_gpuSub.Visibility = Visibility.Visible;
				UpdateBar(_gpuBar, s.Gpu.LoadPercent ?? 0.0);
			}
			else
			{
				_gpuVal.Text = "—  ·  —  ·  Fan —";
				_gpuSub.Text = "No GPU telemetry";
				_gpuSub.Visibility = Visibility.Visible;
				UpdateBar(_gpuBar, 0.0);
			}

			_ramVal.Text = $"{s.RamUsedGb:0.0} / {s.RamTotalGb:0.0} GB ({s.RamPercent:0}%)";
			UpdateBar(_ramBar, s.RamPercent);
			_netVal.Text = $"↓ {SystemStats.FormatRate(s.DownBytesPerSec)}  ↑ {SystemStats.FormatRate(s.UpBytesPerSec)}";

			if (s.Disk != null)
			{
				_diskTitle.Text = $"Disk ({s.Disk.Drive})";
				_diskVal.Text = $"{s.Disk.UsedGb:0} / {s.Disk.TotalGb:0} GB ({s.Disk.UsedPercent:0}%)";
			}
			else
			{
				_diskTitle.Text = "Disk";
				_diskVal.Text = "—";
			}

			if (s.HasBattery)
			{
				_batSep.Visibility = Visibility.Visible;
				_batRow.Visibility = Visibility.Visible;
				_batVal.Text = s.BatteryCharging
					? $"{s.BatteryPercent}% · Charging"
					: (s.BatterySecondsLeft > 0
						? $"{s.BatteryPercent}% · {SystemStats.FormatDuration(s.BatterySecondsLeft)} left"
						: $"{s.BatteryPercent}% · — remaining");
			}
			else
			{
				_batSep.Visibility = Visibility.Collapsed;
				_batRow.Visibility = Visibility.Collapsed;
			}

			if (showProcs)
			{
				RenderProcs(procs);
			}
		}
		finally
		{
			_busy = false;
		}
	}

	private static void UpdateBar(Border fill, double percent)
	{
		double total = 300.0;
		double target = Math.Clamp(percent / 100.0, 0.0, 1.0) * total;
		Motion.To(fill, FrameworkElement.WidthProperty, target, 260.0, Motion.Out);
		string hex = ((percent >= 85.0) ? "#FF6B6B" : ((percent >= 65.0) ? "#FACC15" : "#4ADE80"));
		if (fill.Background is SolidColorBrush scb && !scb.IsFrozen)
		{
			Motion.Color(scb, ThemeManager.Hex(hex), 240.0);
		}
	}

	private void RenderProcs(List<SystemStats.ProcInfo> procs)
	{
		_procs.Children.Clear();
		foreach (SystemStats.ProcInfo p in procs)
		{
			Grid rowGrid = new Grid
			{
				Margin = new Thickness(8.0, 5.0, 6.0, 5.0)
			};
			rowGrid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = new GridLength(24.0)
			});
			rowGrid.ColumnDefinitions.Add(new ColumnDefinition());
			rowGrid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			rowGrid.ColumnDefinitions.Add(new ColumnDefinition
			{
				Width = GridLength.Auto
			});
			Image icon = new Image
			{
				Width = 18.0,
				Height = 18.0,
				VerticalAlignment = VerticalAlignment.Center
			};
			RenderOptions.SetBitmapScalingMode(icon, BitmapScalingMode.HighQuality);
			LoadProcIcon(icon, p.Path);
			rowGrid.Children.Add(icon);
			TextBlock name = Ui.Label(p.Name, 12.5, "Text");
			name.TextTrimming = TextTrimming.CharacterEllipsis;
			name.VerticalAlignment = VerticalAlignment.Center;
			name.Margin = new Thickness(6.0, 0.0, 8.0, 0.0);
			Grid.SetColumn(name, 1);
			rowGrid.Children.Add(name);
			TextBlock metrics = Ui.Label($"{p.CpuPercent:0}% · {p.MemoryMb:0} MB", 11.5, "TextDim");
			metrics.VerticalAlignment = VerticalAlignment.Center;
			metrics.Margin = new Thickness(0.0, 0.0, 6.0, 0.0);
			Grid.SetColumn(metrics, 2);
			rowGrid.Children.Add(metrics);
			Border kill = new Border
			{
				Width = 24.0,
				Height = 24.0,
				CornerRadius = new CornerRadius(12.0),
				Child = Ui.Icon("\ue711", 9.5, "TextFaint"),
				ToolTip = Ui.Tip("End task")
			};
			int pid = p.Pid;
			kill.Press(() =>
			{
				try
				{
					using Process proc = Process.GetProcessById(pid);
					proc.Kill();
				}
				catch (Exception)
				{
				}
				Refresh();
			}, 1.08, 0.9, kill);
			Grid.SetColumn(kill, 3);
			rowGrid.Children.Add(kill);
			Border card = new Border
			{
				CornerRadius = new CornerRadius(10.0),
				Margin = new Thickness(0.0, 1.0, 0.0, 1.0),
				Child = rowGrid
			}.Res(Border.BackgroundProperty, "Field");
			_procs.Children.Add(card);
		}
	}

	private static async void LoadProcIcon(Image target, string? path)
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
