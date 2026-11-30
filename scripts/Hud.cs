using Godot;

// HUD del nivel: siluetas de llave que se rellenan al recogerlas y tres runas que muestran el ECHO
// (cuáles se usaron y la recarga). Lee los datos del jugador cada cuadro.
public partial class Hud : Control
{
	[Export] public int TotalKeys = 3;
	[Export] public Texture2D KeyTexture;
	[Export] public bool ShowMasterKey;  // Level3: una llave morada más grande, aparte de las comunes

	private static readonly Color KeyOff = new(1f, 1f, 1f, 0.25f);  // llave desvanecida: el hueco por rellenar
	private static readonly Color MasterOn = new(0.75f, 0.45f, 1f);  // llave maestra conseguida
	private static readonly Color MasterOff = new(0.75f, 0.45f, 1f, 0.25f);

	private TextureRect _master;

	private static readonly Color RuneBlocked = new(0.35f, 0.35f, 0.4f);  // runa bloqueada entre echos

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

		if (ShowMasterKey)
		{
			_master = new TextureRect
			{
				Texture = KeyTexture,
				CustomMinimumSize = new Vector2(62, 58),
				ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
				StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
				Modulate = MasterOff
			};
			keyRow.AddChild(_master);
		}

		_echoRow = GetNode<Control>("Column/EchoIcons");
		foreach (Node rune in _echoRow.GetChildren())
			_runes.Add((TextureProgressBar)rune);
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

		if (_master != null)
		{
			if (_player.HasMasterKey && _master.Modulate == MasterOff) Pop(_master);
			_master.Modulate = _player.HasMasterKey ? MasterOn : MasterOff;
		}

		// Runa j: gastada (0) si ya se usó en este ciclo, llena (1) si falta usarla.
		// Entre echos (enfriamiento corto) las que quedan se ven opacadas: bloqueadas, sin recarga.
		// Con el contador en 0 (tras el tercero) las tres se recargan juntas con la animación.
		int next = _player.EchoCount;
		bool blocked = next != 0 && !_player.Echo.IsReady;
		for (int j = 0; j < _runes.Count; j++)
		{
			_runes[j].Value = next == 0 ? _player.Echo.CooldownRatio : (j < next ? 0f : 1f);
			_runes[j].Modulate = blocked && j >= next ? RuneBlocked : Colors.White;
		}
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
