using UnityEngine;

public class TribunalResetBreaker : Interactable
{
    public TribunalTrialController trial;
    public bool NeedsFuse { get; private set; }

    public override string GetPrompt()
    {
        if (trial == null)
            return prompt;
        if (NeedsFuse)
            return TribunalFusePickup.HeldFuse != null
                ? "Установить предохранитель [E]"
                : "Плавкая вставка выгорела. Найдите и установите предохранитель [E]";
        return trial.GetBreakerPrompt();
    }

    public override bool CanInteract()
    {
        return trial != null && trial.CanUseBreaker;
    }

    public override void Interact(GameObject who)
    {
        if (CanInteract())
            trial.HandleBreakerInteraction();
    }

    public void SetNeedsFuse(bool value)
    {
        NeedsFuse = value;
    }
}