using Godot;

public partial class CrystalCounter : Label
{
	[Export] public Crystal CrystalBlue;
	[Export] public Crystal CrystalYellow;
	[Export] public Crystal CrystalPurple;

	[Export] public float IconWidth = 48f;
	[Export] public float IconHeight = 72f;
	[Export] public float IconSpacing = 12f;

	private TextureRect[] _icons = new TextureRect[3];

	private AtlasTexture[] _offTextures =
		new AtlasTexture[3];

	private AtlasTexture[] _onTextures =
		new AtlasTexture[3];

	private bool[] _states = new bool[3];

	private Crystal[] _crystals;

	public override void _Ready()
	{
		// Eliminar el contador de texto.
		Text = "";

		MouseFilter = MouseFilterEnum.Ignore;

		_crystals = new Crystal[]
		{
			CrystalBlue,
			CrystalYellow,
			CrystalPurple
		};

		Texture2D atlas = GD.Load<Texture2D>(
            "res://assets/art/crystals/crystals.png"
		);

		if (atlas == null)
		{
			GD.PushError("CrystalCounter: falta crystals.png");
			SetProcess(false);
			return;
		}

		// Mantener la estetica pixel art.
		TextureFilter = TextureFilterEnum.Nearest;

		// Regiones individuales del spritesheet.
		_offTextures[0] = CreateTexture(
			atlas, 110, 145, 270, 420);

		_onTextures[0] = CreateTexture(
			atlas, 420, 145, 270, 420);

		_offTextures[1] = CreateTexture(
			atlas, 790, 145, 270, 420);

		_onTextures[1] = CreateTexture(
			atlas, 1100, 145, 270, 420);

		_offTextures[2] = CreateTexture(
			atlas, 1470, 145, 270, 420);

		_onTextures[2] = CreateTexture(
			atlas, 1780, 145, 270, 420);

		for (int i = 0; i < 3; i++)
		{
			TextureRect icon = new TextureRect();

			AddChild(icon);

			icon.Position = new Vector2(
				i * (IconWidth + IconSpacing),
				0
			);

			icon.ExpandMode =
				TextureRect.ExpandModeEnum.IgnoreSize;

			icon.StretchMode =
				TextureRect.StretchModeEnum.KeepAspectCentered;

			icon.Size = new Vector2(
				IconWidth,
				IconHeight
			);

			icon.PivotOffset = icon.Size / 2f;

			icon.MouseFilter = MouseFilterEnum.Ignore;

			_states[i] =
				_crystals[i] != null &&
				_crystals[i].IsActivated;

			icon.Texture = _states[i]
				? _onTextures[i]
				: _offTextures[i];

			_icons[i] = icon;
		}
	}

	private AtlasTexture CreateTexture(
		Texture2D atlas,
		float x,
		float y,
		float width,
		float height)
	{
		return new AtlasTexture
		{
			Atlas = atlas,
			Region = new Rect2(
				x, y, width, height
			),
			FilterClip = true
		};
	}

	public override void _Process(double delta)
	{
		for (int i = 0; i < 3; i++)
		{
			if (_crystals[i] == null ||
				_icons[i] == null)
				continue;

			bool activated =
				_crystals[i].IsActivated;

			if (activated == _states[i])
				continue;

			_states[i] = activated;

			_icons[i].Texture = activated
				? _onTextures[i]
				: _offTextures[i];

			if (activated)
				AnimateCrystal(_icons[i]);
		}
	}

	private void AnimateCrystal(TextureRect icon)
	{
		icon.Scale = Vector2.One;

		Tween tween = CreateTween();

		tween.TweenProperty(
			icon,
			"scale",
			new Vector2(1.25f, 1.25f),
			0.15f
		).SetTrans(Tween.TransitionType.Back)
		 .SetEase(Tween.EaseType.Out);

		tween.TweenProperty(
			icon,
			"scale",
			Vector2.One,
			0.25f
		).SetTrans(Tween.TransitionType.Sine)
		 .SetEase(Tween.EaseType.Out);
	}
}
