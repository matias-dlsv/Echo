
using Godot;

// Runa del suelo que brilla cuando la alcanza un ECHO.
// Modo nuevo (GlowMask asignado): runa grabada en el piso; con el ECHO una capa de brillo suave, del color
// que le dé RuneDoor (las del puzzle) o apenas visible (los señuelos). Modo viejo (Level3): cambia de textura.
public partial class RuneTile : Area2D
{
	[Export] public Texture2D CarvedTexture;
	[Export] public Texture2D GlowTexture;
	[Export] public Texture2D GlowMask;       // silueta blanca de la runa (modo nuevo)
	[Export] public string RuneId = "";       // nombre de la runa (eye, chain...), igual al del puzzle
	[Export] public float GlowDuration = 2.0f;
	[Export] public float FadeIn = 0.3f;
	[Export] public float FadeOut = 0.8f;
	[Export] public float DecoyAlpha = 0.28f;   // brillo de los señuelos (sin color)
	[Export] public float ColoredAlpha = 0.6f;  // brillo de las runas del puzzle

	// Color del brillo; RuneDoor se lo asigna a las 3 runas del puzzle. null = señuelo
	public Color? GlowColor { get; private set; }

	private Sprite2D _sprite;
	private Sprite2D _glow;
	private EchoController _echo;
	private Tween _glowTween;
	private bool _fullLightShown;  // si el brillo permanente de la luz total ya está puesto

	public override void _Ready()
	{
		_sprite = GetNode<Sprite2D>("RuneSprite");

		if (GlowMask != null) BuildGlowLayer();
		else SetGlowing(false);

		_echo = GetTree().GetFirstNodeInGroup("player")
			?.GetNodeOrNull<EchoController>("PointLight2D");

		if (_echo == null)
		{
			GD.PushWarning("RuneTile: no se encontró EchoController.");
			return;
		}

		_echo.EchoActivated += OnEchoActivated;
	}

	// Capa de brillo: sin sombreado, así se ve aunque el piso esté a oscuras
	private void BuildGlowLayer()
	{
		AddToGroup("floor_runes");
		_sprite.Texture = CarvedTexture;

		_glow = new Sprite2D
		{
			Texture = GlowMask,
			Position = _sprite.Position,
			Modulate = new Color(1, 1, 1, 0),
			Material = new CanvasItemMaterial { LightMode = CanvasItemMaterial.LightModeEnum.Unshaded }
		};
		AddChild(_glow);
	}

	// Lo llama RuneDoor: esta runa es parte de la combinación y brilla de ese color
	public void SetPuzzleColor(Color color) => GlowColor = color;

	private void OnEchoActivated(Vector2 origin, float radius)
	{
		if (GlobalPosition.DistanceTo(origin) > radius)
			return;

		if (_glow != null)
		{
			ShowGlow();
			return;
		}

		SetGlowing(true);

		if (_glowTween != null && _glowTween.IsValid())
			_glowTween.Kill();

		_glowTween = CreateTween();
		_glowTween.TweenInterval(GlowDuration);
		_glowTween.TweenCallback(
			Callable.From(() => SetGlowing(Cheats.FullLight))
		);
	}

	// Modo nuevo: aparece suave, se queda un rato y se apaga (con luz total queda encendida)
	private void ShowGlow()
	{
		Color baseColor = GlowColor ?? new Color(0.75f, 0.65f, 0.85f);
		float alpha = GlowColor.HasValue ? ColoredAlpha : DecoyAlpha;
		var on = new Color(baseColor, alpha);

		if (_glowTween != null && _glowTween.IsValid())
			_glowTween.Kill();

		_glowTween = CreateTween();
		_glowTween.TweenProperty(_glow, "modulate", on, FadeIn);
		_glowTween.TweenInterval(GlowDuration);
		_glowTween.TweenCallback(Callable.From(() =>
		{
			if (Cheats.FullLight) return;
			_glowTween = CreateTween();
			_glowTween.TweenProperty(_glow, "modulate", new Color(baseColor, 0f), FadeOut);
		}));
	}

	// Luz total (F4): las runas se ven siempre encendidas, también en el modo nuevo
	public override void _Process(double delta)
	{
		if (_glow == null || Cheats.FullLight == _fullLightShown)
			return;

		_fullLightShown = Cheats.FullLight;
		if (_glowTween != null && _glowTween.IsValid())
			_glowTween.Kill();

		Color baseColor = GlowColor ?? new Color(0.75f, 0.65f, 0.85f);
		float alpha = _fullLightShown ? (GlowColor.HasValue ? ColoredAlpha : DecoyAlpha) : 0f;
		_glow.Modulate = new Color(baseColor, alpha);
	}

	public void SetGlowing(bool glowing)
	{
		if (_sprite == null)
			return;

		_sprite.Texture = glowing ? GlowTexture : CarvedTexture;
	}

	public override void _ExitTree()
	{
		if (_echo != null)
			_echo.EchoActivated -= OnEchoActivated;
	}
}
