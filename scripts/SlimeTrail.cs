using Godot;

// Mancha de la estela del slime: al tocarla te deja lento un tiempo fijo (aunque salgas de ella) y se desvanece sola.
// La crea Slime en código; se borra al terminar su tiempo o al morir el jugador (grupo "resettable").
public partial class SlimeTrail : Area2D
{
	public float SlowFactor = 0.3f;
	public float SlowTime = 3f;  // segundos que dura el frenado desde la última mancha tocada
	public float Lifetime = 3f;

	private const float Radius = 28f;

	public override void _Ready()
	{
		AddToGroup("resettable");
		Monitorable = false;
		ZIndex = -1;  // sobre el piso (también z -1, pero antes en el árbol) y debajo de todo lo demás
		AddChild(new CollisionShape2D { Shape = new CircleShape2D { Radius = Radius } });

		// Se desvanece y se borra
		Tween fade = CreateTween();
		fade.TweenProperty(this, "modulate:a", 0f, Lifetime).SetEase(Tween.EaseType.In);
		fade.TweenCallback(Callable.From(QueueFree));
	}

	public override void _Draw()
	{
		DrawCircle(Vector2.Zero, Radius, new Color(0.35f, 0.75f, 0.3f, 0.45f));
	}

	// Mientras sigas encima el tiempo se renueva; el frenado dura SlowTime desde que sales
	public override void _PhysicsProcess(double delta)
	{
		foreach (Node2D body in GetOverlappingBodies())
			if (body is Player p) p.SlowFor(SlowFactor, SlowTime);
	}

	public void ResetToDefault() => QueueFree();
}
