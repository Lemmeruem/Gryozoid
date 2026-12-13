using UnityEngine;

/// <summary>
/// Дверь, которая плавно сдвигается (по умолчанию — вверх, как шлюз).
/// Может быть заперта: так в прологе заперты все двери зала R2, кроме одной.
/// Пример наследования от Interactable.
/// </summary>
public class Door : Interactable
{
    [Header("Состояние")]
    public bool locked = false;
    public string lockedPrompt = "Заперто";

    [Header("Анимация")]
    [Tooltip("Смещение в локальных координатах, когда дверь открыта")]
    public Vector3 openOffset = new Vector3(0f, 3f, 0f);
    public float speed = 3f;

    Vector3 closedPos;
    Vector3 openPos;
    public bool isOpen { get; private set; }

    void Awake()
    {
        closedPos = transform.localPosition;
        openPos = closedPos + openOffset;
    }

    void Update()
    {
        Vector3 target = isOpen ? openPos : closedPos;
        transform.localPosition = Vector3.MoveTowards(transform.localPosition, target, speed * Time.deltaTime);
    }

    public override string GetPrompt()
    {
        if (locked)
            return lockedPrompt;
        return isOpen ? "Закрыть" : "Открыть";
    }

    public override bool CanInteract()
    {
        return true;
    }

    public override void Interact(GameObject who)
    {
        if (locked)
            return;

        isOpen = !isOpen;
        if (onInteract != null)
            onInteract.Invoke();
    }

    public void SetLocked(bool value)
    {
        locked = value;
    }

    /// <summary>Принудительно закрывает дверь (например, при смене цикла или тревоге).</summary>
    public void Close(bool instant = false)
    {
        isOpen = false;
        if (instant)
        {
            if (closedPos == Vector3.zero && transform.localPosition != Vector3.zero)
                closedPos = transform.localPosition;
            transform.localPosition = closedPos;
        }
    }

    /// <summary>Восстановить исходную подпись двери после временных надписей испытания (CARD-009).</summary>
    public void RestoreLockedPrompt(string originalPrompt)
    {
        lockedPrompt = originalPrompt;
    }
}
