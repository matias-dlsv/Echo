using Godot;

// Antorcha = checkpoint. Se enciende una sola vez con E: guarda la partida, marca dónde reapareces
// y deja una luz permanente. Alrededor hay una zona segura (SafeRadius, con un anillo de luz en el borde):
// los enemigos no atacan dentro de ella y no pueden entrar (ver Shelters y KeepOut).
public partial class Torch : Interactable
{
	[Export] public AudioStream IgniteSound;
	[Export] public float IgniteVolumeDb = -4f;
	[Export] public float SafeRadius = 200f;      // px globales: radio de la zona segura; la luz y el anillo se ajustan solos
	[Export] public float LightEnergy = 2.0f;
	[Export] public float RingEnergy = 0.8f;
	[Export] public bool ExplainOnLight = false;  // tutorial: la primera antorcha explica qué hace

	private const int LitFrames = 4;      // la hoja tiene 1 cuadro apagado y 4 con llama
	private const float FrameRate = 8f;   // cuadros de llama por segundo
	private const float EdgeBand = 8f;    // margen fuera del borde donde los enemigos ya no avanzan hacia dentro
	private const float PushOutSpeed = 150f;  // velocidad con que se saca a un enemigo que quedó dentro

	public bool Lit { get; private set; }

	private Sprite2D _sprite;
	private PointLight2D _light;
	private PointLight2D _ring;  // anillo de luz en el borde de la zona segura
	private Marker2D _spawn;
	private Player _playerNode;
	private float _lightFactor;  // 0 = luz apagada, 1 = plena (sube al encender)
	private float _time;
	private Tween _igniteTween;

	protected override string DefaultPrompt => "Presiona E para encender";
	protected override bool CanInteract => !Lit;

	public override void _Ready()
	{
		base._Ready();
		AddToGroup("torches");
		_sprite = GetNode<Sprite2D>("Sprite");
		_light = GetNode<PointLight2D>("Light");
		_spawn = GetNode<Marker2D>("SpawnPoint");
		_time = GD.Randf() * 10f;  // cada antorcha parpadea distinto

		// Radio en px globales = (mitad de la textura * tramo visible del degradado) * escala del nodo * TextureScale
		float scale = Mathf.Abs(GlobalScale.X);
		_light.TextureScale = SafeRadius / (24.6f * scale);  // textura de 80 px; el degradado llega a negro en 0.615 del radio
		CreateRing(scale);
	}

	// Anillo de luz (negro al centro y fuera, claro en el borde): marca hasta dónde llega la zona segura
	private void CreateRing(float scale)
	{
		var gradient = new Gradient
		{
			Offsets = new[] { 0f, 0.44f, 0.5f, 0.56f, 1f },
			Colors = new[] { Colors.Black, Colors.Black, Colors.White, Colors.Black, Colors.Black }
		};
		var texture = new GradientTexture2D
		{
			Gradient = gradient,
			Fill = GradientTexture2D.FillEnum.Radial,
			FillFrom = new Vector2(0.5f, 0.5f),
			FillTo = new Vector2(1f, 0.5f),
			Width = 256,
			Height = 256
		};

		_ring = new PointLight2D
		{
			Texture = texture,
			TextureScale = SafeRadius / (0.5f * 128f * scale),  // el anillo brilla a la mitad del radio de la textura
			Color = _light.Color,
			Energy = 0f,
			Enabled = false,
			Position = new Vector2(0f, -2f),  // centrado en la base del brasero
			ShadowEnabled = _light.ShadowEnabled,
			ShadowFilter = _light.ShadowFilter
		};
		AddChild(_ring);
	}

	// ---------- Zona segura ----------

	// ¿Esta posición está dentro de la zona de alguna antorcha encendida? Lo consultan perros y esqueletos.
	public static bool Shelters(SceneTree tree, Vector2 position)
	{
		foreach (Node node in tree.GetNodesInGroup("torches"))
			if (node is Torch { Lit: true } torch && torch.GlobalPosition.DistanceTo(position) <= torch.SafeRadius)
				return true;
		return false;
	}

	// Corrige la velocidad de un enemigo para que no entre a ninguna zona segura: contra el borde se desliza
	// por fuera (se quita la parte de la velocidad que apunta hacia dentro) y si ya está dentro se le empuja hacia fuera.
	public static Vector2 KeepOut(SceneTree tree, Vector2 position, Vector2 velocity)
	{
		foreach (Node node in tree.GetNodesInGroup("torches"))
		{
			if (node is not Torch { Lit: true } torch) continue;

			Vector2 away = position - torch.GlobalPosition;
			float distance = away.Length();
			if (distance > torch.SafeRadius + EdgeBand) continue;

			Vector2 normal = distance > 1f ? away / distance : Vector2.Down;
			float inward = velocity.Dot(normal);
			if (inward < 0f) velocity -= normal * inward;
			if (distance < torch.SafeRadius) velocity += normal * PushOutSpeed;
		}
		return velocity;
	}

	// ---------- Encender ----------

	
	protected override void Interact()
	{
		// Apagar todas las demás antorchas.
		foreach (Node node in GetTree().GetNodesInGroup("torches"))
		{
			if (node is Torch torch && torch != this && torch.Lit)
			{
				torch.SetUnlit();
			}
		}

		// Encender la antorcha actual.
		Tween rise = SetLit(animate: true);

		Vector2 spawn = _spawn.GlobalPosition;
		Player.SetCheckpoint(spawn);

		SaveGame save = GetNode<SaveGame>("/root/SaveGame");
		save.MarkTorchLit(this);
		save.SaveCheckpoint(spawn);

		GetNode<AudioManager>("/root/AudioManager")
			.PlaySound(IgniteSound, IgniteVolumeDb);

		ShowCornerIcon();

		// Mantener el mensaje original del tutorial.
		if (ExplainOnLight)
			rise.TweenCallback(Callable.From(() => MessageBox.Of(this).ShowMessage(
				"Antorcha encendida",
				"Tu progreso queda guardado",
				"Si mueres, volverás a la última antorcha que encendiste. Las criaturas no pueden entrar al círculo de luz.")));
	}


	// Deja la antorcha encendida. También lo usa SaveGame al continuar (sin animación).
	
	public Tween SetLit(bool animate = false)
	{
		_igniteTween?.Kill();

		Lit = true;

		_light.Enabled = true;
		_ring.Enabled = true;

		if (!animate)
		{
			_lightFactor = 1f;
			return null;
		}

		_lightFactor = 0f;

		_igniteTween = CreateTween();

		_igniteTween.TweenMethod(
			Callable.From<float>(v => _lightFactor = v),
			0f,
			1f,
			0.8f
		);

		return _igniteTween;
	}
	
	// apaga la luz 
	public void SetUnlit()
	{
		// Cancelar cualquier animación pendiente.
		_igniteTween?.Kill();
		_igniteTween = null;

		// Permitir que vuelva a encenderse.
		Lit = false;

		// Restaurar apariencia apagada.
		_lightFactor = 0f;
		_sprite.Frame = 0;

		// Apagar la luz.
		_light.Enabled = false;
		_light.Energy = 0f;

		// Desactivar el anillo de protección.
		_ring.Enabled = false;
		_ring.Energy = 0f;
	}



	// Llama animada, luz que parpadea suave y orden de dibujo respecto al jugador
	public override void _Process(double delta)
	{
		base._Process(delta);
		SortWithPlayer();
		if (!Lit) return;

		_time += (float)delta;
		_sprite.Frame = 1 + (int)(_time * FrameRate) % LitFrames;
		float flicker = 1f + 0.07f * Mathf.Sin(_time * 9f) + 0.05f * Mathf.Sin(_time * 23.3f);
		_light.Energy = LightEnergy * _lightFactor * flicker;
		_ring.Energy = RingEnergy * _lightFactor;
	}

	// El jugador tiene z_index 1: si sus pies están más arriba que la base del brasero, el brasero se dibuja
	// encima (el jugador pasa por detrás); si no, queda debajo del jugador
	private void SortWithPlayer()
	{
		_playerNode ??= GetTree().GetFirstNodeInGroup("player") as Player;
		if (_playerNode != null) ZIndex = _playerNode.FeetPosition.Y < GlobalPosition.Y ? 2 : 0;
	}

	// Ícono de la antorcha en la esquina superior derecha: aparece, se queda un momento y se desvanece
	private void ShowCornerIcon()
	{
		var layer = new CanvasLayer { Layer = 90 };
		GetTree().CurrentScene.AddChild(layer);

		var icon = new TextureRect
		{
			Texture = new AtlasTexture { Atlas = _sprite.Texture, Region = new Rect2(64, 0, 32, 32) },
			TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
			MouseFilter = Control.MouseFilterEnum.Ignore,
			Modulate = new Color(1f, 1f, 1f, 0f)
		};
		layer.AddChild(icon);
		icon.SetAnchorsPreset(Control.LayoutPreset.TopRight);
		icon.OffsetLeft = -84;
		icon.OffsetRight = -20;
		icon.OffsetTop = 20;
		icon.OffsetBottom = 84;

		Tween tween = layer.CreateTween();
		tween.TweenProperty(icon, "modulate:a", 1f, 0.3f);
		tween.TweenInterval(1.8f);
		tween.TweenProperty(icon, "modulate:a", 0f, 0.6f);
		tween.TweenCallback(Callable.From(layer.QueueFree));
	}
}
