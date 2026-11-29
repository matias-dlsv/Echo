using Godot;

// Componente del PODER ECHO: va en el nodo PointLight2D del jugador.
// Agranda la luz en 3 niveles y decide cuál de ellos hace ruido (el que oye el perro).
public partial class EchoController : PointLight2D
{
	[Signal]
	public delegate void EchoActivatedEventHandler(Vector2 origin, float radius);
	[Signal]
	public delegate void EchoDeniedEventHandler();  // se apretó el ECHO durante el enfriamiento
	[Export] public float[] LightBoostMultipliers = { 1.5f, 2.5f, 4.0f };
	[Export] public float BoostDuration = 1.0f;
	[Export] public float TransitionTime = 0.15f;
	[Export] public int LoudEchoIndex = 2;            // cuál echo hace ruido (0 = primero, 2 = tercero)
	[Export] public float LightRadiusPerScale = 123f; // px globales de luz por cada 1.0 de TextureScale (estimación)
	[Export] public float ShortCooldown = 1.5f;       // espera tras el 1.º y el 2.º echo
	[Export] public float LongCooldown = 5f;          // espera tras el 3.º (el ruidoso)
	[Export] public Color WaveColor = new(0.3f, 1f, 0.65f);       // onda de los echos 1 y 2 (se ve más fría que el color real al mezclarse con el suelo)
	[Export] public Color LoudWaveColor = new(1f, 0.35f, 0.25f);  // onda del echo ruidoso
	[Export] public float WaveTime = 0.8f;            // lo que tarda la onda en llegar al borde
	[Export] public float FlickerAmount = 0.06f;      // parpadeo de la luz: fracción de su energía que varía
	[Export] public int DustCount = 25;               // partículas de polvo alrededor del jugador

	// true mientras dura un echo que hace ruido
	public bool IsEchoLoud { get; private set; }

	// Radio actual de la luz en px globales (crece con el echo)
	public float LightRadius => TextureScale * LightRadiusPerScale;

	// true mientras la luz está agrandada por un echo (cualquiera de los tres)
	public bool IsBoosted => TextureScale > _baseScale + 0.01f;

	private float _baseScale = 1f;
	private int _chargeIndex;
	public int EchoCount => _chargeIndex;

	// Enfriamiento: 1 = listo, 0 = recién usado
	public bool IsReady => _cooldownLeft <= 0f;
	public float CooldownRatio => _cooldownTotal <= 0f ? 1f : 1f - Mathf.Clamp(_cooldownLeft / _cooldownTotal, 0f, 1f);
	private float _cooldownLeft;
	private float _cooldownTotal;

	private float _baseEnergy;

	private PointLight2D _wave;  // anillo de luz que se expande con cada echo
	private Tween _waveTween;
	// Cuenta los ECHOS utilizados desde el último reinicio
	public int TotalEchoesUsed { get; private set; } = 0;

	// Indica si completó los tres ECHOS del tutorial
	public bool CompletedEchoTraining => TotalEchoesUsed >= 3;
	private Tween _tween;

	public override void _Ready()
	{
		_baseScale = TextureScale;
		_baseEnergy = Energy;
		CreateWave();
		CreateDust();
	}

	public override void _Process(double delta)
	{
		if (_cooldownLeft > 0f) _cooldownLeft -= (float)delta;

		// Parpadeo suave: dos senos de distinta frecuencia se ven irregulares sin ser bruscos
		float t = Time.GetTicksMsec() / 1000f;
		Energy = _baseEnergy * (1f + FlickerAmount * (Mathf.Sin(t * 7.3f) * 0.6f + Mathf.Sin(t * 12.9f + 1.7f) * 0.4f));
	}

	// Avisa que se apretó el ECHO sin estar listo (sonido e ícono parpadeando)
	public void Deny() => EmitSignal(SignalName.EchoDenied);

	// Lanza el siguiente echo. Devuelve true si este echo hace ruido.
	public bool Activate()
	{
		KillTween();

		bool loud = _chargeIndex == LoudEchoIndex;
		IsEchoLoud = loud;

		float target = _baseScale * LightBoostMultipliers[_chargeIndex];
		float echoRadius = target * LightRadiusPerScale;
		EmitSignal(SignalName.EchoActivated, GlobalPosition, echoRadius);

		_tween = CreateTween();
		_tween.TweenProperty(this, "texture_scale", target, TransitionTime);
		_tween.TweenInterval(BoostDuration);
		_tween.TweenProperty(this, "texture_scale", _baseScale, TransitionTime * 2);
		_tween.TweenCallback(Callable.From(() => { IsEchoLoud = false; }));

		// Enfriamiento corto entre ecos y largo tras el último del ciclo
		_cooldownTotal = _chargeIndex == LightBoostMultipliers.Length - 1 ? LongCooldown : ShortCooldown;
		_cooldownLeft = _cooldownTotal;

		StartWave(echoRadius, loud);

		_chargeIndex = (_chargeIndex + 1) % LightBoostMultipliers.Length;
		TotalEchoesUsed++;
		return loud;
	}

	// Vuelve todo al estado inicial (al morir)
	public void ResetEcho()
	{
		KillTween();
		TextureScale = _baseScale;
		IsEchoLoud = false;
		_chargeIndex = 0;
		_cooldownLeft = 0f;
		_waveTween?.Kill();
		_wave.Enabled = false;
	}

	// Polvo flotando alrededor del jugador, en coordenadas del mundo: solo se ve donde llega la luz
	private void CreateDust()
	{
		float radius = LightRadius / Mathf.Abs(GlobalScale.X);  // radio de la luz en unidades locales
		var dust = new CpuParticles2D
		{
			Amount = DustCount,
			Lifetime = 5f,
			Preprocess = 5f,
			LocalCoords = false,
			EmissionShape = CpuParticles2D.EmissionShapeEnum.Sphere,
			EmissionSphereRadius = radius,
			Direction = Vector2.Up,
			Spread = 180f,
			Gravity = Vector2.Zero,
			InitialVelocityMin = 1f,
			InitialVelocityMax = 4f,
			ScaleAmountMin = 1.5f,
			ScaleAmountMax = 3f,
			Color = new Color(1f, 0.9f, 0.8f, 0.5f)
		};
		AddChild(dust);
	}

	// Luz con forma de anillo (negro al centro, borde claro): al crecer parece una onda de sonar
	private void CreateWave()
	{
		var gradient = new Gradient
		{
			Offsets = new[] { 0f, 0.7f, 0.85f, 1f },
			Colors = new[] { Colors.Black, Colors.Black, Colors.White, Colors.Black }
		};
		var texture = new GradientTexture2D
		{
			Gradient = gradient,
			Fill = GradientTexture2D.FillEnum.Radial,
			FillFrom = new Vector2(0.5f, 0.5f),
			FillTo = new Vector2(1f, 0.5f),
			Width = 256,
			Height = 256
		};

		_wave = new PointLight2D
		{
			Texture = texture,
			Enabled = false,
			ShadowEnabled = ShadowEnabled,
			ShadowFilter = ShadowFilter,
			RangeItemCullMask = RangeItemCullMask,
			ShadowItemCullMask = ShadowItemCullMask
		};
		AddChild(_wave);
	}

	// La onda nace en el jugador y llega al radio del echo mientras se apaga; las dos primeras son cian como las runas; la ruidosa es roja y más fuerte
	private void StartWave(float radius, bool loud)
	{
		_waveTween?.Kill();

		// Radio en px globales = mitad de la textura (128) * escala de la luz * escala del jugador; el anillo brilla al 85 %
		float fullScale = radius / (0.85f * 128f * Mathf.Abs(GlobalScale.X));
		_wave.Color = loud ? LoudWaveColor : WaveColor;
		float energy = loud ? 2.5f : 1.2f;

		_wave.TextureScale = fullScale * 0.1f;
		_wave.Energy = energy;
		_wave.Enabled = true;

		_waveTween = CreateTween().SetParallel();
		_waveTween.TweenProperty(_wave, "texture_scale", fullScale, WaveTime).SetTrans(Tween.TransitionType.Quad).SetEase(Tween.EaseType.Out);
		_waveTween.TweenProperty(_wave, "energy", 0f, WaveTime);
		_waveTween.Chain().TweenCallback(Callable.From(() => _wave.Enabled = false));
	}

	private void KillTween()
	{
		if (_tween != null && _tween.IsValid())
		{
			_tween.Kill();
		}
	}
}
