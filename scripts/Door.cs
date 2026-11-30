using Godot;
using System.Linq;
using System.Threading.Tasks;

// Puerta: teletransporta al jugador al destino. Puede exigir el entrenamiento del echo, una llave, los 3 cristales
// (con un sello de gemas) o la llave maestra (con un candado morado).
public partial class Door : Interactable
{
	[Export] public Node2D Destination;

	// Sonidos: al cruzar y al intentar abrirla sin cumplir la condición
	[Export] public AudioStream OpenSound;
	[Export] public AudioStream LockedSound;
	[Export] public float DoorVolumeDb = -10f;  // más bajo que el ECHO
	[Export] public float CrossFadeTime = 0.25f;  // duración de cada fundido al cruzar

	// Condiciones configurables
	[Export] public bool RequiresEchoTraining = false;
	[Export] public bool RequiresTorchTraining = false;
	[Export] public bool RequiresMapTraining = false;
	[Export] public bool RequiresKey = false;
	[Export] public int KeysRequired = 1;  // cuántas llaves pide (con RequiresKey)
	[Export] public bool RequiresCrystals = false;  // lleva un sello con 3 gemas (CrystalSeal)
	[Export] public bool RequiresMasterKey = false;  // lleva un candado morado y se abre con la llave maestra

	// Cristales asignados desde el Inspector
	[Export] public Crystal CrystalBlue;
	[Export] public Crystal CrystalYellow;
	[Export] public Crystal CrystalPurple;

	// Candado y sello: se dibujan sobre la puerta, desplazados desde su centro
	[Export] public Texture2D LockTexture;  // hoja del candado: 17 cuadros, el 0 cerrado y el 8 abierto
	[Export] public Texture2D KeyTexture;   // la llave que vuela al candado (hoja del tileset)
	[Export] public Vector2 LockOffset = new(0f, -55f);  // sobre la hoja de la puerta, no bajo ella
	[Export] public Vector2 SealOffset = new(0f, -46f);  // posición del sello sobre la hoja, en ejes locales de la puerta
	[Export] public float SealRotation = 0f;  // grados extra del sello (180 lo da vuelta en las puertas de lado)
	[Export] public float StandDistance = 130f;  // cinemática: a cuántos px al costado se para el jugador
	[Export] public float CinematicZoom = 1.8f;

	private const int LockOpenFrame = 8;
	private static readonly Color MasterColor = new(0.75f, 0.45f, 1f);

	private Sprite2D _lock;
	private CrystalSeal _seal;
	private bool _busy;  // cinemática en curso
	private bool _opened;  // el candado o el sello ya se abrió: después se cruza sin cinemática

	protected override string DefaultPrompt => "Press E to open";
	protected override bool CanInteract => Destination != null && !_busy;

	public override void _Ready()
	{
		base._Ready();

		if (RequiresMasterKey && LockTexture != null)
		{
			_lock = new Sprite2D { Texture = LockTexture, Hframes = 17, Position = LockOffset, Scale = Vector2.One * 2.4f, Modulate = MasterColor, ZIndex = 1 };
			AddChild(_lock);
		}
		if (RequiresCrystals)
		{
			AddToGroup("sealed_doors");
			_seal = new CrystalSeal { Position = SealOffset, Rotation = Mathf.DegToRad(SealRotation), ZIndex = -1 };  // detrás del jugador; gira con la puerta (vertical en las puertas de lado)
			AddChild(_seal);
			_seal.Setup(CrystalYellow, CrystalPurple, CrystalBlue);
		}
	}

	protected override void Interact()
	{
		MessageBox messages = MessageBox.Of(this);

		// 1. Tutorial: exige haber usado los 3 ECHOS
		if (RequiresEchoTraining && !Player.CompletedEchoTraining)
		{
			messages.ShowMessage(
				 "Discover your power",
					"Use the ECHO",
					"Use your 3 ECHOES to unlock this door.\n\n" +
					"Press SPACE to use the ECHO.");
			return;
		}
		// Tutorial de la antorcha: antes de seguir hay que haber encendido alguna (es donde reaparecerás)
		if (RequiresTorchTraining && !GetTree().GetNodesInGroup("torches").OfType<Torch>().Any(t => t.Lit))
		{
			messages.ShowMessage(
				"The torch",
				"Light a torch",
				"If you die, you will respawn at the last torch you lit, and its light protects you from monsters.\n\n" +
				"Get close to the torch and press E to light it before crossing.");
			return;
		}
		// Tutorial del mapa
		if (RequiresMapTraining)
		{
			ExplorationMap map = GetTree()
				.GetFirstNodeInGroup("exploration_map")
				as ExplorationMap;

			if (map == null)
			{
				GD.PushError(
					"Door: falta ExplorationMap en el nivel.");
				return;
			}

			if (!map.CompletedMapTraining)
			{
				messages.ShowMessage(
					"The temple map",
					"Do not lose your way",
					"Press M to open the map. " +
					"Move the cursor with WASD or the arrows and " +
					"press E on an explored area to " +
					"place an X. Close the map with M " +
					"and open this door again.");

				return;
			}
		}

		// 2. Nivel 3: comprobar cristales
		if (RequiresCrystals)
		{
			int activated = 0;
			if (CrystalBlue != null && CrystalBlue.IsActivated) activated++;
			if (CrystalYellow != null && CrystalYellow.IsActivated) activated++;
			if (CrystalPurple != null && CrystalPurple.IsActivated) activated++;

			if (activated < 3)
			{
				Play(LockedSound);
				messages.Notify(
					"Sealed door",
					$"You have awakened {activated} of 3 crystals. Awaken all three to continue.");
				return;
			}
		}

		// 3. Niveles: comprobar llave
		if (RequiresKey && Player.KeysCollected < KeysRequired)
		{
			Play(LockedSound);
			messages.Notify("The door is locked", KeysRequired == 1
				? "You need a key to open this door."
				: $"You need {KeysRequired} keys to open this door.");
			return;
		}

		// 4. Llave maestra (Level3)
		if (RequiresMasterKey && !Player.HasMasterKey)
		{
			Play(LockedSound);
			messages.Notify("The door is sealed", "Only the master key can open this door.");
			return;
		}

		// 5. Primera vez con candado o sello: cinemática y luego cruza
		if (!_opened && (_lock != null || _seal != null))
		{
			_ = OpenWithCinematic();
			return;
		}

		// 6. Abrir puerta normalmente
		Cross();
	}

	// El candado se abre con la llave maestra volando hasta él, o el sello de cristales se quiebra
	private async Task OpenWithCinematic()
	{
		_busy = true;
		Node2D target = _lock != null ? _lock : _seal;

		await Cinematic.Play(this, Player, target.GlobalPosition, CinematicZoom, StandDistance, async () =>
		{
			if (_lock != null) await OpenLock();
			else await _seal.Break();
		}, lightFocus: true);

		_opened = true;
		_busy = false;

		// Las puertas selladas de la misma sala se abren juntas: el sello de la otra desaparece
		if (_seal != null)
			foreach (Door other in GetTree().GetNodesInGroup("sealed_doors").OfType<Door>())
				other.RemoveSeal();
		Cross();
	}

	// Sello ya roto desde otra puerta: esta se cruza sin cinemática
	private void RemoveSeal()
	{
		_opened = true;
		_seal.Visible = false;
	}

	// La llave maestra vuela al candado, este se abre y se desvanece
	private async Task OpenLock()
	{
		await Cinematic.FlyKey(this, Player, KeyTexture, _lock.GlobalPosition, 4f, MasterColor);
		Play(OpenSound);

		Tween open = Cinematic.NewTween(this);
		open.TweenProperty(_lock, "frame", LockOpenFrame, 0.6f);
		open.TweenInterval(0.3f);
		open.TweenProperty(_lock, "modulate:a", 0f, 0.3f);
		await ToSignal(open, Tween.SignalName.Finished);
	}

	// Cruza con fundido: negro, teletransporte y vuelta (el juego queda pausado un instante)
	private async void Cross()
	{
		Player player = Player;
		ScreenFade fade = ScreenFade.Of(this);

		Play(OpenSound);
		GamePause.Request(GetTree(), this);
		await ToSignal(fade.FadeTo(1f, CrossFadeTime), Tween.SignalName.Finished);

		player.TeleportTo(Destination.GlobalPosition);
		await ToSignal(fade.FadeTo(0f, CrossFadeTime), Tween.SignalName.Finished);
		GamePause.Release(GetTree(), this);
	}

	private void Play(AudioStream sound) => GetNode<AudioManager>("/root/AudioManager").PlaySound(sound, DoorVolumeDb);
}
