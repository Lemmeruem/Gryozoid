using UnityEngine;

/// <summary>
/// Стартовая капсула криосна в комнате R0.
/// До прохождения испытания зала напоминает о необходимости явиться в шлюз.
/// После прохождения зала позволяет лечь спать и перейти к следующему дню (новому циклу).
/// </summary>
public class StartCapsule : Interactable
{
    public override string GetPrompt()
    {
        if (CycleManager.Instance != null && CycleManager.Instance.trialCompletedThisCycle)
            return "Лечь в капсулу — завершить цикл и уснуть";

        return "Капсула криосна (заблокирована до завершения испытания)";
    }

    public override void Interact(GameObject who)
    {
        if (!CanInteract()) return;
        if (CycleManager.Instance == null) return;

        if (CycleManager.Instance.trialCompletedThisCycle)
        {
            Debug.Log("Игрок лёг в капсулу криосна. Завершение цикла и переход ко сну...");
            CycleManager.Instance.AdvanceToNextCycle();
        }
        else
        {
            string msg = "ИИ: Отдых заблокирован. Следуйте в шлюзовой блок для прохождения назначенного испытания.";
            Debug.Log(msg);
            CycleManager.Instance.ShowScreenMessage(msg, 5f);
        }
    }
}
