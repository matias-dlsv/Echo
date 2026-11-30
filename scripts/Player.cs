using Godot;

// Jugador = COORDINADOR. No hace el trabajo: conecta sus componentes (nodos hijos) y expone
// la API que usan el resto de scripts (perro, puertas, checkpoints, llaves, telarañas).
//
//   InputController   -> lee las teclas
//   PhysicsController -> mueve el cuerpo, lentitud, teletransporte
//   StateController   -> animaciones, llaves, checkpoint
//   AudioController   -> sonidos
//   PointLight2D      -> (script EchoController) poder echo y su luz
public partial class Player : CharacterBody2D
{
	private InputController _input;
	private PhysicsController _physics;
	private StateController _state;
	private AudioController _audio;
	private EchoController _echo;
	public int EchoCount => _echo?.EchoCount ?? 0;
	public bool CompletedEchoTraining =>
		_echo != null && _echo.CompletedEchoTraining;
	private CanvasLayer _deathUI;
	private ColorRect _deathBackground;
	private Label _deathLabel;
	private bool _isDying = false;
	private bool _tutorialDeathTipShown = false;

	// ---- Lo que leen otros scripts ----
	public bool IsEchoBoosted => _echo != null && _echo.IsBoosted;  // el esqueleto se congela con esta luz
	public bool IsDying => _isDying;
	public EchoController Echo => _echo;  // el HUD lee su enfriamiento

	// Pies del jugador: los enemigos miden el ataque y la profundidad desde aquí.
	// El origen está en el centro del cuerpo; los pies quedan 25 px más abajo (sprite de 32 px a escala 5).
	public Vector2 FeetPosition => GlobalPosition + new Vector2(0f, 25f);
	public float LightRadius => _echo?.LightRadius ?? 0f;
	public int KeysCollected => _state?.KeysCollected ?? 0;
	public bool HasMasterKey => _state?.HasMasterKey ?? false;

	public override void _Ready()
	{
		_input = Find<InputController>("InputController");
		_physics = Find<PhysicsController>("PhysicsController");
		_state = Find<StateController>("StateController");
		_audio = Find<AudioController>("AudioController");
		_echo = Find<EchoController>("PointLight2D");
		_deathUI = Find<CanvasLayer>("DeathUI");
		_deathBackground = Find<ColorRect>("DeathUI/ColorRect");
		_deathLabel = Find<Label>("DeathUI/DeathLabel");

		if (_deathUI == null || _deathBackground == null || _deathLabel == null)
		{
			SetPhysicsProcess(false);
			return;
		}

		// Inicializar la interfaz de muerte
		_deathUI.Show();

		_deathBackground.Show();
		_deathBackground.Modulate = new Color(1, 1, 1, 0);

		_deathLabel.Hide();

		if (_input == null || _physics == null || _state == null || _audio == null || _echo == null)
		{
			SetPhysicsProcess(false);  // faltan componentes: ya se avisó del error arriba
			return;
		}

		_input.EchoPressed += OnEchoPressed;
		_echo.EchoActivated += OnEchoActivated;

		AddToGroup("player");
		_state.SetCheckpoint(GlobalPosition);  // el punto de inicio es tu primer checkpoint
	}

	public override void _PhysicsProcess(double delta)
	{
		if (_isDying)
		{
			Velocity = Vector2.Zero;
			return;
		}
		_physics.SetDirection(_input.Direction);
		_state.UpdateAnimation(_physics.IsMoving, _physics.LastDirection, _physics.SlowFactor);
		_physics.Move();
	}

	private void OnEchoPressed()
	{
		if (_isDying)
			return;

		// En la zona segura de una antorcha encendida no se puede usar el ECHO (sería explorar la sala sin riesgo)
		if (!_echo.IsReady || Torch.Shelters(GetTree(), FeetPosition))
		{
			_echo.Deny();
			_audio.PlayEchoDenied();
			return;
		}

		bool loud = _echo.Activate();
		if (loud) _audio.PlayEcho();
	}

	// El echo ruidoso se oye: avisa a los enemigos que escuchan (grupo "listeners") dónde y hasta qué distancia
	private void OnEchoActivated(Vector2 origin, float radius)
	{
		if (_echo.IsEchoLoud)
		{
			GetTree().CallGroup("listeners", "HearNoise", origin, radius);
			Shake(10f, 0.3f);
		}
	}

	// ---- API pública (otros scripts llaman esto) ----

	// El perro (o una trampa) llama a esto cuando te alcanza
	public void TakeHit()
	{
		if (!Cheats.Invincible) Die();
	}

	// Sacude la cámara un momento (el tercer ECHO, que hace ruido)
	public void Shake(float amount, float time)
	{
		var camera = GetNodeOrNull<Camera2D>("Camera2D");
		if (camera == null) return;

		Tween shake = CreateTween();
		const int steps = 8;
		for (int i = 0; i < steps; i++)
		{
			float fade = 1f - (float)i / steps;
			var offset = new Vector2((float)GD.RandRange(-1.0, 1.0), (float)GD.RandRange(-1.0, 1.0)) * amount * fade;
			shake.TweenProperty(camera, "offset", offset, time / steps);
		}
		shake.TweenProperty(camera, "offset", Vector2.Zero, 0.05f);
	}

	// ---- Cinemáticas de interacción (ver Cinematic) ----
	public Camera2D Camera => GetNode<Camera2D>("Camera2D");

	// Con el juego pausado, el sprite y la cámara deben seguir funcionando
	public void SetCinematic(bool on)
	{
		var mode = on ? ProcessModeEnum.Always : ProcessModeEnum.Inherit;
		GetNode<AnimatedSprite2D>("AnimatedSprite2D").ProcessMode = mode;
		Camera.ProcessMode = mode;
	}

	// Anima al jugador mirando hacia dir, corriendo o quieto
	public void Face(Vector2 dir, bool moving) => _state.UpdateAnimation(moving, dir, 1f);

	// Un Checkpoint guarda dónde reapareces
	public void SetCheckpoint(Vector2 globalPos) => _state.SetCheckpoint(globalPos);

	// Una KeyPickup suma una llave
	public void AddKey() => _state.AddKey();

	// Lo usa el cheat de llaves
	public void SetKeys(int count) => _state.SetKeys(count);

	// El cofre final da la llave maestra; también la usa el cheat de llaves
	public void SetMasterKey(bool has) => _state.SetMasterKey(has);

	// Una Cobweb te frena mientras estás dentro
	public void EnterSlow(float factor) => _physics.EnterSlow(factor);
	public void ExitSlow() => _physics.ExitSlow();

	// La baba del slime te deja lento un tiempo fijo
	public void SlowFor(float factor, float seconds) => _physics.SlowFor(factor, seconds);

	// Una Door te mueve al otro lado
	public void TeleportTo(Vector2 globalPos) => _physics.TeleportTo(globalPos);

	private async void Die()
	{
		if (_isDying)
			return;

		_isDying = true;

		_echo.ResetEcho();
		_audio.StopAll();
		_audio.PlayDeathHit();

		// Animación de muerte completa y después el fundido a negro
		AnimatedSprite2D sprite = GetNode<AnimatedSprite2D>("AnimatedSprite2D");
		sprite.SpeedScale = 1f;
		sprite.Play("x_dying");
		await ToSignal(sprite, AnimatedSprite2D.SignalName.AnimationFinished);
		_audio.PlayDeathFall();

		_deathBackground.Show();
		_deathLabel.Hide();

		// Oscurecer gradualmente la pantalla
		Tween fadeOut = CreateTween();
		fadeOut.TweenProperty(
			_deathBackground,
			"modulate:a",
			1.0f,
			0.5f
		);

		await ToSignal(fadeOut, Tween.SignalName.Finished);

		// Mostrar mensaje de muerte
		_deathLabel.Show();

		await ToSignal(
			GetTree().CreateTimer(1.0),
			SceneTreeTimer.SignalName.Timeout
		);

		// Reiniciar enemigos y trampas
		GetTree().CallGroup("resettable", "ResetToDefault");

		// Volver al último checkpoint y ponerse de pie (la pantalla sigue en negro)
		TeleportTo(_state.RespawnPosition);
		_physics.ClearTimedSlow();
		_state.UpdateAnimation(false, _physics.LastDirection, 1f);

		// Ocultar mensaje
		_deathLabel.Hide();

		// Volver a iluminar la pantalla
		Tween fadeIn = CreateTween();
		fadeIn.TweenProperty(
			_deathBackground,
			"modulate:a",
			0.0f,
			0.5f
		);

		await ToSignal(fadeIn, Tween.SignalName.Finished);

		_deathBackground.Hide();
		_isDying = false;

		// Mostrar consejo después de la primera muerte del tutorial
		if (!_tutorialDeathTipShown)
		{
			TutorialController tutorial = GetTree()
				.CurrentScene.GetNodeOrNull<TutorialController>("TutorialController");

			if (tutorial != null)
			{
				_tutorialDeathTipShown = true;

				MessageBox.Of(this).ShowMessage(
					"Use the ECHO to your advantage",
					"Survival tip",
					"The third ECHO makes a sound that attracts creatures. Use it to lure them away from your path and escape."
				);
			}
		}
	}

	// Busca un componente por nombre y avisa exactamente qué falta
	private T Find<T>(string path) where T : Node
	{
		Node raw = GetNodeOrNull(path);

		if (raw == null)
		{
			GD.PushError($"Player: no existe un nodo hijo llamado '{path}'.");
			return null;
		}
		if (raw is not T node)
		{
			GD.PushError($"Player: el nodo '{path}' existe, pero le falta asignarle el script {typeof(T).Name}.");
			return null;
		}
		return node;
	}
}
