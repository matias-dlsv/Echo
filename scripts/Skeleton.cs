using Godot;

// Esqueleto (sentido: LUZ). Avanza hacia ti en la oscuridad y se congela cuando lo ilumina un echo.
// Tu luz normal no lo frena: solo el echo (o el cheat de luz total). Defiende un territorio alrededor
// de su lugar, y el echo ruidoso lo desarma: se desploma en huesos un rato y después vuelve a su sitio.
//
// Árbol de decisión (se recorre cada frame):
//   ¿Jugador no disponible (muriendo / recién reaparecido)?  sí → Quieto
//   ¿Está desarmado?  sí → Seguir en el suelo (y rearmarse al final)
//   ¿Lo ilumina un echo?  sí → Congelado (se detiene en seco y pausa la animación)
//   ¿Jugador a salvo en la luz de una antorcha?  sí → Volver con pathfinding (como si estuvieras fuera de rango)
//   ¿Jugador toca su zona de ataque?  sí → Atacar (mata)
//   ¿Despierto y el jugador dentro de su territorio?  sí → Perseguir con pathfinding
//   ¿Lejos de su lugar?  sí → Volver con pathfinding
//   → Quieto
public partial class Skeleton : Enemy
{
	[ExportGroup("Persecución")]
	[Export] public float AwakeRadius = 350f;      // despierta si estás a esta distancia (tu luz normal llega a ~185)
	[Export] public float TerritoryRadius = 700f;  // no te sigue más allá de esta distancia desde su lugar
	[Export] public float MaxPathLength = 1500f;   // si el camino real es más largo, no te persigue

	[ExportGroup("Desarme")]
	[Export] public float DisarmTime = 4f;  // segundos en el suelo tras el echo ruidoso

	private const float AwakeCheckInterval = 0.5f;  // el camino se revisa cada medio segundo, no cada frame
	private const float RebuildTime = 0.5f;         // los últimos segundos del desarme, se rearma
	private const float WalkRattleInterval = 0.4f;  // al caminar, un traqueteo corto cada tanto

	private AnimatedSprite2D _sprite;
	private AnimatedSprite2D _eyes;      // ojos rojos sin sombreado: se ven en la oscuridad (pista de que está ahí)
	private AudioStreamPlayer2D _bones;  // un clic de hueso al azar; varios seguidos suenan a traqueteo
	private bool _awake;
	private float _awakeTimer;
	private float _disarmTimer;
	private float _walkRattleTimer;
	private Vector2 _facing = Vector2.Down;

	public override void _Ready()
	{
		base._Ready();
		AddToGroup("listeners");
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_bones = GetNode<AudioStreamPlayer2D>("Bones");
		BuildEyes();
	}

	// Copia las animaciones del esqueleto usando la hoja de ojos (mismas regiones) y la pone encima, sin luz
	private void BuildEyes()
	{
		var eyesSheet = GD.Load<Texture2D>("res://assets/art/cute_fantasy/enemies/skeleton_eyes.png");
		var frames = new SpriteFrames();
		frames.RemoveAnimation("default");
		foreach (string anim in _sprite.SpriteFrames.GetAnimationNames())
		{
			frames.AddAnimation(anim);
			for (int i = 0; i < _sprite.SpriteFrames.GetFrameCount(anim); i++)
			{
				var atlas = (AtlasTexture)_sprite.SpriteFrames.GetFrameTexture(anim, i);
				frames.AddFrame(anim, new AtlasTexture { Atlas = eyesSheet, Region = atlas.Region });
			}
		}

		_eyes = new AnimatedSprite2D
		{
			SpriteFrames = frames,
			Modulate = new Color(1f, 0.15f, 0.1f),
			Material = new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded }
		};
		_sprite.AddChild(_eyes);
	}

	// Los ojos siguen la animación del esqueleto y se apagan si está congelado (iluminado) o desarmado
	public override void _Process(double delta)
	{
		_eyes.Animation = _sprite.Animation;
		_eyes.Frame = _sprite.Frame;
		_eyes.FlipH = _sprite.FlipH;
		_eyes.Visible = _disarmTimer <= 0f && !IsLit();
	}

	protected override DecisionNode BuildBrain()
	{
		var idle = DecisionNode.Do(dt => { Stop(dt); PlayAnimation("idle"); });

		var goHome = DecisionNode.Ask(() => GlobalPosition.DistanceTo(HomePosition) > 30f,
			DecisionNode.Do(dt => Walk(HomePosition, dt)),
			idle);

		// Si el jugador está muriendo no cambia la animación: así se ve el ataque completo
		return DecisionNode.Ask(() => PlayerUnavailable,
			DecisionNode.Do(Stop),
			DecisionNode.Ask(() => _disarmTimer > 0f,
				DecisionNode.Do(StayDisarmed),
				DecisionNode.Ask(IsLit,
					DecisionNode.Do(_ => Freeze()),
					DecisionNode.Ask(() => PlayerSheltered,
						goHome,
						DecisionNode.Ask(() => PlayerInAttackRange,
							DecisionNode.Do(_ => Attack()),
							DecisionNode.Ask(() => IsAwake() && PlayerInTerritory(),
								DecisionNode.Do(dt => Walk(Player.FeetPosition, dt)),
								goHome))))));
	}

	// Lo llama el Player con el echo ruidoso (grupo "listeners"): se desploma en huesos
	public void HearNoise(Vector2 origin, float radius)
	{
		if (_disarmTimer > 0f || !CanHear(origin, radius)) return;
		_disarmTimer = DisarmTime;
		_awake = false;
		Halt();
		_sprite.Play("collapse");
		Rattle(8);
	}

	// Iluminado: el echo del jugador lo alcanza, está activa la luz total, o la luz de una antorcha
	// cubre al propio esqueleto (si el jugador está a salvo, el esqueleto vuelve a su lugar)
	private bool IsLit() =>
		Cheats.FullLight || (Player.IsEchoBoosted && DistanceToPlayer <= Player.LightRadius)
		|| Torch.Shelters(GetTree(), GlobalPosition);

	private bool PlayerInTerritory() => Player.FeetPosition.DistanceTo(HomePosition) <= TerritoryRadius;

	// Despierta cuando el jugador está cerca y hay un camino corto hasta él (no a través de otra sala).
	// Ya despierto, sigue así mientras exista ese camino; el territorio decide hasta dónde te sigue.
	private bool IsAwake()
	{
		_awakeTimer -= (float)GetPhysicsProcessDeltaTime();
		if (_awakeTimer <= 0f)
		{
			_awakeTimer = AwakeCheckInterval;
			bool near = _awake || DistanceToPlayer <= AwakeRadius;
			bool wasAwake = _awake;
			_awake = near && HasPathTo(Player.FeetPosition, MaxPathLength);
			if (_awake && !wasAwake) Rattle(4);  // despierta
		}
		return _awake;
	}

	// ---------- Acciones ----------

	// En el suelo: la animación "collapse" termina en el montón de huesos; al final la reproduce al revés
	private void StayDisarmed(float dt)
	{
		Halt();
		float before = _disarmTimer;
		_disarmTimer -= dt;
		if (before > RebuildTime && _disarmTimer <= RebuildTime)
		{
			_sprite.PlayBackwards("collapse");
			Rattle(4);
		}
	}

	private void WalkRattle(float dt)
	{
		_walkRattleTimer -= dt;
		if (_walkRattleTimer > 0f) return;
		_walkRattleTimer = WalkRattleInterval;
		Rattle(2);
	}

	// Traqueteo de huesos: varios clics al azar muy seguidos
	private void Rattle(int clicks)
	{
		Tween tween = CreateTween();
		for (int i = 0; i < clicks; i++)
		{
			tween.TweenCallback(Callable.From(() => _bones.Play()));
			tween.TweenInterval(0.06f);
		}
	}

	private void Freeze()
	{
		Halt();
		_sprite.Pause();
	}

	private void Attack()
	{
		Halt();
		_facing = Player.GlobalPosition - GlobalPosition;
		PlayAnimation("attack");
		Player.TakeHit();
	}

	private void Walk(Vector2 target, float dt)
	{
		MoveAlongPath(target, Speed, dt);
		if (Velocity.Length() > 10f)
		{
			_facing = Velocity;
			WalkRattle(dt);
		}
		PlayAnimation(Velocity.Length() > 10f ? "walk" : "idle");
	}

	public override void ResetToDefault()
	{
		base.ResetToDefault();
		_awake = false;
		_awakeTimer = 0f;
		_disarmTimer = 0f;
		_facing = Vector2.Down;
		PlayAnimation("idle");
	}

	// Elige la animación por dirección: "_right" (volteada para la izquierda), "_up" o "_down"
	private void PlayAnimation(string prefix)
	{
		string suffix;
		if (Mathf.Abs(_facing.X) > Mathf.Abs(_facing.Y))
		{
			suffix = "_right";
			_sprite.FlipH = _facing.X < 0f;
		}
		else
		{
			suffix = _facing.Y < 0f ? "_up" : "_down";
		}
		_sprite.Play(prefix + suffix);
	}
}
