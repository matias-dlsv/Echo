using Godot;

// Luz cálida que parpadea como fuego (antorchas decorativas de los muros). Si no tiene textura, crea una radial.
public partial class FlickerLight : PointLight2D
{
	[Export] public float BaseEnergy = 0.9f;
	[Export] public float EnergyVariation = 0.25f;  // cuánto sube y baja la energía
	[Export] public float ScaleVariation = 0.06f;   // cuánto "respira" el tamaño
	[Export] public float Speed = 1.0f;             // más alto = parpadeo más rápido

	private readonly FastNoiseLite _noise = new();
	private float _baseScale;
	private float _seed;

	public override void _Ready()
	{
		if (Texture == null)
		{
			var gradient = new Gradient();
			gradient.SetColor(0, Colors.White);
			gradient.SetColor(1, new Color(1, 1, 1, 0));
			Texture = new GradientTexture2D
			{
				Gradient = gradient,
				Fill = GradientTexture2D.FillEnum.Radial,
				FillFrom = new Vector2(0.5f, 0.5f),
				FillTo = new Vector2(1f, 0.5f),
				Width = 128,
				Height = 128
			};
		}

		_baseScale = TextureScale;
		_seed = GD.Randf() * 1000f;
		_noise.Frequency = 0.6f;
	}

	// Ruido suave: cada luz tiene su propia fase para que no parpadeen juntas
	public override void _Process(double delta)
	{
		float t = Time.GetTicksMsec() / 1000f * Speed * 4f + _seed;
		float n = _noise.GetNoise1D(t);  // -1..1
		Energy = BaseEnergy + n * EnergyVariation;
		TextureScale = _baseScale * (1f + n * ScaleVariation);
	}
}
