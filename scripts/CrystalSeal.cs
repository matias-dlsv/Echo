using Godot;
using System.Threading.Tasks;

// Sello de piedra (pixel art) sobre las puertas que piden los 3 cristales (Level3): tres gemas del color de cada
// cristal que se encienden al activarlo, así el sello muestra cuántos faltan. Al abrir la puerta se quiebra con una
// animación propia. Es un óvalo para dar profundidad contra la puerta.
public partial class CrystalSeal : Node2D
{
	private const float PixelScale = 3f;  // cada pixel del dibujo mide 3 px en el juego
	private static readonly string[] GemNames = { "yellow", "purple", "blue" };
	private static readonly Color[] GemColors = { new(1f, 0.82f, 0.4f), new(0.7f, 0.42f, 0.98f), new(0.09f, 0.68f, 0.88f) };
	private static readonly Vector2[] GemOffsets = { new(0f, -2.5f), new(-5f, 2.5f), new(5f, 2.5f) };  // desde el centro de la base, en pixeles del dibujo

	private Crystal[] _crystals;
	private readonly bool[] _lit = new bool[3];
	private Sprite2D[] _gems;
	private Texture2D[] _litTextures, _dimTextures;
	private PointLight2D[] _lights;
	private float _flash;  // 0 a 1: destello de las gemas al abrir

	// Un cristal por gema (amarillo, morado, azul), en ese orden
	public void Setup(Crystal yellow, Crystal purple, Crystal blue)
	{
		_crystals = new[] { yellow, purple, blue };

		var baseSprite = new Sprite2D { Texture = GD.Load<Texture2D>("res://assets/art/seal/seal_base.png"), Scale = Vector2.One * PixelScale, TextureFilter = TextureFilterEnum.Nearest };
		AddChild(baseSprite);

		var glow = new GradientTexture2D
		{
			Gradient = new Gradient { Offsets = new[] { 0f, 1f }, Colors = new[] { Colors.White, Colors.Black } },
			Fill = GradientTexture2D.FillEnum.Radial,
			FillFrom = new Vector2(0.5f, 0.5f),
			FillTo = new Vector2(1f, 0.5f),
			Width = 64,
			Height = 64
		};

		_gems = new Sprite2D[3];
		_litTextures = new Texture2D[3];
		_dimTextures = new Texture2D[3];
		_lights = new PointLight2D[3];
		for (int i = 0; i < 3; i++)
		{
			_litTextures[i] = GD.Load<Texture2D>($"res://assets/art/seal/gem_{GemNames[i]}_lit.png");
			_dimTextures[i] = GD.Load<Texture2D>($"res://assets/art/seal/gem_{GemNames[i]}_dim.png");
			Vector2 position = GemOffsets[i] * PixelScale;

			_gems[i] = new Sprite2D { Texture = _dimTextures[i], Position = position, Scale = Vector2.One * PixelScale, TextureFilter = TextureFilterEnum.Nearest };
			AddChild(_gems[i]);

			_lights[i] = new PointLight2D { Texture = glow, TextureScale = 1.6f, Color = GemColors[i], Energy = 0f, Position = position };
			AddChild(_lights[i]);
		}
	}

	// Cada gema sigue el estado de su cristal
	public override void _Process(double delta)
	{
		if (_crystals == null) return;

		for (int i = 0; i < 3; i++)
		{
			bool on = _crystals[i] != null && _crystals[i].IsActivated;
			if (on != _lit[i])
			{
				_lit[i] = on;
				_gems[i].Texture = on ? _litTextures[i] : _dimTextures[i];
			}
			_gems[i].Modulate = _lit[i] ? Colors.White * (1f + _flash * 1.5f) : Colors.White;
			_lights[i].Energy = _lit[i] ? 0.7f + _flash * 1.5f : 0f;
		}
	}

	// Animación al abrir: las gemas destellan, el sello tiembla, se parte y se desvanece
	public async Task Break()
	{
		Tween flash = Cinematic.NewTween(this);
		flash.TweenMethod(Callable.From<float>(t => _flash = t), 0f, 1f, 0.6f);
		await ToSignal(flash, Tween.SignalName.Finished);

		Tween shake = Cinematic.NewTween(this);
		for (int i = 0; i < 6; i++)
			shake.TweenProperty(this, "position", Position + new Vector2(i % 2 == 0 ? 4f : -4f, 0f), 0.04f);
		await ToSignal(shake, Tween.SignalName.Finished);

		Tween shatter = Cinematic.NewTween(this).SetParallel();
		shatter.TweenProperty(this, "scale", Scale * 1.5f, 0.5f);
		shatter.TweenProperty(this, "modulate:a", 0f, 0.5f);
		await ToSignal(shatter, Tween.SignalName.Finished);
		Visible = false;
	}
}
