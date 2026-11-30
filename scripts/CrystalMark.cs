using Godot;

// Marca muy sutil del color de un cristal: unos fragmentos pequeños en el piso que guían hacia su zona.
// Se dibujan con sombreado normal, así que solo se ven donde llega la luz.
public partial class CrystalMark : Node2D
{
	[Export] public Color MarkColor = new(0.4f, 0.7f, 1f);
	[Export] public float Alpha = 0.45f;

	public override void _Ready()
	{
		QueueRedraw();
	}

	// Tres fragmentos en rombo, de tamaño y giro distintos (siempre iguales para una misma marca)
	public override void _Draw()
	{
		var rng = new RandomNumberGenerator { Seed = (ulong)GetPath().ToString().Hash() };
		var color = new Color(MarkColor, Alpha);

		for (int i = 0; i < 3; i++)
		{
			Vector2 center = new Vector2(rng.RandfRange(-18f, 18f), rng.RandfRange(-10f, 10f));
			float height = rng.RandfRange(7f, 13f);
			float width = height * 0.45f;
			float angle = rng.RandfRange(-0.7f, 0.7f);

			Vector2[] shard =
			{
				new(0, -height), new(width, 0), new(0, height * 0.7f), new(-width, 0)
			};
			for (int p = 0; p < shard.Length; p++)
				shard[p] = center + shard[p].Rotated(angle);

			DrawColoredPolygon(shard, color);
		}
	}
}
