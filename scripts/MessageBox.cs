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

	// Acceso corto desde cualquier nodo
	public static MessageBox Of(Node node) => node.GetNode<MessageBox>("/root/MessageBox");

	public override void _Ready()
	{
		ProcessMode = ProcessModeEnum.Always;  // debe recibir E justo cuando el juego está pausado

		_dialog = GetNode<Control>("Dialog");
		_title = GetNode<Label>("Dialog/Panel/VBox/TitleLabel");
		_subtitle = GetNode<Label>("Dialog/Panel/VBox/SubtitleLabel");
		_body = GetNode<Label>("Dialog/Panel/VBox/BodyLabel");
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
