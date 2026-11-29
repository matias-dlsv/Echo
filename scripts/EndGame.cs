using Godot;

// Pantalla final: al terminar el último nivel, el botón vuelve al menú principal.
public partial class EndGame : Control
{
	public override void _Ready()
	{
		GamePause.Clear(GetTree());

		var menuButton = GetNode<Button>("CenterContainer/PanelContainer/VBoxContainer/MenuButton");
		menuButton.Pressed += () => GetNode<GlobalInput>("/root/GlobalInput").GoToMainMenu();
		menuButton.GrabFocus();  // sin foco, Enter no activa el botón
	}
}
