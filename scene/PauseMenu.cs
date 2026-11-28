using Godot;

// Menú de pausa (Autoload): la acción "pause" (P) lo abre y lo cierra en cualquier nivel.
public partial class PauseMenu : CanvasLayer
{
	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;  // debe funcionar justamente cuando el juego está pausado
		Hide();

		GetNode<Button>("Menu/ResumeButton").Pressed += Close;
		GetNode<Button>("Menu/QuitButton").Pressed += () =>
			GetNode<GlobalInput>("/root/GlobalInput").GoToMainMenu();

		var controls = GetNode<ControlsPanel>("ControlsPanel");
		var controlsButton = GetNode<Button>("Menu/ControlsButton");
		controlsButton.Pressed += controls.Open;
		controls.Closed += () => controlsButton.GrabFocus();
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
		// No abrir en el menú principal, ni si un puzzle o cambio de nivel ya pausó el juego
		if (GetTree().CurrentScene is MainMenu || GetTree().Paused) return;

		Show();
		GetTree().Paused = true;
		GetNode<Button>("Menu/ResumeButton").GrabFocus();
	}

	private void Close()
	{
		GetNode<ControlsPanel>("ControlsPanel").Hide();
		Hide();
		GetTree().Paused = false;
	}
}
