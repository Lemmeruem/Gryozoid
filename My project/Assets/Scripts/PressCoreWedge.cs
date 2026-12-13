using UnityEngine;

/// <summary>Центральный стопорный клин под плитой Пресса.</summary>
public class PressCoreWedge : MonoBehaviour
{
    public Transform housing;
    public Renderer bodyRenderer;
    public bool isUnlocked;
    public bool isBroken;

    [Range(0f, 1f)] public float resistance;

    public void SetUnlocked(bool unlocked)
    {
        isUnlocked = unlocked;
        if (housing != null)
            housing.gameObject.SetActive(!unlocked);
    }

    public void ResetWedge()
    {
        isUnlocked = false;
        isBroken = false;
        resistance = 0f;
        if (housing != null)
            housing.gameObject.SetActive(true);
    }
}