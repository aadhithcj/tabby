using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Tabby.Dock;

public sealed class TogglesOverflowPanel : Flyout
{
	private sealed class TileState
	{
		public required ToggleDef Def { get; init; }

		public required Border Root { get; init; }

		public required Border IconBox { get; init; }

		public required TextBlock Icon { get; init; }

		public required TextBlock Sub { get; init; }
	}

	private readonly DockSettings _s;

	private readonly TogglesIsland _island;

	private readonly UniformGrid _grid = new UniformGrid
	{
		Columns = 3
	};

	private readonly Dictionary<string, TileState> _tiles = new Dictionary<string, TileState>(StringComparer.OrdinalIgnoreCase);

	public TogglesOverflowPanel(DockSettings s, TogglesIsland island)
		: base(348.0)
	{
		_s = s;
		_island = island;
		Card.Padding = new Thickness(14.0, 14.0, 14.0, 10.0);

		StackPanel root = new StackPanel();
		Grid header = new Grid
		{
			Margin = new Thickness(4.0, 0.0, 2.0, 10.0)
		};
		header.ColumnDefinitions.Add(new ColumnDefinition());
		header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

		TextBlock title = Ui.Label("MORE TOGGLES", 11.0, "TextFaint", bold: true);
		title.VerticalAlignment = VerticalAlignment.Center;
		header.Children.Add(title);

		Border editBtn = new Border
		{
			CornerRadius = new CornerRadius(8.0),
			Padding = new Thickness(9.0, 4.0, 9.0, 4.0),
			Child = Ui.Label("Edit toggles", 11.0, "AccentText", bold: true),
			ToolTip = Ui.Tip("Organize toggles")
		}.Res(Border.BackgroundProperty, "AccentSoft");
		editBtn.Press(() =>
		{
			_island.OpenEditor();
		}, 1.03, 0.95, editBtn);
		Grid.SetColumn(editBtn, 1);
		header.Children.Add(editBtn);
		root.Children.Add(header);

		root.Children.Add(Ui.SmoothScroll(new ScrollViewer
		{
			MaxHeight = 320.0,
			VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
			Content = _grid
		}));
		Card.Child = root;

		Shown += () =>
		{
			_island.StateChanged += OnStateChanged;
		};
		Dismissed += () =>
		{
			_island.StateChanged -= OnStateChanged;
		};
	}

	protected override void OnOpening()
	{
		BuildTiles();
		RefreshTiles();
	}

	private void OnStateChanged()
	{
		Dispatcher.BeginInvoke(() =>
		{
			if (IsOpen)
			{
				RefreshTiles();
			}
		});
	}

	private void BuildTiles()
	{
		_grid.Children.Clear();
		_tiles.Clear();
		List<string> ids = (_s.TogglesMore ?? new List<string>())
			.Where(id => TogglesIsland.All.Any(d => d.Id == id))
			.ToList();
		if (ids.Count == 0)
		{
			_grid.Columns = 1;
			_grid.Children.Add(PanelParts.Note("Drag rare toggles into \"More toggles\" from Edit toggles."));
			return;
		}
		_grid.Columns = (ids.Count < 3 ? ids.Count : 3);
		foreach (string id in ids)
		{
			ToggleDef def = TogglesIsland.All.First(d => d.Id == id);
			TileState tile = CreateTile(def);
			_tiles[id] = tile;
			_grid.Children.Add(tile.Root);
		}
	}

	private TileState CreateTile(ToggleDef def)
	{
		TextBlock icon = Ui.Icon(def.Glyph, 15.0, "Text");
		Border iconBox = new Border
		{
			Width = 30.0,
			Height = 30.0,
			CornerRadius = new CornerRadius(15.0),
			BorderThickness = new Thickness(1.0),
			HorizontalAlignment = HorizontalAlignment.Left,
			Child = icon
		};
		TextBlock name = Ui.Label(def.Name, 11.5, "Text", bold: true);
		name.TextTrimming = TextTrimming.CharacterEllipsis;
		name.Margin = new Thickness(0.0, 6.0, 0.0, 0.0);

		TextBlock sub = Ui.Label("", 10.0, "TextFaint");
		sub.TextTrimming = TextTrimming.CharacterEllipsis;
		sub.Margin = new Thickness(0.0, 1.0, 0.0, 0.0);

		StackPanel stack = new StackPanel
		{
			Margin = new Thickness(9.0, 8.0, 9.0, 8.0),
			Children = { iconBox, name, sub }
		};
		Border root = new Border
		{
			CornerRadius = new CornerRadius(12.0),
			BorderThickness = new Thickness(1.0),
			Margin = new Thickness(3.0),
			Child = stack
		};
		root.Press(() =>
		{
			_island.ActivateFromOverflow(def, root);
		}, 1.03, 0.96, root, () =>
		{
			_island.ShowMenuFor(def, root);
		});
		if (def.Id == "volume")
		{
			root.MouseWheel += (_, e) =>
			{
				Audio.SetVolume(Audio.Read().Volume + Math.Sign(e.Delta) * 2);
				e.Handled = true;
			};
		}
		else if (def.Id == "brightness")
		{
			root.MouseWheel += (_, e) =>
			{
				Brightness.AdjustAll(Math.Sign(e.Delta) * 5);
				e.Handled = true;
			};
		}
		return new TileState
		{
			Def = def,
			Root = root,
			IconBox = iconBox,
			Icon = icon,
			Sub = sub
		};
	}

	private void RefreshTiles()
	{
		foreach (TileState t in _tiles.Values)
		{
			var (on, standby, glyph, status, tip) = _island.DescribeToggle(t.Def.Id);
			if (!string.IsNullOrEmpty(glyph))
			{
				t.Icon.Text = glyph;
			}
			t.Sub.Text = status;
			t.Root.ToolTip = tip;

			if (on)
			{
				t.Root.Res(Border.BackgroundProperty, "AccentSoft").Res(Border.BorderBrushProperty, "Accent");
				t.IconBox.Res(Border.BackgroundProperty, "Accent").Res(Border.BorderBrushProperty, "Accent");
				t.Icon.Foreground = Brushes.Black;
				t.Sub.Res(TextBlock.ForegroundProperty, "AccentText");
			}
			else if (standby)
			{
				t.Root.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
				t.IconBox.Res(Border.BackgroundProperty, "Row").Res(Border.BorderBrushProperty, "IslandEdge");
				t.Icon.Res(TextBlock.ForegroundProperty, "TextDim");
				t.Sub.Res(TextBlock.ForegroundProperty, "TextFaint");
			}
			else
			{
				t.Root.Res(Border.BackgroundProperty, "Field").Res(Border.BorderBrushProperty, "IslandEdge");
				t.IconBox.Res(Border.BackgroundProperty, "Row").Res(Border.BorderBrushProperty, "IslandEdge");
				t.Icon.Res(TextBlock.ForegroundProperty, "Text");
				t.Sub.Res(TextBlock.ForegroundProperty, "TextFaint");
			}
		}
	}
}
