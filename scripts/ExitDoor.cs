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
			"PUERTA BLOQUEADA",
			missingKeys == 1
				? "Necesitas 1 llave más para abrir esta puerta."
				: $"Necesitas {missingKeys} llaves más para abrir esta puerta.");
	}

	// Completar nivel (también lo usa el cheat F1)
	public void CompleteLevel()
	{
		if (_completingLevel)
			return;

		_completingLevel = true;
		GetNode<AudioManager>("/root/AudioManager").PlaySound(OpenSound, DoorVolumeDb);

		GamePause.Request(GetTree(), this);

		_overlay = new CanvasLayer
		{
			Layer = 100,
			ProcessMode = ProcessModeEnum.Always
		};

		AddChild(_overlay);

		// Fondo negro
		var black = new ColorRect
		{
			Color = Colors.Black,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};

		_overlay.AddChild(black);

		black.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect
		);

		black.Modulate = new Color(1, 1, 1, 0);

		// Texto de nivel completado
		var label = new Label
		{
			Text = "Nivel completado",
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};

		label.AddThemeFontSizeOverride("font_size", 48);

		_overlay.AddChild(label);

		label.SetAnchorsAndOffsetsPreset(
			Control.LayoutPreset.FullRect
		);

		label.Modulate = new Color(1, 1, 1, 0);

		// Animación
		Tween tween = _overlay.CreateTween();

		tween.TweenProperty(
			black,
			"modulate:a",
			1.0f,
			FadeTime
		);

		tween.TweenProperty(
			label,
			"modulate:a",
			1.0f,
			0.4f
		);

		tween.TweenInterval(TextHoldTime);

		tween.TweenCallback(
			Callable.From(OnFadeFinished)
		);
	}

	// Cambiar al siguiente nivel
	private void OnFadeFinished()
	{
		GamePause.Release(GetTree(), this);

		if (!string.IsNullOrEmpty(NextScene))
		{
			if (ResourceLoader.Exists(NextScene))
			{
				GetTree().ChangeSceneToFile(NextScene);
				return;
			}

			GD.PushError(
				$"ExitDoor: no existe la escena '{NextScene}'."
			);
		}

		if (GodotObject.IsInstanceValid(_overlay))
			_overlay.QueueFree();

		_overlay = null;
		_completingLevel = false;
	}
}
