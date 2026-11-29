using Godot;

// Menú de pausa (Autoload): la acción "pause" (P) lo abre y lo cierra en cualquier nivel.
public partial class PauseMenu : CanvasLayer
{
	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;  // debe funcionar justamente cuando el juego está pausado
		Hide();
		VisibilityChanged += () => GetNode<AudioManager>("/root/AudioManager").SetPaused(Visible);  // la música baja con el menú abierto

		GetNode<Button>("Menu/ResumeButton").Pressed += Close;
		GetNode<Button>("Menu/QuitButton").Pressed += () =>
			GetNode<GlobalInput>("/root/GlobalInput").GoToMainMenu();

		GetNode<MenuPanel>("ControlsPanel").BindButton(GetNode<Button>("Menu/ControlsButton"));
		GetNode<MenuPanel>("VolumePanel").BindButton(GetNode<Button>("Menu/VolumeButton"));
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (!@event.IsActionPressed("pause")) return;

		if (Visible) Close();
		else TryOpen();

		GetViewport().SetInputAsHandled();
	}

	// Si algo quitó la pausa desde afuera (ej. Backspace), el menú se esconde solo
	public override void _Process(double delta)
	{
		if (Visible && !GetTree().Paused) Hide();
	}

	private void TryOpen()
	{
		// No abrir en el menú principal, ni si un mensaje, puzzle o cambio de nivel ya pausó el juego
		if (GetTree().CurrentScene is MainMenu || GamePause.IsPaused) return;

		Show();
		GamePause.Request(GetTree(), this);
		GetNode<Button>("Menu/ResumeButton").GrabFocus();
	}

	private void Close()
	{
		GetNode<Control>("ControlsPanel").Hide();
		GetNode<Control>("VolumePanel").Hide();
		Hide();
		GamePause.Release(GetTree(), this);
	}
}
