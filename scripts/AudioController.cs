using Godot;

// Componente de AUDIO: reproduce los sonidos del jugador (echo ruidoso, pasos y muerte).
// Espera hijos AudioStreamPlayer2D "EchoSound" (solo guarda el sonido y su volumen) y "Footsteps". La muerte suena sin posición (AudioManager).
// "Footsteps" usa un AudioStreamRandomizer: elige un paso al azar y varía un poco el tono.
public partial class AudioController : Node
{
	// Cuadros de la animación "run_*" en que el pie toca el suelo
	[Export] public int[] FootstepFrames = { 0, 3 };
	[Export] public AudioStream DeathHit;   // al recibir el golpe
	[Export] public AudioStream DeathFall;  // al caer al suelo (fin de la animación)

	private AudioStreamPlayer2D _echoSound;
	private AudioStreamPlayer2D _footsteps;
	private AnimatedSprite2D _sprite;

	public override void _Ready()
	{
		_echoSound = GetNodeOrNull<AudioStreamPlayer2D>("EchoSound");
		_footsteps = GetNodeOrNull<AudioStreamPlayer2D>("Footsteps");
		_sprite = GetParent().GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		_sprite.FrameChanged += OnFrameChanged;
	}

	// Un paso por cada cuadro de apoyo mientras corre
	private void OnFrameChanged()
	{
		if (_sprite.Animation.ToString().StartsWith("run") && System.Array.IndexOf(FootstepFrames, _sprite.Frame) >= 0)
			_footsteps?.Play();
	}

	// Suena sin posición (un reproductor nuevo cada vez): el nodo EchoSound solo aporta el sonido y el volumen
	public void PlayEcho() =>
		GetNode<AudioManager>("/root/AudioManager").PlaySound(_echoSound.Stream, _echoSound.VolumeDb);

	// Sonido corto y grave cuando se aprieta el ECHO en enfriamiento
	public void PlayEchoDenied() =>
		GetNode<AudioManager>("/root/AudioManager").PlaySound(AudioManager.Focus, -4f, 0.5f);

	public void PlayDeathHit() => GetNode<AudioManager>("/root/AudioManager").PlaySound(DeathHit);
	public void PlayDeathFall() => GetNode<AudioManager>("/root/AudioManager").PlaySound(DeathFall);

	public void StopAll()
	{
		_footsteps?.Stop();
	}
}
