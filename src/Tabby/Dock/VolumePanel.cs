using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class VolumePanel : Flyout
{
	private readonly Slider _slider;

	private readonly TextBlock _percent;

	private readonly TextBlock _device;

	private readonly TextBlock _muteGlyph;

	private readonly Border _mute;

	private IDisposable? _listen;

	private bool _updating;

	private bool _muted;

	public VolumePanel()
		: base(320.0)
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
		_device.Margin = new Thickness(2.0, 12.0, 0.0, 4.0);
		stackPanel.Children.Add(_device);
		Border border = Ui.Divider();
		border.Margin = new Thickness(0.0, 4.0, 0.0, 4.0);
		stackPanel.Children.Add(border);
		stackPanel.Children.Add(Ui.Row("\ue713", "Sound settings", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:sound");
		}));
		stackPanel.Children.Add(Ui.Row("\ue9e9", "Volume mixer", () =>
		{
			Dismiss();
			SystemState.Open("ms-settings:apps-volume");
		}));
		Card.Child = stackPanel;
		Card.MouseWheel += (object _, MouseWheelEventArgs e) =>
		{
			_slider.Value = Math.Clamp(_slider.Value + (double)(Math.Sign(e.Delta) * 2), 0.0, 100.0);
		};
		Shown += () =>
		{
			_listen = Audio.Listen(() =>
			{
				Dispatcher.BeginInvoke(new Action(Read));
			});
		};
		Dismissed += () =>
		{
			_listen?.Dispose();
			_listen = null;
		};
	}

	protected override void OnOpening()
	{
		Read();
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
}
