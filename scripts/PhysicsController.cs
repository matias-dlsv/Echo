using Godot;

// Componente de FÍSICA: mueve el cuerpo del jugador, aplica la lentitud de las telarañas y teletransporta.
public partial class PhysicsController : Node
{
	[Export] public float Speed = 300.0f;

	public Vector2 LastDirection { get; private set; } = Vector2.Right;
	// 1 = velocidad normal; vale el más lento entre la telaraña que pisas y el frenado temporal de la baba
	public float SlowFactor => Mathf.Min(_zoneFactor, _timedSlowLeft > 0f ? _timedFactor : 1f);
	public bool IsMoving => _body.Velocity != Vector2.Zero;

	private CharacterBody2D _body;
	private int _slowZones;  // cuántas telarañas te están frenando a la vez
	private float _zoneFactor = 1f;
	private float _timedFactor = 1f;   // frenado temporal (baba del slime)
	private float _timedSlowLeft;      // segundos que le quedan

	public override void _Ready()
	{
		_body = GetParent<CharacterBody2D>();
	}

	// Calcula la velocidad según la dirección pedida
	public void SetDirection(Vector2 direction)
	{
		_timedSlowLeft = Mathf.Max(0f, _timedSlowLeft - (float)GetPhysicsProcessDeltaTime());
		if (direction != Vector2.Zero)
		{
			float slow = Cheats.Invincible ? 1f : SlowFactor;  // el cheat de invencibilidad ignora las telarañas
			_body.Velocity = direction * Speed * slow * (Cheats.FastMove ? 3f : 1f);
			LastDirection = direction;
		}
		else
		{
			_body.Velocity = Vector2.Zero;
		}
	}

	// Mueve el cuerpo y lo desliza contra paredes
	public void Move()
	{
		_body.MoveAndSlide();
	}

	public void EnterSlow(float factor)
	{
		_slowZones++;
		_zoneFactor = factor;
	}

	public void ExitSlow()
	{
		_slowZones = Mathf.Max(0, _slowZones - 1);
		if (_slowZones == 0) _zoneFactor = 1f;
	}

	// Frena por un tiempo fijo aunque salgas de la mancha; tocar otra renueva el tiempo
	public void SlowFor(float factor, float seconds)
	{
		_timedFactor = factor;
		_timedSlowLeft = seconds;
	}

	public void ClearTimedSlow() => _timedSlowLeft = 0f;

	public void TeleportTo(Vector2 globalPos)
	{
		_body.GlobalPosition = globalPos;
		_body.Velocity = Vector2.Zero;
		_body.GetNodeOrNull<Camera2D>("Camera2D")?.ResetSmoothing();  // que la cámara no "viaje" hasta ahí
	}
}
