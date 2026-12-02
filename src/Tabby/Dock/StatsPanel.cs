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

	private readonly TextBlock _ramVal;

	private readonly Border _ramBar;

	private readonly TextBlock _netVal;

	private readonly StackPanel _procs = new StackPanel();

	private readonly DispatcherTimer _tick = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(1L)
	};

	private bool _busy;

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
		root.Children.Add(MetricCard("Memory", out _ramVal, out _ramBar, "#5AA9FF"));
		Grid netGrid = new Grid
		{
			Margin = new Thickness(10.0, 8.0, 10.0, 8.0)
		};
		netGrid.ColumnDefinitions.Add(new ColumnDefinition
		{
			Width = GridLength.Auto
		});
		netGrid.ColumnDefinitions.Add(new ColumnDefinition());
		netGrid.Children.Add(Ui.Label("Network", 12.5, "TextDim", bold: true));
		_netVal = Ui.Label("↓ 0 B/s  ↑ 0 B/s", 12.5, "Text");
		_netVal.HorizontalAlignment = HorizontalAlignment.Right;
		Grid.SetColumn(_netVal, 1);
		netGrid.Children.Add(_netVal);
		root.Children.Add(PanelParts.Card(netGrid));
		TextBlock procHeader = Ui.Label("TOP PROCESSES", 11.0, "TextFaint", bold: true);
		procHeader.Margin = new Thickness(4.0, 10.0, 0.0, 6.0);
		root.Children.Add(procHeader);
		root.Children.Add(new ScrollViewer
		{
			Content = _procs,
			MaxHeight = 230.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto
		});
		root.Children.Add(PanelParts.Link("Open Task Manager", () =>
		{
			Dismiss();
			SystemState.Open("taskmgr.exe");
		}));
		Card.Child = root;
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
		Refresh();
	}

	private static Border MetricCard(string title, out TextBlock value, out Border fill, string hex)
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
			var (s, procs) = await Task.Run(() => (SystemStats.Read(), SystemStats.TopProcesses(6)));
			if (!IsOpen)
			{
				return;
			}
			string up = (s.Uptime.TotalDays >= 1.0)
				? $"{(int)s.Uptime.TotalDays}d {s.Uptime.Hours}h {s.Uptime.Minutes}m"
				: $"{(int)s.Uptime.TotalHours}h {s.Uptime.Minutes}m";
			_status.Text = $"Up {up} · {Environment.ProcessorCount} threads";
			_cpuVal.Text = $"{s.CpuPercent:0}%";
			_ramVal.Text = $"{s.RamUsedGb:0.0} / {s.RamTotalGb:0.0} GB ({s.RamPercent:0}%)";
			_netVal.Text = $"↓ {SystemStats.FormatRate(s.DownBytesPerSec)}  ↑ {SystemStats.FormatRate(s.UpBytesPerSec)}";
			UpdateBar(_cpuBar, s.CpuPercent);
			UpdateBar(_ramBar, s.RamPercent);
			RenderProcs(procs);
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
