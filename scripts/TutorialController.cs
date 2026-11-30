using Godot;

// Controlador del tutorial: muestra el mensaje de bienvenida. Su presencia en la escena
// también indica que es el tutorial (Checkpoint y Player lo usan para eso).
public partial class TutorialController : Node
{
	public override void _Ready()
	{
		CallDeferred(nameof(ShowWelcome));
	}

	private void ShowWelcome()
	{
		MessageBox.Of(this).ShowMessage(
			"Welcome to ECHO",
			"Tutorial",
			"You are trapped in a dark temple. Learn to use your powers to escape.");
	}
}
