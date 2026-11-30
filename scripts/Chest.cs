using Godot;
using System.Threading.Tasks;

// Cofre con una llave: se abre una sola vez con E (sin indicador, se entiende solo).
// Al abrirlo (con una cinemática) suma la llave, queda abierto y avisa con un mensaje que pausa el juego.
// Mientras está cerrado, los enemigos no pueden acercarse (SafeRadius) para no estorbar la cinemática.
// Tiene una alfombra bajo el cofre y una luz cálida que solo se nota al acercarse (más tenue una vez abierto).
public partial class Chest : Interactable
{
	[Export] public AudioStream OpenSound;
	[Export] public AudioStream KeySound;
	[Export] public float StandDistance = 90f;  // cinemática: a cuántos px al costado se para el jugador
	[Export] public float CinematicZoom = 1.8f;
	[Export] public float SafeRadius = 170f;    // px: zona sin enemigos alrededor del cofre cerrado
	[Export] public float GlowEnergy = 0.6f;    // energía máxima de la luz cálida
	[Export] public float GlowNear = 160f;      // px: a esta distancia o menos brilla al máximo
	[Export] public float GlowFar = 460f;       // px: más lejos que esto está apagada

	private const int OpenFrame = 7;       // la hoja tiene 8 cuadros: 0 cerrado, 7 abierto
	private const float OpenTime = 0.8f;

	private bool _opened;
	private Sprite2D _sprite;
	private PointLight2D _glow;
	private Player _player;

	protected override string DefaultPrompt => "Presiona E para abrir";
	protected override bool CanInteract => !_opened;

	public override void _Ready()
	{
		base._Ready();
		AddToGroup("chests");
		_sprite = GetNode<Sprite2D>("Sprite");
		_glow = GetNode<PointLight2D>("Glow");
	}

	// La luz cálida crece al acercarse el jugador; abierto, queda a media intensidad
	public override void _Process(double delta)
	{
		base._Process(delta);

		_player ??= GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null) return;

		float t = 1f - Mathf.Clamp((GlobalPosition.DistanceTo(_player.GlobalPosition) - GlowNear) / (GlowFar - GlowNear), 0f, 1f);
		_glow.Energy = GlowEnergy * t * (_opened ? 0.5f : 1f);
	}

	// Corrige la velocidad de un enemigo para que no entre a la zona de ningún cofre cerrado
	public static Vector2 KeepOut(SceneTree tree, Vector2 position, Vector2 velocity)
	{
		foreach (Node node in tree.GetNodesInGroup("chests"))
			if (node is Chest { _opened: false } chest)
				velocity = Torch.PushOut(position, velocity, chest.GlobalPosition, chest.SafeRadius);
		return velocity;
	}

	protected override void Interact()
	{
		_opened = true;  // no se puede interactuar dos veces
		_ = Cinematic.Play(this, Player, GlobalPosition, CinematicZoom, StandDistance, Open);
	}

	// Parte de la cinemática: se abre, suma la llave y avisa con un mensaje (silencioso: ya suena la llave)
	private async Task Open()
	{
		Tween opening = SetOpened(animate: true);
		Player.AddKey();
		GetNode<SaveGame>("/root/SaveGame").MarkKeyCollected(this);

		AudioManager audio = GetNode<AudioManager>("/root/AudioManager");
		audio.PlaySound(OpenSound);
		audio.PlaySound(KeySound);

		await ToSignal(opening, Tween.SignalName.Finished);
		await Cinematic.ShowMessage(this,
			"Cofre abierto",
			"Encontraste una llave",
			"Reúne todas las llaves para abrir la puerta de salida.",
			silent: true);
	}

	// Deja el cofre abierto (cuadros de la hoja hasta el último). También lo usa SaveGame al continuar.
	public Tween SetOpened(bool animate = false)
	{
		_opened = true;
		_sprite ??= GetNode<Sprite2D>("Sprite");

		if (!animate)
		{
			_sprite.Frame = OpenFrame;
			return null;
		}

		Tween tween = CreateTween();
		tween.TweenProperty(_sprite, "frame", OpenFrame, OpenTime);
		return tween;
	}
}
