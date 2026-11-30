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
	[Export] public bool RequiresCrystals = false;

	// Cristales asignados desde el Inspector
	[Export] public Crystal CrystalBlue;
	[Export] public Crystal CrystalYellow;
	[Export] public Crystal CrystalPurple;

	protected override string DefaultPrompt => "Presiona E para abrir";
	protected override bool CanInteract => Destination != null;

	protected override void Interact()
	{
		MessageBox messages = MessageBox.Of(this);

		// 1. Tutorial: exige haber usado los 3 ECHOS
		if (RequiresEchoTraining && !Player.CompletedEchoTraining)
		{
			messages.ShowMessage(
				 "Descubre tu poder",
					"Utiliza el ECHO",
					"Utiliza tus 3 ECHOS para desbloquear esta puerta.\n\n" +
					"Presiona SPACE para activar el ECHO.");
			return;
		}
		// Tutorial de la antorcha: antes de seguir hay que haber encendido alguna (es donde reaparecerás)
		if (RequiresTorchTraining && !GetTree().GetNodesInGroup("torches").OfType<Torch>().Any(t => t.Lit))
		{
			messages.ShowMessage(
				"La antorcha",
				"Enciende una antorcha",
				"Si mueres, reaparecerás en la última antorcha que enciendas, y su luz te protege de los monstruos.\n\n" +
				"Acércate a la antorcha y presiona E para encenderla antes de cruzar.");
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
					"El mapa del templo",
					"No pierdas tu camino",
					"Presiona M para abrir el mapa. " +
					"Mueve el cursor con WASD o las flechas y " +
					"presiona E sobre una zona explorada para " +
					"colocar una X. Cierra el mapa con M " +
					"y vuelve a abrir esta puerta.");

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
					"Puerta sellada",
					$"Has despertado {activated} de 3 cristales. Despierta los tres para continuar.");
				return;
			}
		}

		// 3. Niveles: comprobar llave
		if (RequiresKey && Player.KeysCollected < 1)
		{
			Play(LockedSound);
			messages.Notify("La puerta está cerrada", "Necesitas una llave para abrir esta puerta.");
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
