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
			"¡Cuidado!",
			"No estás solo",
			"Hay criaturas que pueden matarte. Si mueres, reaparecerás en la última antorcha que encendiste.");
	}
}
