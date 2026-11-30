using Godot;
using System;
using System.Collections.Generic;
using System.Linq;

// Puzzle de runas, manejado solo con teclado: WASD o flechas mueven el cursor, E elige, Q vuelve o cierra,
// Retroceso vacía el espacio. Se elige un espacio con E y el cursor salta a las runas; al elegir una runa
// con E queda puesta y el cursor vuelve a los espacios. El jugador decide el orden en que los llena.
public partial class RunePuzzle : CanvasLayer
{
	[Signal]
	public delegate void PuzzleSolvedEventHandler();

	[Signal]
	public delegate void PuzzleClosedEventHandler();

	// Combinación configurable desde Godot o desde Crystal/RuneDoor.
	// No hay una combinación ganadora fija.
	[Export]
	public string[] CorrectSequence = new string[3];

	// Cantidad de espacios (3 en Level2, 2 en los cristales de Level3) y si el orden importa
	public int SlotCount = 3;
	public bool AnyOrder;

	// Modo runas del piso (Level2): RuneDoor asigna, antes de agregar el puzzle a la escena, las runas disponibles
	// y el color del borde de cada espacio. Sin esto se usan las runas y bordes de la escena (Level3).
	public string[] FloorRuneIds;
	public Color[] SlotColors;

	private enum Area { Slots, Runes, Buttons }

	private const float SlotIdleScale = 0.88f;  // con espacios de color, el no seleccionado se ve un poco más chico

	private readonly Panel[] _slotPanels = new Panel[3];
	private readonly TextureRect[] _slots = new TextureRect[3];
	private readonly string[] _selectedRunes = new string[3];
	private readonly Dictionary<string, Texture2D> _textures = new();
	private readonly List<List<(string Id, TextureRect Rect)>> _runeRows = new();

	private Button _activateButton;
	private Button _exitButton;
	private Label _instructionLabel;
	private Label _hintLabel;

	private Area _area = Area.Slots;
	private int _slotCursor;      // espacio marcado
	private int _pendingSlot = -1; // espacio que espera una runa (mientras el cursor está en las runas)
	private int _runeRow;
	private int _runeCol;
	private int _buttonCursor;    // 0 = activar, 1 = salir

	private Panel _cursorFrame;
	private Panel _pendingFrame;

	private bool _solved = false;

	public bool IsSolved => _solved;

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;

		var slotsContainer = GetNode<HBoxContainer>(
			"PuzzlePanel/ContentMargin/MainVBox/RuneSlots"
		);

		_activateButton = GetNode<Button>(
			"PuzzlePanel/ContentMargin/MainVBox/ActionButtons/ActivateButton"
		);

		_exitButton = GetNode<Button>(
			"PuzzlePanel/ContentMargin/MainVBox/ActionButtons/ExitButton"
		);

		_instructionLabel = GetNode<Label>(
			"PuzzlePanel/ContentMargin/MainVBox/InstructionLabel"
		);

		_hintLabel = GetNode<Label>(
			"PuzzlePanel/ContentMargin/MainVBox/HintLabel"
		);

		_instructionLabel.Text = "Choose a slot with E.";
		_hintLabel.Text = "Move: WASD or arrows    Choose: E    Back: Q    Clear: Backspace";

		GetNode<Control>("DarkBackground").MouseFilter = Control.MouseFilterEnum.Ignore;
		foreach (Button button in new[] { _activateButton, _exitButton })
		{
			button.MouseFilter = Control.MouseFilterEnum.Ignore;
			button.FocusMode = Control.FocusModeEnum.None;
		}

		for (int i = 0; i < 3; i++)
		{
			Panel panel = slotsContainer.GetNode<Panel>($"Slot{i + 1}");
			_slotPanels[i] = panel;

			// El espacio va dentro de una celda: un contenedor reinicia la escala de sus hijos al reordenarse,
			// y así el espacio crece parejo desde su centro
			var cell = new Control { CustomMinimumSize = panel.CustomMinimumSize, MouseFilter = Control.MouseFilterEnum.Ignore };
			int index = panel.GetIndex();
			slotsContainer.RemoveChild(panel);
			slotsContainer.AddChild(cell);
			slotsContainer.MoveChild(cell, index);
			cell.AddChild(panel);
			Vector2 half = panel.CustomMinimumSize / 2;
			panel.SetAnchorsPreset(Control.LayoutPreset.Center);
			panel.OffsetLeft = -half.X;
			panel.OffsetRight = half.X;
			panel.OffsetTop = -half.Y;
			panel.OffsetBottom = half.Y;
			panel.PivotOffset = half;

			if (i >= SlotCount)
			{
				cell.Visible = false;
				continue;
			}

			panel.MouseFilter = Control.MouseFilterEnum.Ignore;

			var icon = new TextureRect
			{
				MouseFilter = Control.MouseFilterEnum.Ignore,
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered
			};

			panel.AddChild(icon);
			icon.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
			_slots[i] = icon;

			if (SlotColors != null)
				ColorSlotBorder(panel, SlotColors[i]);
		}

		if (FloorRuneIds != null)
			BuildFloorRunes();

		RegisterRunes("AvailableRunes");
		RegisterRunes("AvailableRunes2");

		_cursorFrame = MakeFrame(new Color(0.95f, 0.82f, 0.54f), 4);
		_pendingFrame = MakeFrame(new Color(0.6f, 0.5f, 0.3f), 3);

		_activateButton.Pressed += CheckSequence;
		_exitButton.Pressed += ClosePuzzle;
		VisibilityChanged += OnVisibilityChanged;

		UpdateSlots();
		RefreshCursor();
	}

	// Borde del espacio del color que le tocó: el mismo con el que brilla su runa en el piso
	private static void ColorSlotBorder(Panel panel, Color color)
	{
		var box = (StyleBoxFlat)panel.GetThemeStylebox("panel").Duplicate();
		box.BorderColor = color;
		box.SetBorderWidthAll(5);
		panel.AddThemeStyleboxOverride("panel", box);
	}

	// Reemplaza las runas de la escena por las del piso (una sola fila, silueta clara)
	private void BuildFloorRunes()
	{
		var row1 = GetNode<HBoxContainer>("PuzzlePanel/ContentMargin/MainVBox/AvailableRunes");
		var row2 = GetNode<HBoxContainer>("PuzzlePanel/ContentMargin/MainVBox/AvailableRunes2");

		foreach (HBoxContainer row in new[] { row1, row2 })
			foreach (Node child in row.GetChildren())
			{
				row.RemoveChild(child);
				child.QueueFree();
			}

		row1.AddThemeConstantOverride("separation", 10);
		row2.Visible = false;

		foreach (string id in FloorRuneIds)
		{
			row1.AddChild(new TextureRect
			{
				Name = id,
				Texture = GD.Load<Texture2D>($"res://assets/art/runes/floor/rune_{id}_mask.png"),
				CustomMinimumSize = new Vector2(44, 44),
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
				Modulate = new Color(0.9f, 0.85f, 0.95f)
			});
		}
	}

	private void RegisterRunes(string containerName)
	{
		var container = GetNode<HBoxContainer>(
			$"PuzzlePanel/ContentMargin/MainVBox/{containerName}"
		);

		var row = new List<(string, TextureRect)>();

		foreach (Node child in container.GetChildren())
		{
			if (child is not TextureRect rune || rune.Texture == null)
				continue;

			string id = rune.Name.ToString().ToLowerInvariant();
			_textures[id] = rune.Texture;
			rune.MouseFilter = Control.MouseFilterEnum.Ignore;
			row.Add((id, rune));
		}

		if (row.Count > 0)
			_runeRows.Add(row);
	}

	// ==========================================
	// TECLADO
	// ==========================================

	public override void _UnhandledInput(InputEvent @event)
	{
		// Con otro panel con foco encima (ej. la confirmación de ESC) el puzzle no responde
		if (!Visible || _solved || GetViewport().GuiGetFocusOwner() != null)
			return;

		if (@event is not InputEventKey { Pressed: true } key)
			return;

		if (@event.IsActionPressed("ui_left", true)) Move(-1, 0);
		else if (@event.IsActionPressed("ui_right", true)) Move(1, 0);
		else if (@event.IsActionPressed("ui_up", true)) Move(0, -1);
		else if (@event.IsActionPressed("ui_down", true)) Move(0, 1);
		else if (key.Echo) return;
		else if (@event.IsActionPressed("interact")) Choose();
		else if (key.Keycode == Key.Q) Back();
		else if (key.Keycode == Key.Backspace && _area == Area.Slots) ClearSlot(_slotCursor);
		else return;

		GetViewport().SetInputAsHandled();
		RefreshCursor();
	}

	// Mueve el cursor según el área en la que está
	private void Move(int dx, int dy)
	{
		switch (_area)
		{
			case Area.Slots:
				if (dy > 0) { _area = Area.Buttons; _buttonCursor = _activateButton.Disabled ? 1 : 0; }
				else _slotCursor = Wrap(_slotCursor + dx, SlotCount);
				break;

			case Area.Runes:
				if (dy != 0)
				{
					_runeRow = Math.Clamp(_runeRow + dy, 0, _runeRows.Count - 1);
					_runeCol = Math.Min(_runeCol, _runeRows[_runeRow].Count - 1);
				}
				else _runeCol = Wrap(_runeCol + dx, _runeRows[_runeRow].Count);
				break;

			case Area.Buttons:
				if (dy < 0) _area = Area.Slots;
				else if (dx != 0) _buttonCursor = _activateButton.Disabled ? 1 : Wrap(_buttonCursor + dx, 2);
				break;
		}
	}

	private static int Wrap(int value, int count) => (value % count + count) % count;

	// E: elegir espacio -> elegir runa -> volver a los espacios (o pulsar el botón marcado)
	private void Choose()
	{
		switch (_area)
		{
			case Area.Slots:
				_pendingSlot = _slotCursor;
				_area = Area.Runes;
				break;

			case Area.Runes:
				_selectedRunes[_pendingSlot] = _runeRows[_runeRow][_runeCol].Id;
				_slotCursor = NextEmptySlot(_pendingSlot);
				_pendingSlot = -1;
				_area = Area.Slots;
				_instructionLabel.Text = "Choose a slot with E.";
				UpdateSlots();
				break;

			case Area.Buttons:
				if (_buttonCursor == 0) CheckSequence();
				else ClosePuzzle();
				break;
		}
	}

	// Después de poner una runa el cursor pasa al siguiente espacio vacío (o se queda si ya están todos)
	private int NextEmptySlot(int from)
	{
		for (int step = 1; step <= SlotCount; step++)
		{
			int slot = (from + step) % SlotCount;
			if (string.IsNullOrEmpty(_selectedRunes[slot])) return slot;
		}

		return from;
	}

	// Q: de las runas vuelve a los espacios; desde los espacios o los botones cierra el puzzle
	private void Back()
	{
		if (_area == Area.Runes)
		{
			_slotCursor = _pendingSlot;
			_pendingSlot = -1;
			_area = Area.Slots;
			return;
		}

		ClosePuzzle();
	}

	private void ClearSlot(int index)
	{
		_selectedRunes[index] = null;
		UpdateSlots();
	}

	// Al abrir el puzzle el cursor vuelve a los espacios (lo puesto se conserva)
	private void OnVisibilityChanged()
	{
		if (!Visible) return;

		_area = Area.Slots;
		_pendingSlot = -1;
		_instructionLabel.Text = "Choose a slot with E.";
		RefreshCursor();
	}

	// ==========================================
	// CURSOR VISIBLE
	// ==========================================

	private static Panel MakeFrame(Color color, int width)
	{
		var box = new StyleBoxFlat { BgColor = Colors.Transparent, BorderColor = color };
		box.SetBorderWidthAll(width);
		box.SetCornerRadiusAll(4);

		var frame = new Panel { MouseFilter = Control.MouseFilterEnum.Ignore };
		frame.AddThemeStyleboxOverride("panel", box);
		return frame;
	}

	// Pone el marco sobre un control (o lo esconde si es null)
	private static void Attach(Panel frame, Control target)
	{
		frame.GetParent()?.RemoveChild(frame);
		if (target == null) return;

		target.AddChild(frame);
		frame.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);
		frame.OffsetLeft = frame.OffsetTop = 0;
		frame.OffsetRight = frame.OffsetBottom = 0;
	}

	private void RefreshCursor()
	{
		// Espacios con color (Level2): el seleccionado se agranda en vez de llevar marco, para no tapar su color
		bool scaleSlots = SlotColors != null;

		Control target = _area switch
		{
			Area.Slots => scaleSlots ? null : _slotPanels[_slotCursor],
			Area.Runes => _runeRows[_runeRow][_runeCol].Rect,
			_ => _buttonCursor == 0 ? _activateButton : _exitButton
		};

		Attach(_cursorFrame, target);
		Attach(_pendingFrame, _area == Area.Runes && !scaleSlots ? _slotPanels[_pendingSlot] : null);

		if (scaleSlots)
		{
			int active = _area == Area.Slots ? _slotCursor : _area == Area.Runes ? _pendingSlot : -1;
			for (int i = 0; i < SlotCount; i++)
				_slotPanels[i].Scale = Vector2.One * (i == active ? 1f : SlotIdleScale);
		}

		if (_area == Area.Runes)
			_instructionLabel.Text = "Choose the rune for that slot.";
	}

	// ==========================================
	// COMBINACIÓN
	// ==========================================

	private void UpdateSlots()
	{
		for (int i = 0; i < SlotCount; i++)
		{
			string id = _selectedRunes[i];

			_slots[i].Texture =
				!string.IsNullOrEmpty(id) && _textures.ContainsKey(id)
					? _textures[id]
					: null;

			// La runa puesta toma el color de su espacio (en las opciones se ve clara)
			_slots[i].Modulate = SlotColors != null ? SlotColors[i] : Colors.White;
		}

		_activateButton.Disabled =
			_solved ||
			_selectedRunes.Take(SlotCount).Any(string.IsNullOrEmpty);
	}

	private async void CheckSequence()
	{
		// Verificar que se configuraron las runas ganadoras de todos los espacios.
		if (CorrectSequence == null || CorrectSequence.Length != SlotCount)
		{
			GD.PushError(
				$"RunePuzzle: debes configurar exactamente {SlotCount} runas ganadoras."
			);

			_instructionLabel.Text =
				"Error: combination not configured.";

			return;
		}

		// Verificar que las runas ganadoras tengan nombres válidos.
		for (int i = 0; i < SlotCount; i++)
		{
			string rune = CorrectSequence[i]?.Trim().ToLowerInvariant();

			if (string.IsNullOrEmpty(rune) || !_textures.ContainsKey(rune))
			{
				GD.PushError(
					$"RunePuzzle: la runa ganadora '{CorrectSequence[i]}' " +
					"no existe entre las runas disponibles."
				);

				_instructionLabel.Text =
					"Error: check the configured combination.";

				return;
			}
		}

		// Comprobar la combinación seleccionada (con AnyOrder basta con tener las mismas runas).
		var wanted = CorrectSequence.Select(r => r?.Trim().ToLowerInvariant()).ToList();
		var chosen = _selectedRunes.Take(SlotCount).Select(r => r?.Trim().ToLowerInvariant()).ToList();
		if (AnyOrder)
		{
			wanted.Sort(StringComparer.Ordinal);
			chosen.Sort(StringComparer.Ordinal);
		}

		bool correct = wanted.SequenceEqual(chosen);

		if (!correct)
		{
			_instructionLabel.Text =
				"Incorrect sequence. Try again.";

			return;
		}

		_solved = true;

		_instructionLabel.Text = "The seal has been broken!";

		UpdateSlots();
		HideContentAfterSolving();

		// Notificar al objeto que abrió el puzzle:
		// RuneDoor desbloquea la puerta.
		// Crystal enciende su luz.
		EmitSignal(SignalName.PuzzleSolved);

		// Mostrar el mensaje antes de cerrar.
		await ToSignal(
			GetTree().CreateTimer(1.5, true),
			SceneTreeTimer.SignalName.Timeout
		);

		ClosePuzzle();
	}

	// Al resolverlo solo queda el título y el mensaje del sello roto
	private void HideContentAfterSolving()
	{
		Attach(_cursorFrame, null);
		Attach(_pendingFrame, null);

		foreach (string node in new[] { "RuneSlots", "AvailableRunes", "AvailableRunes2", "ActionButtons", "HintLabel" })
			GetNode<Control>($"PuzzlePanel/ContentMargin/MainVBox/{node}").Visible = false;

		// El panel se encoge y el mensaje queda centrado
		var panel = GetNode<Control>("PuzzlePanel");
		panel.OffsetTop = -90;
		panel.OffsetBottom = 90;
		GetNode<VBoxContainer>("PuzzlePanel/ContentMargin/MainVBox").Alignment = BoxContainer.AlignmentMode.Center;
	}

	private void ClosePuzzle()
	{
		// Conservamos la selección si el jugador sale.
		EmitSignal(SignalName.PuzzleClosed);
	}
}
