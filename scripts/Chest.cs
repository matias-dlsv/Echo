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
	[Export] public Texture2D KeyTexture;       // la llave que sale del cofre (hoja del tileset)
	[Export] public float StandDistance = 90f;  // cinemática: a cuántos px al costado se para el jugador
	[Export] public float CinematicZoom = 1.8f;
	[Export] public float SafeRadius = 170f;    // px: zona sin enemigos alrededor del cofre cerrado
	[Export] public float GlowEnergy = 0.6f;    // energía máxima de la luz cálida
	[Export] public float GlowNear = 160f;      // px: a esta distancia o menos brilla al máximo
	[Export] public float GlowFar = 460f;       // px: más lejos que esto está apagada

	// Cofre final de Level3: da la llave maestra (morada y más grande) en vez de una llave común
	[Export] public bool GivesMasterKey;
	[Export] public Shader MasterShader;        // cuerpo morado con detalles dorados
	[Export] public AudioStream RewardSound;    // jingle al aparecer la llave maestra
	[Export] public float GlowScale = 1f;       // tamaño de la luz (el cofre final ilumina toda su sala)
	[Export] public Color GlowColor = new(1f, 0.78f, 0.45f);
	[Export] public Color CarpetColor = Colors.White;
	[Export] public float CarpetScale = 1f;

	private const int OpenFrame = 7;       // la hoja tiene 8 cuadros: 0 cerrado, 7 abierto
	private const float OpenTime = 0.8f;

	private bool _opened;
	private Sprite2D _sprite;
	private PointLight2D _glow;
	private Player _player;

	protected override string DefaultPrompt => "Press E to open";
	protected override bool CanInteract => !_opened;

	public override void _Ready()
	{
		base._Ready();
		AddToGroup("chests");
		_sprite = GetNode<Sprite2D>("Sprite");
		_glow = GetNode<PointLight2D>("Glow");
		_glow.Color = GlowColor;
		_glow.TextureScale = GlowScale;

		var carpet = GetNode<Sprite2D>("Carpet");
		carpet.Modulate = CarpetColor;
		carpet.Scale = Vector2.One * CarpetScale;
		if (GivesMasterKey && MasterShader != null) _sprite.Material = new ShaderMaterial { Shader = MasterShader };
	}

	// La luz cálida crece al acercarse el jugador; abierto, queda a media intensidad. La del cofre final pulsa suave.
	public override void _Process(double delta)
	{
		base._Process(delta);

		_player ??= GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null) return;

		float t = 1f - Mathf.Clamp((GlobalPosition.DistanceTo(_player.GlobalPosition) - GlowNear) / (GlowFar - GlowNear), 0f, 1f);
		float pulse = GivesMasterKey ? 0.85f + 0.15f * Mathf.Sin(Time.GetTicksMsec() / 600f) : 1f;
		_glow.Energy = GlowEnergy * t * pulse * (_opened ? 0.5f : 1f);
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
		_ = Cinematic.Play(this, Player, GlobalPosition, CinematicZoom, StandDistance, Open, lightFocus: GivesMasterKey);
	}

	// Parte de la cinemática: se abre, suma la llave y avisa con un mensaje (silencioso: ya suena la llave)
	private async Task Open()
	{
		Tween opening = SetOpened(animate: true);
		Sprite2D key = ShowKey();
		if (GivesMasterKey) Player.SetMasterKey(true);
		else Player.AddKey();
		GetNode<SaveGame>("/root/SaveGame").MarkKeyCollected(this);

		AudioManager audio = GetNode<AudioManager>("/root/AudioManager");
		audio.PlaySound(OpenSound);
		audio.PlaySound(KeySound);

		if (GivesMasterKey)
		{
			await Cinematic.Wait(this, 0.4);
			audio.PlaySound(RewardSound);
		}

		await ToSignal(opening, Tween.SignalName.Finished);
		await FadeKey(key);
		if (GivesMasterKey)
			await Cinematic.ShowMessage(this,
				"Chest opened",
				"You found the master key!",
				"It unlocks the sealed door that leads to the stairs.",
				silent: true);
		else
			await Cinematic.ShowMessage(this,
				"Chest opened",
				"You found a key!",
				"Gather all the keys to open the exit door.",
				silent: true);
	}

	// La llave sale del cofre mientras se abre la tapa: sube y queda flotando sin sombreado (se ve en la oscuridad)
	private Sprite2D ShowKey()
	{
		var key = new Sprite2D
		{
			Texture = new AtlasTexture { Atlas = KeyTexture, Region = new Rect2(145.6f, 147f, 14.4f, 13f) },
			TextureFilter = TextureFilterEnum.Nearest,
			Position = new Vector2(0f, -4f),
			Scale = Vector2.One * 0.6f * (GivesMasterKey ? 1.5f : 1f),
			ZIndex = 1,
			Modulate = GivesMasterKey ? new Color(0.75f, 0.45f, 1f, 0f) : new Color(1, 1, 1, 0),
			Material = new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded }
		};
		AddChild(key);

		Tween rise = Cinematic.NewTween(this).SetParallel();
		rise.TweenProperty(key, "modulate:a", 1f, 0.25f).SetDelay(0.3f);
		rise.TweenProperty(key, "position:y", -17f, 0.7f).SetDelay(0.3f).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.Out);
		rise.TweenProperty(key, "scale", Vector2.One * 0.9f * (GivesMasterKey ? 1.5f : 1f), 0.7f).SetDelay(0.3f);
		return key;
	}

	// Tras abrirse, la llave se queda un momento y se desvanece antes del mensaje
	private async Task FadeKey(Sprite2D key)
	{
		Tween fade = Cinematic.NewTween(this);
		fade.TweenInterval(0.5f);
		fade.TweenProperty(key, "modulate:a", 0f, 0.35f);
		await ToSignal(fade, Tween.SignalName.Finished);
		key.QueueFree();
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
