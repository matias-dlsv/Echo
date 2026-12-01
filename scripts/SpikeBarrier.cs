using Godot;

// Barrera de pinchos: una fila recta (vertical, o horizontal con Horizontal) que cruza un pasillo de muro a muro. Está abajo un rato (se puede
// cruzar), asoma unos pinchos como aviso y sube de golpe; arriba mata si los PIES del jugador tocan la fila.
// El origen del nodo es el extremo de arriba de la fila (Height la extiende hacia abajo; en horizontal, el extremo izquierdo y hacia la derecha). Todo se calcula con el
// reloj del juego, así varias barreras suben y bajan a la vez (Phase las desfasa).
public partial class SpikeBarrier : Node2D
{
	[Export] public float Height = 160f;     // largo de la fila, de muro a muro (px)
	[Export] public bool Horizontal = false; // fila horizontal para pasillos norte-sur (los pinchos siguen dibujados de pie)
	[Export] public float DownTime = 1.6f;   // abajo, sin peligro
	[Export] public float WarnTime = 0.4f;   // asoman un poco antes de subir
	[Export] public float UpTime = 2f;       // arriba, mortales
	[Export] public float Phase = 0f;        // desfase del ciclo (s)
	[Export] public float Spacing = 20f;     // distancia entre pinchos (px)
	[Export] public float HalfWidth = 24f;   // ancho de la zona mortal a cada lado de la fila (px)
	[Export] public float HalfDepth = 14f;   // en horizontal: alto de la zona mortal a cada lado de la fila (el piso se ve aplastado)
	[Export] public Texture2D Frames;        // hoja de 4 cuadros: 0 abajo, 1 asoman, 2 casi arriba, 3 arriba

	private const float RiseTime = 0.06f;    // subida casi instantánea
	private const float FallTime = 0.08f;
	private const float SpikeScale = 3f;

	private Sprite2D[] _spikes;
	private Player _player;

	public override void _Ready()
	{
		// De arriba hacia abajo: los de abajo se dibujan encima de los de arriba
		float usable = Height - 12f;
		int count = Mathf.CeilToInt(usable / Spacing) + 1;
		_spikes = new Sprite2D[count];
		for (int i = 0; i < count; i++)
		{
			_spikes[i] = new Sprite2D
			{
				Texture = Frames,
				Hframes = 4,
				Offset = new Vector2(0f, -10f),  // la base queda en el origen del sprite
				Scale = new Vector2(SpikeScale, SpikeScale),
				Position = Horizontal ? new Vector2(8f + usable * i / (count - 1), 0f) : new Vector2(0f, 8f + usable * i / (count - 1))
			};
			AddChild(_spikes[i]);
		}
	}

	public override void _PhysicsProcess(double delta)
	{
		int frame = FrameAt(Time.GetTicksMsec() / 1000.0 + Phase);
		foreach (Sprite2D spike in _spikes) spike.Frame = frame;

		_player ??= GetTree().GetFirstNodeInGroup("player") as Player;
		if (_player == null || _player.IsDying || frame < 2) return;

		Vector2 feet = ToLocal(_player.FeetPosition);
		bool inside = Horizontal
			? Mathf.Abs(feet.Y) <= HalfDepth && feet.X >= 0f && feet.X <= Height + 10f
			: Mathf.Abs(feet.X) <= HalfWidth && feet.Y >= 0f && feet.Y <= Height + 10f;
		if (inside) _player.TakeHit();
	}

	// Cuadro del ciclo: 0 abajo, 1 asoman, 2 subiendo o bajando, 3 arriba
	private int FrameAt(double time)
	{
		double t = time % (DownTime + WarnTime + RiseTime + UpTime + FallTime);

		if (t < DownTime) return 0;
		t -= DownTime;
		if (t < WarnTime) return 1;
		t -= WarnTime;
		if (t < RiseTime) return 2;
		t -= RiseTime;
		if (t < UpTime) return 3;
		t -= UpTime;
		return t < FallTime ? 2 : 0;
	}
}
