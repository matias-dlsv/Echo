using Godot;

// Zona del tutorial (sobre el punto de llegada de la sala): la primera vez que entra el jugador, explica cómo recoger la llave.
public partial class KeyTutorialTrigger : Area2D
{
	private bool _messageShown = false;

	public override void _Ready()
	{
		BodyEntered += OnBodyEntered;
	}

	private void OnBodyEntered(Node2D body)
	{
		// Solo se activa cuando entra el jugador
		if (body is not Player || _messageShown)
			return;

		_messageShown = true;

		MessageBox.Of(this).ShowMessage(
			"Find the key",
			"",
			"Look for the key and press E to pick it up. You will need to gather all the keys to open the exit door.");
	}
}
