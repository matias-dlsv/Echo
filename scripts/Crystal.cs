using Godot;
using System.Linq;

// Cristal del nivel 3: al interactuar abre el puzzle de runas; al resolverlo se enciende su luz.
// Su sector (Sector) agrupa las runas del piso candidatas: al empezar elige 2 al azar (separadas entre sí),
// que brillan con el ECHO del color de su luz, y las guarda para que morir o continuar no las cambie.
public partial class Crystal : Interactable
{
	[Export]
	public PackedScene PuzzleScene;

	[Export] public Node2D Sector;               // nodo cuyos hijos RuneTile son las candidatas
	[Export] public int RuneCount = 2;
	[Export] public float MinRuneDistance = 900; // px: distancia mínima entre las runas elegidas
	[Export] public Texture2D DimTexture;        // sprite apagado y encendido (opcionales: sin ellos se usa el del tilemap)
	[Export] public Texture2D LitTexture;
	[Export] public float BaseOffset = 75f;      // px desde el centro hasta la base del pedestal (para el orden de dibujo)

	private RunePuzzle _puzzle;
	private PointLight2D _light;
	private Sprite2D _sprite;
	private Player _playerNode;
	private string[] _correctRunes = System.Array.Empty<string>();

	private bool _activated = false;
	private bool _puzzleOpen = false;

	public bool IsActivated => _activated;
	public bool Discovered { get; private set; }  // ya interactuó con él: sale en el mapa
	public Color RuneColor => _light.Color;

	protected override string DefaultPrompt => "Press E to activate";
	protected override bool CanInteract => !_puzzleOpen && !_activated;

	public override void _Ready()
	{
		base._Ready();
		AddToGroup("crystals");

		_light = GetNode<PointLight2D>("PointLight2D");
		_light.Enabled = false;
		_sprite = GetNodeOrNull<Sprite2D>("Sprite");
		SetLit(false);

		// Las runas del piso están más abajo en la escena: esperar a que estén listas
		Callable.From(SetupRunes).CallDeferred();
	}

	// Sprite apagado o encendido (si el cristal tiene sprite propio)
	private void SetLit(bool lit)
	{
		var texture = lit ? LitTexture : DimTexture;
		if (_sprite != null && texture != null) _sprite.Texture = texture;
	}

	// El jugador tiene z_index 1: si sus pies están más arriba que la base del pedestal, el cristal se dibuja
	// encima (el jugador pasa por detrás); si no, queda debajo del jugador
	public override void _Process(double delta)
	{
		base._Process(delta);
		if (_sprite == null) return;
		_playerNode ??= GetTree().GetFirstNodeInGroup("player") as Player;
		if (_playerNode != null) ZIndex = _playerNode.FeetPosition.Y < GlobalPosition.Y + BaseOffset ? 2 : 0;
	}

	// Elige (o recupera) las runas de este cristal y las pinta de su color
	private void SetupRunes()
	{
		if (Sector == null) return;

		var tiles = Sector.GetChildren().OfType<RuneTile>().ToList();
		var save = GetNode<SaveGame>("/root/SaveGame");

		if (!save.TryGetCrystalRunes(Name, out string[] names) ||
			!names.All(n => tiles.Any(t => t.Name == n)))
		{
			names = PickTiles(tiles).Select(t => t.Name.ToString()).ToArray();
			save.SetCrystalRunes(Name, names);
		}

		_correctRunes = names.Select(n => tiles.First(t => t.Name == n).RuneId).ToArray();
		foreach (string n in names)
			tiles.First(t => t.Name == n).SetPuzzleColor(RuneColor);
	}

	// Al azar, de runas distintas y lejos entre sí (si no alcanza el espacio, se relaja la distancia)
	private System.Collections.Generic.List<RuneTile> PickTiles(System.Collections.Generic.List<RuneTile> tiles)
	{
		var rng = new RandomNumberGenerator();
		rng.Randomize();

		for (float minDistance = MinRuneDistance; ; minDistance *= 0.7f)
		{
			var picked = new System.Collections.Generic.List<RuneTile>();
			foreach (RuneTile tile in tiles.OrderBy(_ => rng.Randi()))
			{
				if (picked.Any(p => p.RuneId == tile.RuneId || p.GlobalPosition.DistanceTo(tile.GlobalPosition) < minDistance))
					continue;
				picked.Add(tile);
				if (picked.Count == RuneCount) return picked;
			}

			if (minDistance < 1f) return tiles.Take(RuneCount).ToList();
		}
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

		// La primera vez queda marcado en el mapa y este se abre para mostrarlo; después sigue el flujo normal
		bool first = !Discovered;
		Discover();
		if (first && GetTree().GetFirstNodeInGroup("exploration_map") is ExplorationMap map)
		{
			GetNode<AudioManager>("/root/AudioManager").PlaySound(AudioManager.LandingConfirm);  // mismo sonido que los mensajes
			map.OpenToShow(StartPuzzleFlow);
		}
		else
			StartPuzzleFlow();
	}

	// announce = false al restaurar una partida
	public void Discover(bool announce = true)
	{
		if (Discovered) return;
		Discovered = true;
		if (announce) GetNode<SaveGame>("/root/SaveGame").MarkCrystalSeen(this);
	}

	private void StartPuzzleFlow()
	{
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

			// Dos espacios, en cualquier orden, con el color del cristal; las runas ofrecidas son todas las del piso
			_puzzle.SlotCount = RuneCount;
			_puzzle.AnyOrder = true;
			_puzzle.CorrectSequence = (string[])_correctRunes.Clone();
			_puzzle.SlotColors = Enumerable.Repeat(RuneColor, RuneCount).ToArray();
			_puzzle.FloorRuneIds = GetTree().GetNodesInGroup("floor_runes")
				.OfType<RuneTile>().Select(t => t.RuneId).Distinct().ToArray();

			GetTree().CurrentScene.AddChild(_puzzle);

			_puzzle.PuzzleSolved += OnSolved;
			_puzzle.PuzzleClosed += ClosePuzzle;
		}

		_puzzle.Show();

		// Pausar el nivel mientras se resuelve
		GamePause.Request(GetTree(), this);
	}

	private void OnSolved() => Activate();

	// announce = false al restaurar una partida: no hay que volver a marcarlo para guardar
	public void Activate(bool announce = true)
	{
		if (_activated)
			return;

		_activated = true;

		// Encender la luz del cristal
		_light.Enabled = true;
		SetLit(true);
		if (announce) GetNode<SaveGame>("/root/SaveGame").MarkCrystalActive(this, true);
	}

	// Lo usa el cheat de cristales
	public void Deactivate()
	{
		_activated = false;
		_light.Enabled = false;
		SetLit(false);
		GetNode<SaveGame>("/root/SaveGame").MarkCrystalActive(this, false);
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
			_puzzle.PuzzleSolved -= OnSolved;
			_puzzle.PuzzleClosed -= ClosePuzzle;
		}

		if (_puzzleOpen)
			GamePause.Release(GetTree(), this);
	}
}
