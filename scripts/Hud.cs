using Godot;

// HUD del nivel: siluetas de llave que se rellenan al recogerlas y tres runas que muestran el ECHO
// (cuáles se usaron y la recarga). Lee los datos del jugador cada cuadro.
public partial class Hud : Control
{
	[Export] public int TotalKeys = 3;
	[Export] public Texture2D KeyTexture;

	private static readonly Color KeyOff = new(1f, 1f, 1f, 0.25f);  // llave desvanecida: el hueco por rellenar

	private Player _player;
	private Control _echoRow;
	private Tween _flash;
	private readonly System.Collections.Generic.List<TextureRect> _keys = new();
	private readonly System.Collections.Generic.List<TextureProgressBar> _runes = new();

	public override void _Ready()
	{
		var keyRow = GetNode<HBoxContainer>("Column/Keys");
		for (int i = 0; i < TotalKeys; i++)
		{
			var icon = new TextureRect
			{
				Texture = KeyTexture,
				CustomMinimumSize = new Vector2(42, 39),
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
				Modulate = KeyOff
			};
			keyRow.AddChild(icon);
			_keys.Add(icon);
		}

		_echoRow = GetNode<Control>("Column/EchoIcons");
		foreach (Node rune in _echoRow.GetChildren())
			_runes.Add((TextureProgressBar)rune);

		// Número romano sobre cada runa; la del tercer echo (el ruidoso) es roja
		string[] numerals = { "I", "II", "III" };
		for (int i = 0; i < _runes.Count; i++)
		{
			var label = new Label
			{
				Text = numerals[i],
				HorizontalAlignment = HorizontalAlignment.Center,
				VerticalAlignment = VerticalAlignment.Center,
				MouseFilter = MouseFilterEnum.Ignore
			};
			label.AddThemeFontSizeOverride("font_size", 12);
			label.AddThemeColorOverride("font_outline_color", Colors.Black);
			label.AddThemeConstantOverride("outline_size", 6);
			label.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
			_runes[i].AddChild(label);
		}
		_runes[^1].TextureProgress = Redden(_runes[^1].TextureProgress);
	}

	public override void _Process(double delta)
	{
		if (_player == null)
		{
			_player = GetTree().GetFirstNodeInGroup("player") as Player;
			if (_player?.Echo == null) { _player = null; return; }
			_player.Echo.EchoDenied += Flash;
		}

		for (int i = 0; i < _keys.Count; i++)
		{
			bool have = i < _player.KeysCollected;
			if (have && _keys[i].Modulate == KeyOff) Pop(_keys[i]);  // recién recogida
			_keys[i].Modulate = have ? Colors.White : KeyOff;
		}

		// Runa j: gastada (0) si ya se usó en este ciclo, recargando (r) si es la siguiente, llena (1) si falta usarla.
		// Con el contador en 0 (tras el tercero) las tres se recargan juntas.
		int next = _player.EchoCount;
		float r = _player.Echo.CooldownRatio;
		for (int j = 0; j < _runes.Count; j++)
			_runes[j].Value = next == 0 ? r : (j < next ? 0f : j == next ? r : 1f);
	}

	// La runa es cian: intercambiar rojo y azul de cada pixel la deja roja
	private static Texture2D Redden(Texture2D texture)
	{
		Image image = texture.GetImage();
		for (int y = 0; y < image.GetHeight(); y++)
			for (int x = 0; x < image.GetWidth(); x++)
			{
				Color c = image.GetPixel(x, y);
				image.SetPixel(x, y, new Color(c.B, c.G * 0.25f, c.R, c.A));
			}
		return ImageTexture.CreateFromImage(image);
	}

	// La llave recién recogida "se rellena" con un pequeño salto
	private void Pop(TextureRect icon)
	{
		icon.PivotOffset = icon.Size / 2f;
		icon.Scale = new Vector2(1.5f, 1.5f);
		CreateTween().TweenProperty(icon, "scale", Vector2.One, 0.3f).SetTrans(Tween.TransitionType.Back).SetEase(Tween.EaseType.Out);
	}

	// ECHO apretado sin estar listo: las runas parpadean en rojo
	private void Flash()
	{
		_flash?.Kill();
		_echoRow.Modulate = new Color(1f, 0.3f, 0.3f);
		_flash = CreateTween();
		_flash.TweenProperty(_echoRow, "modulate", Colors.White, 0.3f);
	}
}
