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
			"BIENVENIDO A ECHO",
			"TUTORIAL",
			"Estás atrapado en un templo oscuro. Aprende a utilizar tus poderes para escapar.");
	}
}
