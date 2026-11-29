using Godot;

// Cofre con una llave: se abre una sola vez con E (sin indicador, se entiende solo).
// Al abrirlo suma la llave, queda abierto y avisa con un mensaje que pausa el juego.
public partial class Chest : Interactable
{
	[Export] public AudioStream OpenSound;
	[Export] public AudioStream KeySound;

	private bool _opened;
	private Sprite2D _lid;
	private Sprite2D _body;

	protected override string DefaultPrompt => "Presiona E para abrir";
	protected override bool CanInteract => !_opened;

	public override void _Ready()
	{
		base._Ready();
		_lid = GetNode<Sprite2D>("Lid");
		_body = GetNode<Sprite2D>("Body");
	}

	protected override void Interact()
	{
		Tween lift = SetOpened(animate: true);
		Player.AddKey();
		GetNode<SaveGame>("/root/SaveGame").MarkKeyCollected(this);

		AudioManager audio = GetNode<AudioManager>("/root/AudioManager");
		audio.PlaySound(OpenSound);
		audio.PlaySound(KeySound);

		// El mensaje pausa el juego, así que espera a que termine de abrirse (silencioso: ya suena la llave)
		lift.TweenCallback(Callable.From(() => MessageBox.Of(this).ShowMessage(
			"Cofre abierto",
			"Encontraste una llave",
			"Reúne todas las llaves para abrir la puerta de salida.",
			silent: true)));
	}

	// Deja el cofre abierto: la tapa sube y el cuerpo se oscurece. También lo usa SaveGame al continuar.
	public Tween SetOpened(bool animate = false)
	{
		_opened = true;
		_lid ??= GetNode<Sprite2D>("Lid");
		_body ??= GetNode<Sprite2D>("Body");

		var openLid = new Vector2(0, -9);
		_body.Modulate = new Color(0.5f, 0.5f, 0.5f);

		if (!animate)
		{
			_lid.Position = openLid;
			return null;
		}

		Tween tween = CreateTween();
		tween.TweenProperty(_lid, "position", openLid, 0.3f);
		return tween;
	}
}
