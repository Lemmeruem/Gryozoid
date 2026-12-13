using UnityEngine;

/// <summary>
/// Интерактивный объект завершения испытания в залах R3a..R3d (клапан, терминал, плиты, постаменты).
/// Срабатывает только 1 раз за цикл (если !trialCompletedThisCycle),
/// прокачивает указанный стат и даёт разрешение завершить цикл в капсуле R0.
/// </summary>
public class TrialInteractable : Interactable
{
    [Header("Настройки испытания")]
    public Stat statReward = Stat.Resolve;
    public string targetDescription = "Объект испытания";
    [TextArea(2, 3)]
    public string successMessage = "Испытание пройдено!";

    public override string GetPrompt()
    {
        if (CycleManager.Instance != null && CycleManager.Instance.trialCompletedThisCycle)
            return "(испытание завершено — возвращайтесь в R0)";

        return prompt;
    }

    public override bool CanInteract()
    {
        if (CycleManager.Instance != null && CycleManager.Instance.trialCompletedThisCycle)
            return false;

        return true;
    }

    public override void Interact(GameObject who)
    {
        if (!CanInteract()) return;

        if (CycleManager.Instance != null)
        {
            Debug.Log("TrialInteractable: взаимодействие с " + targetDescription + " (+" + PlayerStats.DisplayName(statReward) + ").");
            CycleManager.Instance.CompleteHallTrial(statReward, successMessage);
        }
    }
}
