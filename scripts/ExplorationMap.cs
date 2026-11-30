// Mapa de exploración del nivel: se revela al caminar, se abre con M y permite poner marcas con un cursor (WASD/flechas y E).
using Godot;
using System.Linq;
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
	private Vector2I _cursorCell;  // celda marcada por el cursor del teclado
	private Control _errorPanel;   // alerta de marca inválida
	private Tween _errorTween;
	private float _cursorShake;    // desplazamiento horizontal del cursor durante la vibración
	private bool _cursorError;     // el cursor se dibuja en rojo mientras dura el error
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
		// La baldosa de relleno que cubre todo lo que no es sala es, por lejos, la más usada: no es piso
		var uses = new Dictionary<(int, Vector2I), int>();
		foreach (Vector2I cell in Terrain.GetUsedCells())
		{
			var key = (Terrain.GetCellSourceId(cell), Terrain.GetCellAtlasCoords(cell));
			uses[key] = uses.GetValueOrDefault(key) + 1;
		}

		var filler = (-1, Vector2I.Zero);
		int total = Terrain.GetUsedCells().Count;
		foreach (var pair in uses)
			if (pair.Value > total / 2) filler = pair.Key;

		foreach (Vector2I cell in Terrain.GetUsedCells())
		{
			if ((Terrain.GetCellSourceId(cell), Terrain.GetCellAtlasCoords(cell)) == filler)
				continue;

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

		title.Text = "Temple map";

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
		mapBackground.OffsetBottom = -190;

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
		_map.OffsetBottom = -210;

		_map.ClipContents = true;

		_map.MouseFilter =
			Control.MouseFilterEnum.Ignore;

		_map.Draw += DrawMap;
		_map.Resized += () => _map.QueueRedraw();

		// Pie: leyenda con los mismos íconos del mapa, y debajo los controles
		var footer = new VBoxContainer();
		_panel.AddChild(footer);

		footer.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.BottomWide);

		footer.OffsetLeft = 40;
		footer.OffsetRight = -40;
		footer.OffsetTop = -170;
		footer.OffsetBottom = -40;
		footer.Alignment = BoxContainer.AlignmentMode.Begin;
		footer.AddThemeConstantOverride("separation", 36);
		footer.MouseFilter = Control.MouseFilterEnum.Ignore;

		var legend = new HBoxContainer();
		legend.Alignment = BoxContainer.AlignmentMode.Center;
		legend.AddThemeConstantOverride("separation", 48);
		footer.AddChild(legend);

		AddLegendItem(legend, DrawPlayerIcon, "Your position");
		AddLegendItem(legend, DrawMarkIcon, "Your mark");

		Label controls = new Label();
		footer.AddChild(controls);

		controls.Text = "Move cursor: WASD or arrows    Mark: E    Close: M";
		controls.HorizontalAlignment = HorizontalAlignment.Center;
		controls.AddThemeFontSizeOverride("font_size", 14);
		controls.AddThemeColorOverride(
			"font_color", new Color("#bcb3c4"));
		controls.MouseFilter = Control.MouseFilterEnum.Ignore;

		// Alerta al intentar marcar fuera de lo explorado: cuadro centrado sobre el mapa (como los mensajes del juego)
		var alertStyle = new StyleBoxFlat
		{
			BgColor = new Color("#17141f"),
			BorderColor = new Color("#e8736c"),
			ContentMarginLeft = 28,
			ContentMarginRight = 28,
			ContentMarginTop = 16,
			ContentMarginBottom = 16
		};
		alertStyle.SetBorderWidthAll(2);
		alertStyle.SetCornerRadiusAll(8);

		var errorPanel = new PanelContainer
		{
			Modulate = new Color(1, 1, 1, 0),
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		errorPanel.AddThemeStyleboxOverride("panel", alertStyle);
		_panel.AddChild(errorPanel);
		errorPanel.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.Center);
		errorPanel.GrowHorizontal = Control.GrowDirection.Both;
		errorPanel.GrowVertical = Control.GrowDirection.Both;
		_errorPanel = errorPanel;

		var errorText = new Label
		{
			Text = "You can only mark explored areas",
			HorizontalAlignment = HorizontalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		errorText.AddThemeFontSizeOverride("font_size", 18);
		errorText.AddThemeColorOverride("font_color", new Color("#f0d9d6"));
		errorPanel.AddChild(errorText);

		_panel.Hide();
	}

	// Ítem de la leyenda: ícono dibujado con la misma función que el mapa + texto
	private void AddLegendItem(
		Control parent, System.Action<CanvasItem, Vector2, float> drawIcon, string text)
	{
		var item = new HBoxContainer();
		item.AddThemeConstantOverride("separation", 12);
		parent.AddChild(item);

		var icon = new Control { CustomMinimumSize = new Vector2(28, 28) };
		icon.MouseFilter = Control.MouseFilterEnum.Ignore;
		icon.Draw += () => drawIcon(icon, icon.Size / 2f, 9f);
		item.AddChild(icon);

		var label = new Label { Text = text };
		label.AddThemeFontSizeOverride("font_size", 14);
		label.AddThemeColorOverride("font_color", new Color("#bcb3c4"));
		label.MouseFilter = Control.MouseFilterEnum.Ignore;
		item.AddChild(label);
	}

	// Jugador: punto claro con anillo oscuro y halo
	private static void DrawPlayerIcon(CanvasItem canvas, Vector2 center, float radius)
	{
		canvas.DrawCircle(center, radius * 1.9f, new Color(1f, 0.95f, 0.8f, 0.15f));
		canvas.DrawCircle(center, radius * 1.2f, new Color("#100e16"));
		canvas.DrawCircle(center, radius, new Color("#fff4d6"));
	}

	// Cristal: rombo del color del cristal (hueco y tenue si ya está activado)
	private static void DrawCrystalIcon(CanvasItem canvas, Vector2 center, float radius, Color color, bool activated)
	{
		var points = new[]
		{
			center + new Vector2(0, -radius * 1.3f), center + new Vector2(radius, 0),
			center + new Vector2(0, radius * 1.3f), center + new Vector2(-radius, 0), center + new Vector2(0, -radius * 1.3f)
		};
		if (activated)
		{
			canvas.DrawPolyline(points, new Color(color, 0.6f), 2f, true);
			return;
		}

		canvas.DrawColoredPolygon(points[..4], color);
		canvas.DrawPolyline(points, new Color("#100e16"), 1.5f, true);
	}

	// Marca: X dorada
	private static void DrawMarkIcon(CanvasItem canvas, Vector2 center, float radius)
	{
		var gold = new Color("#e2b96d");
		canvas.DrawLine(center + new Vector2(-radius, -radius), center + new Vector2(radius, radius), gold, 3f, true);
		canvas.DrawLine(center + new Vector2(-radius, radius), center + new Vector2(radius, -radius), gold, 3f, true);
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

		if (!key.Pressed)
			return;

		// Con el mapa abierto: WASD o flechas mueven el cursor (también al mantener) y E marca
		if (_open && TryUseCursor(@event))
		{
			GetViewport().SetInputAsHandled();
			return;
		}

		if (key.Echo)
			return;

		// El mapa abierto pausa el juego: el cheat F5 se atiende aquí para poder usarlo con el mapa a la vista
		if (key.Keycode == Key.F5 && _open)
		{
			GetNode<Cheats>("/root/Cheats").ToggleFullMap();
			UpdateDisplayBounds();
			_cursorCell = _playerCell;  // el área mostrada cambió: el cursor vuelve al jugador
			_map.QueueRedraw();
			GetViewport().SetInputAsHandled();
			return;
		}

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

	// Lo usa Crystal: abre el mapa para mostrar el cristal recién descubierto; onClosed corre al cerrarlo
	public void OpenToShow(System.Action onClosed)
	{
		_onClosed = onClosed;
		OpenMap();
	}

	private System.Action _onClosed;

	private void OpenMap()
	{
		UpdateExploration();
		UpdateDisplayBounds();

		HasOpenedMap = true;
		_open = true;
		_cursorCell = _playerCell;
		_errorTween?.Kill();
		_cursorError = false;
		_cursorShake = 0f;
		_errorPanel.Modulate = new Color(1, 1, 1, 0);

		GamePause.Request(GetTree(), this);

		_panel.Show();
		_map.QueueRedraw();
	}

	private void CloseMap()
	{
		_open = false;

		_panel.Hide();

		GamePause.Release(GetTree(), this);

		System.Action onClosed = _onClosed;
		_onClosed = null;
		onClosed?.Invoke();
	}

	// ==========================================
	// ZOOM DINAMICO
	// ==========================================

	private void UpdateDisplayBounds()
	{
		Vector2I min = _playerCell;
		Vector2I max = _playerCell;

		foreach (Vector2I cell in Shown)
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

		// Terreno descubierto (todo el piso con el cheat del mapa completo)
		foreach (Vector2I cell in Shown)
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

			DrawMarkIcon(_map, center, radius);
		}

		// Cristales ya vistos: rombo de su color (apagado y hueco una vez activado)
		foreach (Crystal crystal in GetTree().GetNodesInGroup("crystals").OfType<Crystal>())
		{
			if (!crystal.Discovered && !Cheats.FullMap) continue;  // el cheat de mapa completo también los muestra
			Vector2I cell = Terrain.LocalToMap(Terrain.ToLocal(crystal.GlobalPosition));

			Vector2 center = CellToMap(cell) + Vector2.One * (_cellSize / 2f);
			DrawCrystalIcon(_map, center, Mathf.Clamp(_cellSize * 0.6f, 6f, 12f), crystal.RuneColor, crystal.IsActivated);
		}

		// Posicion del jugador
		Vector2 playerPosition = CellToMap(_playerCell) +
			Vector2.One * (_cellSize / 2f);

		float playerRadius = Mathf.Clamp(
			_cellSize * 0.30f,
			4f,
			9f
		);

		DrawPlayerIcon(_map, playerPosition, playerRadius);

		// Cursor del teclado: cuadro dorado sobre la celda elegida
		_map.DrawRect(
			new Rect2(CellToMap(_cursorCell) + new Vector2(_cursorShake, 0), Vector2.One * _cellSize),
			_cursorError ? new Color("#e8736c") : new Color("#e2b96d"),
			false,
			2f
		);
	}

	// ==========================================
	// MARCAS PERSONALES
	// ==========================================

	// Mueve el cursor (dentro de lo que muestra el mapa) o pone/quita la marca; devuelve si usó la tecla
	private bool TryUseCursor(InputEvent @event)
	{
		Vector2I step = Vector2I.Zero;
		if (@event.IsActionPressed("ui_left", true)) step = Vector2I.Left;
		else if (@event.IsActionPressed("ui_right", true)) step = Vector2I.Right;
		else if (@event.IsActionPressed("ui_up", true)) step = Vector2I.Up;
		else if (@event.IsActionPressed("ui_down", true)) step = Vector2I.Down;

		if (step != Vector2I.Zero)
		{
			Vector2I next = _cursorCell + step;
			if (_displayBounds.HasPoint(next))
				_cursorCell = next;

			_map.QueueRedraw();
			return true;
		}

		if (!@event.IsActionPressed("interact") || @event.IsEcho())
			return false;

		ToggleMark(_cursorCell);
		return true;
	}

	// Marca inválida: el cursor vibra en rojo y aparece un aviso
	private void RejectMark()
	{
		_errorTween?.Kill();
		_cursorError = true;
		_errorPanel.Modulate = Colors.White;

		_errorTween = CreateTween();
		_errorTween.TweenMethod(Callable.From<float>(t =>
		{
			_cursorShake = Mathf.Sin(t * 50f) * (1f - t) * 8f;
			_map.QueueRedraw();
		}), 0f, 1f, 0.4f);
		_errorTween.TweenCallback(Callable.From(() =>
		{
			_cursorShake = 0f;
			_cursorError = false;
			_map.QueueRedraw();
		}));
		_errorTween.TweenInterval(0.8f);
		_errorTween.TweenProperty(_errorPanel, "modulate:a", 0f, 0.4f);
	}

	private void ToggleMark(Vector2I cell)
	{
		if (!Shown.Contains(cell))
		{
			RejectMark();
			return;
		}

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
	}

	// ==========================================
	// GUARDADO Y CHEAT
	// ==========================================

	// Lo usa SaveGame: celdas exploradas y marcas del jugador
	public Godot.Collections.Array<Vector2I> GetExplored() => new(_explored);

	public Godot.Collections.Array<Vector2I> GetMarks() => new(_marks);

	// Lo usa SaveGame al continuar: devuelve el mapa al estado guardado
	public void Restore(IEnumerable<Vector2I> explored, IEnumerable<Vector2I> marks)
	{
		_explored.UnionWith(explored);
		_marks.UnionWith(marks);
		_map?.QueueRedraw();
	}

	// Lo que se dibuja: lo explorado, o todo el piso con el cheat F5. El cheat solo cambia lo que se ve:
	// lo explorado se sigue guardando aparte, así al apagarlo el mapa vuelve a lo que descubrió el jugador.
	private HashSet<Vector2I> Shown => Cheats.FullMap ? _floor : _explored;

	// ==========================================
	// LIMPIEZA
	// ==========================================

	public override void _ExitTree()
	{
		if (_open)
			GamePause.Release(GetTree(), this);
	}
}
