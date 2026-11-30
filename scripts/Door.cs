using Godot;
using System.Linq;

// Puerta: teletransporta al jugador al destino. Puede exigir el entrenamiento del echo, una llave o los 3 cristales.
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
	[Export] public bool RequiresCrystals = false;

	// Cristales asignados desde el Inspector
	[Export] public Crystal CrystalBlue;
	[Export] public Crystal CrystalYellow;
	[Export] public Crystal CrystalPurple;

	protected override string DefaultPrompt => "Press E to open";
	protected override bool CanInteract => Destination != null;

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

		// 4. Abrir puerta normalmente
		Cross();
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
