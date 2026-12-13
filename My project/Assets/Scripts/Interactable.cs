using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Всё, с чем можно взаимодействовать клавишей E: капсула, шкафчик, предмет, NPC.
/// Для простых случаев хватает события onInteract в инспекторе.
/// Для сложных наследуйтесь и переопределяйте методы (пример — Door).
/// </summary>
public class Interactable : MonoBehaviour
{
    [Tooltip("Подсказка, которая показывается игроку")]
    public string prompt = "Взаимодействовать";

    [Tooltip("Если включено, объект срабатывает только один раз")]
    public bool oneShot = false;

    public UnityEvent onInteract;

    bool used;

    public virtual string GetPrompt()
    {
        return prompt;
    }

    public virtual bool CanInteract()
    {
        return !(oneShot && used);
    }

    public virtual void Interact(GameObject who)
    {
        if (!CanInteract())
            return;

        used = true;
        if (onInteract != null)
            onInteract.Invoke();
    }
}
