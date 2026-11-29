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
		Bind("Center/Panel/VBox/MusicSlider", AudioManager.MusicBus);
		Bind("Center/Panel/VBox/SfxSlider", AudioManager.SfxBus);
	}

	private void Bind(string path, string bus)
	{
		var slider = GetNode<HSlider>(path);
		slider.Value = _audio.GetVolume(bus);
		slider.ValueChanged += value =>
		{
			_audio.SetVolume(bus, (float)value);
			_audio.SaveVolumes();
		};
	}
}
