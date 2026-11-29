using Godot;

// Puerta de runas: abre un puzzle; al resolverlo funciona como una puerta normal.
public partial class RuneDoor : Interactable
{
	[Export] public Node2D Destination;

	[Export]
	public PackedScene PuzzleScene;
	[Export]
	public string[] CorrectSequence = new string[3];

	private RunePuzzle _puzzle;

	private bool _unlocked = false;
	private bool _puzzleOpen = false;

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
