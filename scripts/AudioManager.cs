using Godot;

// Audio global (Autoload): música de fondo, sonidos de interfaz y volumen de los buses Music y Sfx.
// La música vive aquí para no cortarse al cambiar de escena; el volumen se guarda en user://settings.cfg.
public partial class AudioManager : Node
{
	public const string MusicBus = "Music";
	public const string SfxBus = "Sfx";

	private const string SettingsPath = "user://settings.cfg";  // aparte del guardado de partida
	private const string Section = "audio";
	private const float FadeTime = 1.0f;
	private const float MenuMusicDb = -6f;    // en el menú la música suena más baja
	private const float PausedMusicDb = -10f; // y en la pausa baja todavía más
	private const float SilentDb = -40f;

	private static readonly AudioStream MenuMusic = Looped("res://assets/audio/music/menu_dark_cavern_ambient.ogg");
	private static readonly AudioStream LevelMusic = Looped("res://assets/audio/music/level_dungeon_ambience.ogg");
	private static readonly AudioStream Click = GD.Load<AudioStream>("res://assets/audio/ui/click.ogg");
	public static readonly AudioStream Focus = GD.Load<AudioStream>("res://assets/audio/ui/focus.ogg");
	public static readonly AudioStream LandingConfirm = GD.Load<AudioStream>("res://assets/audio/ui/landing_confirm.ogg");

	private AudioStreamPlayer _music;
	private Tween _fade;
	private float _musicDb;       // volumen de la pista según la escena (menú o nivel)
	private bool _paused;         // menú de pausa abierto
	private Control _focused;     // control con el foco, para saber si el foco cambió de uno a otro
	private ulong _clickFrame;    // cuadro del último clic: ese cuadro no suena el foco

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;  // la música y los clics siguen en la pausa
		_music = new AudioStreamPlayer { Bus = MusicBus, VolumeDb = SilentDb };
		AddChild(_music);

		LoadVolumes();
		GetTree().SceneChanged += OnSceneChanged;
		GetTree().NodeAdded += OnNodeAdded;
		GetViewport().GuiFocusChanged += OnFocusChanged;
		CallDeferred(MethodName.OnSceneChanged);  // la primera escena ya cargó antes de conectar la señal
	}

	// Menú y pantalla final usan la pista del menú; todo lo demás es un nivel
	private void OnSceneChanged()
	{
		bool menu = GetTree().CurrentScene is MainMenu or EndGame;
		_musicDb = menu ? MenuMusicDb : 0f;
		_paused = false;
		PlayMusic(menu ? MenuMusic : LevelMusic);
	}

	// Lo llama el menú de pausa al abrirse y cerrarse
	public void SetPaused(bool paused)
	{
		if (_paused == paused) return;  // al salir al menú ya se reinició en OnSceneChanged
		_paused = paused;
		PlayMusic(_music.Stream);
	}

	// Fundido: baja la pista actual, cambia y sube. Si es la misma pista, sigue sonando (de nivel a nivel)
	private void PlayMusic(AudioStream track)
	{
		float targetDb = _musicDb + (_paused ? PausedMusicDb : 0f);
		_fade?.Kill();
		_fade = CreateTween();

		if (_music.Stream != track)
		{
			if (_music.Playing) _fade.TweenProperty(_music, "volume_db", SilentDb, FadeTime / 2);
			_fade.TweenCallback(Callable.From(() => { _music.Stream = track; _music.Play(); }));
		}
		_fade.TweenProperty(_music, "volume_db", targetDb, _music.Stream == track ? FadeTime / 3 : FadeTime);
	}

	// Cada botón que aparece en cualquier escena suena al presionarlo
	private void OnNodeAdded(Node node)
	{
		if (node is not BaseButton button) return;
		button.Pressed += () =>
		{
			_clickFrame = Engine.GetProcessFrames();
			PlaySound(Click);
		};
	}

	// Moverse entre opciones suena. No suena si antes nada tenía el foco (un menú que recién aparece)
	// ni si en este cuadro hubo un clic (abrir o cerrar un panel mueve el foco y ya sonó el clic)
	private void OnFocusChanged(Control control)
	{
		bool moved = IsInstanceValid(_focused) && _focused.IsVisibleInTree() && control != _focused;
		_focused = control;
		if (moved && Engine.GetProcessFrames() != _clickFrame) PlaySound(Focus, -6f);
	}

	// Sonido sin posición (interfaz, llaves, puertas): un reproductor temporal que se borra al terminar.
	// Sin sonido asignado en el Inspector no hace nada (si no, el reproductor nunca terminaría).
	public void PlaySound(AudioStream stream, float volumeDb = 0f, float pitch = 1f)
	{
		if (stream == null) return;

		var player = new AudioStreamPlayer { Stream = stream, Bus = SfxBus, VolumeDb = volumeDb, PitchScale = pitch };
		AddChild(player);
		player.Finished += player.QueueFree;
		player.Play();
	}

	// Reproduce solo un tramo de una grabación larga y lo apaga con un fundido corto
	public static void PlaySlice(AudioStreamPlayer2D player, float from, float length)
	{
		float baseDb = player.VolumeDb;
		player.Play(from);

		Tween tween = player.CreateTween();
		tween.TweenInterval(length);
		tween.TweenProperty(player, "volume_db", SilentDb, 0.15f);
		tween.TweenCallback(Callable.From(() => { player.Stop(); player.VolumeDb = baseDb; }));
	}

	// ---- Volumen (0 a 1). En cero el bus queda en silencio ----

	public float GetVolume(string bus) => Mathf.DbToLinear(AudioServer.GetBusVolumeDb(AudioServer.GetBusIndex(bus)));

	public void SetVolume(string bus, float linear)
	{
		int index = AudioServer.GetBusIndex(bus);
		AudioServer.SetBusVolumeDb(index, Mathf.LinearToDb(linear));
		AudioServer.SetBusMute(index, linear <= 0.001f);
	}

	public void SaveVolumes()
	{
		var file = new ConfigFile();
		file.SetValue(Section, MusicBus, GetVolume(MusicBus));
		file.SetValue(Section, SfxBus, GetVolume(SfxBus));
		file.Save(SettingsPath);
	}

	private void LoadVolumes()
	{
		var file = new ConfigFile();
		if (file.Load(SettingsPath) != Error.Ok) return;

		SetVolume(MusicBus, (float)file.GetValue(Section, MusicBus, 1f));
		SetVolume(SfxBus, (float)file.GetValue(Section, SfxBus, 1f));
	}

	// Las pistas de música se repiten sin pausa
	private static AudioStream Looped(string path)
	{
		var stream = GD.Load<AudioStreamOggVorbis>(path);
		stream.Loop = true;
		return stream;
	}
}
