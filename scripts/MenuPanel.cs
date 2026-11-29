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
		KeepFocusInside(_backButton);
	}

	// Las flechas recorren los controles en orden y se detienen en los extremos (sin dar la vuelta)
	protected void KeepFocusInside(params Control[] controls)
	{
		for (int i = 0; i < controls.Length; i++)
		{
			Control up = controls[Mathf.Max(i - 1, 0)];
			Control down = controls[Mathf.Min(i + 1, controls.Length - 1)];
			controls[i].FocusNeighborTop = controls[i].GetPathTo(up);
			controls[i].FocusNeighborBottom = controls[i].GetPathTo(down);
			controls[i].FocusNeighborLeft = controls[i].GetPathTo(controls[i]);
			controls[i].FocusNeighborRight = controls[i].GetPathTo(controls[i]);
		}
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
