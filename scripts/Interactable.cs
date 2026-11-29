using Godot;

// Base de todo lo que se usa con E (llaves, puertas, cristales, carteles, cofres).
// Detecta al jugador en su zona, llama a Interact() al apretar E y pide el aviso "Presiona E para..." al MessageBox
public partial class Interactable : Area2D
{
	[Export] public bool ShowPrompt = true;
	[Export] public string PromptText = "";  // vacío = texto por defecto del objeto

	protected Player Player { get; private set; }  // el jugador, mientras esté dentro de la zona

	protected virtual string DefaultPrompt => "Presiona E para interactuar";
	protected virtual bool CanInteract => true;
	protected virtual void Interact() { }

	private bool _wasNear;  // si el aviso estaba pedido en el cuadro anterior

	public override void _Ready()
	{
		BodyEntered += body => { if (body is Player p) Player = p; };
		BodyExited += body => { if (body == Player) Player = null; };
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (Player == null || !CanInteract) return;
		if (!@event.IsActionPressed("interact") || @event.IsEcho()) return;

		GetViewport().SetInputAsHandled();
		Interact();
	}

	// Cerca: el objeto brilla suave y pide el aviso al MessageBox; al alejarse lo retira
	public override void _Process(double delta)
	{
		bool near = ShowPrompt && Player != null && CanInteract;
		Modulate = near ? Colors.White * (1.15f + 0.15f * Mathf.Sin(Time.GetTicksMsec() / 250f)) : Colors.White;

		if (near == _wasNear) return;
		_wasNear = near;

		MessageBox box = MessageBox.Of(this);
		if (near) box.ShowInteractPrompt(this, string.IsNullOrEmpty(PromptText) ? DefaultPrompt : PromptText);
		else box.HideInteractPrompt(this);
	}

	// Si el objeto desaparece con el jugador cerca (ej. una llave recogida), el aviso no puede quedar colgado
	public override void _ExitTree()
	{
		if (_wasNear) MessageBox.Of(this).HideInteractPrompt(this);
	}
}
