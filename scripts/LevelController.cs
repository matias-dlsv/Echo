using Godot;
using System;

// Controlador de los niveles 1 a 3: por ahora solo guarda la pista del primer cristal.
public partial class LevelController : Node
{
	public bool CrystalHintShown { get; private set; }

	// Pista que aparece una sola vez, al interactuar con el primer cristal; onClosed se ejecuta al cerrarla
	public void ShowFirstCrystalHint(Action onClosed)
	{
		CrystalHintShown = true;

		MessageBox.Of(this).ShowMessage(
			"The secret of the runes",
			"My runes share my color",
			"Two runes awaken my power. Use the ECHO to find the ones that glow in my color, in the rooms around me, and place them in any order.",
			onClosed);
	}
}
