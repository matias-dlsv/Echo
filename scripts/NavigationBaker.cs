using Godot;

// Región de navegación del nivel: al cargar, hornea la malla por la que caminan los enemigos.
// Zona caminable = el rectángulo que ocupa el tilemap principal; obstáculos = los tiles con colisión
// de todas las capas. AgentRadius deja un margen junto a las paredes para que no rocen las esquinas.
public partial class NavigationBaker : NavigationRegion2D
{
	[Export] public TileMapLayer Ground;       // capa que define el tamaño del nivel
	[Export] public float AgentRadius = 32f;  // radio del enemigo más grande (px globales)

	public override void _Ready()
	{
		var polygon = new NavigationPolygon
		{
			AgentRadius = AgentRadius,
			ParsedGeometryType = NavigationPolygon.ParsedGeometryTypeEnum.StaticColliders,
		};
		polygon.AddOutline(LevelOutline());

		// Lee las colisiones de todo el nivel (los tilemaps son hijos del nodo raíz) y hornea
		var geometry = new NavigationMeshSourceGeometryData2D();
		NavigationServer2D.ParseSourceGeometryData(polygon, geometry, GetParent());
		NavigationServer2D.BakeFromSourceGeometryData(polygon, geometry);
		NavigationPolygon = polygon;
	}

	// Esquinas del área usada por el tilemap, en coordenadas de esta región
	private Vector2[] LevelOutline()
	{
		Rect2I cells = Ground.GetUsedRect();
		Vector2 tile = Ground.TileSet.TileSize;
		Vector2 topLeft = ToLocal(Ground.ToGlobal(cells.Position * tile));
		Vector2 bottomRight = ToLocal(Ground.ToGlobal(cells.End * tile));
		return new[]
		{
			topLeft,
			new Vector2(bottomRight.X, topLeft.Y),
			bottomRight,
			new Vector2(topLeft.X, bottomRight.Y),
		};
	}
}
