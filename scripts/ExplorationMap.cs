using Godot;
using System.Collections.Generic;

public partial class ExplorationMap : CanvasLayer
{
	[Export] public TileMapLayer Terrain;
	[Export] public int RevealRadius = 5;

	private Player _player;
	private Control _panel;
	private Control _map;

	public bool HasOpenedMap { get; private set; }
	public bool HasPlacedMark { get; private set; }

	public bool CompletedMapTraining =>
		HasOpenedMap && HasPlacedMark;

	private bool _open = false;

	private readonly HashSet<Vector2I> _floor = new();
	private readonly HashSet<Vector2I> _explored = new();
	private readonly HashSet<Vector2I> _marks = new();

	private Rect2I _displayBounds;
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
		{
			Terrain = GetParent()
				.GetNodeOrNull<TileMapLayer>("TileMapLayer");
		}

		if (Terrain == null || Terrain.TileSet == null)
		{
			GD.PushError("ExplorationMap: falta TileMapLayer o TileSet.");
			SetProcess(false);
			SetProcessInput(false);
			return;
		}

		BuildTerrain();
		BuildUI();

		AddToGroup("exploration_map");
	}

	// ==========================================
	// TERRENO
	// ==========================================

	private void BuildTerrain()
	{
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

	// ==========================================
	// INTERFAZ
	// ==========================================

	private void BuildUI()
	{
		_panel = new Control();
		AddChild(_panel);

		_panel.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect);

		// Fondo general
		ColorRect background = new ColorRect();
		_panel.AddChild(background);

		background.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect);

		background.Color = new Color("#100e16");

		background.MouseFilter =
			Control.MouseFilterEnum.Ignore;

		// Titulo
		Label title = new Label();
		_panel.AddChild(title);

		title.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.TopWide);

		title.OffsetLeft = 40;
		title.OffsetRight = -40;
		title.OffsetTop = 20;
		title.OffsetBottom = 80;

		title.Text = "MAPA DEL TEMPLO";

		title.HorizontalAlignment =
			HorizontalAlignment.Center;

		title.VerticalAlignment =
			VerticalAlignment.Center;

		title.AddThemeFontSizeOverride(
			"font_size", 28);

		title.AddThemeColorOverride(
			"font_color", new Color("#d8b875"));

		title.MouseFilter =
			Control.MouseFilterEnum.Ignore;

		// Marco del mapa
		Panel mapBackground = new Panel();
		_panel.AddChild(mapBackground);

		mapBackground.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect);

		mapBackground.OffsetLeft = 65;
		mapBackground.OffsetRight = -65;
		mapBackground.OffsetTop = 100;
		mapBackground.OffsetBottom = -145;

		var mapStyle = new StyleBoxFlat();

		mapStyle.BgColor = new Color("#191621");
		mapStyle.BorderColor = new Color("#65563e");

		mapStyle.SetBorderWidthAll(2);
		mapStyle.SetCornerRadiusAll(8);

		mapBackground.AddThemeStyleboxOverride(
			"panel", mapStyle);

		mapBackground.MouseFilter =
			Control.MouseFilterEnum.Ignore;

		// Area interactiva
		_map = new Control();
		_panel.AddChild(_map);

		_map.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect);

		_map.OffsetLeft = 85;
		_map.OffsetRight = -85;
		_map.OffsetTop = 120;
		_map.OffsetBottom = -165;

		_map.ClipContents = true;

		_map.MouseFilter =
			Control.MouseFilterEnum.Stop;

		_map.Draw += DrawMap;
		_map.GuiInput += OnMapInput;
		_map.Resized += () => _map.QueueRedraw();

		// Instrucciones inferiores
		Label footer = new Label();
		_panel.AddChild(footer);

		footer.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.BottomWide);

		footer.OffsetLeft = 40;
		footer.OffsetRight = -40;
		footer.OffsetTop = -125;
		footer.OffsetBottom = -15;

		footer.Text =
			"● Tu posición    X Tu marca\n" +
			"Clic: marcar / borrar\n" +
			"M: cerrar mapa";

		footer.HorizontalAlignment =
			HorizontalAlignment.Center;

		footer.VerticalAlignment =
			VerticalAlignment.Center;

		footer.AddThemeFontSizeOverride(
			"font_size", 16);

		footer.AddThemeColorOverride(
			"font_color", new Color("#bcb3c4"));

		footer.MouseFilter =
			Control.MouseFilterEnum.Ignore;

		_panel.Hide();
	}

	// ==========================================
	// EXPLORACION
	// ==========================================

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

	// ==========================================
	// ABRIR Y CERRAR MAPA
	// ==========================================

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
		UpdateDisplayBounds();

		HasOpenedMap = true;
		_open = true;

		GamePause.Request(GetTree(), this);

		_panel.Show();
		_map.QueueRedraw();
	}

	private void CloseMap()
	{
		_open = false;

		_panel.Hide();

		GamePause.Release(GetTree(), this);
	}

	// ==========================================
	// ZOOM DINAMICO
	// ==========================================

	private void UpdateDisplayBounds()
	{
		Vector2I min = _playerCell;
		Vector2I max = _playerCell;

		foreach (Vector2I cell in _explored)
		{
			min = new Vector2I(
				Mathf.Min(min.X, cell.X),
				Mathf.Min(min.Y, cell.Y));

			max = new Vector2I(
				Mathf.Max(max.X, cell.X),
				Mathf.Max(max.Y, cell.Y));
		}

		int width = max.X - min.X + 1;
		int height = max.Y - min.Y + 1;

		int displayWidth = Mathf.Max(width + 6, 19);
		int displayHeight = Mathf.Max(height + 6, 19);

		Vector2I start = min - new Vector2I(
			(displayWidth - width) / 2,
			(displayHeight - height) / 2
		);

		_displayBounds = new Rect2I(
			start,
			new Vector2I(displayWidth, displayHeight)
		);
	}

	private Vector2 CellToMap(Vector2I cell)
	{
		return _mapOrigin + new Vector2(
			(cell.X - _displayBounds.Position.X)
				* _cellSize,

			(cell.Y - _displayBounds.Position.Y)
				* _cellSize
		);
	}

	// ==========================================
	// DIBUJAR MAPA
	// ==========================================

	private void DrawMap()
	{
		if (_displayBounds.Size.X <= 0 ||
			_displayBounds.Size.Y <= 0 ||
			_map.Size.X <= 0 ||
			_map.Size.Y <= 0)
			return;

		_cellSize = Mathf.Min(
			_map.Size.X / _displayBounds.Size.X,
			_map.Size.Y / _displayBounds.Size.Y
		);

		Vector2 mapSize = new Vector2(
			_displayBounds.Size.X * _cellSize,
			_displayBounds.Size.Y * _cellSize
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
					start,
					end,
					new Color("#9c8867"),
					1.5f
				);
			}
		}

		// Marcas personales
		foreach (Vector2I cell in _marks)
		{
			Vector2 center = CellToMap(cell) +
				Vector2.One * (_cellSize / 2f);

			float radius = Mathf.Clamp(
				_cellSize * 0.45f,
				4f,
				12f
			);

			Color gold = new Color("#e2b96d");

			_map.DrawLine(
				center + new Vector2(-radius, -radius),
				center + new Vector2(radius, radius),
				gold,
				3f,
				true
			);

			_map.DrawLine(
				center + new Vector2(-radius, radius),
				center + new Vector2(radius, -radius),
				gold,
				3f,
				true
			);
		}

		// Posicion del jugador
		Vector2 playerPosition = CellToMap(_playerCell) +
			Vector2.One * (_cellSize / 2f);

		float playerRadius = Mathf.Clamp(
			_cellSize * 0.30f,
			4f,
			9f
		);

		// Resplandor
		_map.DrawCircle(
			playerPosition,
			playerRadius * 2.2f,
			new Color(1f, 0.95f, 0.8f, 0.12f)
		);

		// Punto central
		_map.DrawCircle(
			playerPosition,
			playerRadius,
			new Color("#fff4d6")
		);
	}

	// ==========================================
	// MARCAS PERSONALES
	// ==========================================

	private void OnMapInput(InputEvent @event)
	{
		if (!_open || _cellSize <= 0f)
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
		) + _displayBounds.Position;

		if (!_explored.Contains(cell))
			return;

		if (_marks.Contains(cell))
		{
			_marks.Remove(cell);
		}
		else
		{
			_marks.Add(cell);

			// Completa el entrenamiento del mapa.
			HasPlacedMark = true;
		}

		_map.QueueRedraw();
		_map.AcceptEvent();
	}

	// ==========================================
	// LIMPIEZA
	// ==========================================

	public override void _ExitTree()
	{
		if (_open)
			GamePause.Release(GetTree(), this);
	}
}
