using UnityEngine;

public class TribunalVerdictConsole : Interactable
{
    public TribunalTrialController trial;
    public override string GetPrompt() => trial == null ? prompt : trial.GetVerdictPrompt();
    public override bool CanInteract() => trial != null && trial.CanUseVerdict;
    public override void Interact(GameObject who) { if (CanInteract()) trial.OpenVerdict(); }
}