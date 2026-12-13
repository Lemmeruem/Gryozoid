using UnityEngine;

/// <summary>
/// Вешается на камеру игрока. Пускает луч вперёд, находит Interactable,
/// показывает подсказку и по нажатию E вызывает взаимодействие.
/// Подсказка рисуется через OnGUI, чтобы не требовать настройки UI.
/// </summary>
public class Interactor : MonoBehaviour
{
    /// <summary>Объект, на который сейчас наведён луч. Нужен другим системам,
    /// чтобы не дублировать подсказку на экране.</summary>
    public static Interactable HoveredInteractable { get; private set; }

    public float range = 2.5f;
    public KeyCode key = KeyCode.E;
    public LayerMask mask = ~0;

    Interactable current;
    GUIStyle style;

    void Update()
    {
        current = null;

        RaycastHit hit;
        if (Physics.Raycast(transform.position, transform.forward, out hit, range, mask, QueryTriggerInteraction.Collide))
        {
            Interactable found = hit.collider.GetComponentInParent<Interactable>();
            if (found != null && found.CanInteract())
                current = found;
        }

        if (current != null && Input.GetKeyDown(key))
            current.Interact(gameObject);

        HoveredInteractable = current;
    }

    void OnGUI()
    {
        if (current == null)
            return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleCenter;
            style.fontSize = 20;
        }

        string text = "[" + key + "] " + current.GetPrompt();
        GUI.Label(new Rect(0f, Screen.height * 0.6f, Screen.width, 40f), text, style);
    }
}
