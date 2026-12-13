using UnityEngine;

public class TribunalTerminal : Interactable
{
    public int terminalIndex;
    public TribunalTrialController trial;
    public float interactionRadius = 2.2f;

    public override string GetPrompt() => trial == null ? prompt : trial.GetTerminalPrompt(terminalIndex);
    public override bool CanInteract() => trial != null && trial.CanUseTerminal(terminalIndex);

    public override void Interact(GameObject who)
    {
        if (CanInteract()) trial.OpenTerminal(terminalIndex);
    }
}