using Godot;

// Llave: acércate y aprieta E para recogerla. Al recogerla desaparece.
public partial class KeyPickup : Interactable
{
	[Export] public AudioStream PickupSound;

	private bool _collected;

	protected override string DefaultPrompt => "Presiona E para recoger";
	protected override bool CanInteract => !_collected;

	protected override void Interact()
	{
		_collected = true;
		Player.AddKey();
		GetNode<AudioManager>("/root/AudioManager").PlaySound(PickupSound);
		GetNode<SaveGame>("/root/SaveGame").MarkKeyCollected(this);
		QueueFree();  // desaparece
	}
}
