using Godot;

// Mancha de la estela del slime: frena al jugador como una telaraña y se desvanece sola.
// La crea Slime en código; se borra al terminar su tiempo o al morir el jugador (grupo "resettable").
public partial class SlimeTrail : Area2D
{
	public float SlowFactor = 0.1f;
	public float Lifetime = 3f;

	private const float Radius = 28f;
	private Player _slowed;  // jugador al que está frenando ahora

	public override void _Ready()
	{
		AddToGroup("resettable");
		Monitorable = false;
		ZIndex = -1;  // sobre el piso (también z -1, pero antes en el árbol) y debajo de todo lo demás
		AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });

		BodyEntered += OnBodyEntered;
		BodyExited += OnBodyExited;

		// Se desvanece y se borra
		Tween fade = CreateTween();
		fade.TweenProperty(this, "modulate:a", 0f, Lifetime).SetEase(Tween.EaseType.In);
		fade.TweenCallback(Callable.From(QueueFree));
	}

	public override void _Draw()
	{
		DrawCircle(Vector2.Zero, Radius, new Color(0.35f, 0.75f, 0.3f, 0.45f));
	}

	private void OnBodyEntered(Node2D body)
	{
		if (body is not Player p || _slowed != null) return;
		_slowed = p;
		p.EnterSlow(SlowFactor);
	}

	private void OnBodyExited(Node2D body)
	{
		if (body == _slowed) Release();
	}

	// Si la mancha desaparece con el jugador encima, hay que soltarlo igual
	public override void _ExitTree() => Release();

	public void ResetToDefault() => QueueFree();

	private void Release()
	{
		_slowed?.ExitSlow();
		_slowed = null;
	}
}
