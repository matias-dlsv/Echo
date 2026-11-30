using Godot;

// Pista de Level2: losa con las 3 runas del ECHO grabadas. Cada runa tiene un hijo "Glow" (silueta blanca,
// sin sombreado) que se enciende y se apaga muy despacio y casi imperceptible, al ritmo lento de los pinchos.
// Solo se nota cuando el jugador está cerca de la losa.
public partial class EchoHint : Node2D
{
	[Export] public float MaxAlpha = 0.08f;   // brillo máximo (casi imperceptible)
	[Export] public float NearRadius = 150f;  // a esta distancia del centro de la losa el brillo está completo
	[Export] public float FarRadius = 320f;   // más allá de esta distancia no se ve
	[Export] public float HalfPeriod = 2f;    // segundos que tarda en subir (y en bajar)

	private Sprite2D[] _glows;
	private Color[] _colors;
	private Node2D _player;
	private float _pulse;  // 0..1, sube y baja con el tween

	public override void _Ready()
	{
		var glows = new System.Collections.Generic.List<Sprite2D>();
		foreach (Node child in GetChildren())
			if (child.GetNodeOrNull<Sprite2D>("Glow") is Sprite2D glow) glows.Add(glow);
		_glows = glows.ToArray();
		_colors = System.Array.ConvertAll(_glows, g => g.Modulate);
		_player = GetTree().GetFirstNodeInGroup("player") as Node2D;

		// Un solo tween sube y baja el brillo de las tres a la vez
		Tween pulse = CreateTween().SetLoops();
		pulse.TweenMethod(Callable.From<float>(v => _pulse = v), 0f, 1f, HalfPeriod).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
		pulse.TweenMethod(Callable.From<float>(v => _pulse = v), 1f, 0f, HalfPeriod).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);
	}

	// El brillo es el pulso por la cercanía del jugador (1 cerca, 0 lejos)
	public override void _Process(double delta)
	{
		float distance = _player == null ? FarRadius : GlobalPosition.DistanceTo(_player.GlobalPosition);
		float nearness = 1f - Mathf.Clamp((distance - NearRadius) / (FarRadius - NearRadius), 0f, 1f);
		for (int i = 0; i < _glows.Length; i++)
			_glows[i].Modulate = new Color(_colors[i], MaxAlpha * _pulse * nearness);
	}
}
