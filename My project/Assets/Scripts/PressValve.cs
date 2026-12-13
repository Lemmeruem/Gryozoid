using UnityEngine;

/// <summary>Тормозной вентиль зала R3a. Прогресс и состояние гидроудара живут здесь.</summary>
public class PressValve : MonoBehaviour
{
    public enum AlarmState { None, Warning, Shock }

    public int index;
    public float interactionRadius = 2.4f;

    [Range(0f, 1f)] public float progress;
    public bool isFixed;

    public Renderer indicator;
    public Color normalColor = new Color(0.15f, 0.9f, 0.25f);
    public Color warningColor = new Color(1f, 0.85f, 0.1f);
    public Color shockColor = new Color(1f, 0.12f, 0.1f);

    public AlarmState alarm = AlarmState.None;
    public float alarmTimer;

    public bool IsPlayerNear(Transform player)
    {
        return player != null && Vector3.Distance(player.position, transform.position) <= interactionRadius;
    }

    public string GetPrompt()
    {
        if (isFixed)
            return "Вентиль зафиксирован";
        if (alarm == AlarmState.Shock)
            return "ГИДРОУДАР! Отпустите [E]";
        return "Удерживайте [E] для стравливания — " + Mathf.RoundToInt(progress * 100f) + "%";
    }

    public void SetIndicator(Color color)
    {
        if (indicator != null && indicator.sharedMaterial != null)
            indicator.sharedMaterial.color = color;
    }

    public void ResetValve()
    {
        progress = 0f;
        isFixed = false;
        alarm = AlarmState.None;
        alarmTimer = 0f;
        SetIndicator(normalColor);
    }
}