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
			"El secreto de las runas",
			"Mis runas comparten mi color",
			"Tres runas despiertan mi poder. Busca las que comparten mi color y colócalas en el orden correcto.",
			onClosed);
	}
}
