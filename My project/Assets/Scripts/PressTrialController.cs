using UnityEngine;

/// <summary>
/// Испытание R3a «Пресс»: опускающаяся гидравлическая плита, три тормозных
/// вентиля с обратным гидроударом и центральный стопорный клин.
/// </summary>
public class PressTrialController : MonoBehaviour
{
    [Header("Ссылки")]
    public Transform playerTransform;
    public Transform cameraPivot;
    public Transform ceilingSlab;
    public PressValve[] valves = new PressValve[3];
    public PressCoreWedge coreWedge;
    public Door entryDoor;
    string _originalLockedPrompt;

    [Header("Плита")]
    public float slabTopY = 3.8f;
    public float slabCrushY = 1.1f;
    public float descentDuration = 90f;
    public float valveRelief = 0.45f;
    public float hypoxiaY = 2.2f;
    public float crouchY = 1.65f;

    [Header("Вентили")]
    public float baseValveDuration = 5f;
    public float mightSpeedPerPoint = 0.15f;
    public float shockMinDelay = 6f;
    public float shockMaxDelay = 9f;
    public float shockWarningDuration = 1.2f;
    public float shockDuration = 2.5f;
    public float shockPenalty = 0.3f;
    public float shockStunDuration = 1.2f;

    [Header("Клин")]
    public int wedgePressesRequired = 12;
    public float wedgeWindow = 6f;
    public float wedgeDecayPerSecond = 0.08f;
    public int wedgeMightThreshold = 3;

    enum Phase { Waiting, Valves, Wedge, Completed, Failed }

    Phase phase = Phase.Waiting;
    float slabY;
    float stunTimer;
    float nextShockAt;
    bool shockScheduled;
    float wedgeTimer;
    int wedgePresses;
    bool hypoxiaAnnounced;
    float camBaseLocalY;
    bool camBaseCaptured;
    CycleManager _subscribedCycleManager;

    GUIStyle titleStyle;
    GUIStyle bodyStyle;
    GUIStyle warnStyle;

    public bool IsActive => phase == Phase.Valves || phase == Phase.Wedge;
    public float SlabY => slabY;

    void Awake() => Bind();

    void Start()
    {
        SubscribeToCycleManager();
        Bind();
        if (playerTransform == null && CycleManager.Instance != null)
            playerTransform = CycleManager.Instance.playerTransform;
        if (cameraPivot == null && playerTransform != null)
        {
            Transform found = playerTransform.Find("CameraPivot");
            if (found != null)
                cameraPivot = found;
        }
        if (entryDoor == null)
        {
            GameObject doorObject = GameObject.Find("Door_R3a_Press");
            if (doorObject != null)
                entryDoor = doorObject.GetComponent<Door>();
        }

        EnsureObjectsInScene();
        CaptureCameraBase();
        slabY = slabTopY;
    }

    void Bind()
    {
        if (valves == null)
            valves = new PressValve[3];
        if (cameraPivot == null && playerTransform != null)
        {
            Transform found = playerTransform.Find("CameraPivot");
            if (found != null)
                cameraPivot = found;
        }
    }

    /// <summary>
    /// Авто-инициализация для сцены saved_progress: находит R3a_Press_Hall,
    /// удаляет старые бутафорские пропсы и создаёт плиту/вентили/клин,
    /// не трогая стены, пол, потолок и двери.
    /// </summary>
    void EnsureObjectsInScene()
    {
        Transform hall = transform.parent;
        if (hall == null || hall.name != "R3a_Press_Hall")
        {
            GameObject hallGo = GameObject.Find("R3a_Press_Hall");
            if (hallGo != null)
                hall = hallGo.transform;
        }
        if (hall == null)
            return;

        Bounds bounds = PressSceneFactory.GetHallInnerBounds(hall);

        // 1. Удаляем старые бутафорские объекты (не трогая стены/пол/потолок/двери).
        RemoveLegacyProps(hall);

        // 2. Создаём недостающие объекты.
        if (ceilingSlab == null)
        {
            Transform foundSlab = hall.Find("PressCeilingSlab");
            ceilingSlab = foundSlab != null ? foundSlab : PressSceneFactory.CreateSlab(hall, bounds);
        }

        if (coreWedge == null)
        {
            PressCoreWedge foundWedge = hall.GetComponentInChildren<PressCoreWedge>(true);
            coreWedge = foundWedge != null ? foundWedge : PressSceneFactory.CreateWedge(hall, bounds);
        }

        // 3. Вентили: ищем существующие или создаём три новых.
        PressValve[] existing = hall.GetComponentsInChildren<PressValve>(true);
        if (existing != null && existing.Length >= 3)
        {
            valves = new PressValve[3] { existing[0], existing[1], existing[2] };
        }
        else
        {
            valves = new PressValve[3];
            valves[0] = PressSceneFactory.CreateValve(hall, "PressValve_1", new Vector3(bounds.min.x + 2f, 0f, bounds.max.z - 2f), 0);
            valves[1] = PressSceneFactory.CreateValve(hall, "PressValve_2", new Vector3(bounds.min.x + 2f, 0f, bounds.min.z + 2f), 1);
            valves[2] = PressSceneFactory.CreateValve(hall, "PressValve_3", new Vector3(bounds.center.x, 0f, bounds.max.z - 2f), 2);
        }

        // 4. Обновляем HallEntryTrigger для R3a, чтобы он стоял у двери.
        EnsureEntryTrigger(hall);
    }

    void RemoveLegacyProps(Transform hall)
    {
        // Удаляем старые бутафорские кубы/стойки вентилей и клапан, но не стены/пол/потолок.
        string[] legacyNames = { "PressValve_Trial", "ValveWheel", "Stand", "Figure", "Base" };
        foreach (string legacyName in legacyNames)
        {
            Transform legacy = hall.Find(legacyName);
            if (legacy != null && legacy != ceilingSlab && (coreWedge == null || legacy != coreWedge.transform))
            {
                Destroy(legacy.gameObject);
            }
        }
    }

    void EnsureEntryTrigger(Transform hall)
    {
        Transform existingTrigger = hall.Find("EntryTrigger");
        if (existingTrigger == null)
            return;

        BoxCollider box = existingTrigger.GetComponent<BoxCollider>();
        if (box != null)
        {
            box.size = new Vector3(2f, 3f, 4f);
            existingTrigger.position = new Vector3(-11.6f, 1.6f, 34.5f);
        }
        HallEntryTrigger trigger = existingTrigger.GetComponent<HallEntryTrigger>();
        if (trigger != null)
        {
            trigger.doorPosition = new Vector3(-10f, 0f, 34.5f);
            trigger.inwardDirection = Vector3.left;
            trigger.minPenetration = 0.85f;
        }
    }

    void CaptureCameraBase()
    {
        if (camBaseCaptured || cameraPivot == null)
            return;
        camBaseLocalY = cameraPivot.localPosition.y;
        camBaseCaptured = true;
    }

    void Update()
    {
        if (phase != Phase.Valves && phase != Phase.Wedge)
            return;

        if (stunTimer > 0f)
        {
            stunTimer -= Time.deltaTime;
            if (stunTimer <= 0f)
                SetPlayerInput(true);
        }

        MoveSlab();
        UpdateHypoxia();

        if (phase == Phase.Valves)
        {
            UpdateValves();
            UpdateShockSchedule();
            if (AllValvesFixed())
                EnterWedgePhase();
        }
        else
        {
            UpdateWedge();
        }
    }

    void MoveSlab()
    {
        float speed = (slabTopY - slabCrushY) / Mathf.Max(1f, descentDuration);
        if (phase == Phase.Wedge)
            speed *= 2f;

        slabY = Mathf.Max(slabCrushY, slabY - speed * Time.deltaTime);
        ApplySlabTransform();

        if (slabY <= slabCrushY + 0.001f)
            FailTrial();
    }

    void ApplySlabTransform()
    {
        if (ceilingSlab == null)
            return;
        Vector3 pos = ceilingSlab.position;
        ceilingSlab.position = new Vector3(pos.x, slabY, pos.z);
    }

    void UpdateHypoxia()
    {
        if (cameraPivot == null)
            return;
        CaptureCameraBase();

        float targetY = camBaseLocalY;
        if (slabY < crouchY)
            targetY = camBaseLocalY * 0.55f;

        Vector3 local = cameraPivot.localPosition;
        cameraPivot.localPosition = new Vector3(local.x, Mathf.Lerp(local.y, targetY, Time.deltaTime * 4f), local.z);

        if (!hypoxiaAnnounced && slabY < hypoxiaY)
        {
            hypoxiaAnnounced = true;
            Show("Грёза-3.4-К: «Фиксирую компрессию грудной клетки. Кислородный резерв сектора: критический»", 6f);
        }
    }

    void UpdateValves()
    {
        int might = CycleManager.Instance != null ? CycleManager.Instance.stats.Get(Stat.Might) : 0;
        float duration = baseValveDuration / Mathf.Max(0.25f, 1f + mightSpeedPerPoint * might);

        foreach (PressValve valve in valves)
        {
            if (valve == null || valve.isFixed)
                continue;

            TickAlarm(valve);

            bool holding = playerTransform != null
                && valve.IsPlayerNear(playerTransform)
                && Input.GetKey(KeyCode.E)
                && stunTimer <= 0f;

            if (!holding)
                continue;

            if (valve.alarm == PressValve.AlarmState.Shock)
            {
                ApplyShockPenalty(valve);
                continue;
            }

            valve.progress = Mathf.Clamp01(valve.progress + Time.deltaTime / duration);
            if (valve.progress >= 1f)
            {
                valve.isFixed = true;
                valve.alarm = PressValve.AlarmState.None;
                valve.alarmTimer = 0f;
                valve.SetIndicator(valve.normalColor);
                slabY = Mathf.Min(slabTopY, slabY + valveRelief);
                ApplySlabTransform();
                Show("Вентиль " + (valve.index + 1) + " зафиксирован. Плита приподнялась.", 3f);
            }
        }
    }

    void TickAlarm(PressValve valve)
    {
        if (valve.alarm == PressValve.AlarmState.None)
            return;

        valve.alarmTimer -= Time.deltaTime;
        if (valve.alarmTimer > 0f)
            return;

        if (valve.alarm == PressValve.AlarmState.Warning)
        {
            valve.alarm = PressValve.AlarmState.Shock;
            valve.alarmTimer = shockDuration;
            valve.SetIndicator(valve.shockColor);
        }
        else
        {
            valve.alarm = PressValve.AlarmState.None;
            valve.alarmTimer = 0f;
            valve.SetIndicator(valve.normalColor);
        }
    }

    void UpdateShockSchedule()
    {
        if (!shockScheduled)
        {
            nextShockAt = Time.time + Random.Range(shockMinDelay, shockMaxDelay);
            shockScheduled = true;
        }

        if (Time.time < nextShockAt)
            return;

        shockScheduled = false;
        PressValve target = PickRandomUnfixedValve();
        if (target == null)
            return;

        target.alarm = PressValve.AlarmState.Warning;
        target.alarmTimer = shockWarningDuration;
        target.SetIndicator(target.warningColor);
    }

    PressValve PickRandomUnfixedValve()
    {
        System.Collections.Generic.List<PressValve> candidates = new System.Collections.Generic.List<PressValve>();
        foreach (PressValve valve in valves)
            if (valve != null && !valve.isFixed && valve.alarm == PressValve.AlarmState.None)
                candidates.Add(valve);
        if (candidates.Count == 0)
            return null;
        return candidates[Random.Range(0, candidates.Count)];
    }

    void ApplyShockPenalty(PressValve valve)
    {
        valve.progress = Mathf.Clamp01(valve.progress - shockPenalty);
        valve.alarm = PressValve.AlarmState.None;
        valve.alarmTimer = 0f;
        valve.SetIndicator(valve.normalColor);
        shockScheduled = false;

        stunTimer = shockStunDuration;
        SetPlayerInput(false);
        PushPlayerBack();
        Show("ГИДРОУДАР! Вентиль бьёт по рукам — прогресс откатился.", 3f);
    }

    void PushPlayerBack()
    {
        if (playerTransform == null)
            return;
        Vector3 direction = (playerTransform.position - transform.position);
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.01f)
            direction = Vector3.back;
        playerTransform.position += direction.normalized * 1.2f;
    }

    void SetPlayerInput(bool enabled)
    {
        if (playerTransform == null)
            return;
        FirstPersonController controller = playerTransform.GetComponent<FirstPersonController>();
        if (controller != null)
            controller.inputEnabled = enabled;
    }

    bool AllValvesFixed()
    {
        foreach (PressValve valve in valves)
            if (valve != null && !valve.isFixed)
                return false;
        return true;
    }

    void EnterWedgePhase()
    {
        phase = Phase.Wedge;
        wedgePresses = 0;
        wedgeTimer = 0f;
        if (coreWedge != null)
        {
            coreWedge.SetUnlocked(true);
            coreWedge.resistance = 0f;
        }
        Show("Все вентили стравлены. Кожух центрального клина открыт! Плита ускорилась.", 6f);
    }

    void UpdateWedge()
    {
        if (coreWedge == null || coreWedge.isBroken)
            return;

        if (wedgeTimer > 0f)
        {
            wedgeTimer -= Time.deltaTime;
            coreWedge.resistance = Mathf.Max(0f, coreWedge.resistance - wedgeDecayPerSecond * Time.deltaTime);
            if (wedgeTimer <= 0f && coreWedge.resistance < 1f)
            {
                wedgePresses = 0;
                Show("Клин не поддался. Попробуйте снова.", 3f);
            }
        }

        if (NearWedge())
        {
            if (Input.GetKeyDown(KeyCode.Alpha1))
            {
                TryForceBreak();
                return;
            }

            if (Input.GetKeyDown(KeyCode.E))
            {
                if (wedgeTimer <= 0f)
                {
                    wedgeTimer = wedgeWindow;
                    wedgePresses = 0;
                }
                wedgePresses++;
                coreWedge.resistance = Mathf.Clamp01(coreWedge.resistance + 0.12f);
                if (coreWedge.resistance >= 1f || wedgePresses >= wedgePressesRequired)
                    BreakWedge();
            }
        }
    }

    bool NearWedge()
    {
        return playerTransform != null && coreWedge != null
            && Vector3.Distance(playerTransform.position, coreWedge.transform.position) <= 2.6f;
    }

    void TryForceBreak()
    {
        int might = CycleManager.Instance != null ? CycleManager.Instance.stats.Get(Stat.Might) : 0;
        if (might < wedgeMightThreshold)
        {
            Show("Мощи не хватает: нужно " + wedgeMightThreshold + ". Выбивайте клин вручную [E].", 4f);
            return;
        }
        BreakWedge();
    }

    void BreakWedge()
    {
        if (coreWedge == null)
            return;
        coreWedge.isBroken = true;
        CompleteTrial();
    }

    public void BeginTrial()
    {
        if (phase != Phase.Waiting)
            return;
        if (CycleManager.Instance != null && CycleManager.Instance.currentHall != Hall.Press)
            return;

        phase = Phase.Valves;
        slabY = slabTopY;
        ApplySlabTransform();
        stunTimer = 0f;
        shockScheduled = false;
        hypoxiaAnnounced = false;
        wedgeTimer = 0f;
        wedgePresses = 0;

        foreach (PressValve valve in valves)
            if (valve != null)
                valve.ResetValve();

        if (coreWedge != null)
        {
            coreWedge.ResetWedge();
            coreWedge.SetUnlocked(false);
        }

        LockEntryDoor();
        if (CycleManager.Instance != null)
            CycleManager.Instance.NotifyTrialStarted();
        Show("Пресс запущен. Стравливайте три вентиля и не попадайте под гидроудар.", 6f);
    }

    void LockEntryDoor()
    {
        if (entryDoor == null)
            return;
        _originalLockedPrompt = entryDoor.lockedPrompt;
        entryDoor.SetLocked(true);
        entryDoor.lockedPrompt = "Испытание идёт — дверь заперта";
        entryDoor.Close(true);
    }

    void UnlockEntryDoor()
    {
        if (entryDoor != null)
        {
            entryDoor.SetLocked(false);
            // CARD-009: вернуть исходную подпись («Пресс (занято)»), а не оставлять текст испытания.
            if (!string.IsNullOrEmpty(_originalLockedPrompt))
                entryDoor.RestoreLockedPrompt(_originalLockedPrompt);
        }
    }

    void RestoreEntryDoorPrompt()
    {
        if (entryDoor != null && !string.IsNullOrEmpty(_originalLockedPrompt))
            entryDoor.RestoreLockedPrompt(_originalLockedPrompt);
    }

    void CompleteTrial()
    {
        if (phase == Phase.Completed || phase == Phase.Failed)
            return;

        phase = Phase.Completed;
        slabY = slabTopY;
        ApplySlabTransform();
        RestoreCamera();
        UnlockEntryDoor();
        SetPlayerInput(true);

        if (CycleManager.Instance != null)
            CycleManager.Instance.CompleteHallTrial(Stat.Might, "Пресс: клин выбит, плита ушла вверх. Мощь выросла.");
    }

    void FailTrial()
    {
        if (phase == Phase.Completed || phase == Phase.Failed)
            return;

        phase = Phase.Failed;
        RestoreCamera();
        UnlockEntryDoor();
        SetPlayerInput(true);
        Show("Плита Пресса опустилась до критической отметки.", 3f);

        if (CycleManager.Instance != null)
            CycleManager.Instance.FailTrial("Подопытный раздавлен гидравлической плитой в R3a.");
    }

    void RestoreCamera()
    {
        if (cameraPivot == null || !camBaseCaptured)
            return;
        Vector3 local = cameraPivot.localPosition;
        cameraPivot.localPosition = new Vector3(local.x, camBaseLocalY, local.z);
    }

    void Show(string text, float duration)
    {
        if (CycleManager.Instance != null)
            CycleManager.Instance.ShowScreenMessage(text, duration);
    }

    void OnEnable()
    {
        SubscribeToCycleManager();
    }

    void OnDisable()
    {
        UnsubscribeFromCycleManager();
    }

    void SubscribeToCycleManager()
    {
        CycleManager manager = CycleManager.Instance;
        if (manager == null || manager == _subscribedCycleManager)
            return;

        UnsubscribeFromCycleManager();
        _subscribedCycleManager = manager;
        _subscribedCycleManager.RunEnded += ResetTrial;
        _subscribedCycleManager.CycleStarted += OnCycleStarted;
    }

    void UnsubscribeFromCycleManager()
    {
        if (_subscribedCycleManager == null)
            return;

        _subscribedCycleManager.RunEnded -= ResetTrial;
        _subscribedCycleManager.CycleStarted -= OnCycleStarted;
        _subscribedCycleManager = null;
    }

    void OnCycleStarted(int cycle) => ResetTrial();

    void ResetTrial()
    {
        phase = Phase.Waiting;
        slabY = slabTopY;
        ApplySlabTransform();
        stunTimer = 0f;
        shockScheduled = false;
        hypoxiaAnnounced = false;
        wedgeTimer = 0f;
        wedgePresses = 0;
        RestoreCamera();
        SetPlayerInput(true);
        // HallDoorsController обрабатывает HallSelected до CycleStarted и владеет замком.
        // При сбросе восстанавливаем только временный текст, не отпирая невыбранный зал.
        RestoreEntryDoorPrompt();

        foreach (PressValve valve in valves)
            if (valve != null)
                valve.ResetValve();

        if (coreWedge != null)
        {
            coreWedge.ResetWedge();
            coreWedge.SetUnlocked(false);
        }
    }

    void OnGUI()
    {
        if (!IsActive)
            return;

        InitStyles();
        float width = Mathf.Min(820f, Screen.width - 40f);
        float x = (Screen.width - width) / 2f;

        if (slabY < hypoxiaY)
            DrawVignette();

        GUI.Box(new Rect(x, 258f, width, 96f), GUIContent.none);
        GUI.Label(new Rect(x + 15f, 266f, width - 30f, 26f), "R3a — ПРЕСС", titleStyle);

        string valveLine = "";
        foreach (PressValve valve in valves)
            if (valve != null)
                valveLine += (valve.isFixed ? "✔" : Mathf.RoundToInt(valve.progress * 100f) + "%") + "   ";

        GUI.Label(new Rect(x + 15f, 294f, width - 30f, 24f),
            "Плита: " + slabY.ToString("0.00") + " м   |   Вентили: " + valveLine, bodyStyle);

        if (phase == Phase.Wedge)
        {
            GUI.Label(new Rect(x + 15f, 320f, width - 30f, 26f),
                "Клин: " + Mathf.RoundToInt((coreWedge != null ? coreWedge.resistance : 0f) * 100f) +
                "%   [E] выбивать   [1] силовой срыв", warnStyle);
        }
    }

    void DrawVignette()
    {
        float intensity = Mathf.InverseLerp(hypoxiaY, slabCrushY, slabY);
        Color shade = new Color(0f, 0f, 0f, Mathf.Lerp(0.15f, 0.75f, intensity));
        GUI.color = shade;

        float band = Screen.height * 0.28f;
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, band), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0f, Screen.height - band, Screen.width, band), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width * 0.12f, Screen.height), Texture2D.whiteTexture);
        GUI.DrawTexture(new Rect(Screen.width * 0.88f, 0f, Screen.width * 0.12f, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void InitStyles()
    {
        if (titleStyle == null)
        {
            titleStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 20, fontStyle = FontStyle.Bold };
            titleStyle.normal.textColor = new Color(1f, 0.62f, 0.25f);
        }
        if (bodyStyle == null)
        {
            bodyStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 16, wordWrap = true };
            bodyStyle.normal.textColor = Color.white;
        }
        if (warnStyle == null)
        {
            warnStyle = new GUIStyle(bodyStyle) { fontStyle = FontStyle.Bold };
            warnStyle.normal.textColor = new Color(1f, 0.35f, 0.25f);
        }
    }
}