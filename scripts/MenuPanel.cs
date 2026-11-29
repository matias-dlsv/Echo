using Godot;

// Base de los paneles que se abren sobre un menú (controles, volumen): botón "Volver" y señal Closed.
public partial class MenuPanel : Control
{
	[Signal] public delegate void ClosedEventHandler();

	private Button _backButton;

	public override void _Ready()
	{
		_backButton = GetNode<Button>("Center/Panel/VBox/BackButton");
		_backButton.Pressed += Close;
		Hide();
	}

	// El botón del menú abre el panel, y al cerrarlo el foco vuelve a ese botón
	public void BindButton(Button button)
	{
		button.Pressed += Open;
		Closed += () => button.GrabFocus();
	}

	public void Open()
	{
		Show();
		_backButton.GrabFocus();
	}

	public void Close()
	{
		Hide();
		EmitSignal(SignalName.Closed);
	}
}
