using Godot;

// Zona del tutorial: la primera vez que entra el jugador, avisa de los monstruos y despierta a los perros
// que esperaban en su camino (se van hacia su ruta, a un lado).
public partial class MonsterWarningTrigger : Area2D
{
	private bool _messageShown = false;

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
	}

	private void OnBodyEntered(Node2D body)
	{
		if (body is not Player || _messageShown)
			return;

		_messageShown = true;
		GetTree().CallGroup("dormant_dogs", "Wake");

		MessageBox.Of(this).ShowMessage(
			"Careful!",
			"You are not alone",
			"There are creatures that can kill you. If you die, you will respawn at the last torch you lit.");
	}
}
