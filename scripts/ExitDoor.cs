using Godot;

// Puerta de salida: pide las llaves del nivel, hace un fundido a negro y carga el siguiente nivel.
public partial class ExitDoor : Interactable
{
	[Export] public int RequiredKeys = 2;

	[Export(PropertyHint.File, "*.tscn")]
	public string NextScene = "";

	[Export] public float FadeTime = 1.0f;
	[Export] public float TextHoldTime = 1.5f;

	// Sonidos: al salir del nivel y al intentar salir sin todas las llaves
	[Export] public AudioStream OpenSound;
	[Export] public AudioStream LockedSound;
	[Export] public float DoorVolumeDb = -10f;  // más bajo que el ECHO

	private CanvasLayer _overlay;
	private bool _completingLevel = false;

	protected override string DefaultPrompt => "Presiona E para abrir";
	protected override bool CanInteract => !_completingLevel;

	protected override void Interact()
	{
		if (Player.KeysCollected < RequiredKeys)
		{
			ShowMissingKeysMessage();
			return;
		}

		CompleteLevel();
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
	public async void CompleteLevel()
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
		_completingLevel = false;
		fade.FadeTo(0f, FadeTime);
	}
}
