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
			"Encuentra la llave",
			"",
			"Busca la llave y presiona E para recogerla. Necesitarás reunir todas las llaves para abrir la puerta de salida.");
	}
}
