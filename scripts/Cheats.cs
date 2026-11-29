using Godot;
using System.Collections.Generic;
using System.Linq;

// Cheats (Autoload). F1: completar nivel, F2: +1 llave (cicla hasta las que pide la salida),
// F3: invencible, F4: luz total, F5: mapa completo (se activa y se apaga), F6: activar/desactivar los cristales. F3, F4 y F5 se mantienen entre niveles.
public partial class Cheats : CanvasLayer
{
	// Lo leen Player y PhysicsController
	public static bool Invincible { get; private set; }

	// Lo lee el esqueleto: con luz total queda siempre iluminado (congelado)
	public static bool FullLight { get; private set; }

	// Lo lee ExplorationMap: dibuja todo el piso sin tocar lo que el jugador exploró
	public static bool FullMap { get; private set; }
	private Label _label;  // muestra los cheats activos

	public override void _Ready()
	{
		Layer = 95;
		_label = new Label { MouseFilter = Control.MouseFilterEnum.Ignore };
		_label.SetAnchorsPreset(Control.LayoutPreset.TopRight);
		_label.OffsetRight = -16;
		_label.OffsetTop = 16;
		_label.GrowHorizontal = Control.GrowDirection.Begin;  // crece hacia la izquierda: no se sale de la pantalla
		_label.AddThemeFontSizeOverride("font_size", 14);
		AddChild(_label);

		GetTree().SceneChanged += OnSceneChanged;
	}

	// La luz total sigue activa en el siguiente nivel; la etiqueta solo se ve en niveles
	private void OnSceneChanged()
	{
		ApplyFullLight();
		_label.Visible = GetTree().GetFirstNodeInGroup("player") != null;
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (@event is not InputEventKey key || !key.Pressed || key.Echo) return;
		if (GetTree().GetFirstNodeInGroup("player") is not Player player) return;  // solo en niveles

		switch (key.Keycode)
		{
			case Key.F1: FindAll<ExitDoor>().FirstOrDefault()?.CompleteLevel(); break;
			case Key.F2: CycleKeys(player); break;
			case Key.F3: Invincible = !Invincible; break;
			case Key.F4: FullLight = !FullLight; ApplyFullLight(); break;
			case Key.F5: ToggleFullMap(); break;
			case Key.F6: ToggleCrystals(); break;
			default: return;
		}

		GetViewport().SetInputAsHandled();
		UpdateLabel();
	}

	// F5: lo llama también el mapa, que con el juego en pausa no recibe las teclas de este nodo
	public void ToggleFullMap()
	{
		FullMap = !FullMap;
		UpdateLabel();
	}

	// Suma una llave; al pasar de las que pide la puerta de salida, vuelve a 0
	private void CycleKeys(Player player)
	{
		int max = FindAll<ExitDoor>().FirstOrDefault()?.RequiredKeys ?? 0;
		if (player.KeysCollected >= max) player.SetKeys(0);
		else player.AddKey();
	}

	// Si no están todos activos, los activa todos; si ya lo están, los apaga
	private void ToggleCrystals()
	{
		var crystals = FindAll<Crystal>().ToList();
		bool activate = !crystals.All(c => c.IsActivated);
		foreach (Crystal c in crystals)
		{
			if (activate) c.Activate();
			else c.Deactivate();
		}
	}

	// La oscuridad de cada nivel es un CanvasModulate negro: ocultarlo muestra todo. Las runas del suelo también brillan.
	private void ApplyFullLight()
	{
		foreach (CanvasModulate dark in FindAll<CanvasModulate>())
			dark.Visible = !FullLight;
		foreach (RuneTile rune in FindAll<RuneTile>())
			rune.SetGlowing(FullLight);
	}

	private void UpdateLabel()
	{
		var active = new List<string>();
		if (Invincible) active.Add("Invencible");
		if (FullLight) active.Add("Luz total");
		if (FullMap) active.Add("Mapa completo");
		_label.Text = string.Join("  ·  ", active);
	}

	// Busca en toda la escena actual los nodos de un tipo (incluye scripts C#)
	private IEnumerable<T> FindAll<T>() where T : Node =>
		GetTree().CurrentScene.FindChildren("*", "", true, false).OfType<T>();
}
