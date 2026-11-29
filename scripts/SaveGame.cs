using Godot;
using System.Collections.Generic;

// Guardado de partida (Autoload): escena, posición del último checkpoint, llaves recogidas, antorchas encendidas y mapa explorado.
// Se guarda al tocar un checkpoint, al encender una antorcha y al entrar a un nivel. Lo hecho después no se guarda.
public partial class SaveGame : Node
{
	private const string SavePath = "user://save.cfg";  // user:// = carpeta de datos del juego en el PC
	private const string Section = "save";

	private readonly List<string> _collectedKeys = new();  // llaves recogidas en el nivel actual (ruta del nodo)
	private readonly List<string> _litTorches = new();     // antorchas encendidas en el nivel actual (ruta del nodo)
	private bool _restoring;  // true entre "Continuar" y que la escena termine de cargar

	public bool HasSave => FileAccess.FileExists(SavePath);

	public override void _Ready()
	{
		GetTree().SceneChanged += OnSceneChanged;
	}

	// "Nueva partida": olvida la partida anterior
	public void Delete()
	{
		if (HasSave) DirAccess.RemoveAbsolute(ProjectSettings.GlobalizePath(SavePath));
	}

	// "Continuar": carga la escena guardada; el resto se aplica en OnSceneChanged
	public void Continue()
	{
		var file = new ConfigFile();
		if (file.Load(SavePath) != Error.Ok) return;

		_restoring = true;
		ScreenFade.Of(this).ChangeScene((string)file.GetValue(Section, "scene"));
	}

	// Lo llaman KeyPickup y Chest: la llave queda pendiente hasta el próximo guardado
	public void MarkKeyCollected(Node key)
	{
		_collectedKeys.Add(GetTree().CurrentScene.GetPathTo(key).ToString());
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


	// Lo llaman Torch y Checkpoint
	public void SaveCheckpoint(Vector2 position)
	{
		var file = new ConfigFile();
		file.SetValue(Section, "scene", GetTree().CurrentScene.SceneFilePath);
		file.SetValue(Section, "position", position);
		file.SetValue(Section, "keys", _collectedKeys.ToArray());
		file.SetValue(Section, "torches", _litTorches.ToArray());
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
			player.AddKey();
			_collectedKeys.Add(path);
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
