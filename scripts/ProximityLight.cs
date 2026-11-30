using Godot;

// Luz decorativa que solo se enciende cuando el jugador está cerca: no delata desde lejos dónde está el objeto.
// Si no tiene textura, crea una radial (igual que FlickerLight). Parpadea muy suave.
public partial class ProximityLight : PointLight2D
{
	[Export] public float MaxEnergy = 0.7f;
	[Export] public float NearRadius = 300f;  // a esta distancia del jugador la luz está completa
	[Export] public float FarRadius = 520f;   // más allá de esta distancia está apagada
	[Export] public float Flicker = 0.08f;    // variación de energía (0 = fija)

	private Node2D _player;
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

		_seed = GD.Randf() * 100f;
		_player = GetTree().GetFirstNodeInGroup("player") as Node2D;
	}

	// Energía = máximo por la cercanía del jugador (1 cerca, 0 lejos)
	public override void _Process(double delta)
	{
		float distance = _player == null ? FarRadius : GlobalPosition.DistanceTo(_player.GlobalPosition);
		float nearness = 1f - Mathf.Clamp((distance - NearRadius) / (FarRadius - NearRadius), 0f, 1f);
		float flicker = 1f + Flicker * Mathf.Sin(Time.GetTicksMsec() / 1000f * 3f + _seed);
		Energy = MaxEnergy * nearness * flicker;
		Visible = nearness > 0f;
	}
}
