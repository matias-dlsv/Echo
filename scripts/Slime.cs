using Godot;

// Slime (sentido: TERRITORIO). Trampa móvil: no persigue; recorre su ruta atravesando el camino y deja
// una estela larga que te deja lento unos segundos (SlimeTrail), para que otros monstruos te alcancen. Mata si lo tocas,
// pero es lento y se puede esquivar. La ruta son los Marker2D hijos (en orden); sin marcadores, se queda quieto.
//
// Árbol de decisión (se recorre cada frame):
//   ¿Jugador no disponible (muriendo / recién reaparecido)?  sí → Quieto
//   ¿Jugador toca su zona de ataque?  sí → Atacar (mata)
//   ¿Tiene ruta?  sí → Patrullar (con pathfinding)  /  no → Quieto
public partial class Slime : Enemy
{
	[ExportGroup("Estela")]
	[Export] public float TrailSpacing = 40f;      // cada cuántos px deja una mancha
	[Export] public float TrailLifetime = 6f;      // segundos que dura cada mancha
	[Export] public float TrailSlowFactor = 0.3f;  // velocidad del jugador tras tocar la baba (0.3 = al 30 %)
	[Export] public float TrailSlowTime = 3f;      // segundos que dura el frenado tras tocarla

	[ExportGroup("Sonido")]
	[Export] public float SquishInterval = 0.9f;  // segundos entre chapoteos al moverse (solo se oye de cerca)

	private AnimatedSprite2D _sprite;
	private Vector2 _lastTrailPos;
	private AudioStreamPlayer2D _squish;
	private float _squishTimer;

	public override void _Ready()
	{
		base._Ready();
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_lastTrailPos = GlobalPosition;
		_squish = GetNode<AudioStreamPlayer2D>("Squish");
	}

	protected override bool RespectsSafeZones => false;

	protected override DecisionNode BuildBrain()
	{
		return DecisionNode.Ask(() => PlayerUnavailable,
			DecisionNode.Do(Stop),
			DecisionNode.Ask(() => PlayerInAttackRange,
				DecisionNode.Do(_ => Player.TakeHit()),
				DecisionNode.Ask(() => Route.Length > 0,
					DecisionNode.Do(dt => Patrol(Speed, dt)),
					DecisionNode.Do(Stop))));
	}

	public override void _PhysicsProcess(double delta)
	{
		base._PhysicsProcess(delta);
		_sprite.Play(Velocity.Length() > 10f ? "move" : "idle");
		if (Mathf.Abs(Velocity.X) > 10f) _sprite.FlipH = Velocity.X < 0f;
		LeaveTrail();
		Squish((float)delta);
	}

	// Chapoteo cada SquishInterval segundos mientras se mueve
	private void Squish(float dt)
	{
		if (Velocity.Length() <= 10f) return;
		_squishTimer -= dt;
		if (_squishTimer > 0f) return;
		_squishTimer = SquishInterval;
		_squish.Play();
	}

	// Deja una mancha cada TrailSpacing px recorridos
	private void LeaveTrail()
	{
		if (GlobalPosition.DistanceTo(_lastTrailPos) < TrailSpacing) return;
		_lastTrailPos = GlobalPosition;

		var trail = new SlimeTrail { SlowFactor = TrailSlowFactor, SlowTime = TrailSlowTime, Lifetime = TrailLifetime };
		GetParent().AddChild(trail);
		trail.GlobalPosition = GlobalPosition;
	}

	public override void ResetToDefault()
	{
		base.ResetToDefault();
		_lastTrailPos = GlobalPosition;
	}
}
