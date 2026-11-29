using Godot;

// Perro (sentido: OÍDO). Patrulla o deambula; el ruido (echo ruidoso) lo hace correr hasta el punto,
// donde busca alerta: si estás cerca te persigue. Muerde si tocas su cuerpo.
//
// Árbol de decisión (se recorre cada frame):
//   ¿Jugador no disponible (muriendo / recién reaparecido)?  sí → Quieto
//   ¿Jugador dentro de la luz de una antorcha (zona segura)?  sí → Olvidar el ruido y seguir su rutina, sin atacar
//   ¿Jugador toca su zona de mordida (y no está ya mordiendo)?  sí → Morder (mata, no se puede esquivar)
//   ¿Está cargando o mordiendo?  sí → Continuar la acción
//   ¿Oyó un ruido?  sí → Cargar: gruñe 1 s y después corre al punto
//   ¿Está persiguiendo al jugador?  sí → ¿Lo perdió (lejos) o se acabó el tiempo?  sí → Dejar de perseguir
//                                                                               no → Perseguir con pathfinding
//   ¿Está investigando un ruido?  sí → ¿Jugador cerca (alerta si ya llegó, más corto si va corriendo)?  sí → Empezar a perseguir
//                                      no → ¿Llegó (o no puede acercarse más)?  sí → Buscar alrededor
//                                                                              no → Correr al ruido
//   ¿Tiene ruta?  sí → Patrullar  /  no → Deambular cerca de su lugar
public partial class Dog : Enemy
{
	private enum Action { None, Windup, Bite }

	[ExportGroup("Ruido")]
	[Export] public float WindupTime = 1.0f;      // gruñe y carga antes de correr
	[Export] public float SearchTime = 4.0f;      // cuánto busca en el punto del ruido
	[Export] public float SearchRadius = 140f;    // qué tan lejos del ruido olfatea
	[Export] public float AlertRadius = 250f;     // en el punto del ruido, te detecta a esta distancia
	[Export] public float CloseRadius = 120f;     // corriendo al ruido, solo te detecta si pasas tan cerca
	[Export] public float LoseRadius = 450f;      // persiguiendo, te pierde a esta distancia
	[Export] public float ChaseTime = 4.0f;       // la persecución dura como máximo esto

	[ExportGroup("Patrulla")]
	[Export] public float WalkSpeedFactor = 0.35f;  // patrulla y búsqueda: fracción de Speed
	[Export] public float WanderRadius = 120f;      // sin ruta, deambula hasta esta distancia de su lugar
	[Export] public bool StartDormant = false;      // se queda quieto en su lugar (pero muerde) hasta que lo despierten con Wake()

	// Las grabaciones traen varios gruñidos seguidos: se toca solo un tramo (inicio y duración en segundos)
	[ExportGroup("Sonido")]
	[Export] public float GrowlFrom = 0f;     // al oír el ruido y cargar
	[Export] public float GrowlLength = 1.2f;
	[Export] public float SnarlFrom = 0f;     // al empezar a perseguir
	[Export] public float SnarlLength = 1.2f;

	private const float BiteTime = 0.4f;

	private Action _action = Action.None;
	private float _timer;

	// Memoria del ruido y de la persecución
	private bool _heardNoise;
	private Vector2 _noisePos;
	private bool _investigating;
	private bool _arrivedAtNoise;  // llegó al punto (o lo más cerca posible): ahora busca
	private Vector2 _searchPoint;
	private float _searchTimer;
	private bool _chasing;
	private float _chaseTimer;
	private bool _dormant;

	// Animación hecha por código (el dibujo es una sola imagen)
	private Sprite2D _sprite;
	private Vector2 _spriteBaseScale;
	private float _spriteBaseY;
	private float _animTime;
	private AudioStreamPlayer2D _growl;
	private AudioStreamPlayer2D _snarl;

	public override void _Ready()
	{
		base._Ready();
		AddToGroup("listeners");
		_dormant = StartDormant;
		if (_dormant) AddToGroup("dormant_dogs");
		_sprite = GetNode<Sprite2D>("Sprite2D");
		_spriteBaseScale = _sprite.Scale;
		_spriteBaseY = _sprite.Position.Y;
		_growl = GetNode<AudioStreamPlayer2D>("Growl");
		_snarl = GetNode<AudioStreamPlayer2D>("Snarl");
	}

	protected override DecisionNode BuildBrain()
	{
		float walkSpeed = Speed * WalkSpeedFactor;

		var routine = DecisionNode.Ask(() => _dormant,
			DecisionNode.Do(Stop),
			DecisionNode.Ask(() => Route.Length > 0,
				DecisionNode.Do(dt => Patrol(walkSpeed, dt)),
				DecisionNode.Do(dt => Wander(WanderRadius, walkSpeed, dt))));

		// En la luz de una antorcha olvida lo que oyó y sigue con su rutina, sin atacar
		var sheltered = DecisionNode.Do(dt =>
		{
			_heardNoise = false;
			_investigating = false;
			_chasing = false;
			if (_action == Action.Windup) _action = Action.None;
			routine.Run(dt);
		});

		var chase = DecisionNode.Ask(() => DistanceToPlayer > LoseRadius || _chaseTimer <= 0f,
			DecisionNode.Do(_ => _chasing = false),
			DecisionNode.Do(dt => { _chaseTimer -= dt; MoveAlongPath(Player.FeetPosition, Speed, dt); }));

		// Corriendo al ruido solo te ve si pasas muy cerca; al llegar (o buscando) te ve a AlertRadius
		var investigate = DecisionNode.Ask(() => DistanceToPlayer <= (_arrivedAtNoise ? AlertRadius : CloseRadius),
			DecisionNode.Do(_ => StartChase()),
			DecisionNode.Ask(() => _arrivedAtNoise,
				DecisionNode.Do(Search),
				DecisionNode.Do(RunToNoise)));

		return DecisionNode.Ask(() => PlayerUnavailable,
			// Si el jugador está muriendo, la mordida termina su animación
			DecisionNode.Do(dt => { Stop(dt); if (_action == Action.Bite) ProcessBite(dt); }),
			DecisionNode.Ask(() => PlayerSheltered,
				sheltered,
			DecisionNode.Ask(() => PlayerInAttackRange && _action != Action.Bite,
				DecisionNode.Do(_ => StartBite()),
				DecisionNode.Ask(() => _action != Action.None,
					DecisionNode.Do(ContinueAction),
					DecisionNode.Ask(() => _heardNoise,
						DecisionNode.Do(_ => StartWindup()),
						DecisionNode.Ask(() => _chasing,
							chase,
							DecisionNode.Ask(() => _investigating,
								investigate,
								routine)))))));
	}

	public override void _PhysicsProcess(double delta)
	{
		base._PhysicsProcess(delta);
		Animate((float)delta);
	}

	// Lo llama el Player con el echo ruidoso (grupo "listeners"). Persiguiendo o mordiendo no se distrae.
	public void HearNoise(Vector2 origin, float radius)
	{
		if (_chasing || _action == Action.Bite || !CanHear(origin, radius)) return;
		_dormant = false;
		_heardNoise = true;
		_noisePos = origin;
	}

	// Lo llama el tutorial (grupo "dormant_dogs") al avisar de los monstruos: empieza su ruta
	public void Wake() => _dormant = false;

	// ---------- Acciones ----------

	private void ContinueAction(float dt)
	{
		if (_action == Action.Windup) ProcessWindup(dt);
		else ProcessBite(dt);
	}

	// Mordida: el jugador muere al instante; el resto es la animación
	private void StartBite()
	{
		_action = Action.Bite;
		_timer = BiteTime;
		Halt();
		Face(Player.GlobalPosition - GlobalPosition);
		Player.TakeHit();
	}

	private void ProcessBite(float dt)
	{
		_timer -= dt;
		if (_timer <= 0f) _action = Action.None;
	}

	// Cargar: gruñe y se queda quieto mirando hacia el ruido
	private void StartWindup()
	{
		_heardNoise = false;
		_investigating = false;
		_action = Action.Windup;
		_timer = WindupTime;
		AudioManager.PlaySlice(_growl, GrowlFrom, GrowlLength);
	}

	private void ProcessWindup(float dt)
	{
		Stop(dt);
		Face(_noisePos - GlobalPosition);
		_timer -= dt;
		if (_timer > 0f) return;

		_action = Action.None;
		_investigating = true;
		_arrivedAtNoise = false;
		_searchPoint = _noisePos;
		_searchTimer = SearchTime;
	}

	// Corre al ruido rodeando paredes; si no se puede llegar, el agente se detiene en el punto más cercano
	private void RunToNoise(float dt)
	{
		if (MoveAlongPath(_noisePos, Speed, dt)) _arrivedAtNoise = true;
	}

	// Buscar: olfatea puntos al azar cerca del ruido; al acabar el tiempo vuelve a su ruta o a su lugar
	private void Search(float dt)
	{
		if (!Waiting(dt) && MoveAlongPath(_searchPoint, Speed * WalkSpeedFactor, dt))
		{
			_searchPoint = _noisePos + Vector2.FromAngle(GD.Randf() * Mathf.Tau) * GD.Randf() * SearchRadius;
			Pause(0.6f);  // olfatea un momento en cada punto
		}

		_searchTimer -= dt;
		if (_searchTimer <= 0f) _investigating = false;
	}

	private void StartChase()
	{
		_investigating = false;
		_chasing = true;
		_chaseTimer = ChaseTime;
		AudioManager.PlaySlice(_snarl, SnarlFrom, SnarlLength);
	}

	public override void ResetToDefault()
	{
		base.ResetToDefault();
		_action = Action.None;
		_heardNoise = false;
		_investigating = false;
		_chasing = false;
		_growl.Stop();
		_snarl.Stop();
	}

	// dog.png mira a la izquierda: se voltea cuando el objetivo está a la derecha.
	// Solo con un movimiento horizontal claro, para que no parpadee al ser empujado.
	private void Face(Vector2 dir)
	{
		if (Mathf.Abs(dir.X) > 40f) _sprite.FlipH = dir.X > 0f;
	}

	// ---------- Animación por código ----------
	// Respira quieto, olfatea al buscar, camina o corre (balanceo y rebote según la velocidad),
	// se encoge y tiembla al cargar, y se lanza al morder
	private void Animate(float dt)
	{
		_animTime += dt;
		Vector2 scale;
		float rotation = 0f;
		float bob = 0f;
		float lunge = 0f;
		float speed = Velocity.Length();

		if (_action == Action.Windup)
		{
			scale = new Vector2(1.12f, 0.85f);
			rotation = 0.05f * Mathf.Sin(_animTime * 40f);
		}
		else if (_action == Action.Bite)
		{
			scale = Vector2.One;
			lunge = 24f * Mathf.Sin((1f - _timer / BiteTime) * Mathf.Pi);
		}
		else if (speed > 20f)
		{
			Face(Velocity);
			float run = Mathf.Clamp(speed / Speed, 0f, 1f);  // 0 = caminando lento, 1 = corriendo
			float step = _animTime * Mathf.Lerp(8f, 18f, run);
			rotation = Mathf.Lerp(0.05f, 0.12f, run) * Mathf.Sin(step);
			bob = Mathf.Lerp(2f, 8f, run) * Mathf.Abs(Mathf.Sin(step));
			scale = new Vector2(1f + 0.06f * run, 1f - 0.04f * run);  // se estira un poco al correr
		}
		else if (_investigating)
		{
			scale = new Vector2(1f, 1f + 0.04f * Mathf.Sin(_animTime * 18f));  // olfatea rápido
		}
		else
		{
			scale = new Vector2(1f, 1f + 0.03f * Mathf.Sin(_animTime * 2.5f));  // respira
		}

		float facing = _sprite.FlipH ? 1f : -1f;  // hacia dónde mira, para la mordida
		_sprite.Scale = _spriteBaseScale * scale;
		_sprite.Rotation = rotation;
		_sprite.Position = new Vector2(lunge * facing, _spriteBaseY - bob);
	}
}
