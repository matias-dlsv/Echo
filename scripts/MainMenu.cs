using Godot;

// Menú principal: primero la landing ("presiona cualquier tecla"), después los botones.
public partial class MainMenu : Control
{
	[Export(PropertyHint.File, "*.tscn")]
	public string FirstLevel = "res://scenes/levels/Tutorial.tscn";

	private Control _landing;
	private Control _menu;
	private bool _menuShown;
	private SaveGame _save;

	public override void _Ready()
	{
		_landing = GetNode<Control>("Landing");
		_menu = GetNode<Control>("Menu");

		_save = GetNode<SaveGame>("/root/SaveGame");

		GetNode<Button>("Menu/NewGameButton").Pressed += OnNewGame;
		GetNode<Button>("Menu/QuitButton").Pressed += () => GetTree().Quit();

		// "Continuar" solo si hay partida guardada
		var continueButton = GetNode<Button>("Menu/ContinueButton");
		continueButton.Disabled = !_save.HasSave;
		continueButton.Pressed += _save.Continue;

		GetNode<MenuPanel>("ControlsPanel").BindButton(GetNode<Button>("Menu/ControlsButton"));
		GetNode<MenuPanel>("VolumePanel").BindButton(GetNode<Button>("Menu/VolumeButton"));

		_menu.Hide();
		_landing.Show();

		// El título aparece con fundido y "Presiona cualquier tecla" pulsa suave
		_landing.Modulate = new Color(1, 1, 1, 0);
		CreateTween().TweenProperty(_landing, "modulate:a", 1f, 1.2f);

		Label pressKey = GetNode<Label>("Landing/PressKey");
		Tween pulse = CreateTween().SetLoops();
		pulse.TweenProperty(pressKey, "modulate:a", 0.35f, 0.9f).SetTrans(Tween.TransitionType.Sine);
		pulse.TweenProperty(pressKey, "modulate:a", 1f, 0.9f).SetTrans(Tween.TransitionType.Sine);
	}

	// Cualquier tecla o clic en la landing muestra el menú
	public override void _UnhandledInput(InputEvent @event)
	{
		if (_menuShown) return;
		if (@event is not (InputEventKey or InputEventMouseButton) || !@event.IsPressed()) return;
		if (@event is InputEventKey { Keycode: Key.Escape }) return;  // ESC la maneja GlobalInput: cierra el juego
		// Las teclas de volumen y multimedia no cuentan como "cualquier tecla"
		if (@event is InputEventKey { Keycode: Key.Volumedown or Key.Volumeup or Key.Volumemute or Key.Mediaplay or Key.Mediastop or Key.Mediaprevious or Key.Medianext }) return;

		GetViewport().SetInputAsHandled();
		ShowMenu();
	}

	private void ShowMenu()
	{
		_menuShown = true;
		GetNode<AudioManager>("/root/AudioManager").PlaySound(AudioManager.LandingConfirm);
		_menu.Modulate = new Color(1, 1, 1, 0);
		_menu.Show();

		Tween tween = CreateTween();
		tween.TweenProperty(_landing, "modulate:a", 0f, 0.3f);
		tween.TweenCallback(Callable.From(_landing.Hide));
		tween.TweenProperty(_menu, "modulate:a", 1f, 0.3f);
		tween.TweenCallback(Callable.From(() => GetNode<Button>("Menu/NewGameButton").GrabFocus()));
	}

	// Nueva partida: borra el guardado anterior
	private void OnNewGame()
	{
		_save.Delete();
		ScreenFade.Of(this).ChangeScene(FirstLevel);
	}
}
