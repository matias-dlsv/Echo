using Godot;
using System.Threading.Tasks;

// Puerta de salida: pide las llaves del nivel, hace un fundido a negro y carga el siguiente nivel.
// Con Stairs es una escalera hacia abajo (se dibuja en código): el jugador baja y se desvanece en vez de usar el candado.
public partial class ExitDoor : Interactable
{
	[Export] public int RequiredKeys = 2;
	[Export] public bool Stairs;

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
	[Export] public AudioStream CompleteSound;  // jingle de nivel completado
	[Export] public float CompleteVolumeDb = -4f;  // la escalera final suena más fuerte
	[Export] public float DoorVolumeDb = -10f;  // más bajo que el ECHO

	// Candado sobre la puerta: la hoja tiene 17 cuadros; el 0 es cerrado y el 8 abierto
	private const int LockOpenFrame = 8;
	private Sprite2D _lock;

	private CanvasLayer _overlay;
	private bool _completingLevel = false;

	protected override string DefaultPrompt => Stairs ? "Press E to climb the stairs" : "Press E to open";
	protected override bool CanInteract => !_completingLevel;

	public override void _Ready()
	{
		base._Ready();
		_lock = GetNode<Sprite2D>("Lock");
		if (Stairs)
		{
			_lock.Visible = false;
			QueueRedraw();

			// La zona de la escalera es más grande: cubre la entrada y parte de la sala, así el aviso aparece al acercarse
			GetNode<CollisionShape2D>("CollisionShape2D").Shape = new RectangleShape2D { Size = new Vector2(220f, 240f) };
			GetNode<CollisionShape2D>("CollisionShape2D").Position = new Vector2(0f, 90f);

			// La escalera es sólida: no se puede subir encima
			var solid = new StaticBody2D();
			solid.AddChild(new CollisionShape2D { Shape = new RectangleShape2D { Size = new Vector2(162f, 104f) } });
			AddChild(solid);
		}
	}

	// Escalera: hueco oscuro con escalones que se oscurecen hacia abajo
	public override void _Draw()
	{
		if (!Stairs) return;

		const int steps = 5;
		const float width = 150f, stepHeight = 16f;
		DrawRect(new Rect2(-width / 2 - 6, -stepHeight * steps / 2 - 6, width + 12, stepHeight * steps + 12), new Color(0.05f, 0.04f, 0.06f));
		for (int i = 0; i < steps; i++)
		{
			float shade = 0.42f - 0.075f * i;
			float y = -stepHeight * steps / 2 + i * stepHeight;
			DrawRect(new Rect2(-width / 2 + i * 4, y, width - i * 8, stepHeight), new Color(shade, shade * 0.95f, shade * 1.05f));
			DrawRect(new Rect2(-width / 2 + i * 4, y, width - i * 8, 3), new Color(shade + 0.12f, shade + 0.1f, shade + 0.14f));
		}
	}

	protected override void Interact()
	{
		if (Player.KeysCollected < RequiredKeys)
		{
			ShowMissingKeysMessage();
			return;
		}

		_completingLevel = true;  // no se puede interactuar dos veces
		Player player = Player;  // la referencia se pierde al salir de la zona

		if (Stairs)
		{
			// Escalera: el jugador no se corre al costado; la cámara se acerca, hay una pausa y recién entonces sube
			_ = Cinematic.Play(this, player, GlobalPosition, CinematicZoom, 0f, async () =>
			{
				await Cinematic.Wait(this, 0.9);
				await Descend(player);
				_completingLevel = false;  // CompleteLevel lo vuelve a marcar
				await CompleteLevel();
			}, lightFocus: true, stay: true);
			return;
		}

		_ = Cinematic.Play(this, player, _lock.GlobalPosition, CinematicZoom, StandDistance, async () =>
		{
			await Cinematic.FlyKey(this, player, KeyTexture, _lock.GlobalPosition, 3f, Colors.White);
			_completingLevel = false;  // CompleteLevel lo vuelve a marcar
			await CompleteLevel();
		}, lightFocus: true);
	}

	// El jugador camina despacio hasta la escalera y sube por la entrada, encogiéndose y desvaneciéndose, con pasos
	private async Task Descend(Player player)
	{
		const float walkSpeed = 150f, climbTime = 1.8f;
		player.Face(Vector2.Up, true);
		Vector2 bottom = GlobalPosition + new Vector2(0f, 24f);
		float walkTime = player.GlobalPosition.DistanceTo(bottom) / walkSpeed;
		_ = PlaySteps(player, walkTime + climbTime);

		Tween walk = Cinematic.NewTween(this);
		walk.TweenProperty(player, "global_position", bottom, walkTime);
		await ToSignal(walk, Tween.SignalName.Finished);

		Tween up = Cinematic.NewTween(this).SetParallel();
		up.TweenProperty(player, "global_position", GlobalPosition + new Vector2(0f, -30f), climbTime);
		up.TweenProperty(player, "scale", player.Scale * 0.55f, climbTime);
		up.TweenProperty(player, "modulate:a", 0f, climbTime);
		await ToSignal(up, Tween.SignalName.Finished);
	}

	// Pasos del jugador (los mismos del juego) durante el tiempo que dura la subida
	private async Task PlaySteps(Player player, float seconds)
	{
		var footsteps = player.FindChild("Footsteps", true, false) as AudioStreamPlayer2D;
		if (footsteps == null) return;

		AudioManager audio = GetNode<AudioManager>("/root/AudioManager");
		for (float t = 0f; t < seconds; t += 0.45f)
		{
			audio.PlaySound(footsteps.Stream, footsteps.VolumeDb);
			await Cinematic.Wait(this, 0.45);
		}
	}

	// Aviso cuando faltan llaves
	private void ShowMissingKeysMessage()
	{
		GetNode<AudioManager>("/root/AudioManager").PlaySound(LockedSound, DoorVolumeDb);
		int missingKeys = RequiredKeys - Player.KeysCollected;

		MessageBox.Of(this).Notify(
			"Locked door",
			missingKeys == 1
				? "You need 1 more key to open this door."
				: $"You need {missingKeys} more keys to open this door.");
	}

	// Completar nivel (también lo usa el cheat F1): pantalla negra con "Level complete" y carga del siguiente
	public async Task CompleteLevel()
	{
		if (_completingLevel)
			return;

		_completingLevel = true;
		if (!Stairs) GetNode<AudioManager>("/root/AudioManager").PlaySound(OpenSound, DoorVolumeDb);  // la escalera no tiene puerta
		GetNode<AudioManager>("/root/AudioManager").PlaySound(CompleteSound, CompleteVolumeDb);

		GamePause.Request(GetTree(), this);

		// El texto va en una capa sobre el negro del ScreenFade (capa 99)
		_overlay = new CanvasLayer { Layer = 100, ProcessMode = ProcessModeEnum.Always };
		AddChild(_overlay);

		var label = new Label
		{
			Text = "Level complete",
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
