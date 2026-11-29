using Godot;

// Puerta: teletransporta al jugador al destino. Puede exigir el entrenamiento del echo, una llave o los 3 cristales.
public partial class Door : Interactable
{
	[Export] public Node2D Destination;

	// Sonidos: al cruzar y al intentar abrirla sin cumplir la condición
	[Export] public AudioStream OpenSound;
	[Export] public AudioStream LockedSound;
	[Export] public float DoorVolumeDb = -10f;  // más bajo que el ECHO

	// Condiciones configurables
	[Export] public bool RequiresEchoTraining = false;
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
				"DESCUBRE TU PODER",
				"UTILIZA ECHO",
				"Utiliza tus 3 ECHOS para desbloquear esta puerta.");
			return;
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
					"PUERTA SELLADA",
					$"Has despertado {activated} de 3 cristales. Despierta los tres para continuar.");
				return;
			}
		}

		// 3. Niveles: comprobar llave
		if (RequiresKey && Player.KeysCollected < 1)
		{
			Play(LockedSound);
			messages.Notify("LA PUERTA ESTÁ CERRADA", "Necesitas una llave para abrir esta puerta.");
			return;
		}

		// 4. Abrir puerta normalmente
		Play(OpenSound);
		Player.TeleportTo(Destination.GlobalPosition);
	}

	private void Play(AudioStream sound) => GetNode<AudioManager>("/root/AudioManager").PlaySound(sound, DoorVolumeDb);
}
