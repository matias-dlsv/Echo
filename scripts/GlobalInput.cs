using Godot;

// Teclas globales que funcionan en cualquier escena (registrado como Autoload).
// ESC y Backspace piden confirmación antes de salir del juego o volver al menú (pulsar la misma tecla otra vez confirma).
// El juego es solo de teclado: oculta el cursor y descarta todos los eventos del mouse.
public partial class GlobalInput : Node
{
	public const string MainMenuScene = "res://scenes/ui/MainMenu.tscn";

	private CanvasLayer _confirm;
	private Label _question;
	private Button _noButton;
	private Control _previousFocus;
	private System.Action _onYes;
	private Key _confirmKey;  // la tecla que abrió la ventana: pulsarla otra vez confirma

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;  // sigue funcionando aunque el juego esté en pausa
		Input.MouseMode = Input.MouseModeEnum.Hidden;
		BuildConfirmDialog();
	}

	// Corre antes que la interfaz: sin eventos de mouse, ningún botón responde a clics ni al hover
	public override void _Input(InputEvent @event)
	{
		if (@event is InputEventMouse) GetViewport().SetInputAsHandled();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;

		if (_confirm.Visible)
		{
			// La misma tecla que abrió la ventana confirma (como "Yes"); la otra cancela
			if (key.Keycode == _confirmKey) Accept();
			else if (key.Keycode is Key.Escape or Key.Backspace) CloseConfirm();
			return;
		}

		if (key.Keycode == Key.Escape)
			AskConfirm(key.Keycode, "Are you sure you want to quit the game?", () => GetTree().Quit());
		else if (key.Keycode == Key.Backspace && GetTree().CurrentScene is not MainMenu)
			AskConfirm(key.Keycode, "Are you sure you want to return to the main menu?", GoToMainMenu);
	}

	// Ventana de confirmación: pausa el juego, el foco empieza en "No" y devuelve el foco al cerrarse
	private void AskConfirm(Key trigger, string question, System.Action onYes)
	{
		_confirmKey = trigger;
		_onYes = onYes;
		_question.Text = question;
		_previousFocus = GetViewport().GuiGetFocusOwner();
		_confirm.Show();
		GamePause.Request(GetTree(), this);
		_noButton.GrabFocus();
	}

	// "Yes": cierra la ventana y ejecuta la acción
	private void Accept()
	{
		var action = _onYes;
		CloseConfirm();
		action();
	}

	private void CloseConfirm()
	{
		_confirm.Hide();
		GamePause.Release(GetTree(), this);
		if (IsInstanceValid(_previousFocus)) _previousFocus.GrabFocus();
	}

	// Crea la ventana por código (sobre el menú de pausa, que está en la capa 110)
	private void BuildConfirmDialog()
	{
		_confirm = new CanvasLayer { Layer = 120, Visible = false };
		AddChild(_confirm);

		var dim = new ColorRect { Color = new Color(0, 0, 0, 0.7f) };
		dim.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_confirm.AddChild(dim);

		var center = new CenterContainer();
		center.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_confirm.AddChild(center);

		var panel = new PanelContainer();
		center.AddChild(panel);
		var box = new VBoxContainer();
		box.AddThemeConstantOverride("separation", 24);
		panel.AddChild(box);

		_question = new Label { HorizontalAlignment = HorizontalAlignment.Center };
		box.AddChild(_question);

		var buttons = new HBoxContainer { Alignment = BoxContainer.AlignmentMode.Center };
		buttons.AddThemeConstantOverride("separation", 24);
		box.AddChild(buttons);

		var yes = new Button { Text = "Yes" };
		_noButton = new Button { Text = "No" };
		buttons.AddChild(yes);
		buttons.AddChild(_noButton);
		yes.Pressed += Accept;
		_noButton.Pressed += CloseConfirm;

		// Izquierda y derecha cambian de botón sin salirse de la ventana
		yes.FocusNeighborLeft = yes.GetPathTo(yes);
		yes.FocusNeighborRight = yes.GetPathTo(_noButton);
		_noButton.FocusNeighborLeft = _noButton.GetPathTo(yes);
		_noButton.FocusNeighborRight = _noButton.GetPathTo(_noButton);
		foreach (Button b in new[] { yes, _noButton })
		{
			b.FocusNeighborTop = b.GetPathTo(b);
			b.FocusNeighborBottom = b.GetPathTo(b);
		}
	}

	// También lo va a usar el botón "Salir" del menú de pausa
	public void GoToMainMenu()
	{
		GamePause.Clear(GetTree());  // la pausa no se borra sola al cambiar de escena
		GetNode<MessageBox>("/root/MessageBox").Reset();  // ni los mensajes abiertos
		GetTree().ChangeSceneToFile(MainMenuScene);
	}
}
