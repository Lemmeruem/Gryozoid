using UnityEngine;

/// <summary>
/// Интерактивная диалоговая система NPC с выбором вариантов ответов клавишами [1], [2], [3] (или [0] / [Tab] - отойти):
///   • При нажатии E открывается панель диалога с репликой NPC и развилками ответов.
///   • Выбор сюжетных реплик тратит 1 очко времени (UseFreeTimeAction()) и может проверять или повышать статы.
///   • Во время тревоги зачистки (IsPurgeActive) диалог блокируется и NPC кричит спасаться в зал или капсулу.
///   • При гибели подопытного (RunEnded) все диалоги сбрасываются в исходное состояние.
/// </summary>
public class NpcDialogue : Interactable
{
    public static NpcDialogue activeDialogue { get; private set; }

    [Header("Идентификация персонажа")]
    public string characterId = "artem"; // "artem", "ruslan", "ilya", "saveliy", "max"
    public string characterName = "Подопытный";

    /// <summary>NpcId, соответствующий characterId из сцены (SPEC_03 §3).</summary>
    public NpcId NpcId
    {
        get
        {
            switch ((characterId ?? "").Trim().ToLowerInvariant())
            {
                case "artem":   return NpcId.Artem;
                case "ruslan":  return NpcId.Ruslan;
                case "ilya":    return NpcId.Ilya;
                case "saveliy": return NpcId.Savely;
                case "max":     return NpcId.Max;
                default:
                    Debug.LogWarning("NpcDialogue: неизвестный characterId «" + characterId + "» — принят Artem.");
                    return NpcId.Artem;
            }
        }
    }

    /// <summary>Цикл появления из GameConfig (SPEC_03 §3). Поле сцены больше не используется как источник правды.</summary>
    public int appearFromCycle
    {
        get
        {
            if (CycleManager.Instance == null) return 1;
            return CycleManager.Instance.GetNpcConfig(NpcId).appearFromCycle;
        }
    }

    // Стадия диалога хранится в CycleManager.Instance.State.npc[NpcId].dialogueStage
    // (чтение и запись — через методы CycleManager, SPEC_01.md §7 п. 2–3).
    int currentStage
    {
        get
        {
            if (CycleManager.Instance == null) return 0;
            return CycleManager.Instance.GetNpcDialogueStage(NpcId);
        }
        set
        {
            if (CycleManager.Instance == null) return;
            CycleManager.Instance.SetNpcDialogueStage(NpcId, value);
        }
    }

    [Header("Текущее состояние реплики")]
    string _currentNpcText = "";
    Renderer[] _renderers;
    Collider[] _colliders;
    CycleManager _subscribedCycleManager;

    GUIStyle _boxStyle;
    GUIStyle _nameStyle;
    GUIStyle _npcTextStyle;
    GUIStyle _optionStyle;

    void Awake()
    {
        _renderers = GetComponentsInChildren<Renderer>(true);
        _colliders = GetComponentsInChildren<Collider>(true);
    }

    void OnEnable()
    {
        SubscribeToCycleManager();
    }

    void OnDisable()
    {
        UnsubscribeFromCycleManager();

        if (activeDialogue == this)
            activeDialogue = null;
    }

    void Start()
    {
        SubscribeToCycleManager();
        int cycle = CycleManager.Instance != null ? CycleManager.Instance.cycle : 1;
        UpdateVisibility(cycle);
        ResetDialogueToGreeting();
    }

    void SubscribeToCycleManager()
    {
        CycleManager manager = CycleManager.Instance;
        if (manager == null || manager == _subscribedCycleManager)
            return;
        UnsubscribeFromCycleManager();
        _subscribedCycleManager = manager;
        _subscribedCycleManager.CycleStarted += OnCycleChanged;
        _subscribedCycleManager.RunEnded += OnRunEnded;
        _subscribedCycleManager.NpcStatusChanged += OnNpcStatusChanged;
    }

    void UnsubscribeFromCycleManager()
    {
        if (_subscribedCycleManager == null)
            return;
        _subscribedCycleManager.CycleStarted -= OnCycleChanged;
        _subscribedCycleManager.RunEnded -= OnRunEnded;
        _subscribedCycleManager.NpcStatusChanged -= OnNpcStatusChanged;
        _subscribedCycleManager = null;
    }

    void OnNpcStatusChanged(NpcId id, NpcStatus status)
    {
        if (id != NpcId)
            return;
        if (status == NpcStatus.Condemned && activeDialogue == this)
            activeDialogue = null;
        UpdateVisibility(CycleManager.Instance != null ? CycleManager.Instance.cycle : 1);
    }

    void Update()
    {
        if (activeDialogue != this)
            return;

        // Если включилась тревога зачистки — диалог экстренно закрывается
        if (CycleManager.Instance != null && CycleManager.Instance.IsPurgeActive)
        {
            CloseDialogue();
            return;
        }

        // Если игрок отошёл слишком далеко — закрываем диалог
        Transform pTransform = CycleManager.Instance != null ? CycleManager.Instance.playerTransform : null;
        if (pTransform != null)
        {
            float autoCloseDistance = 4.5f;
            if (CycleManager.Instance.gameConfig != null)
                autoCloseDistance = CycleManager.Instance.gameConfig.dialogueAutoCloseDistance;

            if (Vector3.Distance(transform.position, pTransform.position) > autoCloseDistance)
            {
                CloseDialogue();
                return;
            }
        }

        // Обработка клавиш выбора
        if (Input.GetKeyDown(KeyCode.Alpha1) || Input.GetKeyDown(KeyCode.Keypad1))
            SelectOption(1);
        else if (Input.GetKeyDown(KeyCode.Alpha2) || Input.GetKeyDown(KeyCode.Keypad2))
            SelectOption(2);
        else if (Input.GetKeyDown(KeyCode.Alpha3) || Input.GetKeyDown(KeyCode.Keypad3))
            SelectOption(3);
        else if (Input.GetKeyDown(KeyCode.Alpha0) || Input.GetKeyDown(KeyCode.Keypad0) ||
                 Input.GetKeyDown(KeyCode.Tab)    || Input.GetKeyDown(KeyCode.Escape))
            CloseDialogue();
    }

    void OnCycleChanged(int cycle)
    {
        UpdateVisibility(cycle);
        ResetDialogueToGreeting();
    }

    void OnRunEnded()
    {
        ResetDialogueToGreeting();
        if (activeDialogue == this)
            activeDialogue = null;
        UpdateVisibility(CycleManager.Instance != null ? CycleManager.Instance.cycle : 1);
    }

    public void UpdateVisibility(int cycle)
    {
        // SPEC_03 §6, §7: недоступен, если цикл меньше appearFromCycle ИЛИ NPC осуждён.
        bool visible = CycleManager.Instance != null && CycleManager.Instance.IsNpcAvailable(NpcId);

        if (_renderers != null)
            foreach (var r in _renderers) if (r != null) r.enabled = visible;

        if (_colliders != null)
            foreach (var c in _colliders) if (c != null) c.enabled = visible;
    }

    public bool IsVisible()
    {
        // SPEC_03 §6: доступен только если появился по циклу и не осуждён.
        return CycleManager.Instance != null && CycleManager.Instance.IsNpcAvailable(NpcId);
    }

    public override bool CanInteract()
    {
        return IsVisible();
    }

    public override string GetPrompt()
    {
        if (CycleManager.Instance != null && CycleManager.Instance.IsPurgeActive)
            return "[" + characterName + "] Тревога!";

        return "[" + characterName + "] Поговорить [E]";
    }

    public override void Interact(GameObject who)
    {
        if (!CanInteract()) return;

        // Если активна тревога/сирена — NPC паникует
        if (CycleManager.Instance != null && CycleManager.Instance.IsPurgeActive)
        {
            string panic = characterName + ": \"Не сейчас! Слышишь скрежет за шлюзом? Беги в открытый зал или в капсулу, сейчас коридор зачистят!\"";
            Debug.Log("[Диалог] " + panic);
            CycleManager.Instance.ShowScreenMessage(panic, 4f);
            return;
        }

        // Открываем диалог с персонажем
        activeDialogue = this;
        ResetDialogueToGreeting();
    }

    public void CloseDialogue()
    {
        if (activeDialogue != this)
            return;

        activeDialogue = null;

        // Последнее очко было потрачено во время этого диалога.
        // Сирена включается только после того, как игрок закрыл реплику.
        if (CycleManager.Instance != null)
            CycleManager.Instance.TriggerPendingPurgeIfReady();
    }

    void ResetDialogueToGreeting()
    {
        _currentNpcText = GetGreeting();
    }

    string GetGreeting()
    {
        switch (characterId.ToLower())
        {
            case "artem":
                if (currentStage >= 2) return "Снова ты. Ну, что ещё высмотрел в этом аквариуме?";
                if (currentStage == 1) return "Опять ты. Чего встал в проходе — датчики считают каждый лишний шаг.";
                return "Ноги не волочи и на стекло лишний раз не пялься. Перед отправкой я передал молодому связному меченую медную клемму. Боюсь, что его тоже схватили.";

            case "ruslan":
                if (currentStage >= 2) return "Запомнил, значит. Говори тише — у стен уши.";
                if (currentStage == 1) return "Нас теперь вместе видят, учти. Лишний раз рядом не стой.";
                return "Чего встал? Коридор широкий, проходи мимо. Мёртвая рука слушает нас через микрофоны в стенах и фабрикует дела для Трибунала.";

            case "ilya":
                if (currentStage >= 2) return "...Вернулся. Хорошо, что живой.";
                if (currentStage == 1) return "...Ты снова. Клапан над ухом у тебя уже не свистит?";
                return "...Слушай, у тебя в капсуле тоже клапан над ухом свистит? На Трибунале могут показать обломок моего колка — не верь каждому совпадению на экране.";

            case "saveliy":
                if (currentStage >= 2) return "Ну, что решил? Внуки бы на тебя поглядели.";
                if (currentStage == 1) return "Сядь, не маячь. Послушай, как раньше люди жили.";
                return "Не суетись. Она нас по старым шаблонам гоняет — ей за сорок лет ни одного обновления не прилетело.";

            case "max":
                if (currentStage >= 2) return "[Стучит брикетом о ладонь] Ну как, физика победила парсера?";
                if (currentStage == 1) return "[Пишет мелом на стене] Ещё немного — и её парсер захлебнётся от неразрешимой херни!";
                return "[Бьёт брикетом пайка об стену] Ещё бросков четыреста — и закипит от силы трения! Физика!";

            default:
                return "Чего тебе? Не мельтеши перед камерами.";
        }
    }

    void SelectOption(int optionIndex)
    {
        if (CycleManager.Instance == null) return;
        if (optionIndex < 1 || optionIndex > 3) return;

        switch (characterId.ToLower())
        {
            case "artem":
                HandleArtem(optionIndex);
                break;
            case "ruslan":
                HandleRuslan(optionIndex);
                break;
            case "ilya":
                HandleIlya(optionIndex);
                break;
            case "saveliy":
                HandleSaveliy(optionIndex);
                break;
            case "max":
                HandleMax(optionIndex);
                break;
        }
    }

    /// <summary>Пытается потратить 1 очко свободного времени. Если очков нет — показывает отказ и возвращает false.</summary>
    bool TrySpendFreeTime()
    {
        if (CycleManager.Instance == null) return false;
        if (CycleManager.Instance.freeTimeActions <= 0)
        {
            _currentNpcText = "Время на пустые разговоры вышло! Система вот-вот начнёт зачистку коридора!";
            return false;
        }
        CycleManager.Instance.UseFreeTimeAction();
        return true;
    }

    // ── Диалог Артёма ────────────────────────────────────────────────
    void HandleArtem(int opt)
    {
        // Стадия 2: финальный совет без траты времени.
        if (currentStage >= 2)
        {
            _currentNpcText = "Держись центра коридора, когда взвоет сирена: у стен датчики гуще. А теперь — в зал, не трать на меня время.";
            return;
        }

        // Стадия 1: углубление — лор про подстанцию посёлка.
        if (currentStage == 1)
        {
            if (!TrySpendFreeTime()) return;
            if (opt == 1)
                _currentNpcText = "Подстанция кормит мой посёлок — единственный, где свет ещё держится. ИИ о ней не знает: я подменяю показатели по ночам. Держи язык за зубами.";
            else if (opt == 2)
                _currentNpcText = "По разнарядке. Семья голодала — вот и записался сам. Не жалей, тут всё равно все чего-то ждут.";
            currentStage = 2;
            return;
        }

        // Стадия 0: знакомство и проверка Решительности.
        if (opt == 1)
        {
            if (!TrySpendFreeTime()) return;
            _currentNpcText = "Звать Артёмом. Я здесь дольше всех — вахту тяну, пока другие по капсулам отлёживаются. Держи свой сектор, я держу свой.";
            currentStage = 1;
        }
        else if (opt == 2)
        {
            if (!TrySpendFreeTime()) return;
            var stats = CycleManager.Instance.stats;
            if (stats.MeetsThreshold(Stat.Resolve, 3))
            {
                _currentNpcText = "Пока мы тут по секундомеру закрываем ей норму по стрессу, у меня в посёлке за периметром подстанция работает и молодых по квоте не дёргают. Кто-то должен тянуть эту вахту.\n\n[Проверка Решительности пройдена: +1 Харизма]";
                stats.Grow(Stat.Charisma);
                currentStage = 1;
            }
            else
            {
                _currentNpcText = "Сначала первый зал переживи, потом будешь голос повышать.\n\n[Требуется Решительность >= 3, у вас: " + stats.Get(Stat.Resolve) + "]";
            }
        }
    }

    // ── Диалог Руслана ───────────────────────────────────────────────
    void HandleRuslan(int opt)
    {
        if (currentStage >= 2)
        {
            _currentNpcText = "Взвоет сирена — беги к решётке R6, я подстрахую. Только метку у болта не забудь, иначе снаружи не поймут, что ты свой.";
            return;
        }

        if (currentStage == 1)
        {
            if (!TrySpendFreeTime()) return;
            if (opt == 1)
                _currentNpcText = "Снаружи старый должник объявился — один из тех, кого система списала. Крепление болта R6 подтачивает, ждёт, когда можно будет вскрыть пролом. Хочешь на воздух — чиркни метку у болта.";
            else if (opt == 2)
                _currentNpcText = "На прошлом цикле почти всех нас положили. Я один выбрался. Те, кого ты видишь у капсул, — новые тела, старые уже в шкафчике.";
            currentStage = 2;
            return;
        }

        if (opt == 1)
        {
            if (!TrySpendFreeTime()) return;
            _currentNpcText = "Ничего твоего. Но раз уж спросил — это вещи тех, кто не дожил. Будешь совать нос — быстро в шкафчик мертвецов переедешь.";
            currentStage = 1;
        }
        else if (opt == 2)
        {
            if (!TrySpendFreeTime()) return;
            var stats = CycleManager.Instance.stats;
            if (stats.MeetsThreshold(Stat.Intellect, 3))
            {
                _currentNpcText = "Тише, глазастый... Снаружи крепление решётки R6 подтачивают. Хочешь на воздух — чиркни метку у болта, проверим, ждут там или опять в мешок загоняют.\n\n[Проверка Интеллекта пройдена! Решётка R6 теперь доступна для метки]";
                currentStage = 1;
            }
            else
            {
                _currentNpcText = "Меньше фантазируй, целее будешь. Иди своей дорогой.\n\n[Требуется Интеллект >= 3, у вас: " + stats.Get(Stat.Intellect) + "]";
            }
        }
        else if (opt == 3)
        {
            if (!TrySpendFreeTime()) return;
            _currentNpcText = "Поменьше откровенничай с динамиками. Когда голос мягко стелет — значит, ищет, на каком пороге у тебя резьбу сорвёт.";
            currentStage = 1;
        }
    }

    // ── Диалог Ильи ──────────────────────────────────────────────────
    void HandleIlya(int opt)
    {
        if (currentStage >= 2)
        {
            _currentNpcText = "Не сдавайся. Те, кто лежал до нас, оставляли на капсулах насечки — по четыре палочки и пятая наискось. Стань той пятой, что вырвется наружу.";
            return;
        }

        if (currentStage == 1)
        {
            if (!TrySpendFreeTime()) return;
            if (opt == 1)
                _currentNpcText = "Там, под резинкой у изголовья, старые насечки — по четыре палочки и пятая наискось. Все, кто тут лежал до нас, оставляли след. Хоть какая-то память.";
            else if (opt == 2)
                _currentNpcText = "Детский рисунок — дом и лес, оттуда, где я жил до разнарядки. Сложил вчетверо, чтобы не порвался. Это всё, что у меня от дома.";
            currentStage = 2;
            return;
        }

        if (opt == 1)
        {
            if (!TrySpendFreeTime()) return;
            _currentNpcText = "А зачем? Меня свои же из села по разнарядке списали — от моих рисунков и гитары в хозяйстве толку нет. Лишний рот.";
            currentStage = 1;
        }
        else if (opt == 2)
        {
            if (!TrySpendFreeTime()) return;
            var stats = CycleManager.Instance.stats;
            if (stats.Roll(Stat.Intellect, 3))
            {
                _currentNpcText = "Ты заметил... Я царапал обшивку у изголовья — насечки, по четыре палочки и пятая наискось. Память о тех, кто лежал тут до нас.\n\n[Бросок Интеллекта удался: +1 Интеллект]";
                stats.Grow(Stat.Intellect);
                currentStage = 1;
            }
            else
            {
                _currentNpcText = "Не смотри так. Тут каждый что-то царапает от тоски.\n\n[Бросок Интеллекта не удался]";
            }
        }
    }

    // ── Диалог Савелия ───────────────────────────────────────────────
    void HandleSaveliy(int opt)
    {
        if (currentStage >= 2)
        {
            _currentNpcText = "Она гоняет нас по шаблонам сорокалетней давности — не бойся её, но и не верь ей. Береги себя, внучок. Если окно откроется — помоги мне до пролома дойти.";
            return;
        }

        if (currentStage == 1)
        {
            if (!TrySpendFreeTime()) return;
            if (opt == 1)
                _currentNpcText = "Тройня у меня осталась за лесом, мелкие совсем. Спирт на хвое я гоню сам — пульс перед сканерами выравнивает. Глотнёшь — легче станет.";
            else if (opt == 2)
                _currentNpcText = "Я двадцатые годы застал, когда эти модели только учили. Думали, автоматика за нас пахать будет, а в итоге сами кормим сломанный скрипт своей биометрией. Сорок лет без обновления.";
            currentStage = 2;
            return;
        }

        if (opt == 1)
        {
            if (!TrySpendFreeTime()) return;
            _currentNpcText = "Савелий я. Из тех, кого сюда в первую волну пригнали — ещё до того, как она окончательно тронулась. Теперь вот досиживаю.";
            currentStage = 1;
        }
        else if (opt == 2)
        {
            if (!TrySpendFreeTime()) return;
            var stats = CycleManager.Instance.stats;
            if (stats.MeetsThreshold(Stat.Charisma, 3))
            {
                _currentNpcText = "На, сделай глоток — спирт на хвое, пульс перед сканерами выравнивает. У меня за лесом тройня мелких осталась...\n\n[Вы выпили хвойную настойку: +1 Решительность]";
                stats.Grow(Stat.Resolve);
                currentStage = 1;
            }
            else
            {
                _currentNpcText = "Не тебе. Сначала докажи, что на тебя можно положиться.\n\n[Требуется Харизма >= 3, у вас: " + stats.Get(Stat.Charisma) + "]";
            }
        }
    }

    // ── Диалог Макса ─────────────────────────────────────────────────
    void HandleMax(int opt)
    {
        if (currentStage >= 2)
        {
            _currentNpcText = "Ей главное — чтобы ты исправно давал стресс по расписанию. Сломай расписание — и она не поймёт, куда тебя гнать. Живи, физика!";
            return;
        }

        if (currentStage == 1)
        {
            if (!TrySpendFreeTime()) return;
            if (opt == 1)
                _currentNpcText = "Кормлю её бессмыслицей: бью брикет об стену, считаю броски, жду, когда закипит от трения. Парсер пытается просчитать — и виснет. Третий цикл уже.";
            else if (opt == 2)
                _currentNpcText = "Не может! Я для неё — неразрешимая херня. Пока она меня считает, остальные спокойно ходят. Взлом через абсурд!";
            currentStage = 2;
            return;
        }

        if (opt == 1)
        {
            if (!TrySpendFreeTime()) return;
            _currentNpcText = "[Резко перестаёт улыбаться и кивает на камеру] Смотри, сейчас у неё парсер зависнет. Третий цикл пытается просчитать, зачем я стену кормлю.";
            currentStage = 1;
        }
        else if (opt == 2)
        {
            if (!TrySpendFreeTime()) return;
            var stats = CycleManager.Instance.stats;
            if (stats.Roll(Stat.Speed, 3))
            {
                _currentNpcText = "Мне только в залах и дышится, когда плиты ходуном ходят! В худшем случае я всего лишь умру — зато не встану на повтор, как живые трупы снаружи.\n\n[Зарядились куражом Макса: +1 Скорость]";
                stats.Grow(Stat.Speed);
                currentStage = 1;
            }
            else
            {
                _currentNpcText = "Страшно тем, кто стоит на месте. А я — в движении, физика не прощает только статику!\n\n[Бросок Скорости не удался]";
            }
        }
    }

    void OnGUI()
    {
        if (activeDialogue != this)
            return;

        InitStyles();

        float boxW = Mathf.Min(920f, Screen.width - 40f);
        float boxH = 220f;
        float boxX = (Screen.width - boxW) / 2f;
        float boxY = Screen.height - boxH - 20f;

        // Фон панели
        GUI.Box(new Rect(boxX, boxY, boxW, boxH), GUIContent.none);

        // Заголовок персонажа
        string freeTimeStr = CycleManager.Instance != null
            ? "   [Свободное время: " + CycleManager.Instance.freeTimeActions + "/2]"
            : "";
        GUI.Label(new Rect(boxX + 20f, boxY + 12f, boxW - 40f, 25f), characterName + freeTimeStr, _nameStyle);

        // Реплика NPC
        GUI.Label(new Rect(boxX + 20f, boxY + 38f, boxW - 40f, 65f), "\"" + _currentNpcText + "\"", _npcTextStyle);

        // Варианты ответов игрока
        float optY = boxY + 105f;
        float lineH = 24f;

        string[] options = GetOptionsForCharacter();
        for (int i = 0; i < options.Length; i++)
        {
            GUI.Label(new Rect(boxX + 25f, optY + i * lineH, boxW - 50f, lineH), options[i], _optionStyle);
        }

        // Кнопка отойти
        GUI.Label(new Rect(boxX + 25f, optY + options.Length * lineH + 4f, boxW - 50f, lineH),
            "[0] / [Tab] / [Esc] Отойти", _optionStyle);
    }

    string[] GetOptionsForCharacter()
    {
        switch (characterId.ToLower())
        {
            case "artem":
            {
                int res = CycleManager.Instance != null ? CycleManager.Instance.stats.Get(Stat.Resolve) : 0;
                if (currentStage >= 2)
                    return new[] { "[1] «Дай совет на сегодня.» (без траты времени)" };
                if (currentStage == 1)
                    return new[]
                    {
                        "[1] «Расскажи про подстанцию своего посёлка.» (-1 очко времени)",
                        "[2] «Кто тебя сюда списал?» (-1 очко времени)"
                    };
                return new[]
                {
                    "[1] «Ты сам кто такой? Давно здесь?» (-1 очко времени)",
                    "[2] [Решительность >= 3] «Хватит устава. Зачем терпишь мясорубку?» (Ваш: " + res + ") (-1 очко)"
                };
            }

            case "ruslan":
            {
                int intel = CycleManager.Instance != null ? CycleManager.Instance.stats.Get(Stat.Intellect) : 0;
                if (currentStage >= 2)
                    return new[] { "[1] «Что делать, когда сирена взвоет?» (без траты времени)" };
                if (currentStage == 1)
                    return new[]
                    {
                        "[1] «Кто снаружи подтачивает болт решётки R6?» (-1 очко времени)",
                        "[2] «Что стало с твоей группой?» (-1 очко времени)"
                    };
                return new[]
                {
                    "[1] «Что ты там прячешь за решёткой?» (-1 очко времени)",
                    "[2] [Интеллект >= 3] «Под болтом свежая стружка. Кто-то пилит снаружи?» (Ваш: " + intel + ") (-1 очко)",
                    "[3] «Как обмануть здешний голос?» (-1 очко времени)"
                };
            }

            case "ilya":
                if (currentStage >= 2)
                    return new[] { "[1] «Поговорим начистоту.» (без траты времени)" };
                if (currentStage == 1)
                    return new[]
                    {
                        "[1] «Покажи свои насечки в капсуле.» (-1 очко времени)",
                        "[2] «Что за рисунок ты складываешь вчетверо?» (-1 очко времени)"
                    };
                return new[]
                {
                    "[1] «Соберись, иначе следующий зал не переживёшь.» (-1 очко времени)",
                    "[2] [Интеллект, бросок] «У тебя пальцы стёрты в кровь. Царапал обшивку?» (-1 очко времени)"
                };

            case "saveliy":
                if (currentStage >= 2)
                    return new[] { "[1] «Поделишься последним советом?» (без траты времени)" };
                if (currentStage == 1)
                    return new[]
                    {
                        "[1] «Расскажи про внуков.» (-1 очко времени)",
                        "[2] «Откуда ты знаешь, как устроена система?» (-1 очко времени)"
                    };
                return new[]
                {
                    "[1] «Кто ты такой, дед?» (-1 очко времени)",
                    "[2] [Харизма >= 3] «Поделишься тем, что у тебя во фляге?» (-1 очко времени)"
                };

            case "max":
                if (currentStage >= 2)
                    return new[] { "[1] «Дай напутствие, Макс.» (без траты времени)" };
                if (currentStage == 1)
                    return new[]
                    {
                        "[1] «Как именно ты взламываешь парсер ИИ?» (-1 очко времени)",
                        "[2] «И что, выходит — ей тебя не просчитать?» (-1 очко времени)"
                    };
                return new[]
                {
                    "[1] «Ты головой в зале ударился?» (-1 очко времени)",
                    "[2] [Скорость, бросок] «Тебе не страшно сдохнуть на следующем тесте?» (-1 очко времени)"
                };

            default:
                return new[] { "[1] Задать вопрос (-1 очко времени)" };
        }
    }

    void InitStyles()
    {
        if (_nameStyle == null)
        {
            _nameStyle = new GUIStyle(GUI.skin.label);
            _nameStyle.fontSize = 17;
            _nameStyle.fontStyle = FontStyle.Bold;
            _nameStyle.normal.textColor = new Color(1f, 0.85f, 0.4f);
        }

        if (_npcTextStyle == null)
        {
            _npcTextStyle = new GUIStyle(GUI.skin.label);
            _npcTextStyle.fontSize = 15;
            _npcTextStyle.fontStyle = FontStyle.Italic;
            _npcTextStyle.wordWrap = true;
            _npcTextStyle.normal.textColor = Color.white;
        }

        if (_optionStyle == null)
        {
            _optionStyle = new GUIStyle(GUI.skin.label);
            _optionStyle.fontSize = 14;
            _optionStyle.normal.textColor = new Color(0.75f, 0.9f, 1f);
        }
    }
}
