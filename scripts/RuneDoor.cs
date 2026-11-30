using Godot;
using System.Linq;

// Puerta de runas: abre un puzzle; al resolverlo funciona como una puerta normal.
// Con RandomFromFloor elige al azar 3 de las runas del piso (grupo "floor_runes") y el color de cada una;
// la combinación se guarda en SaveGame para que "Continuar" y la muerte no la cambien.
public partial class RuneDoor : Interactable
{
	// Colores posibles de las runas de la combinación (turquesa, ámbar, violeta, rojo, verde)
	private static readonly Color[] Palette =
	{
		new(0.25f, 0.85f, 0.80f), new(1.00f, 0.70f, 0.20f), new(0.70f, 0.45f, 1.00f),
		new(1.00f, 0.35f, 0.35f), new(0.45f, 0.90f, 0.40f)
	};

	[Export] public bool RandomFromFloor;

	[Export] public Node2D Destination;

	[Export]
	public PackedScene PuzzleScene;
	[Export]
	public string[] CorrectSequence = new string[3];

	private RunePuzzle _puzzle;

	private bool _unlocked = false;
	private bool _puzzleOpen = false;
	private string[] _floorIds;   // todas las runas del piso (las que muestra el puzzle)
	private Color[] _slotColors;  // color de cada espacio, en el orden de la combinación

	public override void _Ready()
	{
		base._Ready();

		// Las runas del piso están más abajo en la escena: esperar a que estén listas
		if (RandomFromFloor)
			Callable.From(SetupFloorRunes).CallDeferred();
	}

	// Elige (o recupera) la combinación y pinta de su color las runas correspondientes del piso
	private void SetupFloorRunes()
	{
		var tiles = GetTree().GetNodesInGroup("floor_runes").OfType<RuneTile>().ToList();
		if (tiles.Count < 3)
		{
			GD.PushError("RuneDoor: faltan runas del piso (RuneTile con GlowMask).");
			return;
		}

		var save = GetNode<SaveGame>("/root/SaveGame");
		if (!save.TryGetRuneCombo(out string[] ids, out int[] colors) ||
			!ids.All(id => tiles.Any(t => t.RuneId == id)))
		{
			var rng = new RandomNumberGenerator();
			rng.Randomize();
			ids = tiles.Select(t => t.RuneId).OrderBy(_ => rng.Randi()).Take(3).ToArray();
			colors = Enumerable.Range(0, Palette.Length).OrderBy(_ => rng.Randi()).Take(3).ToArray();
			save.SetRuneCombo(ids, colors);
		}

		CorrectSequence = ids;
		_floorIds = tiles.Select(t => t.RuneId).ToArray();
		_slotColors = colors.Select(c => Palette[c]).ToArray();

		for (int i = 0; i < 3; i++)
			tiles.First(t => t.RuneId == ids[i]).SetPuzzleColor(_slotColors[i]);
	}

	protected override string DefaultPrompt => "Presiona E para abrir";
	protected override bool CanInteract => !_puzzleOpen;

	protected override void Interact()
	{
		// Si ya resolvió el puzle, funciona como una puerta normal
		if (_unlocked)
		{
			if (Destination != null)
				Player.TeleportTo(Destination.GlobalPosition);

			return;
		}

		OpenPuzzle();
	}

	private void OpenPuzzle()
	{
		if (PuzzleScene == null)
		{
			GD.PushError("RuneDoor: falta asignar PuzzleScene.");
			return;
		}

		// Crear el popup una sola vez para conservar el progreso
		if (_puzzle == null)
		{
			_puzzle = PuzzleScene.Instantiate<RunePuzzle>();
			_puzzle.CorrectSequence = (string[])CorrectSequence.Clone();
			_puzzle.FloorRuneIds = _floorIds;
			_puzzle.SlotColors = _slotColors;

			GetTree().CurrentScene.AddChild(_puzzle);

			_puzzle.PuzzleSolved += OnPuzzleSolved;
			_puzzle.PuzzleClosed += ClosePuzzle;
		}

		_puzzleOpen = true;
		_puzzle.Show();

		// Congelar jugador, enemigos y resto del nivel
		GamePause.Request(GetTree(), this);
	}

	private void OnPuzzleSolved()
	{
		_unlocked = true;

		// Teletransportar al jugador al destino de Door10
		if (Player != null && Destination != null)
			Player.TeleportTo(Destination.GlobalPosition);
	}

	private void ClosePuzzle()
	{
		if (_puzzle != null)
			_puzzle.Hide();

		_puzzleOpen = false;

		// Reanudar el nivel
		GamePause.Release(GetTree(), this);
	}

	public override void _ExitTree()
	{
		base._ExitTree();
		if (_puzzle != null && GodotObject.IsInstanceValid(_puzzle))
		{
			_puzzle.PuzzleSolved -= OnPuzzleSolved;
			_puzzle.PuzzleClosed -= ClosePuzzle;
		}

		if (_puzzleOpen)
			GamePause.Release(GetTree(), this);
	}
}
