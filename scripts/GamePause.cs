using Godot;
using System.Collections.Generic;

// Pausa centralizada: el juego queda pausado mientras haya al menos un "dueño" que la pidió
// (menú de pausa, mensaje, puzzle, fundido de nivel). Así uno no quita la pausa de otro.
public static class GamePause
{
	private static readonly HashSet<object> Holders = new();

	public static bool IsPaused => Holders.Count > 0;

	public static void Request(SceneTree tree, object holder)
	{
		Holders.Add(holder);
		tree.Paused = true;
	}

	public static void Release(SceneTree tree, object holder)
	{
		Holders.Remove(holder);
		tree.Paused = Holders.Count > 0;
	}

	// Al volver al menú: nadie debe seguir pausando
	public static void Clear(SceneTree tree)
	{
		Holders.Clear();
		tree.Paused = false;
	}
}
