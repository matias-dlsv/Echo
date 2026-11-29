using Godot;
using System.Linq;

// Clase base de los enemigos: árbol de decisión, movimiento con steering, pathfinding, patrulla y reinicio.
// Cada enemigo hijo arma su árbol en BuildBrain() y usa las acciones de movimiento de aquí.
//
//   Velocity Computation: Seek/Arrive calculan la velocidad deseada, Steer la alcanza con una aceleración
//                         máxima y el avoidance del NavigationAgent2D la corrige para no chocar con otros
//                         enemigos (señal VelocityComputed).
//   Pathfinding:          NavigationAgent2D sobre la malla que hornea NavigationBaker en cada nivel.
//   Decision Trees:       DecisionNode; el árbol se recorre cada frame en _PhysicsProcess.
//
// Profundidad: el origen de cada enemigo está en sus PIES (como si el juego fuera 3D visto desde arriba).
// El ataque y el orden de dibujo se calculan con los pies del enemigo y los del jugador.
public abstract partial class Enemy : CharacterBody2D
{
	[ExportGroup("Movimiento")]
	[Export] public float Speed = 200f;          // velocidad máxima (px/s)
	[Export] public float Acceleration = 1200f;  // cuánto puede cambiar la velocidad por segundo
	[Export] public float SlowRadius = 60f;      // Arrive: empieza a frenar a esta distancia del destino

	[ExportGroup("Patrulla")]
	[Export] public float PatrolPause = 1.5f;    // segundos que se detiene en cada punto de la ruta

	[ExportGroup("Ataque")]
	[Export] public float AttackReach = 60f;     // alcance del ataque hacia los lados (px, en el piso)
	[Export] public float AttackDepth = 28f;     // alcance hacia arriba/abajo: menor, porque el piso se ve "aplastado"
	[Export] public float GraceTime = 2.5f;      // tras morir el jugador, segundos en que no ataca

	protected Player Player;
	protected Vector2 HomePosition;              // dónde empieza; vuelve aquí al reiniciar
	protected NavigationAgent2D Agent;
	protected Vector2[] Route;                   // ruta de patrulla: los Marker2D hijos, en orden (puede estar vacía)

	private DecisionNode _brain;
	private float _graceTimer;

	private int _routeIndex;
	private float _waitTimer;                    // pausa en un punto de la ruta o al deambular
	private Vector2 _wanderPoint;

	private float _stuckTimer;
	private Vector2 _stuckCheckPos;

	private const float RepathDistance = 32f;    // solo pide un camino nuevo si el destino se movió esto
	private const float ReachTolerance = 64f;    // un camino "llega" si termina a esta distancia del objetivo
	private const float StuckTime = 1.5f;        // si en este tiempo avanza menos de StuckDistance, se rinde
	private const float StuckDistance = 20f;

	public override void _Ready()
	{
		HomePosition = GlobalPosition;
		_wanderPoint = HomePosition;
		AddToGroup("resettable");

		Agent = GetNode<NavigationAgent2D>("NavigationAgent2D");
		Agent.TargetPosition = HomePosition;  // sin esto apunta a (0, 0) y el primer camino iría ahí
		Agent.MaxSpeed = Speed;
		Agent.VelocityComputed += OnVelocityComputed;

		// Los marcadores se mueven con el enemigo: se guardan sus posiciones globales al empezar
		Route = GetChildren().OfType<Marker2D>().Select(m => m.GlobalPosition).ToArray();
		_brain = BuildBrain();
	}

	// Cada enemigo define su árbol de decisión
	protected abstract DecisionNode BuildBrain();

	public override void _PhysicsProcess(double delta)
	{
		// La malla de navegación se sincroniza en el primer frame de física: antes no hay caminos
		if (NavigationServer2D.MapGetIterationId(Agent.GetNavigationMap()) == 0) return;

		float dt = (float)delta;
		if (Player == null) FindPlayer();
		_graceTimer = Mathf.Max(0f, _graceTimer - dt);
		_brain.Run(dt);
		SortWithPlayer();
	}

	// Orden de dibujo según la profundidad: el jugador tiene z_index 1 y va antes en el árbol de la escena.
	// Si los pies del enemigo están más abajo que los del jugador, está "delante": z 1 (se dibuja encima);
	// si no, z 0 (el jugador lo tapa). Es lo mismo que haría el y-sort de Godot, pero sin cambiar
	// el orden del resto de objetos del nivel.
	private void SortWithPlayer()
	{
		if (Player != null) ZIndex = GlobalPosition.Y > Player.FeetPosition.Y ? 1 : 0;
	}

	// Los cuerpos del jugador y del enemigo no chocan entre sí (excepción en ambos sentidos): el enemigo
	// choca con los pies y el jugador con todo el cuerpo, y si chocaran el enemigo quedaría pegado a la
	// cabeza del jugador sin alcanzarlo. El ataque lo decide la elipse en el piso, no el choque.
	private void FindPlayer()
	{
		Player = GetTree().GetFirstNodeInGroup("player") as Player;
		if (Player == null) return;
		AddCollisionExceptionWith(Player);
		Player.AddCollisionExceptionWith(this);
	}

	// ---------- Preguntas comunes para los árboles ----------

	// El jugador no existe, está muriendo o acaba de reaparecer: no hay a quién atacar
	protected bool PlayerUnavailable => Player == null || Player.IsDying || _graceTimer > 0f;

	// El jugador está dentro de la luz de una antorcha encendida: zona segura, los enemigos no atacan
	protected bool PlayerSheltered => Torch.Shelters(GetTree(), Player.FeetPosition);

	// Distancias y persecuciones se miden entre pies (los del enemigo son su origen)
	protected float DistanceToPlayer => GlobalPosition.DistanceTo(Player.FeetPosition);

	// Los pies del jugador están dentro de la elipse de ataque, dibujada en el piso alrededor de los pies del enemigo.
	// Así acercarse por arriba (detrás de su cabeza) no cuenta: solo importa la distancia en el piso.
	// Si el jugador va pegado al muro de abajo, sus pies quedan fuera de la malla (que deja margen) y el enemigo
	// no llega a la elipse: se mide hasta el punto de la malla más cercano a sus pies.
	protected bool PlayerInAttackRange
	{
		get
		{
			Vector2 feet = NavigationServer2D.MapGetClosestPoint(Agent.GetNavigationMap(), Player.FeetPosition);
			Vector2 d = feet - GlobalPosition;
			return d.X * d.X / (AttackReach * AttackReach) + d.Y * d.Y / (AttackDepth * AttackDepth) <= 1f;
		}
	}

	// Oye un ruido si está dentro del radio y hay un camino hasta su origen no mucho más largo: no oye a través
	// de muros ni desde otra sala unida solo por una puerta
	protected bool CanHear(Vector2 origin, float radius) =>
		GlobalPosition.DistanceTo(origin) <= radius && HasPathTo(origin, radius * 1.5f);

	// ¿Hay un camino por la malla hasta el punto, y no más largo que maxLength?
	protected bool HasPathTo(Vector2 target, float maxLength)
	{
		Vector2[] path = NavigationServer2D.MapGetPath(Agent.GetNavigationMap(), GlobalPosition, target, true);
		if (path.Length == 0 || path[^1].DistanceTo(target) > ReachTolerance) return false;

		float length = 0f;
		for (int i = 1; i < path.Length; i++) length += path[i - 1].DistanceTo(path[i]);
		return length <= maxLength;
	}

	// ---------- Velocity Computation (steering + avoidance) ----------

	// Seek: velocidad deseada = directo al objetivo a máxima velocidad
	protected Vector2 Seek(Vector2 target, float speed) =>
		(target - GlobalPosition).Normalized() * speed;

	// Arrive: como Seek, pero frena al acercarse para no pasarse
	protected Vector2 Arrive(Vector2 target, float speed)
	{
		float distance = GlobalPosition.DistanceTo(target);
		return Seek(target, speed * Mathf.Min(1f, distance / SlowRadius));
	}

	// Acerca la velocidad a la deseada sin superar la aceleración máxima y se la pasa al avoidance,
	// que la corrige para no chocar con otros enemigos y mueve el cuerpo en OnVelocityComputed
	protected void Steer(Vector2 desired, float dt)
	{
		Agent.Velocity = Velocity.MoveToward(desired, Acceleration * dt);
	}

	protected void Stop(float dt) => Steer(Vector2.Zero, dt);

	// Detenerse en seco (sin frenar de a poco)
	protected void Halt()
	{
		Velocity = Vector2.Zero;
		Agent.Velocity = Vector2.Zero;
	}

	private void OnVelocityComputed(Vector2 safeVelocity)
	{
		Velocity = RespectsSafeZones ? Chest.KeepOut(GetTree(), GlobalPosition, Torch.KeepOut(GetTree(), GlobalPosition, safeVelocity)) : safeVelocity;
		MoveAndSlide();
	}

	// Los enemigos no entran a la luz de las antorchas; el slime (trampa con ruta fija) lo desactiva
	protected virtual bool RespectsSafeZones => true;

	// ---------- Pathfinding ----------

	// Avanza por el camino hacia el objetivo. Devuelve true al llegar, o si lleva un rato sin poder avanzar
	// (otro enemigo le tapa el paso): así nunca se queda atascado para siempre.
	protected bool MoveAlongPath(Vector2 target, float speed, float dt)
	{
		if (Agent.TargetPosition.DistanceTo(target) > RepathDistance)
		{
			Agent.TargetPosition = target;
			ResetStuckCheck();
		}

		if (Agent.IsNavigationFinished() || IsStuck(dt))
		{
			Stop(dt);
			return true;
		}

		// En el último tramo frena (Arrive); en los demás va a toda velocidad hacia la siguiente esquina (Seek)
		Vector2 next = Agent.GetNextPathPosition();
		bool lastStretch = Agent.DistanceToTarget() <= SlowRadius;
		Steer(lastStretch ? Arrive(next, speed) : Seek(next, speed), dt);
		return false;
	}

	private bool IsStuck(float dt)
	{
		_stuckTimer += dt;
		if (_stuckTimer < StuckTime) return false;

		bool stuck = GlobalPosition.DistanceTo(_stuckCheckPos) < StuckDistance;
		ResetStuckCheck();
		return stuck;
	}

	private void ResetStuckCheck()
	{
		_stuckTimer = 0f;
		_stuckCheckPos = GlobalPosition;
	}

	// ---------- Patrulla ----------

	// Recorre la ruta punto por punto, con una pausa en cada uno. Va con pathfinding, así también vuelve a ella.
	protected void Patrol(float speed, float dt)
	{
		if (Waiting(dt)) return;
		if (MoveAlongPath(Route[_routeIndex], speed, dt))
		{
			_routeIndex = (_routeIndex + 1) % Route.Length;
			_waitTimer = PatrolPause;
		}
	}

	// Deambula: camina a puntos al azar cerca de su lugar, con pausas de duración variable
	protected void Wander(float radius, float speed, float dt)
	{
		if (Waiting(dt)) return;
		if (MoveAlongPath(_wanderPoint, speed, dt))
		{
			_wanderPoint = HomePosition + Vector2.FromAngle(GD.Randf() * Mathf.Tau) * GD.Randf() * radius;
			_waitTimer = (float)GD.RandRange(PatrolPause, PatrolPause * 2f);
		}
	}

	// Se queda quieto unos segundos (lo descuenta Waiting)
	protected void Pause(float seconds) => _waitTimer = seconds;

	// Descuenta la pausa; mientras dura, se queda quieto
	protected bool Waiting(float dt)
	{
		if (_waitTimer <= 0f) return false;
		_waitTimer -= dt;
		Stop(dt);
		return true;
	}

	// ---------- Reinicio (grupo "resettable", lo llama el Player al morir) ----------
	public virtual void ResetToDefault()
	{
		GlobalPosition = HomePosition;
		Halt();
		Agent.TargetPosition = HomePosition;
		_graceTimer = GraceTime;
		_routeIndex = 0;
		_waitTimer = 0f;
		_wanderPoint = HomePosition;
		ResetStuckCheck();
	}
}
