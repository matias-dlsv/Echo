using Godot;

// Pinchos que suben y bajan: un par de segundos arriba (mortales) y un par abajo (se puede pasar).
// Matan si los PIES del jugador pisan la placa mientras están arriba; se mide con los pies para que
// coincida con lo que se ve en el piso. Todos se calculan con el mismo reloj, así una fila de pinchos
// que cruza un pasillo sube y baja a la vez (Phase la desfasa si se quiere otro ritmo).
public partial class SpikeTrap : Node2D
{
	[Export] public float UpTime = 2f;          // segundos arriba
	[Export] public float DownTime = 2f;        // segundos abajo
	[Export] public float Transition = 0.15f;    // lo que tarda en subir (y en bajar)
	[Export] public float Phase = 0f;           // desfase del ciclo (s)
	[Export] public int FirstDangerousFrame = 2;
	[Export] public int LastDangerousFrame = 4;
	[Export] public Rect2 HitArea = new(-18f, 4f, 36f, 18f);  // la placa, en coordenadas locales (antes de la escala)

	private AnimatedSprite2D _sprite;
	private Player _player;

	public override void _Ready()
	{
		_sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
	}

	// Cada cuadro de física: dibuja el cuadro que toca y, si los pinchos están arriba y los pies del jugador
	// están sobre la placa, muere
	public override void _PhysicsProcess(double delta)
	{
		int frame = FrameAt(Time.GetTicksMsec() / 1000.0 + Phase);
		_sprite.Frame = frame;

		_player ??= GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null || _player.IsDying) return;
		if (frame < FirstDangerousFrame || frame > LastDangerousFrame) return;

		if (HitArea.HasPoint(ToLocal(_player.FeetPosition))) _player.TakeHit();
	}

	// Cuadro del ciclo: 0 abajo, 1-2 subiendo, 3 arriba, 4-5 bajando
	private int FrameAt(double time)
	{
		double cycle = DownTime + UpTime + 2 * Transition;
		double t = time % cycle;

		if (t < DownTime) return 0;
		t -= DownTime;
		if (t < Transition) return t < Transition / 2 ? 1 : 2;
		t -= Transition;
		if (t < UpTime) return 3;
		t -= UpTime;
		return t < Transition / 2 ? 4 : 5;
	}
}
