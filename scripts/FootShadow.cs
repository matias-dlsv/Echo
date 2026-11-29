using Godot;

// Sombra elíptica bajo los pies de un personaje cuyo sprite no la trae dibujada (hoy solo el perro).
// Va como primer hijo, así se dibuja debajo del sprite.
public partial class FootShadow : Node2D
{
	[Export] public Vector2 Radius = new(35, 12);
	[Export] public float Alpha = 0.35f;

	public override void _Draw()
	{
		const int points = 24;
		var polygon = new Vector2[points];
		for (int i = 0; i < points; i++)
		{
			float angle = Mathf.Tau * i / points;
			polygon[i] = new Vector2(Mathf.Cos(angle) * Radius.X, Mathf.Sin(angle) * Radius.Y);
		}
		DrawColoredPolygon(polygon, new Color(0, 0, 0, Alpha));
	}
}
