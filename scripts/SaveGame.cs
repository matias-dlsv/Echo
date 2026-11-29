using Godot;
using System.Collections.Generic;

// Guardado de partida (Autoload): escena, posición del último checkpoint, llaves recogidas y antorchas encendidas.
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
		_litTorches.Add(GetTree().CurrentScene.GetPathTo(torch).ToString());
	}

	// Lo llaman Torch y Checkpoint
	public void SaveCheckpoint(Vector2 position)
	{
		var file = new ConfigFile();
		file.SetValue(Section, "scene", GetTree().CurrentScene.SceneFilePath);
		file.SetValue(Section, "position", position);
		file.SetValue(Section, "keys", _collectedKeys.ToArray());
		file.SetValue(Section, "torches", _litTorches.ToArray());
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

		// Las antorchas ya encendidas siguen encendidas, sin animación ni sonido
		_litTorches.Clear();
		foreach (string path in (string[])file.GetValue(Section, "torches", System.Array.Empty<string>()))
		{
			GetTree().CurrentScene.GetNodeOrNull<Torch>(path)?.SetLit();
			_litTorches.Add(path);
		}
	}
}
