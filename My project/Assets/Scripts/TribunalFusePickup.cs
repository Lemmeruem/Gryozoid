using UnityEngine;

/// <summary>Физический резервный предохранитель, выброшенный раструбом R3b.</summary>
public class TribunalFusePickup : Interactable
{
    public static TribunalFusePickup HeldFuse { get; private set; }

    public float floorY = 0f;
    public Bounds roomBounds;
    public float bouncePhaseDuration = 2.2f;

    Rigidbody body;
    Collider fuseCollider;
    float spawnedAt;
    bool pickedUp;
    bool inPickupRange;
    GUIStyle promptStyle;
    int extraBounces;

    public bool IsHeld => pickedUp;

    void Awake()
    {
        body = GetComponent<Rigidbody>();
        fuseCollider = GetComponent<Collider>();
        spawnedAt = Time.time;
    }

    void Update()
    {
        if (pickedUp)
            return;

        if (Time.time - spawnedAt >= bouncePhaseDuration && fuseCollider != null)
        {
            PhysicsMaterial material = fuseCollider.material;
            if (material != null)
                material.bounciness = 0.1f;

            if (body != null)
            {
                body.linearDamping = 1.8f;
                body.angularDamping = 1.8f;
            }
        }

        if (transform.position.y < floorY - 0.5f || !roomBounds.Contains(transform.position))
        {
            transform.position = roomBounds.center + Vector3.up * 0.5f;
            if (body != null)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        HandleProximityPickup();
    }

    void OnCollisionEnter(Collision collision)
    {
        if (pickedUp || body == null)
            return;

        // Дополнительные подскоки при первых касаниях пола/стен.
        if (extraBounces < 2 && body.linearVelocity.magnitude > 1.5f)
        {
            extraBounces++;
            Vector3 normal = collision.contacts[0].normal;
            body.linearVelocity = Vector3.Reflect(body.linearVelocity, normal) * 0.85f;
        }
    }

    /// <summary>Резервный подбор: не зависит от точности тонкого Raycast.</summary>
    void HandleProximityPickup()
    {
        inPickupRange = false;
        if (!CanInteract())
            return;

        Camera cam = Camera.main;
        if (cam == null)
            return;

        Vector3 toFuse = transform.position - cam.transform.position;
        if (toFuse.magnitude >= 2.0f || Vector3.Angle(cam.transform.forward, toFuse) >= 45f)
            return;

        inPickupRange = true;
        if (Input.GetKeyDown(KeyCode.E))
        {
            Transform playerRoot = CycleManager.Instance != null && CycleManager.Instance.playerTransform != null
                ? CycleManager.Instance.playerTransform
                : cam.transform.root;
            Interact(playerRoot.gameObject);
        }
    }

    void OnGUI()
    {
        if (!inPickupRange || pickedUp)
            return;

        // Если луч уже навёл на предохранитель, подсказку рисует Interactor.
        Interactable hovered = Interactor.HoveredInteractable;
        if (hovered == this || hovered is TribunalFusePickupHitbox)
            return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label);
            promptStyle.alignment = TextAnchor.MiddleCenter;
            promptStyle.fontSize = 20;
        }

        GUI.Label(new Rect(0f, Screen.height * 0.5f, Screen.width, 40f),
            "[E] Подобрать резервный предохранитель", promptStyle);
    }

    public override string GetPrompt()
    {
        return pickedUp ? "Резервный предохранитель" : "Подобрать резервный предохранитель [E]";
    }

    public override bool CanInteract()
    {
        return !pickedUp && HeldFuse == null;
    }

    public override void Interact(GameObject who)
    {
        if (!CanInteract())
            return;

        pickedUp = true;
        HeldFuse = this;
        if (body != null)
        {
            body.isKinematic = true;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }
        if (fuseCollider != null)
            fuseCollider.enabled = false;

        Transform hitboxTransform = transform.Find("PickupHitbox");
        if (hitboxTransform != null)
            hitboxTransform.gameObject.SetActive(false);

        transform.SetParent(who.transform);
        transform.localPosition = new Vector3(0.25f, -0.15f, 0.5f);
        transform.localRotation = Quaternion.identity;
    }

    public void Consume()
    {
        if (HeldFuse == this)
            HeldFuse = null;
        Destroy(gameObject);
    }
}