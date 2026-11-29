using Godot;

// Teclas globales que funcionan en cualquier escena (registrado como Autoload).
public partial class GlobalInput : Node
{
	public const string MainMenuScene = "res://scenes/ui/MainMenu.tscn";

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;  // sigue funcionando aunque el juego esté en pausa
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;

		if (key.Keycode == Key.Escape)
			GetTree().Quit();
		else if (key.Keycode == Key.Backspace)
			GoToMainMenu();
	}

	// También lo va a usar el botón "Salir" del menú de pausa
	public void GoToMainMenu()
	{
		GamePause.Clear(GetTree());  // la pausa no se borra sola al cambiar de escena
		GetNode<MessageBox>("/root/MessageBox").Reset();  // ni los mensajes abiertos
		GetTree().ChangeSceneToFile(MainMenuScene);
	}
}
