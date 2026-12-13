using UnityEngine;

/// <summary>Большая trigger-зона подбора, пробрасывающая взаимодействие на предохранитель.</summary>
public class TribunalFusePickupHitbox : Interactable
{
    public TribunalFusePickup fuse;

    public override string GetPrompt() => fuse == null ? "Резервный предохранитель" : fuse.GetPrompt();
    public override bool CanInteract() => fuse != null && fuse.CanInteract();

    public override void Interact(GameObject who)
    {
        if (fuse != null && fuse.CanInteract())
            fuse.Interact(who);
    }
}