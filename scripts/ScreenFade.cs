using Godot;

// Fundido a negro de la pantalla (Autoload). Lo usan las puertas y los cambios de nivel.
// Funciona con el juego pausado.
public partial class ScreenFade : CanvasLayer
{
	[Export] public float DefaultTime = 0.3f;

	private ColorRect _black;
	private Tween _tween;
	private bool _changing;

	public static ScreenFade Of(Node node) => node.GetNode<ScreenFade>("/root/ScreenFade");

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;  // debe animarse justo cuando el juego está pausado
		Layer = 99;  // sobre el juego, bajo el menú de pausa y los mensajes

		_black = new ColorRect { Color = Colors.Black, MouseFilter = Control.MouseFilterEnum.Ignore };
		_black.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		_black.Modulate = new Color(1, 1, 1, 0);
		AddChild(_black);
	}

	// Anima la opacidad del negro (1 = pantalla negra); el Tween devuelto avisa cuando termina
	public Tween FadeTo(float alpha, float time = -1f)
	{
		_tween?.Kill();
		_tween = CreateTween();
		_tween.TweenProperty(_black, "modulate:a", alpha, time < 0 ? DefaultTime : time);
		return _tween;
	}

	// Cambia de escena con fundido; si la pantalla ya está negra (ej. "Nivel completado"), salta el primer fundido
	public async void ChangeScene(string path, float time = -1f)
	{
		if (_changing) return;
		_changing = true;

		if (_black.Modulate.A < 1f)
			await ToSignal(FadeTo(1f, time), Tween.SignalName.Finished);

		GetTree().ChangeSceneToFile(path);
		await ToSignal(GetTree(), SceneTree.SignalName.SceneChanged);

		await ToSignal(FadeTo(0f, time), Tween.SignalName.Finished);
		_changing = false;
	}
}
