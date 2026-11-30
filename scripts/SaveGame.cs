using Godot;
using System.Collections.Generic;

// Guardado de partida (Autoload): escena, posición del último checkpoint, llaves recogidas, antorchas encendidas, mapa explorado y combinación de runas.
// Se guarda al tocar un checkpoint, al encender una antorcha y al entrar a un nivel. Lo hecho después no se guarda.
public partial class SaveGame : Node
{
	private const string SavePath = "user://save.cfg";  // user:// = carpeta de datos del juego en el PC
	private const string Section = "save";

	private readonly List<string> _collectedKeys = new();  // llaves recogidas en el nivel actual (ruta del nodo)
	private readonly List<string> _litTorches = new();     // antorchas encendidas en el nivel actual (ruta del nodo)
	private bool _restoring;  // true entre "Continuar" y que la escena termine de cargar

	// Combinación de runas del nivel actual (la elige RuneDoor al azar): ids y colores de la paleta, en orden
	private string _runeScene = "";
	private string[] _runeIds = System.Array.Empty<string>();
	private int[] _runeColors = System.Array.Empty<int>();

	// Cristales (Level3): runas elegidas por cada uno ("Cristal:runa1,runa2", por nombre de nodo) y cristales activados
	private readonly List<string> _crystalRunes = new();
	private readonly List<string> _activeCrystals = new();
	private readonly List<string> _seenCrystals = new();   // cristales ya descubiertos (salen en el mapa)

	public bool HasSave => FileAccess.FileExists(SavePath);

	public override void _Ready()
	{
		GetTree().SceneChanged += OnSceneChanged;
	}

	// "Nueva partida": olvida la partida anterior
	public void Delete()
	{
		_runeScene = "";
		_crystalRunes.Clear();
		if (HasSave) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
	}

	// "Continuar": carga la escena guardada; el resto se aplica en OnSceneChanged
	public void Continue()
	{
		var file = new ConfigFile();
		if (file.Load(SavePath) != Error.Ok) return;

		// La combinación de runas se carga antes que la escena: RuneDoor la lee al iniciarse
		_runeScene = (string)file.GetValue(Section, "runes_scene", "");
		_runeIds = (string[])file.GetValue(Section, "runes_ids", System.Array.Empty<string>());
		_runeColors = (int[])file.GetValue(Section, "runes_colors", System.Array.Empty<int>());

		_crystalRunes.Clear();
		_crystalRunes.AddRange((string[])file.GetValue(Section, "crystal_runes", System.Array.Empty<string>()));

		_restoring = true;
		ScreenFade.Of(this).ChangeScene((string)file.GetValue(Section, "scene"));
	}

	// Lo llaman KeyPickup y Chest: la llave queda pendiente hasta el próximo guardado
	public void MarkKeyCollected(Node key)
	{
		_collectedKeys.Add(GetTree().CurrentScene.GetPathTo(key).ToString());
	}

	// Crystal: las runas (nombres de nodo) que eligió este cristal, si ya existen
	public bool TryGetCrystalRunes(string crystal, out string[] tiles)
	{
		string entry = _crystalRunes.Find(e => e.StartsWith(crystal + ":"));
		tiles = entry?[(crystal.Length + 1)..].Split(',');
		return entry != null;
	}

	// Crystal: guarda la elección; va al archivo en el próximo guardado
	public void SetCrystalRunes(string crystal, string[] tiles)
	{
		_crystalRunes.RemoveAll(e => e.StartsWith(crystal + ":"));
		_crystalRunes.Add($"{crystal}:{string.Join(",", tiles)}");
	}

	// Crystal: lo descubrió el jugador; queda pendiente hasta el próximo guardado
	public void MarkCrystalSeen(Crystal crystal)
	{
		string path = GetTree().CurrentScene.GetPathTo(crystal).ToString();
		if (!_seenCrystals.Contains(path)) _seenCrystals.Add(path);
	}

	// Crystal: queda pendiente hasta el próximo guardado, como las llaves
	public void MarkCrystalActive(Crystal crystal, bool active)
	{
		string path = GetTree().CurrentScene.GetPathTo(crystal).ToString();
		_activeCrystals.Remove(path);
		if (active) _activeCrystals.Add(path);
	}

	// Lo llama Torch al encenderse; se guarda en el próximo SaveCheckpoint
	
	public void MarkTorchLit(Node torch)
	{
		// Conservar solamente la última antorcha encendida.
		_litTorches.Clear();

		_litTorches.Add(
			GetTree().CurrentScene.GetPathTo(torch).ToString()
		);
	}


	// RuneDoor: la combinación de este nivel, si ya existe (se mantiene al morir y al continuar)
	public bool TryGetRuneCombo(out string[] ids, out int[] colors)
	{
		bool found = _runeScene == GetTree().CurrentScene.SceneFilePath && _runeIds.Length == 3;
		ids = _runeIds;
		colors = _runeColors;
		return found;
	}

	// RuneDoor: guarda la combinación nueva; va al archivo en el próximo guardado
	public void SetRuneCombo(string[] ids, int[] colors)
	{
		_runeScene = GetTree().CurrentScene.SceneFilePath;
		_runeIds = ids;
		_runeColors = colors;
	}

	// Lo llaman Torch y Checkpoint
	public void SaveCheckpoint(Vector2 position)
	{
		var file = new ConfigFile();
		file.SetValue(Section, "scene", GetTree().CurrentScene.SceneFilePath);
		file.SetValue(Section, "position", position);
		file.SetValue(Section, "keys", _collectedKeys.ToArray());
		file.SetValue(Section, "torches", _litTorches.ToArray());
		file.SetValue(Section, "crystal_runes", _crystalRunes.ToArray());
		file.SetValue(Section, "crystals", _activeCrystals.ToArray());
		file.SetValue(Section, "crystals_seen", _seenCrystals.ToArray());
		if (_runeScene == GetTree().CurrentScene.SceneFilePath)
		{
			file.SetValue(Section, "runes_scene", _runeScene);
			file.SetValue(Section, "runes_ids", _runeIds);
			file.SetValue(Section, "runes_colors", _runeColors);
		}
		if (GetTree().GetFirstNodeInGroup("exploration_map") is ExplorationMap map)
		{
			file.SetValue(Section, "explored", map.GetExplored());
			file.SetValue(Section, "marks", map.GetMarks());
		}
		file.Save(SavePath);
	}

	// Se ejecuta cuando la nueva escena ya está lista. Solo actúa en escenas con jugador (niveles).
	private void OnSceneChanged()
	{
		if (GetTree().GetFirstNodeInGroup("player") is not Player player) return;

		if (_restoring)
			Restore(player);
		else
		{
			// Entró a un nivel nuevo: guarda el inicio
			_collectedKeys.Clear();
			_litTorches.Clear();
			_activeCrystals.Clear();
			_seenCrystals.Clear();
			SaveCheckpoint(player.GlobalPosition);
		}
	}

	private void Restore(Player player)
	{
		_restoring = false;

		var file = new ConfigFile();
		file.Load(SavePath);
		var position = (Vector2)file.GetValue(Section, "position");

		player.TeleportTo(position);
		player.SetCheckpoint(position);

		// Las llaves ya recogidas desaparecen del nivel y se suman al jugador
		_collectedKeys.Clear();
		foreach (string path in (string[])file.GetValue(Section, "keys"))
		{
			// Un cofre se queda en el nivel, pero abierto
			Node node = GetTree().CurrentScene.GetNodeOrNull(path);
			if (node is Chest chest) chest.SetOpened();
			else node?.QueueFree();
			if (node is Chest { GivesMasterKey: true }) player.SetMasterKey(true);
			else player.AddKey();
			_collectedKeys.Add(path);
		}

		// Los cristales activados siguen activados
		_activeCrystals.Clear();
		foreach (string path in (string[])file.GetValue(Section, "crystals", System.Array.Empty<string>()))
		{
			if (GetTree().CurrentScene.GetNodeOrNull(path) is not Crystal crystal) continue;
			crystal.Activate(false);
			_activeCrystals.Add(path);
		}

		_seenCrystals.Clear();
		foreach (string path in (string[])file.GetValue(Section, "crystals_seen", System.Array.Empty<string>()))
		{
			if (GetTree().CurrentScene.GetNodeOrNull(path) is not Crystal crystal) continue;
			crystal.Discover(false);
			_seenCrystals.Add(path);
		}

		// El mapa vuelve a como estaba en el checkpoint
		if (GetTree().GetFirstNodeInGroup("exploration_map") is ExplorationMap map)
		{
			var empty = new Godot.Collections.Array<Vector2I>();
			map.Restore(
				(Godot.Collections.Array<Vector2I>)file.GetValue(Section, "explored", empty),
				(Godot.Collections.Array<Vector2I>)file.GetValue(Section, "marks", empty));
		}

		// Las antorchas ya encendidas siguen encendidas, sin animación ni sonido
		
		// Restaurar únicamente la última antorcha encendida.
		_litTorches.Clear();

		string[] savedTorches = (string[])file.GetValue(
			Section,
			"torches",
			System.Array.Empty<string>()
		);

		// Asegurar que todas comiencen apagadas.
		foreach (Node node in GetTree().GetNodesInGroup("torches"))
		{
			if (node is Torch torch)
				torch.SetUnlit();
		}

		// Recuperar la última antorcha guardada.
		if (savedTorches.Length > 0)
		{
			string lastPath = savedTorches[savedTorches.Length - 1];

			Torch torch = GetTree().CurrentScene
				.GetNodeOrNull<Torch>(lastPath);

			if (torch != null)
			{
				torch.SetLit();
				_litTorches.Add(lastPath);
			}
		}

	}
}
