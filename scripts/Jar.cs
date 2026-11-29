using Godot;

// Jarrón: se rompe cuando los pies del jugador lo pisan. El ruido atrae a los perros cercanos
// (el esqueleto no lo oye: es solo una trampa). Al morir el jugador vuelve a estar entero.
// El origen del nodo está en la base del jarrón, como en los enemigos.
public partial class Jar : Node2D
{
	[Export] public float NoiseRadius = 400f;   // hasta dónde llega el ruido (px)
	[Export] public float BreakReach = 45f;     // alcance de los pies del jugador hacia los lados (px)
	[Export] public float BreakDepth = 28f;     // y hacia arriba/abajo: menor, el piso se ve "aplastado"
	[Export] public Texture2D BrokenTexture;
	[Export] public AudioStream BreakSound;

	private Sprite2D _sprite;
	private Texture2D _wholeTexture;
	private Player _player;
	private bool _broken;

	public override void _Ready()
	{
		_sprite = GetNode<Sprite2D>("Sprite2D");
		_wholeTexture = _sprite.Texture;
		AddToGroup("resettable");
	}

	public override void _PhysicsProcess(double delta)
	{
		_player ??= GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null) return;

		// Orden de dibujo según la profundidad, igual que los enemigos
		ZIndex = GlobalPosition.Y > _player.FeetPosition.Y ? 1 : 0;

		if (_broken || _player.IsDying) return;

		Vector2 d = _player.FeetPosition - GlobalPosition;
		if (d.X * d.X / (BreakReach * BreakReach) + d.Y * d.Y / (BreakDepth * BreakDepth) <= 1f) Break();
	}

	// Se rompe: deja los trozos en el piso, suena y avisa solo a los perros
	private void Break()
	{
		_broken = true;
		_sprite.Texture = BrokenTexture;
		GetNode<AudioManager>("/root/AudioManager").PlaySound(BreakSound);
		SpawnShards();

		foreach (Node listener in GetTree().GetNodesInGroup("listeners"))
			if (listener is Dog dog) dog.HearNoise(GlobalPosition, NoiseRadius);
	}

	// Trozos que saltan y caen (partículas de un solo disparo, se borran al terminar)
	private void SpawnShards()
	{
		var shards = new CpuParticles2D
		{
			Position = new Vector2(0f, -24f),
			Emitting = true,
			OneShot = true,
			Explosiveness = 1f,
			Amount = 12,
			Lifetime = 0.7f,
			Direction = Vector2.Up,
			Spread = 80f,
			InitialVelocityMin = 120f,
			InitialVelocityMax = 280f,
			Gravity = new Vector2(0f, 900f),
			ScaleAmountMin = 4f,
			ScaleAmountMax = 9f,
			Color = new Color(0.6f, 0.35f, 0.22f)
		};
		AddChild(shards);
		shards.Finished += shards.QueueFree;
	}

	// Al morir el jugador vuelve entero
	public void ResetToDefault()
	{
		_broken = false;
		_sprite.Texture = _wholeTexture;
	}
}
