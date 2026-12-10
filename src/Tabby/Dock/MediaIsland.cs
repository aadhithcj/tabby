using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Tabby.Dock;

public sealed class MediaIsland : IslandButton, IDisposable
{
	private readonly Border _art;

	private readonly Border _play;

	private readonly TextBlock _title;

	private readonly TextBlock _artist;

	private readonly TextBlock _playGlyph;

	private readonly bool _onlyPlaying;

	public MediaIsland(DockSettings s, Metrics m)
		: base(m)
	{
		_onlyPlaying = s.MediaOnlyWhilePlaying;
		IslandButton.FillWash(Wash, m);
		double num = Math.Round(m.Island - 12.0);
		bool compacting = DockWindow.Compacting;
		Width = Math.Round(m.Island * (compacting ? 1.75 : 4.1));
		Grid grid = new Grid
		{
			Margin = new Thickness(6.0, 0.0, 5.0, 0.0),
			VerticalAlignment = VerticalAlignment.Center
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
		_art = new Border
		{
			Width = num,
			Height = num,
			CornerRadius = new CornerRadius(Math.Round(num * 0.3)),
			IsHitTestVisible = false,
			Clip = new RectangleGeometry(new Rect(0.0, 0.0, num, num), Math.Round(num * 0.3), Math.Round(num * 0.3))
		}.Res(Border.BackgroundProperty, "AccentSoft");
		grid.Children.Add(_art);
		Motion.Fx(_art);
		StackPanel stackPanel = new StackPanel
		{
			VerticalAlignment = VerticalAlignment.Center,
			Margin = new Thickness(Math.Round(m.Island * 0.18), 0.0, 4.0, 1.0),
			IsHitTestVisible = false
		};
		_title = Ui.DockLabel("", m.Font - 1.0, "Text", bold: true);
		_artist = Ui.DockLabel("", m.Font - 3.0, "TextDim");
		stackPanel.Children.Add(_title);
		stackPanel.Children.Add(_artist);
		Grid.SetColumn(stackPanel, 1);
		if (!compacting)
		{
			grid.Children.Add(stackPanel);
		}
		double num2 = Math.Round(m.Island * 0.6);
		_playGlyph = Ui.Icon("\ue768", Math.Round(num2 * 0.42));
		_play = new Border
		{
			Width = num2,
			Height = num2,
			CornerRadius = new CornerRadius(num2 / 2.0),
			Child = _playGlyph,
			VerticalAlignment = VerticalAlignment.Center,
			ToolTip = Ui.Tip("Play / pause")
		};
		_play.Press(Media.PlayPause, 1.1, 0.86, _play);
		Grid.SetColumn(_play, 2);
		grid.Children.Add(_play);
		Body.Children.Add(grid);
		MouseEnter += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(_art, 1.06, 460.0, Motion.Bouncy);
		};
		MouseLeave += (object _, MouseEventArgs _) =>
		{
			Motion.Scale(_art, 1.0, 460.0, Motion.Spring);
		};
		ToolTipService.SetInitialShowDelay(this, 700);
		Media.Changed += Update;
		Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Media.Start));
		Update();
	}

	private void Update()
	{
		MediaNow now = Media.Now;
		Visibility = ((_onlyPlaying && ((object)now == null || !now.Playing)) ? Visibility.Collapsed : Visibility.Visible);
		_title.Text = now?.Title ?? "Nothing playing";
		TextBlock artist = _artist;
		string text;
		if ((object)now == null)
		{
			text = "Play something";
		}
		else
		{
			text = ((now.Artist.Length > 0) ? now.Artist : now.App);
		}
		artist.Text = text;
		_playGlyph.Text = (((object)now != null && now.Playing) ? "\ue769" : "\ue768");
		_play.Opacity = (((object)now == null) ? 0.4 : 1.0);
		ImageSource imageSource = now?.Art;
		if (imageSource != null)
		{
			_art.Child = new Image
			{
				Source = imageSource,
				Stretch = Stretch.UniformToFill
			};
		}
		else
		{
			_art.Child = Ui.Icon("\ue8d6", Math.Round(_art.Width * 0.45), "AccentText");
		}
		ToolTip = Ui.Tip(now?.Title ?? "Now playing", ((object)now == null) ? "Nothing is playing" : string.Join(" · ", new string[2] { now.Artist, now.App }.Where((string x) => x.Length > 0)), "Click for the player");
	}

	protected override void OnClick()
	{
		Flyout.Toggle("media", this, () => new MediaPanel());
	}

	public void Dispose()
	{
		Media.Changed -= Update;
	}
}
