using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Tabby.Dock;

public sealed class FocusIsland : IslandButton, IDisposable
{
	private readonly Path _arc;

	private readonly TextBlock _time;

	private readonly TextBlock _label;

	private readonly TextBlock _glyph;

	private readonly double _ring;

	private readonly double _stroke;

	public FocusIsland(Metrics m)
		: base(m)
	{
		IslandButton.FillWash(Wash, m);
		_ring = Math.Round(m.Island - 16.0);
		_stroke = Ui.Stroke(2.4);
		Grid ring = new Grid
		{
			Width = _ring,
			Height = _ring,
			VerticalAlignment = VerticalAlignment.Center
		};
		ring.Children.Add(new Ellipse
		{
			StrokeThickness = _stroke,
			Stroke = new SolidColorBrush(Color.FromArgb(34, byte.MaxValue, byte.MaxValue, byte.MaxValue))
		});
		_arc = new Path
		{
			StrokeThickness = _stroke,
			StrokeStartLineCap = PenLineCap.Round,
			StrokeEndLineCap = PenLineCap.Round
		};
		ring.Children.Add(_arc);
		_glyph = Ui.Icon("\ue916", Math.Round(_ring * 0.42), "TextDim");
		ring.Children.Add(_glyph);
		bool compacting = DockWindow.Compacting;
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(Math.Round(m.Island * (compacting ? 0.14 : 0.2)), 0.0, 0.0, 1.0),
			Width = Math.Round(m.Island * (compacting ? 1.0 : 1.55))
		};
		_time = Ui.DockLabel("", m.Font + 1.0, "Text", bold: true, display: true);
		Typography.SetNumeralAlignment(_time, FontNumeralAlignment.Tabular);
		_label = Ui.DockLabel("", m.Font - 3.0, "TextDim");
		_label.Margin = new Thickness(0.0, -1.0, 0.0, 0.0);
		stackPanel.Children.Add(_time);
		if (!compacting)
		{
			stackPanel.Children.Add(_label);
		}
		double num = Math.Round(m.Island * (compacting ? 0.14 : 0.2));
		StackPanel stackPanel2 = new StackPanel
		{
			Orientation = Orientation.Horizontal,
			Margin = new Thickness(num, 0.0, num + 4.0, 0.0),
			IsHitTestVisible = false,
			VerticalAlignment = VerticalAlignment.Center
		};
		stackPanel2.Children.Add(ring);
		stackPanel2.Children.Add(stackPanel);
		Body.Children.Add(stackPanel2);
		Motion.Fx(ring);
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(ring, 1.08, 460.0, Motion.Bouncy);
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(ring, 1.0, 460.0, Motion.Spring);
		};
		ToolTipService.SetInitialShowDelay(this, 700);
		FocusTimer.Changed += Update;
		FocusTimer.Tick += Update;
		Update();
	}

	private void Update()
	{
		bool active = FocusTimer.Active;
		bool flag = FocusTimer.Phase == "break";
		_time.Text = FocusTimer.Format(FocusTimer.Left);
		TextBlock label = _label;
		string text;
		if (active)
		{
			if (FocusTimer.Paused)
			{
				text = "Paused";
			}
			else if (flag)
			{
				text = "Break";
			}
			else
			{
				text = ((FocusTimer.Task.Length > 0) ? FocusTimer.Task : "Focus");
			}
		}
		else
		{
			text = "Focus";
		}
		label.Text = text;
		Color color = (flag ? ThemeManager.Hex("#4ADE80") : Ui.AccentColor);
		_arc.Stroke = new SolidColorBrush(color);
		_arc.Data = (active ? Ui.Arc(_ring, _stroke, Math.Max(0.004, FocusTimer.Progress)) : null);
		TextBlock glyph = _glyph;
		string text2;
		if (active)
		{
			text2 = (FocusTimer.Paused ? "\ue769" : "");
		}
		else
		{
			text2 = "\ue916";
		}
		glyph.Text = text2;
		FocusIsland focusIsland = this;
		string title;
		if (active)
		{
			title = (flag ? "Break" : "Focusing");
		}
		else
		{
			title = "Focus timer";
		}
		focusIsland.ToolTip = Ui.Tip(title, (!active) ? $"{FocusTimer.Minutes} minutes · {FocusTimer.DoneToday} done today" : (FocusTimer.Format(FocusTimer.Left) + " left"), "Click for the timer · right-click to start or pause");
	}

	protected override void OnClick()
	{
		Flyout.Toggle("focus", this, () => new FocusPanel());
	}

	protected override void OnRightClick()
	{
		List<MenuEntry> list = new List<MenuEntry>();
		if (!FocusTimer.Active)
		{
			list.Add(new MenuEntry("\ue768", $"Start {FocusTimer.Minutes} minutes", () =>
			{
				FocusTimer.Start();
			}));
		}
		else
		{
			list.Add(FocusTimer.Paused ? new MenuEntry("\ue768", "Resume", FocusTimer.Resume) : new MenuEntry("\ue769", "Pause", FocusTimer.Pause));
			if (FocusTimer.Phase == "break")
			{
				list.Add(new MenuEntry("\ue893", "Skip the break", () =>
				{
					FocusTimer.Start();
				}));
			}
			list.Add(new MenuEntry("\ue71a", "Stop", FocusTimer.Stop));
		}
		DockWindow.AddCustomize(list, this);
		MenuFlyout.Show(this, list, "Focus timer");
	}

	public void Dispose()
	{
		FocusTimer.Changed -= Update;
		FocusTimer.Tick -= Update;
	}
}
