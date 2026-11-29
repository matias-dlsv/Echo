using Godot;

// Cristal del nivel 3: al interactuar abre el puzzle de runas; al resolverlo se enciende su luz.
public partial class Crystal : Interactable
{
	[Export]
	public PackedScene PuzzleScene;

	[Export]
	public string[] CorrectSequence = new string[3];

	private RunePuzzle _puzzle;
	private PointLight2D _light;

	private bool _activated = false;
	private bool _puzzleOpen = false;

	public bool IsActivated => _activated;

	protected override string DefaultPrompt => "Presiona E para activar";
	protected override bool CanInteract => !_puzzleOpen && !_activated;

	public override void _Ready()
	{
		base._Ready();

		_light = GetNode<PointLight2D>("PointLight2D");
		_light.Enabled = false;
	}

	protected override void Interact()
	{
		if (PuzzleScene == null)
		{
			GD.PushError($"{Name}: falta asignar PuzzleScene.");
			return;
		}

		// Evitar que se abra más de una vez
		_puzzleOpen = true;

		// La pista aparece solo con el primer cristal del nivel; el puzzle se abre al cerrarla
		LevelController level = GetTree()
			.CurrentScene
			.GetNodeOrNull<LevelController>("LevelController");

		if (level != null && !level.CrystalHintShown)
			level.ShowFirstCrystalHint(OpenPuzzle);
		else
			OpenPuzzle();
	}

	private void OpenPuzzle()
	{
		// Crear el puzzle una sola vez
		if (_puzzle == null)
		{
			_puzzle = PuzzleScene.Instantiate<RunePuzzle>();

			// Cada cristal mantiene su propia combinación
			_puzzle.CorrectSequence =
				(string[])CorrectSequence.Clone();

			GetTree().CurrentScene.AddChild(_puzzle);

			_puzzle.PuzzleSolved += Activate;
			_puzzle.PuzzleClosed += ClosePuzzle;
		}

		_puzzle.Show();

		// Pausar el nivel mientras se resuelve
		GamePause.Request(GetTree(), this);
	}

	public void Activate()
	{
		if (_activated)
			return;

		_activated = true;

		// Encender la luz del cristal
		_light.Enabled = true;
	}

	// Lo usa el cheat de cristales
	public void Deactivate()
	{
		_activated = false;
		_light.Enabled = false;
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
			_puzzle.PuzzleSolved -= Activate;
			_puzzle.PuzzleClosed -= ClosePuzzle;
		}

		if (_puzzleOpen)
			GamePause.Release(GetTree(), this);
	}
}
