using Godot;

// Pantalla de controles reutilizable: se usa en el menú principal y en la pausa.
public partial class ControlsPanel : Control
{
	[Signal] public delegate void ClosedEventHandler();

	private Button _backButton;

	public override void _Ready()
	{
		_backButton = GetNode<Button>("Center/Panel/VBox/BackButton");
		_backButton.Pressed += Close;
		Hide();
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
