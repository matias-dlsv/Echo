
using Godot;
using System.Collections.Generic;

public partial class ExplorationMap : CanvasLayer
{
	[Export] public TileMapLayer Terrain;
	[Export] public int RevealRadius = 5;

	private Player _player;
	private Control _panel;
	private Control _map;
	private Label _hint;

	private bool _open = false;

	private readonly HashSet<Vector2I> _floor = new();
	private readonly HashSet<Vector2I> _explored = new();
	private readonly HashSet<Vector2I> _marks = new();

	private Rect2I _bounds;
	private Vector2I _playerCell;
	private Vector2 _mapOrigin;
	private float _cellSize = 1f;

	private readonly Vector2I[] _directions =
	{
		new Vector2I(1, 0),
		new Vector2I(-1, 0),
		new Vector2I(0, 1),
		new Vector2I(0, -1)
	};

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;
		Layer = 50;

		if (Terrain == null)
			Terrain = GetParent()
				.GetNodeOrNull<TileMapLayer>("TileMapLayer");

		if (Terrain == null)
		{
			GD.PushError("ExplorationMap: falta TileMapLayer.");
			SetProcess(false);
			SetProcessInput(false);
			return;
		}

		BuildTerrain();
		BuildUI();
	}

	private void BuildTerrain()
	{
		_bounds = Terrain.GetUsedRect();

		foreach (Vector2I cell in Terrain.GetUsedCells())
		{
			TileData data = Terrain.GetCellTileData(cell);

			if (data == null)
				continue;

			bool isWall = false;

			for (int i = 0;
				 i < Terrain.TileSet.GetPhysicsLayersCount();
				 i++)
			{
				if (data.GetCollisionPolygonsCount(i) > 0)
				{
					isWall = true;
					break;
				}
			}

			if (!isWall)
				_floor.Add(cell);
		}

		GD.Print($"Mapa: {_floor.Count} casillas transitables.");
	}

	private void BuildUI()
	{
		_hint = new Label();
		AddChild(_hint);

		_hint.Text = "[M]  Mapa";
		_hint.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.BottomRight);

		_hint.OffsetLeft = -210;
		_hint.OffsetRight = -30;
		_hint.OffsetTop = -65;
		_hint.OffsetBottom = -20;

		_hint.HorizontalAlignment = HorizontalAlignment.Right;
		_hint.AddThemeFontSizeOverride("font_size", 24);
		_hint.AddThemeColorOverride(
			"font_color", new Color("#d8c5a0"));

		_hint.MouseFilter = Control.MouseFilterEnum.Ignore;

		_panel = new Control();
		AddChild(_panel);

		_panel.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect);

		ColorRect background = new ColorRect();
		_panel.AddChild(background);

		background.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect);

		background.Color = new Color("#100e16");

		Label title = new Label();
		_panel.AddChild(title);

		title.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.TopWide);

		title.OffsetTop = 25;
		title.OffsetBottom = 80;
		title.Text = "MAPA DEL TEMPLO";
		title.HorizontalAlignment = HorizontalAlignment.Center;

		title.AddThemeFontSizeOverride("font_size", 36);
		title.AddThemeColorOverride(
			"font_color", new Color("#d8b875"));

		_map = new Control();
		_panel.AddChild(_map);

		_map.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect);

		_map.OffsetLeft = 60;
		_map.OffsetRight = -60;
		_map.OffsetTop = 100;
		_map.OffsetBottom = -110;

		_map.MouseFilter = Control.MouseFilterEnum.Stop;

		_map.Draw += DrawMap;
		_map.GuiInput += OnMapInput;
		_map.Resized += () => _map.QueueRedraw();

		Label footer = new Label();
		_panel.AddChild(footer);

		footer.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.BottomWide);

		footer.OffsetTop = -90;
		footer.OffsetBottom = -20;

		footer.Text =
			"●  Tu posición     |     X  Marca personal\n" +
			"Clic izquierdo: colocar o eliminar marca     |     M: cerrar";

		footer.HorizontalAlignment = HorizontalAlignment.Center;
		footer.AddThemeFontSizeOverride("font_size", 22);

		footer.AddThemeColorOverride(
			"font_color", new Color("#bcb3c4"));

		_panel.Hide();
	}

	public override void _Process(double delta)
	{
		if (_player == null)
		{
			_player = GetTree()
				.GetFirstNodeInGroup("player") as Player;

			if (_player == null)
				return;
		}

		if (_player.IsDying || GamePause.IsPaused)
			return;

		UpdateExploration();
	}

	private void UpdateExploration()
	{
		_playerCell = Terrain.LocalToMap(
			Terrain.ToLocal(_player.FeetPosition));

		RevealArea(_playerCell);
	}

	private void RevealArea(Vector2I center)
	{
		if (!_floor.Contains(center))
			return;

		Queue<Vector2I> pending = new();
		HashSet<Vector2I> visited = new();

		pending.Enqueue(center);
		visited.Add(center);

		while (pending.Count > 0)
		{
			Vector2I cell = pending.Dequeue();

			_explored.Add(cell);

			foreach (Vector2I direction in _directions)
			{
				Vector2I next = cell + direction;

				if (visited.Contains(next))
					continue;

				if (!_floor.Contains(next))
					continue;

				int distance =
					Mathf.Abs(next.X - center.X) +
					Mathf.Abs(next.Y - center.Y);

				if (distance > RevealRadius)
					continue;

				visited.Add(next);
				pending.Enqueue(next);
			}
		}
	}

	public override void _Input(InputEvent @event)
	{
		if (@event is not InputEventKey key)
			return;

		if (!key.Pressed || key.Echo)
			return;

		if (key.Keycode != Key.M)
			return;

		if (_open)
		{
			CloseMap();
		}
		else
		{
			if (_player == null ||
				_player.IsDying ||
				GamePause.IsPaused)
				return;

			OpenMap();
		}

		GetViewport().SetInputAsHandled();
	}

	private void OpenMap()
	{
		UpdateExploration();

		_open = true;

		GamePause.Request(GetTree(), this);

		_hint.Hide();
		_panel.Show();
		_map.QueueRedraw();
	}

	private void CloseMap()
	{
		_open = false;

		_panel.Hide();
		_hint.Show();

		GamePause.Release(GetTree(), this);
	}

	private Vector2 CellToMap(Vector2I cell)
	{
		return _mapOrigin + new Vector2(
			(cell.X - _bounds.Position.X) * _cellSize,
			(cell.Y - _bounds.Position.Y) * _cellSize
		);
	}

	private void DrawMap()
	{
		if (_bounds.Size.X <= 0 || _bounds.Size.Y <= 0)
			return;

		_cellSize = Mathf.Min(
			_map.Size.X / _bounds.Size.X,
			_map.Size.Y / _bounds.Size.Y
		);

		Vector2 mapSize = new Vector2(
			_bounds.Size.X * _cellSize,
			_bounds.Size.Y * _cellSize
		);

		_mapOrigin = (_map.Size - mapSize) / 2f;

		// Terreno descubierto
		foreach (Vector2I cell in _explored)
		{
			Vector2 position = CellToMap(cell);

			_map.DrawRect(
				new Rect2(
					position,
					new Vector2(_cellSize, _cellSize)),
				new Color("#494052")
			);

			// Bordes del terreno
			foreach (Vector2I direction in _directions)
			{
				if (_floor.Contains(cell + direction))
					continue;

				Vector2 start = position;
				Vector2 end = position;

				if (direction.X == 1)
				{
					start.X += _cellSize;
					end = start + new Vector2(0, _cellSize);
				}
				else if (direction.X == -1)
				{
					end += new Vector2(0, _cellSize);
				}
				else if (direction.Y == 1)
				{
					start.Y += _cellSize;
					end = start + new Vector2(_cellSize, 0);
				}
				else
				{
					end += new Vector2(_cellSize, 0);
				}

				_map.DrawLine(
					start, end,
					new Color("#9c8867"), 1.5f);
			}
		}

		// Marcas personales
		foreach (Vector2I cell in _marks)
		{
			Vector2 center = CellToMap(cell) +
				Vector2.One * (_cellSize / 2f);

			float radius = Mathf.Max(5f, _cellSize * 0.65f);

			Color gold = new Color("#e2b96d");

			_map.DrawLine(
				center + new Vector2(-radius, -radius),
				center + new Vector2(radius, radius),
				gold, 3f, true);

			_map.DrawLine(
				center + new Vector2(-radius, radius),
				center + new Vector2(radius, -radius),
				gold, 3f, true);
		}

		// Posición del jugador
		Vector2 playerPosition = CellToMap(_playerCell) +
			Vector2.One * (_cellSize / 2f);

		float playerRadius = Mathf.Max(4f, _cellSize * 0.5f);

		_map.DrawCircle(
			playerPosition,
			playerRadius * 2.2f,
			new Color(1f, 0.95f, 0.8f, 0.12f));

		_map.DrawCircle(
			playerPosition,
			playerRadius,
			new Color("#fff4d6"));
	}

	private void OnMapInput(InputEvent @event)
	{
		if (!_open)
			return;

		if (@event is not InputEventMouseButton mouse)
			return;

		if (!mouse.Pressed ||
			mouse.ButtonIndex != MouseButton.Left)
			return;

		Vector2 position =
			(mouse.Position - _mapOrigin) / _cellSize;

		Vector2I cell = new Vector2I(
			Mathf.FloorToInt(position.X),
			Mathf.FloorToInt(position.Y)
		) + _bounds.Position;

		if (!_explored.Contains(cell))
			return;

		if (_marks.Contains(cell))
			_marks.Remove(cell);
		else
			_marks.Add(cell);

		_map.QueueRedraw();
		_map.AcceptEvent();
	}

	public override void _ExitTree()
	{
		if (_open)
			GamePause.Release(GetTree(), this);
	}
}
