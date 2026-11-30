using Godot;

// Pantalla de controles reutilizable: se usa en el menú principal y en la pausa.
// La lista se arma en código: acción a la izquierda, teclas centradas en una columna común y puntos que rellenan el espacio.
public partial class ControlsPanel : MenuPanel
{
	private static readonly (string Action, string Key)[] Rows =
	{
		("Move", "WASD / Arrows"),
		("ECHO", "Space"),
		("Interact", "E"),
		("Map", "M"),
		("Pause", "P"),
		("Main menu", "Backspace"),
		("Quit game", "ESC"),
	};

	private const float KeyColumnWidth = 260f;
	private const float DotsMinWidth = 140f;

	public override void _Ready()
	{
		base._Ready();

		var box = GetNode<VBoxContainer>("Center/Panel/VBox");
		Label oldList = box.GetNode<Label>("List");

		var grid = new GridContainer { Columns = 3 };
		grid.AddThemeConstantOverride("h_separation", 12);
		grid.AddThemeConstantOverride("v_separation", 14);

		foreach ((string action, string key) in Rows)
		{
			grid.AddChild(new Label { Text = action });

			var dots = new Label { ClipText = true, SizeFlagsHorizontal = Control.SizeFlags.ExpandFill, CustomMinimumSize = new Vector2(DotsMinWidth, 0) };
			dots.Resized += () => FillDots(dots);
			grid.AddChild(dots);

			grid.AddChild(new Label { Text = key, HorizontalAlignment = HorizontalAlignment.Center, CustomMinimumSize = new Vector2(KeyColumnWidth, 0) });
		}

		box.AddChild(grid);
		box.MoveChild(grid, oldList.GetIndex());
		oldList.QueueFree();
	}

	// Tantos puntos como quepan en el ancho de la columna
	private static void FillDots(Label dots)
	{
		float dotWidth = dots.GetThemeFont("font").GetStringSize(".", HorizontalAlignment.Left, -1, dots.GetThemeFontSize("font_size")).X;
		dots.Text = new string('.', Mathf.Max(0, (int)(dots.Size.X / dotWidth) - 1));
	}
}
