using Godot;
using System;
using System.Threading.Tasks;

// Cinemática de interacción (antorcha, cofre, puerta de salida): congela el juego, lleva al jugador a un costado del
// objeto, acerca la cámara con zoom, deja que el objeto haga su animación y devuelve todo a la normalidad.
public static class Cinematic
{
	private const float WalkSpeed = 300f;   // px/s del paseo automático (igual a la velocidad del jugador)
	private const float ZoomInTime = 0.5f;
	private const float ZoomOutTime = 0.4f;
	private const float FocusLightScale = 3.2f;   // la textura mide 128 px: el cuadrado de luz mide 128 x 3.2 = 410 px de lado
	private const float FocusLightFront = 60f;   // px hacia abajo: la luz sale desde delante de la puerta para que su muro haga sombra
	private const float FocusLightFlat = 0.7f;    // fracción del cuadrado con luz pareja (el resto es borde suave)
	private const float FocusLightEnergy = 0.8f;  // 1 = colores originales del sprite; la luz del jugador se siente cerca de esto en el borde

	// owner = objeto que se usa; focus = punto al que mira la cámara; scene = lo que ocurre ya con el zoom puesto;
	// lightFocus = el objeto recibe su propia luz durante la cinemática (puertas, que quedan lejos del jugador)
	// stay = el jugador no se corre al costado (la escalera: solo se acerca la cámara)
	public static async Task Play(Node2D owner, Player player, Vector2 focus, float zoom, float standDistance, Func<Task> scene, bool lightFocus = false, bool stay = false)
	{
		GamePause.Request(owner.GetTree(), owner);
		var previousMode = owner.ProcessMode;
		owner.ProcessMode = Node.ProcessModeEnum.Always;  // sus tweens y su _Process siguen con el juego pausado
		player.SetCinematic(true);

		// El jugador se aleja del objeto y su luz con él: una copia de la luz queda donde estaba para que no se oscurezca
		PointLight2D keepLight = CopyPlayerLight(owner, player);
		PointLight2D focusLight = lightFocus ? CreateFocusLight(owner, owner.GlobalPosition, player.Echo.Color) : null;

		// Camina al costado y acerca la cámara a la vez
		Vector2 stand = stay ? player.GlobalPosition : StandPoint(owner, player, standDistance);
		float walkTime = player.GlobalPosition.DistanceTo(stand) / WalkSpeed;
		Vector2 walkDir = (stand - player.GlobalPosition).Normalized();
		if (walkTime > 0.01f) player.Face(walkDir, true);

		Tween tween = NewTween(owner).SetParallel();
		tween.TweenProperty(player, "global_position", stand, walkTime);
		tween.TweenMethod(Callable.From<float>(t => SetFocus(player, focus, zoom, t)), 0f, 1f, Mathf.Max(walkTime, ZoomInTime));
		await owner.ToSignal(tween, Tween.SignalName.Finished);

		// Mira al objeto antes de actuar
		player.Face(stay ? Vector2.Up : new Vector2(owner.GlobalPosition.X >= player.GlobalPosition.X ? 1f : -1f, 0f), false);
		await Wait(owner, 0.25);

		await scene();

		// Si la escena cambió (puerta de salida), el jugador ya no existe
		if (!GodotObject.IsInstanceValid(player) || !GodotObject.IsInstanceValid(owner)) return;

		Tween back = NewTween(owner);
		back.TweenMethod(Callable.From<float>(t => SetFocus(player, focus, zoom, t)), 1f, 0f, ZoomOutTime);
		await owner.ToSignal(back, Tween.SignalName.Finished);

		FadeOutLight(owner, keepLight);
		if (focusLight != null) FadeOutLight(owner, focusLight);
		player.SetCinematic(false);
		owner.ProcessMode = previousMode;
		GamePause.Release(owner.GetTree(), owner);
	}

	// Una llave sale del jugador y vuela hasta el candado de una puerta (ExitDoor y puertas con llave maestra)
	public static async Task FlyKey(Node2D owner, Player player, Texture2D keyTexture, Vector2 target, float scale, Color tint)
	{
		var key = new Sprite2D
		{
			Texture = new AtlasTexture { Atlas = keyTexture, Region = new Rect2(145.6f, 147f, 14.4f, 13f) },
			TextureFilter = CanvasItem.TextureFilterEnum.Nearest,
			Scale = Vector2.One * scale,
			Modulate = tint,
			ZIndex = 10,
			GlobalPosition = player.GlobalPosition + new Vector2(0f, -20f)
		};
		owner.GetTree().CurrentScene.AddChild(key);

		Tween fly = NewTween(owner);
		fly.TweenProperty(key, "global_position", target, 0.6f);
		await owner.ToSignal(fly, Tween.SignalName.Finished);
		key.QueueFree();
	}

	// Espera con el juego pausado
	public static async Task Wait(Node node, double seconds) =>
		await node.ToSignal(node.GetTree().CreateTimer(seconds, true), SceneTreeTimer.SignalName.Timeout);

	// Mensaje que pausa hasta que el jugador lo cierre con E; la tarea termina al cerrarlo
	public static Task ShowMessage(Node node, string title, string subtitle, string body, bool silent = false)
	{
		var done = new TaskCompletionSource();
		MessageBox.Of(node).ShowMessage(title, subtitle, body, () => done.TrySetResult(), silent);
		return done.Task;
	}

	// Tween que corre aunque el juego esté pausado, con arranque y llegada suaves
	public static Tween NewTween(Node node) =>
		node.CreateTween().SetPauseMode(Tween.TweenPauseMode.Process).SetTrans(Tween.TransitionType.Sine).SetEase(Tween.EaseType.InOut);

	// t = 0: cámara normal; t = 1: zoom puesto y cámara centrada en el objeto
	private static void SetFocus(Player player, Vector2 focus, float zoom, float t)
	{
		Camera2D camera = player.Camera;
		camera.Zoom = Vector2.One * Mathf.Lerp(1f, zoom, t);
		camera.Offset = (focus - player.GlobalPosition) * t;
	}

	// Luz igual a la del jugador, fija en el punto donde empezó la cinemática
	private static PointLight2D CopyPlayerLight(Node2D owner, Player player)
	{
		EchoController echo = player.Echo;
		var light = new PointLight2D
		{
			Texture = echo.Texture,
			TextureScale = echo.TextureScale,
			Color = echo.Color,
			Energy = echo.Energy,
			ShadowEnabled = echo.ShadowEnabled,
			ShadowFilter = echo.ShadowFilter,
			ShadowFilterSmooth = echo.ShadowFilterSmooth,
			GlobalPosition = echo.GlobalPosition,
			ProcessMode = Node.ProcessModeEnum.Always
		};
		owner.GetTree().CurrentScene.AddChild(light);
		return light;
	}

	// Luz propia del objeto: cuadrada y pareja (plana en el centro, con borde suave), puesta delante de él y con
	// sombras de las murallas, así el objeto se ve entero e igual de claro aunque el jugador se aleje. Sube mientras la cámara se acerca.
	private static PointLight2D CreateFocusLight(Node2D owner, Vector2 center, Color color)
	{
		var gradient = new Gradient
		{
			Offsets = new[] { 0f, FocusLightFlat, 1f },
			Colors = new[] { Colors.White, Colors.White, Colors.Black }
		};
		var texture = new GradientTexture2D
		{
			Gradient = gradient,
			Fill = GradientTexture2D.FillEnum.Square,
			FillFrom = new Vector2(0.5f, 0.5f),
			FillTo = new Vector2(1f, 0.5f),
			Width = 128,
			Height = 128
		};
		var light = new PointLight2D
		{
			Texture = texture,
			TextureScale = FocusLightScale,
			Color = color,  // el mismo tono que la luz del jugador
			Energy = 0f,
			GlobalPosition = center + new Vector2(0f, FocusLightFront),
			ShadowEnabled = true,  // las murallas la bloquean: no ilumina lo que hay detrás de la puerta
			ShadowFilter = Light2D.ShadowFilterEnum.Pcf5,
			ProcessMode = Node.ProcessModeEnum.Always
		};
		owner.GetTree().CurrentScene.AddChild(light);

		Tween rise = NewTween(light);
		rise.TweenProperty(light, "energy", FocusLightEnergy, ZoomInTime);
		return light;
	}

	// La copia se apaga con suavidad al terminar y luego se borra
	private static void FadeOutLight(Node owner, PointLight2D light)
	{
		Tween fade = NewTween(light);
		fade.TweenProperty(light, "energy", 0f, ZoomOutTime);
		fade.TweenCallback(Callable.From(light.QueueFree));
	}

	// Punto donde se para el jugador, pensado para no tapar el objeto. Orden de preferencia: al costado a la misma
	// altura del jugador, al costado a la altura del objeto y en diagonal (abajo y luego arriba), cada uno en los dos
	// lados (primero el lado donde ya está) y también más cerca. Vale el primero con espacio libre y camino libre
	// de muros; si ninguno sirve, el jugador no se mueve.
	private static Vector2 StandPoint(Node2D target, Player player, float distance)
	{
		float side = player.GlobalPosition.X >= target.GlobalPosition.X ? 1f : -1f;
		Vector2 origin = target.GlobalPosition;

		foreach (float scale in new[] { 1f, 0.7f })
		{
			float d = distance * scale;
			var rise = new[] { 0f, 0.7f, -0.7f, 1.2f };  // desnivel respecto del objeto, en múltiplos de d
			foreach (bool sameHeightAsPlayer in new[] { true, false })
			{
				foreach (float dy in sameHeightAsPlayer ? new[] { 0f } : rise)
				{
					foreach (float s in new[] { side, -side })
					{
						float y = sameHeightAsPlayer ? player.GlobalPosition.Y : origin.Y + dy * d;
						var point = new Vector2(origin.X + s * d * (dy == 0f ? 1f : 0.7f), y);
						if (CanStandAt(player, point)) return point;
					}
				}
			}
		}
		return player.GlobalPosition;
	}

	// ¿Cabe el cuerpo del jugador en el punto y puede llegar hasta ahí sin chocar con muros? (los enemigos se ignoran)
	private static bool CanStandAt(Player player, Vector2 point)
	{
		var body = player.GetNode<CollisionShape2D>("CollisionShape2D");
		var space = player.GetWorld2D().DirectSpaceState;

		var exclude = new Godot.Collections.Array<Rid> { player.GetRid() };
		foreach (Node node in player.GetTree().GetNodesInGroup("resettable"))
			if (node is CollisionObject2D enemy) exclude.Add(enemy.GetRid());

		Vector2 shift = point - player.GlobalPosition;
		var query = new PhysicsShapeQueryParameters2D
		{
			Shape = body.Shape,
			Transform = body.GlobalTransform.Translated(shift),
			CollisionMask = 1,
			Exclude = exclude
		};
		if (space.IntersectShape(query, 1).Count > 0) return false;

		// El camino hasta el punto también debe estar libre
		var path = new PhysicsShapeQueryParameters2D
		{
			Shape = body.Shape,
			Transform = body.GlobalTransform,
			Motion = shift,
			CollisionMask = 1,
			Exclude = exclude
		};
		return space.CastMotion(path)[0] >= 1f;
	}
}
