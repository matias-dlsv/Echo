using Godot;
using System.Threading.Tasks;

// Puerta de salida: pide las llaves del nivel, hace un fundido a negro y carga el siguiente nivel.
public partial class ExitDoor : Interactable
{
	[Export] public int RequiredKeys = 2;

	[Export(PropertyHint.File, "*.tscn")]
	public string NextScene = "";

	[Export] public float StandDistance = 130f;  // cinemática: a cuántos px al costado se para el jugador
	[Export] public float CinematicZoom = 1.8f;
	[Export] public Texture2D KeyTexture;  // la llave que vuela al candado (hoja del tileset)

	[Export] public float FadeTime = 1.0f;
	[Export] public float TextHoldTime = 1.5f;

	// Sonidos: al salir del nivel y al intentar salir sin todas las llaves
	[Export] public AudioStream OpenSound;
	[Export] public AudioStream LockedSound;
	[Export] public float DoorVolumeDb = -10f;  // más bajo que el ECHO

	// Candado sobre la puerta: la hoja tiene 17 cuadros; el 0 es cerrado y el 8 abierto
	private const int LockOpenFrame = 8;
	private Sprite2D _lock;

	private CanvasLayer _overlay;
	private bool _completingLevel = false;

	protected override string DefaultPrompt => "Presiona E para abrir";
	protected override bool CanInteract => !_completingLevel;

	public override void _Ready()
	{
		base._Ready();
		_lock = GetNode<Sprite2D>("Lock");
	}

	protected override void Interact()
	{
		if (Player.KeysCollected < RequiredKeys)
		{
			ShowMissingKeysMessage();
			return;
		}

		_completingLevel = true;  // no se puede interactuar dos veces
		_ = Cinematic.Play(this, Player, _lock.GlobalPosition, CinematicZoom, StandDistance, async () =>
		{
			await FlyKey();
			_completingLevel = false;  // CompleteLevel lo vuelve a marcar
			await CompleteLevel();
		}, lightFocus: true);
	}

	// Una llave sale del jugador y vuela hasta el candado
	private async Task FlyKey()
	{
		var key = new Sprite2D
		{
			Texture = new AtlasTexture { Atlas = KeyTexture, Region = new Rect2(145.6f, 147f, 14.4f, 13f) },
			TextureFilter = TextureFilterEnum.Nearest,
			Scale = Vector2.One * 3f,
			ZIndex = 10,
			GlobalPosition = Player.GlobalPosition + new Vector2(0f, -20f)
		};
		GetTree().CurrentScene.AddChild(key);

		Tween fly = Cinematic.NewTween(this);
		fly.TweenProperty(key, "global_position", _lock.GlobalPosition, 0.6f);
		await ToSignal(fly, Tween.SignalName.Finished);
		key.QueueFree();
	}

	// Aviso cuando faltan llaves
	private void ShowMissingKeysMessage()
	{
		GetNode<AudioManager>("/root/AudioManager").PlaySound(LockedSound, DoorVolumeDb);
		int missingKeys = RequiredKeys - Player.KeysCollected;

		MessageBox.Of(this).Notify(
			"Puerta bloqueada",
			missingKeys == 1
				? "Necesitas 1 llave más para abrir esta puerta."
				: $"Necesitas {missingKeys} llaves más para abrir esta puerta.");
	}

	// Completar nivel (también lo usa el cheat F1): pantalla negra con "Nivel completado" y carga del siguiente
	public async Task CompleteLevel()
	{
		if (_completingLevel)
			return;

		_completingLevel = true;
		GetNode<AudioManager>("/root/AudioManager").PlaySound(OpenSound, DoorVolumeDb);

		GamePause.Request(GetTree(), this);

		// El texto va en una capa sobre el negro del ScreenFade (capa 99)
		_overlay = new CanvasLayer { Layer = 100, ProcessMode = ProcessModeEnum.Always };
		AddChild(_overlay);

		var label = new Label
		{
			Text = "Nivel completado",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			Modulate = new Color(1, 1, 1, 0)
		};
		label.AddThemeFontSizeOverride("font_size", 36);
		_overlay.AddChild(label);
		label.SetAnchorsAndOffsetsPreset(Control.LayoutPreset.FullRect);

		// El candado se abre antes del fundido
		Tween open = _overlay.CreateTween();
		open.TweenProperty(_lock, "frame", LockOpenFrame, 0.6f);
		open.TweenInterval(0.4f);
		await ToSignal(open, Tween.SignalName.Finished);

		ScreenFade fade = ScreenFade.Of(this);
		await ToSignal(fade.FadeTo(1f, FadeTime), Tween.SignalName.Finished);

		Tween text = _overlay.CreateTween();
		text.TweenProperty(label, "modulate:a", 1.0f, 0.4f);
		text.TweenInterval(TextHoldTime);
		await ToSignal(text, Tween.SignalName.Finished);

		GamePause.Release(GetTree(), this);

		if (!string.IsNullOrEmpty(NextScene) && ResourceLoader.Exists(NextScene))
		{
			fade.ChangeScene(NextScene);
			return;
		}

		// Sin siguiente escena válida: avisa y deja jugar
		GD.PushError($"ExitDoor: no existe la escena '{NextScene}'.");
		_overlay.QueueFree();
		_overlay = null;
		_lock.Frame = 0;
		_completingLevel = false;
		fade.FadeTo(0f, FadeTime);
	}
}
