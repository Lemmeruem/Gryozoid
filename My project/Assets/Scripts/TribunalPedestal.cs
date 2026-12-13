using UnityEngine;

/// <summary>
/// Постамент в зале R3b («Трибунал»).
/// Позволяет сделать выбор между Ветераном и Новичком, прокачивая Resolve.
/// </summary>
public class TribunalPedestal : TrialInteractable
{
    [Header("Подопытный")]
    public string subjectDescription = "Подопытный";

    void Awake()
    {
        statReward = Stat.Resolve;
        targetDescription = subjectDescription;
        successMessage = "Трибунал: выбран " + subjectDescription + ". Решительность выросла!";
    }
}
