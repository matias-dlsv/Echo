using Godot;

// Base de todo lo que se usa con E (llaves, puertas, cristales, carteles, cofres).
// Detecta al jugador en su zona, llama a Interact() al apretar E y muestra el indicador "Presiona E para..."
public partial class Interactable : Area2D
{
	[Export] public bool ShowPrompt = true;
	[Export] public string PromptText = "";  // vacío = texto por defecto del objeto
	[Export] public Vector2 PromptOffset = new(0, -56);  // posición del indicador respecto al objeto

	protected Player Player { get; private set; }  // el jugador, mientras esté dentro de la zona

	protected virtual string DefaultPrompt => "Presiona E para interactuar";
	protected virtual bool CanInteract => true;
	protected virtual void Interact() { }

	private CanvasLayer _promptLayer;  // el indicador va en una capa de pantalla para que la oscuridad del nivel no lo apague
	private Label _prompt;
	private float _alpha;  // opacidad actual del indicador (0 a 1)

	public override void _Ready()
	{
		BodyEntered += body => { if (body is Player p) Player = p; };
		BodyExited += body => { if (body == Player) Player = null; };

		_prompt = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
		_prompt.AddThemeFontOverride("font", GD.Load<Font>("res://assets/fonts/press_start_2p.ttf"));
		_prompt.AddThemeFontSizeOverride("font_size", 14);
		_prompt.AddThemeColorOverride("font_outline_color", Colors.Black);
		_prompt.AddThemeConstantOverride("outline_size", 8);

		_promptLayer = new CanvasLayer { Layer = 80 };
		_promptLayer.AddChild(_prompt);
		AddChild(_promptLayer);
		_promptLayer.Hide();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (Player == null || !CanInteract) return;
		if (!@event.IsActionPressed("interact") || @event.IsEcho()) return;

		GetViewport().SetInputAsHandled();
		_promptLayer.Hide();  // si Interact() pausa el juego, el indicador no queda congelado en pantalla
		Interact();
	}

	// Indicador: aparece con fundido al acercarse y el objeto brilla suave; se esconde al alejarse
	public override void _Process(double delta)
	{
		bool near = ShowPrompt && Player != null && CanInteract;
		_alpha = Mathf.MoveToward(_alpha, near ? 1f : 0f, (float)delta * 6f);

		Modulate = near ? Colors.White * (1.15f + 0.15f * Mathf.Sin(Time.GetTicksMsec() / 250f)) : Colors.White;

		_promptLayer.Visible = _alpha > 0f;
		if (_alpha <= 0f) return;

		_prompt.Text = string.IsNullOrEmpty(PromptText) ? DefaultPrompt : PromptText;
		_prompt.ResetSize();
		_prompt.Modulate = new Color(1, 1, 1, _alpha);

		// Del mundo a la pantalla, centrado sobre el objeto
		Vector2 screen = GetViewport().GetCanvasTransform() * (GlobalPosition + PromptOffset);
		_prompt.Position = screen - new Vector2(_prompt.Size.X / 2f, _prompt.Size.Y);
	}
}
