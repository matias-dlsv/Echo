using System;

// Nodo de un árbol de decisión. Puede ser una PREGUNTA (condición con rama sí/no) o una ACCIÓN (hoja).
// Cada enemigo arma su árbol una vez y lo recorre cada frame desde la raíz hasta llegar a una acción.
public class DecisionNode
{
	private readonly Func<bool> _condition;
	private readonly DecisionNode _yes;
	private readonly DecisionNode _no;
	private readonly Action<float> _action;

	private DecisionNode(Func<bool> condition, DecisionNode yes, DecisionNode no, Action<float> action)
	{
		_condition = condition;
		_yes = yes;
		_no = no;
		_action = action;
	}

	// Pregunta: si la condición se cumple sigue por "yes", si no por "no"
	public static DecisionNode Ask(Func<bool> condition, DecisionNode yes, DecisionNode no) =>
		new(condition, yes, no, null);

	// Hoja: la acción que se ejecuta este frame (recibe el delta)
	public static DecisionNode Do(Action<float> action) => new(null, null, null, action);

	// Recorre el árbol desde este nodo hasta ejecutar una acción
	public void Run(float dt)
	{
		if (_action != null)
		{
			_action(dt);
			return;
		}
		(_condition() ? _yes : _no).Run(dt);
	}
}
