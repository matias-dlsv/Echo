using Godot;
using System;
using System.Collections.Generic;

// Mensajes del juego (Autoload). ShowMessage pausa el juego y se cierra con E (si llegan varios, van en cola);
// Notify es un aviso corto que no pausa y se desvanece solo.
public partial class MessageBox : CanvasLayer
{
	[Export] public float NotifyDuration = 3f;

	private record Entry(string Title, string Subtitle, string Body, Action OnClosed, bool Silent);

	private readonly Queue<Entry> _queue = new();
	private Entry _current;  // mensaje que se ve ahora (null = ninguno)

	private Control _dialog;
	private Label _title, _subtitle, _body;
	private Control _notice;
	private Label _noticeTitle, _noticeBody;
	private Tween _noticeTween;

	// Aviso "Presiona E": una sola ventana fija abajo; si hay varios objetos cerca se muestra el último al que te acercaste
	private readonly List<(object Owner, string Text)> _prompts = new();
	private Control _prompt;
	private Label _promptLabel;
	private float _promptAlpha;  // opacidad actual (0 a 1)
	private string _lastPromptText = "";
	private float _promptShownTime;  // cuánto lleva visible el aviso actual
	private const float MinPromptTime = 1.2f;  // tiempo mínimo en pantalla (s)

	// Acceso corto desde cualquier nodo
	public static MessageBox Of(Node node) => node.GetNode<MessageBox>("/root/MessageBox");

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;  // debe recibir E justo cuando el juego está pausado

		_dialog = GetNode<Control>("Dialog");
		_title = GetNode<Label>("Dialog/Panel/VBox/TitleLabel");
		_subtitle = GetNode<Label>("Dialog/Panel/VBox/SubtitleLabel");
		_body = GetNode<Label>("Dialog/Panel/VBox/BodyLabel");
		_prompt = GetNode<Control>("Prompt");
		_promptLabel = GetNode<Label>("Prompt/Label");
		_prompt.Hide();
		_notice = GetNode<Control>("Notice");
		_noticeTitle = GetNode<Label>("Notice/VBox/TitleLabel");
		_noticeBody = GetNode<Label>("Notice/VBox/BodyLabel");

		_dialog.Hide();
		_notice.Hide();

		// "Presiona E para continuar" pulsa para llamar la atención
		Label hint = GetNode<Label>("Dialog/Panel/VBox/HintLabel");
		Tween pulse = CreateTween().SetLoops();
		pulse.TweenProperty(hint, "modulate:a", 0.3f, 0.7f).SetTrans(Tween.TransitionType.Sine);
		pulse.TweenProperty(hint, "modulate:a", 1.0f, 0.7f).SetTrans(Tween.TransitionType.Sine);
	}

	// Un objeto interactuable pide mostrar su aviso (al acercarse) o quitarlo (al alejarse o desaparecer)
	public void ShowInteractPrompt(object owner, string text)
	{
		HideInteractPrompt(owner);
		_prompts.Add((owner, text));
	}

	public void HideInteractPrompt(object owner) => _prompts.RemoveAll(p => p.Owner == owner);

	// El aviso aparece y se va con fundido, y se esconde mientras el juego está pausado (mensaje, fundido de puerta...).
	// Una vez visible se queda al menos MinPromptTime, aunque el jugador ya haya recogido el objeto o se haya ido.
	public override void _Process(double delta)
	{
		float dt = (float)delta;
		bool active = _prompts.Count > 0;
		if (active) _lastPromptText = _prompts[^1].Text;

		bool lingering = !active && _promptAlpha > 0f && _promptShownTime < MinPromptTime;
		bool show = (active || lingering) && !GamePause.IsPaused;

		if (show) _promptShownTime += dt;
		else if (_promptAlpha <= 0f) _promptShownTime = 0f;

		_promptAlpha = Mathf.MoveToward(_promptAlpha, show ? 1f : 0f, dt * (show ? 6f : 3f));

		_prompt.Visible = _promptAlpha > 0f;
		_promptLabel.Text = _lastPromptText;
		_prompt.Modulate = new Color(1, 1, 1, _promptAlpha);
	}

	// Mensaje que pausa el juego hasta apretar E. onClosed se ejecuta al cerrarlo; silent evita el sonido de apertura.
	public void ShowMessage(string title, string subtitle, string body, Action onClosed = null, bool silent = false)
	{
		_queue.Enqueue(new Entry(title, subtitle, body, onClosed, silent));
		if (_current == null) ShowNext();
	}

	// Aviso corto sin pausa
	public void Notify(string title, string body)
	{
		_noticeTitle.Text = title;
		_noticeBody.Text = body;
		_notice.Modulate = Colors.White;
		_notice.Show();

		_noticeTween?.Kill();
		_noticeTween = CreateTween();
		_noticeTween.TweenInterval(NotifyDuration);
		_noticeTween.TweenProperty(_notice, "modulate:a", 0.0f, 0.5f);
		_noticeTween.TweenCallback(Callable.From(_notice.Hide));
	}

	// Al volver al menú: descarta lo que quedara abierto o en cola (la pausa la limpia GamePause.Clear)
	public void Reset()
	{
		_queue.Clear();
		_prompts.Clear();
		_promptAlpha = 0f;
		_promptShownTime = 0f;
		_current = null;
		_dialog.Hide();
		_noticeTween?.Kill();
		_notice.Hide();
	}

	public override void _UnhandledInput(InputEvent @event)
	{
		if (_current == null || !@event.IsActionPressed("interact") || @event.IsEcho()) return;

		GetViewport().SetInputAsHandled();
		CloseCurrent();
	}

	private void ShowNext()
	{
		_current = _queue.Dequeue();
		_title.Text = _current.Title;
		_subtitle.Text = _current.Subtitle;
		_body.Text = _current.Body;

		// Sin subtítulo: se oculta y el espacio se reparte entre los textos
		bool hasSubtitle = !string.IsNullOrEmpty(_current.Subtitle);
		_subtitle.Visible = hasSubtitle;
		GetNode<VBoxContainer>("Dialog/Panel/VBox").AddThemeConstantOverride("separation", hasSubtitle ? 14 : 28);
		_dialog.Show();

		GamePause.Request(GetTree(), this);
		if (!_current.Silent)
			GetNode<AudioManager>("/root/AudioManager").PlaySound(AudioManager.LandingConfirm);
	}

	private void CloseCurrent()
	{
		Action onClosed = _current.OnClosed;
		_current = null;
		_dialog.Hide();

		onClosed?.Invoke();  // puede pedir su propia pausa (ej. abrir un puzzle) o encolar otro mensaje

		if (_current != null) return;  // el callback ya mostró otro mensaje
		if (_queue.Count > 0) ShowNext();
		else GamePause.Release(GetTree(), this);
	}
}
