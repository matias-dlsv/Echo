using Godot;

// Cartel: se lee con E cuando el jugador quiere. El mensaje pausa el juego hasta cerrarlo con E.
// Mientras no se haya leído, flota un "!" encima para que se note que es un cartel.
public partial class Sign : Interactable
{
	[Export] public string Title = "";
	[Export] public string Subtitle = "";
	[Export(PropertyHint.MultilineText)] public string Body = "";

	private Label _marker;

	protected override string DefaultPrompt => "Presiona E para leer";

	public override void _Ready()
	{
		base._Ready();

		// El "!" sube y baja suave
		_marker = GetNode<Label>("Marker");
		Tween bob = CreateTween().SetLoops();
		bob.TweenProperty(_marker, "position:y", _marker.Position.Y - 4f, 0.6f).SetTrans(Tween.TransitionType.Sine);
		bob.TweenProperty(_marker, "position:y", _marker.Position.Y, 0.6f).SetTrans(Tween.TransitionType.Sine);
	}

	protected override void Interact()
	{
		_marker.Hide();  // ya leído
		MessageBox.Of(this).ShowMessage(Title, Subtitle, Body);
	}
}
