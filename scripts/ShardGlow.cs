using Godot;

// Brillo extremadamente tenue de los racimos de cristales: da color y vida, no ilumina. Late despacio y solo se nota
// cuando el jugador está cerca (así no delata de lejos dónde hay cristales).
public partial class ShardGlow : Sprite2D
{
	[Export] public float MaxAlpha = 0.12f;   // opacidad máxima del brillo (muy baja)
	[Export] public float NearRadius = 450f;  // a esta distancia del jugador el brillo está completo
	[Export] public float FarRadius = 850f;   // más allá de esta distancia no se ve
	[Export] public float Period = 3f;        // segundos de un latido completo

	private Node2D _player;
	private Color _color;
	private float _phase;

	public override void _Ready()
	{
		_color = Modulate;
		_phase = GD.Randf() * Mathf.Tau;  // cada racimo late a su ritmo
		_player = GetTree().GetFirstNodeInGroup("player") as Node2D;
	}

	public override void _Process(double delta)
	{
		float distance = _player == null ? FarRadius : GlobalPosition.DistanceTo(_player.GlobalPosition);
		float nearness = 1f - Mathf.Clamp((distance - NearRadius) / (FarRadius - NearRadius), 0f, 1f);
		float pulse = 0.65f + 0.35f * Mathf.Sin(Time.GetTicksMsec() / 1000f * Mathf.Tau / Period + _phase);
		Modulate = new Color(_color, MaxAlpha * nearness * pulse);
	}
}
