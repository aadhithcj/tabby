using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class StatsIsland : IslandButton, IDisposable
{
	private readonly Glyph _glyph;

	private readonly TextBlock _cpu;

	private readonly TextBlock _ram;

	private readonly DispatcherTimer _tick = new DispatcherTimer
	{
		Interval = TimeSpan.FromSeconds(2L)
	};

	private bool _busy;

	protected override MenuEntry? SettingsEntry => new MenuEntry("\ue9d9", "Task Manager", () =>
	{
		SystemState.Open("taskmgr.exe");
	});

	public StatsIsland(Metrics m)
		: base(m)
	{
		IslandButton.FillWash(Wash, m);
		double pad = Math.Round(m.Island * 0.24);
		StackPanel row = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(pad, 0.0, pad, 0.0),
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false
		};
		_glyph = Ui.Glyph("\ue9d9", Math.Round(m.Icon * 0.62), "AccentText");
		_glyph.Margin = new Thickness(0.0, 0.0, Math.Round(m.Island * 0.14), 0.0);
		row.Children.Add(_glyph);
		StackPanel stack = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center
		};
		_cpu = Ui.DockLabel("CPU 100%", m.Font - 0.5, "Text", bold: true, display: true);
		_ram = Ui.DockLabel("RAM 100% · GPU 100%", m.Font - 3.0, "TextDim");
		_cpu.HorizontalAlignment = HorizontalAlignment.Left;
		_ram.HorizontalAlignment = HorizontalAlignment.Left;
		System.Windows.Documents.Typography.SetNumeralAlignment(_cpu, FontNumeralAlignment.Tabular);
		System.Windows.Documents.Typography.SetNumeralAlignment(_ram, FontNumeralAlignment.Tabular);
		_cpu.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		_ram.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
		double maxW = _cpu.DesiredSize.Width;
		if (!DockWindow.Compacting)
		{
			maxW = Math.Max(maxW, _ram.DesiredSize.Width);
		}
		stack.Width = Math.Ceiling(maxW) + 1.0;
		_cpu.Text = "CPU 0%";
		_ram.Text = "RAM 0% · GPU —";
		_ram.Margin = new Thickness(0.0, -1.0, 0.0, 0.0);
		stack.Children.Add(_cpu);
		if (!DockWindow.Compacting)
		{
			stack.Children.Add(_ram);
		}
		row.Children.Add(stack);
		Body.Children.Add(row);
		ToolTipService.SetInitialShowDelay(this, 650);
		_tick.Tick += (_, _) =>
		{
			Refresh();
		};
		_tick.Start();
		Refresh();
	}

	protected override void OnClick()
	{
		Flyout.Toggle("stats", this, () => new StatsPanel());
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
			SystemStats.Snapshot s = await Task.Run(SystemStats.Read);
			int cpu = (int)Math.Round(s.CpuPercent);
			int ram = (int)Math.Round(s.RamPercent);
			int? gpu = s.Gpu?.LoadPercent.HasValue == true ? (int)Math.Round(s.Gpu.LoadPercent.Value) : null;
			_cpu.Text = $"CPU {cpu}%";
			_ram.Text = gpu.HasValue ? $"RAM {ram}% · GPU {gpu.Value}%" : $"RAM {ram}% · GPU —";
			int peak = Math.Max(Math.Max(cpu, ram), gpu ?? 0);
			string hex = ((peak >= 85) ? "#FF6B6B" : ((peak >= 65) ? "#FACC15" : "#4ADE80"));
			SolidColorBrush brush = new SolidColorBrush(ThemeManager.Hex(hex));
			brush.Freeze();
			_glyph.Fill = brush;
			string gpuTip = s.Gpu != null
				? $"GPU {(gpu.HasValue ? $"{gpu.Value}%" : "—")} · {(s.Gpu.TempC.HasValue ? $"{s.Gpu.TempC.Value:0}°C" : "—")}"
				: "GPU —";
			string diskTip = s.Disk != null ? $"Disk {s.Disk.Drive} {s.Disk.UsedPercent:0}%" : "Disk —";
			ToolTip = Ui.Tip(
				$"CPU {cpu}% · {gpuTip} · RAM {ram}%",
				$"{s.RamUsedGb:0.0} / {s.RamTotalGb:0.0} GB · {diskTip} · ↓ {SystemStats.FormatRate(s.DownBytesPerSec)}  ↑ {SystemStats.FormatRate(s.UpBytesPerSec)}",
				"Click for live breakdown");
		}
		finally
		{
			_busy = false;
		}
	}

	public void Dispose()
	{
		_tick.Stop();
	}
}
