using Godot;

// Panel de volumen reutilizable (menú principal y pausa): un deslizador para Música y otro para Efectos.
// El cambio se oye y se guarda al momento (así no se pierde si cierras la pausa con P).
public partial class VolumePanel : MenuPanel
{
	private AudioManager _audio;

	public override void _Ready()
	{
		base._Ready();
		_audio = GetNode<AudioManager>("/root/AudioManager");
		Bind("Center/Panel/VBox/MusicSlider", "Center/Panel/VBox/MusicLabel", AudioManager.MusicBus, "Música");
		Bind("Center/Panel/VBox/SfxSlider", "Center/Panel/VBox/SfxLabel", AudioManager.SfxBus, "Efectos");
		KeepFocusInside(
			GetNode<Control>("Center/Panel/VBox/MusicSlider"),
			GetNode<Control>("Center/Panel/VBox/SfxSlider"),
			GetNode<Control>("Center/Panel/VBox/BackButton"));
	}

	// Enlaza un deslizador con su bus y resalta su fila (etiqueta dorada y marcador) mientras tiene el foco
	private void Bind(string sliderPath, string labelPath, string bus, string name)
	{
		var slider = GetNode<HSlider>(sliderPath);
		var label = GetNode<Label>(labelPath);
		slider.Value = _audio.GetVolume(bus);
		slider.ValueChanged += value =>
		{
			_audio.SetVolume(bus, (float)value);
			_audio.SaveVolumes();
		};

		void Highlight()
		{
			bool focused = slider.HasFocus();
			label.Text = focused ? $"> {name} <" : name;
			label.AddThemeColorOverride("font_color", focused ? Gold : Dim);
			slider.Modulate = focused ? Colors.White : new Color(0.45f, 0.45f, 0.45f);
		}
		slider.FocusEntered += Highlight;
		slider.FocusExited += Highlight;
		Highlight();
	}

	private static readonly Color Gold = new(0.85f, 0.71f, 0.43f);
	private static readonly Color Dim = new(0.5f, 0.48f, 0.45f);
}
