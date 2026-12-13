#if UNITY_EDITOR
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

/// <summary>
/// Генератор серого прототипа Gryozoid:
///   • Единый монолитный внешний короб для R0+R1 (без щелей в скайбокс).
///   • Герметичная ниша ядра ИИ R5 с полупрозрачным синим стеклом во всю ширину проёма.
///   • Просторный шлюз R2 без изломов:
///       - Запад: R3a «Пресс» (12x12 м, +Might)
///       - Восток: R3c «Амфитеатр» (12x12 м, +Charisma)
///       - Север-слева: R3b «Трибунал» (9x12 м, +Resolve)
///       - Север-справа: R3d «Лабиринт» (9x12 м, +Speed / +Intellect)
///   • Корректная ориентация 3D-вывесок над дверями (лицом в центр комнаты R2).
///   • NPC с интерактивными диалогами [1], [2], [3].
/// </summary>
public static class PrologueSceneBuilder
{
    const float WallH = 3.5f;   // высота стен
    const float WallT = 0.3f;   // толщина стен
    const float DoorW = 1.2f;   // ширина двери
    const float DoorH = 2.2f;   // высота двери

    [MenuItem("Gryozoid/Собрать серый прототип (R0–R2)")]
    public static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        var scene = SceneManager.GetActiveScene();
        foreach (var go in scene.GetRootGameObjects())
            Object.DestroyImmediate(go);

        // Направленный свет
        var sun = new GameObject("Directional Light");
        var sunLight = sun.AddComponent<Light>();
        sunLight.type      = LightType.Directional;
        sunLight.intensity = 0.65f;
        sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

        // 1. Монолитный комплекс R0 + R1
        Vector3 playerSpawnPos = new Vector3(0f, 1f, 2.5f);
        Light r1Light = BuildMonolithicR0andR1();

        // 2. Распределительный узел R2 со шлюзами
        Door dPress, dTribunal, dAmphi, dLab;
        Renderer indPress, indTribunal, indAmphi, indLab;
        var r2Hub = BuildR2(out dPress, out dTribunal, out dAmphi, out dLab,
                            out indPress, out indTribunal, out indAmphi, out indLab);

        var hdc = r2Hub.AddComponent<HallDoorsController>();
        hdc.doorPress        = dPress;
        hdc.doorTribunal     = dTribunal;
        hdc.doorAmphitheater = dAmphi;
        hdc.doorLabyrinth    = dLab;
        hdc.indicatorPress        = indPress;
        hdc.indicatorTribunal     = indTribunal;
        hdc.indicatorAmphitheater = indAmphi;
        hdc.indicatorLabyrinth    = indLab;

        // 3. Залы испытаний
        BuildR3a_Press();
        BuildR3b_Tribunal();
        BuildR3c_Amphitheater();
        BuildR3d_Labyrinth();

        // 4. Игрок и CycleManager
        var player = CreatePlayer(playerSpawnPos);

        var cmGo = new GameObject("CycleManager");
        var cm = cmGo.AddComponent<CycleManager>();
        cm.playerTransform = player.transform;
        cm.spawnPosition   = playerSpawnPos;
        cm.r1Light         = r1Light;
        cm.gameConfig      = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/GameConfig.asset");

        EditorSceneManager.MarkSceneDirty(scene);
        Debug.Log("Gryozoid: Герметичный прототип R0–R3 успешно построен!");
        Selection.activeGameObject = player;
    }

    /// <summary>
    /// Обновляет ТОЛЬКО начинку R3a (Пресс) в открытой сцене, не трогая стены,
    /// пол, потолок, двери и остальные комнаты.
    /// </summary>
    [MenuItem("Gryozoid/Обновить ТОЛЬКО начинку R3a (Пресс) без пересборки стен")]
    public static void UpdateR3aContentOnly()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        GameObject hallGo = GameObject.Find("R3a_Press_Hall");
        if (hallGo == null)
        {
            Debug.LogError("UpdateR3aContentOnly: объект R3a_Press_Hall не найден в сцене!");
            return;
        }
        Transform hall = hallGo.transform;

        Bounds bounds = PressSceneFactory.GetHallInnerBounds(hall);

        // Удаляем только старые декоративные пропсы (не стены/пол/потолок/двери).
        string[] legacyNames = { "PressValve_Trial", "ValveWheel", "Stand", "Figure", "Base", "PressCoreHousing", "PressCoreWedge", "PressCeilingSlab" };
        foreach (string legacyName in legacyNames)
        {
            Transform legacy = hall.Find(legacyName);
            if (legacy != null)
                Object.DestroyImmediate(legacy.gameObject);
        }

        // Создаём плиту, вентили, клин.
        Transform slab = PressSceneFactory.CreateSlab(hall, bounds);
        PressValve v1 = PressSceneFactory.CreateValve(hall, "PressValve_1", new Vector3(bounds.min.x + 2f, 0f, bounds.max.z - 2f), 0);
        PressValve v2 = PressSceneFactory.CreateValve(hall, "PressValve_2", new Vector3(bounds.min.x + 2f, 0f, bounds.min.z + 2f), 1);
        PressValve v3 = PressSceneFactory.CreateValve(hall, "PressValve_3", new Vector3(bounds.center.x, 0f, bounds.max.z - 2f), 2);
        PressCoreWedge wedge = PressSceneFactory.CreateWedge(hall, bounds);

        // Вешаем/обновляем контроллер испытания.
        PressTrialController controller = hallGo.GetComponent<PressTrialController>();
        if (controller == null)
            controller = hallGo.AddComponent<PressTrialController>();
        controller.ceilingSlab = slab;
        controller.valves = new PressValve[3] { v1, v2, v3 };
        controller.coreWedge = wedge;
        controller.entryDoor = FindDoorInScene("Door_R3a_Press");

        // Обновляем HallEntryTrigger для R3a.
        Transform trigger = hall.Find("EntryTrigger");
        if (trigger != null)
        {
            BoxCollider box = trigger.GetComponent<BoxCollider>();
            if (box != null)
            {
                box.size = new Vector3(2f, 3f, 4f);
                trigger.position = new Vector3(-11.6f, 1.6f, 34.5f);
            }
            HallEntryTrigger entryTrigger = trigger.GetComponent<HallEntryTrigger>();
            if (entryTrigger != null)
            {
                entryTrigger.doorPosition = new Vector3(-10f, 0f, 34.5f);
                entryTrigger.inwardDirection = Vector3.left;
                entryTrigger.minPenetration = 0.85f;
            }
        }

        EditorSceneManager.MarkSceneDirty(hallGo.scene);
        Debug.Log("UpdateR3aContentOnly: начинка R3a обновлена (стены не тронуты).");
        Selection.activeGameObject = hallGo;
    }

    // ═════════════════════════════════════════════════════════════════
    // R0 + R1: ЕДИНЫЙ МОНОЛИТНЫЙ КОРОБ (Z: -0.5 .. 28.5, X: -5.0 .. 5.0)
    // ═════════════════════════════════════════════════════════════════
    static Light BuildMonolithicR0andR1()
    {
        var root = new GameObject("R0_R1_MonolithicComplex");

        float totalW = 10.0f;
        float zMin = -0.5f;
        float zMax = 28.5f;
        float totalLen = zMax - zMin; // 29m
        float cz = (zMin + zMax) / 2f; // 14.0m

        // ── 1. ВНЕШНЯЯ БЕСШОВНАЯ ОБОЛОЧКА (с запасом 0.4f, исключающая любые щели) ──
        float pad = 0.4f;
        CreateBox("Outer_Floor",   root.transform, new Vector3(0f, -WallT/2f, cz), new Vector3(totalW + pad, WallT, totalLen + pad));
        CreateBox("Outer_Ceiling", root.transform, new Vector3(0f, WallH + WallT/2f, cz), new Vector3(totalW + pad, WallT, totalLen + pad));
        CreateBox("Outer_Wall_Left",  root.transform, new Vector3(-totalW/2f - WallT/2f, WallH/2f, cz), new Vector3(WallT, WallH, totalLen + pad));
        CreateBox("Outer_Wall_Right", root.transform, new Vector3( totalW/2f + WallT/2f, WallH/2f, cz), new Vector3(WallT, WallH, totalLen + pad));
        CreateBox("Outer_Wall_South", root.transform, new Vector3(0f, WallH/2f, zMin - WallT/2f), new Vector3(totalW + pad + WallT*2f, WallH, WallT));

        // ── 2. ВНУТРЕННЯЯ ЗОНА R0 (Бокс героя Z: 0.0 .. 4.5, X: -1.75 .. 1.75) ─────
        // Боковые внутренние стены бокса героя
        CreateBox("R0_WallL", root.transform, new Vector3(-1.75f - WallT/2f, WallH/2f, 2.25f), new Vector3(WallT, WallH, 4.5f));
        CreateBox("R0_WallR", root.transform, new Vector3( 1.75f + WallT/2f, WallH/2f, 2.25f), new Vector3(WallT, WallH, 4.5f));

        // Капсула криосна героя
        var heroPod = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        heroPod.name = "StartCapsule";
        heroPod.transform.SetParent(root.transform);
        heroPod.transform.position   = new Vector3(0f, 1.3f, 1.0f);
        heroPod.transform.localScale = new Vector3(1.0f, 1.3f, 1.0f);
        ApplyColor(heroPod, new Color(0.35f, 0.45f, 0.55f));
        heroPod.AddComponent<StartCapsule>();

        // Перегородка между R0 и R1 на Z = 4.5 со шлюзовой дверью
        BuildWallWithDoor("Wall_R0_to_R1", 0f, 4.5f, totalW, root.transform);
        CreateDoor("Door_R0toR1", new Vector3(0f, DoorH/2f, 4.5f), Quaternion.identity, root.transform);

        // ── 3. ВНУТРЕННИЕ ПОПЕРЕЧНЫЕ ПЕРЕГОРОДКИ ДЛЯ ОТСЕКОВ В R1 ───────────────────
        // Отсеки расположены по бокам от центрального прохода шириной 3.5 м (X: -1.75 .. 1.75)
        // Левые отсеки: X от -5.0 до -1.75 (ширина 3.25м)
        // Правые отсеки: X от 1.75 до 5.0 (ширина 3.25м)
        float[] dividersZ = { 8.5f, 13.0f, 17.5f, 22.0f };
        for (int i = 0; i < dividersZ.Length; i++)
        {
            float z = dividersZ[i];
            // Левая перегородка (от -5.0 до -1.75)
            CreateBox("Divider_L_" + i, root.transform, new Vector3((-5.0f - 1.75f)/2f, WallH/2f, z), new Vector3(3.25f, WallH, WallT));
            // Правая перегородка (от 1.75 до 5.0)
            CreateBox("Divider_R_" + i, root.transform, new Vector3(( 1.75f + 5.0f)/2f, WallH/2f, z), new Vector3(3.25f, WallH, WallT));
        }

        // Внутренние стены коридора на участке от Z=22.0 до Z=28.5 (переход в шлюз R2)
        float lenTrans = 28.5f - 22.0f;
        float czTrans = (22.0f + 28.5f) / 2f;
        CreateBox("Corr_WallL_Trans", root.transform, new Vector3(-1.75f - WallT/2f, WallH/2f, czTrans), new Vector3(WallT, WallH, lenTrans));
        CreateBox("Corr_WallR_Trans", root.transform, new Vector3( 1.75f + WallT/2f, WallH/2f, czTrans), new Vector3(WallT, WallH, lenTrans));

        // Северная торцевая стена R1 на стыке с R2 (Z = 28.5) с дверным порталом
        BuildWallWithDoor("Wall_R1_to_R2", 0f, 28.5f, totalW, root.transform);
        CreateDoor("Door_R1toR2", new Vector3(0f, DoorH/2f, 28.5f), Quaternion.identity, root.transform);

        // ── 4. НАПОЛНЕНИЕ ОТСЕКОВ КОРИДОРА R1 ───────────────────────────────────────
        // Секция 1 (Z: 4.5 .. 8.5, cz = 6.5):
        // Слева: Отсек Ильи (капсула + NPC Илья)
        CreatePodInAlcove("Pod_Ilya", root.transform, new Vector3(-3.5f, 1.3f, 6.5f));
        CreateNpcCharacter("NPC_Ilya", root.transform, new Vector3(-2.2f, 0.9f, 6.5f),
            "ilya", "Илья", 2);

        // Справа: Отсек Артёма (капсула + NPC Артём)
        CreatePodInAlcove("Pod_Artem", root.transform, new Vector3(3.5f, 1.3f, 6.5f));
        CreateNpcCharacter("NPC_Artem", root.transform, new Vector3(2.2f, 0.9f, 6.5f),
            "artem", "Артём", 1);

        // Секция 2 (Z: 8.5 .. 13.0, cz = 10.75):
        // Слева: Изолированная комната R5 с синим стеклом во всю ширину проёма (4.5м)
        BuildSealedR5Window(root.transform, 8.5f, 13.0f);

        // Справа: Ниша R4 со шкафчиком мертвецов
        var locker = GameObject.CreatePrimitive(PrimitiveType.Cube);
        locker.name = "DeadLocker";
        locker.transform.SetParent(root.transform);
        locker.transform.position   = new Vector3(4.6f, 0.8f, 10.75f);
        locker.transform.localScale = new Vector3(0.5f, 1.6f, 1.4f);
        ApplyColor(locker, new Color(0.35f, 0.3f, 0.25f));
        locker.AddComponent<DeadLocker>();

        // Секция 3 (Z: 13.0 .. 17.5, cz = 15.25):
        // Слева: Отсек Макса (капсула + NPC Макс)
        CreatePodInAlcove("Pod_Max", root.transform, new Vector3(-3.5f, 1.3f, 15.25f));
        CreateNpcCharacter("NPC_Max", root.transform, new Vector3(-2.2f, 0.9f, 15.25f),
            "max", "Макс", 3);

        // Справа: Отсек Савелия (капсула + NPC Савелий)
        CreatePodInAlcove("Pod_Saveliy", root.transform, new Vector3(3.5f, 1.3f, 15.25f));
        CreateNpcCharacter("NPC_Saveliy", root.transform, new Vector3(2.2f, 0.9f, 15.25f),
            "saveliy", "Савелий", 2);

        // Секция 4 (Z: 17.5 .. 22.0, cz = 19.75):
        // Слева: Решётка R6 + NPC Руслан
        var grate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        grate.name = "R6_VentGrate";
        grate.transform.SetParent(root.transform);
        grate.transform.position   = new Vector3(-4.8f, 0.35f, 19.75f);
        grate.transform.localScale = new Vector3(WallT * 0.8f, 0.7f, 1.1f);
        ApplyColor(grate, new Color(0.2f, 0.22f, 0.25f));
        var grateInter = grate.AddComponent<Interactable>();
        grateInter.prompt = "Осмотреть решётку / Оставить метку";

        CreateNpcCharacter("NPC_Ruslan", root.transform, new Vector3(-2.3f, 0.9f, 19.75f),
            "ruslan", "Руслан", 1);

        // Справа: Пустой бокс подопытного
        CreatePodInAlcove("Pod_Empty", root.transform, new Vector3(3.5f, 1.3f, 19.75f));

        // ── 5. ОСВЕЩЕНИЕ КОРИДОРА R1 ───────────────────────────────────────────────
        var lGo = new GameObject("R1_Light");
        lGo.transform.SetParent(root.transform);
        lGo.transform.position = new Vector3(0f, WallH - 0.35f, 16.5f);
        var r1Light = lGo.AddComponent<Light>();
        r1Light.type      = LightType.Point;
        r1Light.range     = 24f;
        r1Light.intensity = 2.2f;
        r1Light.color     = new Color(0.9f, 0.9f, 0.95f);

        return r1Light;
    }

    /// <summary>Создаёт капсулу подопытного в боксе.</summary>
    static void CreatePodInAlcove(string name, Transform parent, Vector3 pos)
    {
        var pod = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        pod.name = name;
        pod.transform.SetParent(parent);
        pod.transform.position   = pos;
        pod.transform.localScale = new Vector3(1.0f, 1.3f, 1.0f);
        ApplyColor(pod, new Color(0.35f, 0.38f, 0.42f));
    }

    /// <summary>Создаёт NPC с интерактивной диалоговой системой.</summary>
    static void CreateNpcCharacter(string objectName, Transform parent, Vector3 pos,
                                   string charId, string name, int fromCycle)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        go.name = objectName;
        go.transform.SetParent(parent);
        go.transform.position   = pos;
        go.transform.localScale = new Vector3(0.55f, 0.9f, 0.55f);
        ApplyColor(go, new Color(0.7f, 0.6f, 0.5f));

        var diag = go.AddComponent<NpcDialogue>();
        diag.characterId     = charId;
        diag.characterName   = name;
        // appearFromCycle больше не задаётся в сцене — источник правды GameConfig.npcConfig (SPEC_03 §3).
        _ = fromCycle;
    }

    /// <summary>Герметичное окно в R5 на всю ширину проёма 4.5м без щелей по бокам.</summary>
    static void BuildSealedR5Window(Transform parent, float zStart, float zEnd)
    {
        var root = new GameObject("R5_SealedWindowSection");
        root.transform.SetParent(parent);

        float cz = (zStart + zEnd) / 2f; // 10.75m
        float len = zEnd - zStart;        // 4.5m
        float corrX = -1.75f;

        // Нижний парапет окна (Y: 0 .. 1.0)
        CreateBox("Win_BottomWall", root.transform, new Vector3(corrX - WallT/2f, 0.5f, cz), new Vector3(WallT, 1.0f, len));

        // Верхний козырёк окна (Y: 2.7 .. 3.5)
        CreateBox("Win_TopWall", root.transform, new Vector3(corrX - WallT/2f, 3.1f, cz), new Vector3(WallT, 0.8f, len));

        // Сплошное полупрозрачное синее стекло во всю ширину 4.5м (Y: 1.0 .. 2.7)
        var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
        glass.name = "Window_Glass_R5";
        glass.transform.SetParent(root.transform);
        glass.transform.position   = new Vector3(corrX - WallT/2f, 1.85f, cz);
        glass.transform.localScale = new Vector3(WallT * 0.6f, 1.7f, len);
        ApplyColor(glass, new Color(0.15f, 0.45f, 1f, 0.7f));

        // Комната R5 за стеклом: светящееся ядро ИИ
        float r5CX = corrX - 1.6f;
        var core = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        core.name = "AICore";
        core.transform.SetParent(root.transform);
        core.transform.position   = new Vector3(r5CX, WallH/2f, cz);
        core.transform.localScale = new Vector3(0.9f, WallH/2f, 0.9f);

        var coreMat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        coreMat.color = new Color(0.1f, 0.5f, 1f);
        coreMat.EnableKeyword("_EMISSION");
        coreMat.SetColor("_EmissionColor", new Color(0.1f, 0.6f, 1f) * 2.5f);
        core.GetComponent<Renderer>().sharedMaterial = coreMat;

        var coreLight = new GameObject("CoreLight").AddComponent<Light>();
        coreLight.transform.SetParent(root.transform);
        coreLight.transform.position = new Vector3(r5CX, WallH/2f, cz);
        coreLight.type = LightType.Point;
        coreLight.range = 8f;
        coreLight.intensity = 3.5f;
        coreLight.color = new Color(0.1f, 0.5f, 1f);
    }

    // ═════════════════════════════════════════════════════════════════
    // R2: РАСПРЕДЕЛИТЕЛЬНЫЙ УЗЕЛ (Широкий шлюз X: -10..10, Z: 28.5..40.5)
    // ═════════════════════════════════════════════════════════════════
    static GameObject BuildR2(out Door dPress, out Door dTribunal, out Door dAmphi, out Door dLab,
                              out Renderer indPress, out Renderer indTribunal, out Renderer indAmphi, out Renderer indLab)
    {
        var r2 = new GameObject("R2_AirlockHub");

        float w = 20.0f; // ширина шлюза
        float d = 12.0f; // глубина шлюза
        float cz = 28.5f + d / 2f; // 34.5m
        float pad = 0.4f;

        // Сплошной пол и потолок R2
        CreateBox("Floor",   r2.transform, new Vector3(0f, -WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));
        CreateBox("Ceiling", r2.transform, new Vector3(0f, WallH + WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));

        // Освещение хаба R2
        var hubLight = new GameObject("R2_Light").AddComponent<Light>();
        hubLight.transform.SetParent(r2.transform);
        hubLight.transform.position = new Vector3(0f, WallH - 0.4f, cz);
        hubLight.type = LightType.Point;
        hubLight.range = 22f;
        hubLight.intensity = 2f;
        hubLight.color = new Color(0.95f, 0.95f, 1f);

        // Южная стена (Z = 28.5) с порталом из R1 (X = 0)
        BuildWallWithDoor("R2_South_Portal", 0f, 28.5f, w, r2.transform);

        // ── 1. ЗАПАД (X = -10.0, Z = 34.5): Дверь R3a «Пресс» ──────────
        // Лицом в центр комнаты R2 (на восток, угол Y = -90 / 270)
        dPress = CreateHallDoorWithFrame(r2.transform,
            pos: new Vector3(-10f, DoorH/2f, cz),
            doorRot: Quaternion.Euler(0f, 90f, 0f),
            wallName: "R2_West_Wall",
            wallLen: d,
            isXAxis: false,
            doorName: "Door_R3a_Press",
            doorPrompt: "Пресс",
            signText: "R3a: ПРЕСС",
            signRot: Quaternion.Euler(0f, -90f, 0f), // лицом в центр R2!
            out indPress);

        // ── 2. ВОСТОК (X = +10.0, Z = 34.5): Дверь R3c «Амфитеатр» ─────
        // Лицом в центр комнаты R2 (на запад, угол Y = 90)
        dAmphi = CreateHallDoorWithFrame(r2.transform,
            pos: new Vector3(10f, DoorH/2f, cz),
            doorRot: Quaternion.Euler(0f, -90f, 0f),
            wallName: "R2_East_Wall",
            wallLen: d,
            isXAxis: false,
            doorName: "Door_R3c_Amphitheater",
            doorPrompt: "Амфитеатр",
            signText: "R3c: АМФИТЕАТР",
            signRot: Quaternion.Euler(0f, 90f, 0f), // лицом в центр R2!
            out indAmphi);

        // ── 3. СЕВЕРНАЯ СТЕНА (Z = 40.5): Две двери на расстоянии по оси X ──
        // Левая дверь: X = -5.0 (Трибунал)
        // Правая дверь: X = +5.0 (Лабиринт)
        float northZ = 40.5f;

        // Сегменты стены вдоль X от -10 до +10 (западный сегмент удлинён до -10.9,
        // чтобы закрыть южную грань Трибунала на стыке с западной стеной R3b).
        // [-10.9 .. -5.6]
        CreateBox("R2_N_Seg1", r2.transform, new Vector3((-10.9f - 5.6f)/2f, WallH/2f, northZ + WallT/2f), new Vector3(5.3f, WallH, WallT));
        // [-4.4 .. 4.4] — промежуток между дверями
        CreateBox("R2_N_Seg2", r2.transform, new Vector3(0f, WallH/2f, northZ + WallT/2f), new Vector3(8.8f, WallH, WallT));
        // [5.6 .. 10]
        CreateBox("R2_N_Seg3", r2.transform, new Vector3((5.6f + 10f)/2f, WallH/2f, northZ + WallT/2f), new Vector3(4.4f, WallH, WallT));

        // Перемычки над дверями
        CreateBox("R2_N_Lintel_Tribunal", r2.transform, new Vector3(-5.0f, DoorH + (WallH-DoorH)/2f, northZ + WallT/2f), new Vector3(DoorW, WallH-DoorH, WallT));
        CreateBox("R2_N_Lintel_Lab",      r2.transform, new Vector3( 5.0f, DoorH + (WallH-DoorH)/2f, northZ + WallT/2f), new Vector3(DoorW, WallH-DoorH, WallT));

        // Дверь R3b «Трибунал» (X = -5.0)
        dTribunal = CreateDoor("Door_R3b_Tribunal", new Vector3(-5.0f, DoorH/2f, northZ), Quaternion.identity, r2.transform);
        dTribunal.locked = true;
        dTribunal.lockedPrompt = "Трибунал (занято)";
        dTribunal.prompt = "Трибунал";
        indTribunal = CreateIndicator("Indicator_R3b", new Vector3(-5.0f, WallH - 0.2f, northZ - 0.15f), r2.transform);
        CreateSign("R3b: ТРИБУНАЛ", new Vector3(-5.0f, WallH - 0.55f, northZ - 0.15f), Quaternion.identity, r2.transform);

        // Дверь R3d «Лабиринт» (X = +5.0)
        dLab = CreateDoor("Door_R3d_Labyrinth", new Vector3(5.0f, DoorH/2f, northZ), Quaternion.identity, r2.transform);
        dLab.locked = true;
        dLab.lockedPrompt = "Лабиринт (занято)";
        dLab.prompt = "Лабиринт";
        indLab = CreateIndicator("Indicator_R3d", new Vector3(5.0f, WallH - 0.2f, northZ - 0.15f), r2.transform);
        CreateSign("R3d: ЛАБИРИНТ", new Vector3(5.0f, WallH - 0.55f, northZ - 0.15f), Quaternion.identity, r2.transform);

        return r2;
    }

    /// <summary>Создаёт дверной проём в стене, дверь, индикатор и не зеркальную вывеску.</summary>
    static Door CreateHallDoorWithFrame(Transform parent, Vector3 pos, Quaternion doorRot,
                                        string wallName, float wallLen, bool isXAxis,
                                        string doorName, string doorPrompt, string signText,
                                        Quaternion signRot, out Renderer indicator)
    {
        float cz = pos.z;
        float halfLen = wallLen / 2f;
        float halfDoor = DoorW / 2f;

        float segS = (cz - halfDoor) - (cz - halfLen);
        CreateBox(wallName + "_S", parent, new Vector3(pos.x, WallH/2f, (cz - halfLen) + segS/2f), new Vector3(WallT, WallH, segS));
        float segN = (cz + halfLen) - (cz + halfDoor);
        CreateBox(wallName + "_N", parent, new Vector3(pos.x, WallH/2f, (cz + halfDoor) + segN/2f), new Vector3(WallT, WallH, segN));
        CreateBox(wallName + "_Lintel", parent, new Vector3(pos.x, DoorH + (WallH-DoorH)/2f, cz), new Vector3(WallT, WallH-DoorH, DoorW));

        var door = CreateDoor(doorName, pos, doorRot, parent);
        door.locked = true;
        door.lockedPrompt = doorPrompt + " (занято)";
        door.prompt = doorPrompt;

        Vector3 signOffset = (pos.x < 0f) ? new Vector3(0.2f, 0f, 0f) : new Vector3(-0.2f, 0f, 0f);
        indicator = CreateIndicator("Indicator_" + doorName, pos + new Vector3(signOffset.x, WallH - 0.2f - pos.y, 0f), parent);

        CreateSign(signText, pos + new Vector3(signOffset.x, WallH - 0.55f - pos.y, 0f), signRot, parent);
        return door;
    }

    // ═════════════════════════════════════════════════════════════════
    // R3a: Зал «Пресс» (Запад, размер 12x12 м, X: -22 .. -10, Z: 28.5 .. 40.5)
    // ═════════════════════════════════════════════════════════════════
    static void BuildR3a_Press()
    {
        var hall = new GameObject("R3a_Press_Hall");
        // Восточная стена фиксирована на X=-10 у входа из R2.
        // Северная граница опущена до 38.5, чтобы Пресс не касался угла Трибунала на Z=40.5.
        const float innerMaxX = -10.5f;
        const float innerMinX = -28.5f;
        const float innerMinZ = 22.5f;
        const float innerMaxZ = 38.5f;
        float cx = (innerMinX + innerMaxX) / 2f, cz = (innerMinZ + innerMaxZ) / 2f;
        float w = innerMaxX - innerMinX, d = innerMaxZ - innerMinZ;
        float pad = 0.3f;

        CreateBox("Floor",   hall.transform, new Vector3(cx, -WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));
        CreateBox("Ceiling", hall.transform, new Vector3(cx, WallH+WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));

        CreateBox("Wall_West",  hall.transform, new Vector3(cx - w/2f - WallT/2f, WallH/2f, cz), new Vector3(WallT, WallH, d + pad));
        CreateBox("Wall_North", hall.transform, new Vector3(cx, WallH/2f, cz + d/2f + WallT/2f), new Vector3(w + pad, WallH, WallT));
        CreateBox("Wall_South", hall.transform, new Vector3(cx, WallH/2f, cz - d/2f - WallT/2f), new Vector3(w + pad, WallH, WallT));

        // Восточная стена стыкуется с R2 (X = -10.0), внутренняя грань X=-10.5.
        float halfD = d / 2f;
        CreateBox("Wall_East_S", hall.transform, new Vector3(-10f - WallT/2f, WallH/2f, cz - (halfD + DoorW/2f)/2f), new Vector3(WallT, WallH, halfD - DoorW/2f));
        CreateBox("Wall_East_N", hall.transform, new Vector3(-10f - WallT/2f, WallH/2f, cz + (halfD + DoorW/2f)/2f), new Vector3(WallT, WallH, halfD - DoorW/2f));

        // Полоса входа вплотную за порогом (центр на 1.6 м внутрь от двери).
        CreateHallEntryTrigger(hall.transform,
            new Vector3(-11.6f, 1.6f, 34.5f),
            new Vector3(2f, 3f, 4f),
            new Vector3(-10f, 0f, 34.5f),
            Vector3.left);

        // Освещение зала
        var l = new GameObject("Light_Press").AddComponent<Light>();
        l.transform.SetParent(hall.transform);
        l.transform.position = new Vector3(cx, WallH - 0.4f, cz);
        l.type = LightType.Point;
        l.range = 16f;
        l.intensity = 2.5f;
        l.color = new Color(1f, 0.55f, 0.25f);

        var slab = GameObject.CreatePrimitive(PrimitiveType.Cube);
        slab.name = "PressCeilingSlab";
        slab.transform.SetParent(hall.transform);
        slab.transform.position = new Vector3(cx, 3.8f, cz);
        slab.transform.localScale = new Vector3(w - 0.4f, 0.45f, d - 0.4f);
        ApplyColor(slab, new Color(0.12f, 0.13f, 0.15f));

        PressValve valve1 = CreatePressValve(hall.transform, "PressValve_1", new Vector3(innerMinX + 2f, 0f, innerMaxZ - 2f), 0);
        PressValve valve2 = CreatePressValve(hall.transform, "PressValve_2", new Vector3(innerMinX + 2f, 0f, innerMinZ + 2f), 1);
        PressValve valve3 = CreatePressValve(hall.transform, "PressValve_3", new Vector3(cx, 0f, innerMaxZ - 2f), 2);

        // Кожух, закрывающий клин до стравливания всех вентилей.
        var housingGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        housingGo.name = "PressCoreHousing";
        housingGo.transform.SetParent(hall.transform);
        housingGo.transform.position = new Vector3(cx, 1.1f, cz);
        housingGo.transform.localScale = new Vector3(1.6f, 2.2f, 1.6f);
        ApplyColor(housingGo, new Color(0.3f, 0.32f, 0.36f));

        // Сам стопорный клин под плитой.
        var wedgeGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        wedgeGo.name = "PressCoreWedge";
        wedgeGo.transform.SetParent(hall.transform);
        wedgeGo.transform.position = new Vector3(cx, 0.55f, cz);
        wedgeGo.transform.localScale = new Vector3(1.0f, 1.1f, 1.0f);
        ApplyColor(wedgeGo, new Color(0.8f, 0.55f, 0.1f));
        var wedge = wedgeGo.AddComponent<PressCoreWedge>();
        wedge.housing = housingGo.transform;

        var trialRoot = new GameObject("PressTrialController");
        trialRoot.transform.SetParent(hall.transform);
        var trial = trialRoot.AddComponent<PressTrialController>();
        trial.ceilingSlab = slab.transform;
        trial.valves = new[] { valve1, valve2, valve3 };
        trial.coreWedge = wedge;
        trial.entryDoor = FindDoorInScene("Door_R3a_Press");
    }

    // ═════════════════════════════════════════════════════════════════
    // R3b: Зал «Трибунал» (Север-слева, размер 9x12 м, X: -9.5 .. -0.5, Z: 40.5 .. 52.5)
    // ═════════════════════════════════════════════════════════════════
    static void BuildR3b_Tribunal()
    {
        var hall = new GameObject("R3b_Tribunal_Hall");
        // Топология: восток — общая стена с R3d (X = 0, внутренняя грань X = -0.5),
        // юг — стена с R2 (Z = 40.5). Расширяемся только на запад (-X) и север (+Z).
        const float sharedWallInnerX = -0.5f;
        const float southWallInnerZ = 40.5f;
        // Западная граница выровнена с восточной границей R3a (X=-10.5),
        // чтобы не пересекаться с залом Пресса.
        const float westWallInnerX = -10.5f;
        float w = sharedWallInnerX - westWallInnerX;
        float d = 18.0f;
        float innerMaxX = sharedWallInnerX;
        float innerMinX = westWallInnerX;
        float innerMinZ = southWallInnerZ;
        float innerMaxZ = innerMinZ + d;
        float cx = (innerMinX + innerMaxX) / 2f;
        float cz = (innerMinZ + innerMaxZ) / 2f;
        float pad = 0.3f;

        CreateBox("Floor",   hall.transform, new Vector3(cx, -WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));
        CreateBox("Ceiling", hall.transform, new Vector3(cx, WallH+WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));

        // Западная стена R3b тянется непрерывно от северной стены R3a (Z=38.5)
        // до собственной северной стены, перекрывая угол с Прессом и R2 наглухо.
        float wallSouthZ = 38.5f;
        float wallNorthZ = cz + d / 2f + WallT / 2f;
        float wallLen = wallNorthZ - wallSouthZ;
        CreateBox("Wall_Left",  hall.transform,
            new Vector3(westWallInnerX - WallT/2f, WallH/2f, (wallSouthZ + wallNorthZ) / 2f),
            new Vector3(WallT, WallH, wallLen));
        // Общая монолитная стена с Лабиринтом (R3d) по X=0 — без щели в пустоту.
        CreateBox("Wall_Shared_R3b_R3d", hall.transform, new Vector3(0f, WallH/2f, cz), new Vector3(1.0f, WallH, d + pad + WallT * 2f));
        CreateBox("Wall_North", hall.transform, new Vector3(cx, WallH/2f, cz + d/2f + WallT/2f), new Vector3(w + pad, WallH, WallT));

        // Полоса входа вплотную за порогом (центр на 1.6 м внутрь от двери).
        CreateHallEntryTrigger(hall.transform,
            new Vector3(-5f, 1.6f, innerMinZ + 1.6f),
            new Vector3(3f, 3f, 2f),
            new Vector3(-5f, 0f, innerMinZ),
            Vector3.forward);

        // Освещение зала
        var l = new GameObject("Light_Tribunal").AddComponent<Light>();
        l.transform.SetParent(hall.transform);
        l.transform.position = new Vector3(cx, WallH - 0.4f, cz);
        l.type = LightType.Point;
        l.range = 22f;
        l.intensity = 2f;
        l.color = new Color(0.95f, 0.85f, 0.65f);

        // Западный и восточный боксы: капсула, мутное стекло, силуэт и пульс-индикатор.
        float objectZ = innerMaxZ - 4.0f;
        CreateTribunalBox(hall.transform, "Box_A", new Vector3(innerMinX + 1.5f, 0f, objectZ), "Объект А");
        CreateTribunalBox(hall.transform, "Box_B", new Vector3(innerMaxX - 1.5f, 0f, objectZ), "Объект Б");

        float terminalZ = objectZ - 1.8f;
        TribunalTerminal terminalA = CreateTribunalTerminal(hall.transform, "TribunalTerminal_A", new Vector3(innerMinX + 1.5f, 0.75f, terminalZ), 0);
        TribunalTerminal terminalB = CreateTribunalTerminal(hall.transform, "TribunalTerminal_B", new Vector3(innerMaxX - 1.5f, 0.75f, terminalZ), 1);

        // Южный щит — слева от входного портала.
        var breakerGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        breakerGo.name = "TribunalResetBreaker";
        breakerGo.transform.SetParent(hall.transform);
        breakerGo.transform.position = new Vector3(innerMinX + 3.0f, 1.0f, innerMinZ + 0.35f);
        breakerGo.transform.localScale = new Vector3(1.0f, 1.4f, 0.25f);
        ApplyColor(breakerGo, new Color(0.55f, 0.08f, 0.08f));
        breakerGo.AddComponent<TribunalResetBreaker>();

        // Северный пульт приговора.
        var verdictGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        verdictGo.name = "TribunalVerdictConsole";
        verdictGo.transform.SetParent(hall.transform);
        verdictGo.transform.position = new Vector3((innerMinX + innerMaxX) / 2f, 0.8f, innerMaxZ - 1.2f);
        verdictGo.transform.localScale = new Vector3(2.4f, 1.6f, 0.8f);
        ApplyColor(verdictGo, new Color(0.25f, 0.3f, 0.38f));
        verdictGo.AddComponent<TribunalVerdictConsole>();

        var trial = hall.AddComponent<TribunalTrialController>();
        trial.terminalA = terminalA;
        trial.terminalB = terminalB;
        trial.resetBreaker = breakerGo.GetComponent<TribunalResetBreaker>();
        trial.verdictConsole = verdictGo.GetComponent<TribunalVerdictConsole>();
        trial.hallLight = l;
        trial.entryDoor = FindDoorInScene("Door_R3b_Tribunal");
        trial.roomBounds = new Bounds(
            new Vector3((innerMinX + innerMaxX) / 2f, WallH / 2f, (innerMinZ + innerMaxZ) / 2f),
            new Vector3(w - 0.6f, WallH, d - 0.6f));

        // Центральный раструб пневмосброса резервного предохранителя.
        var chute = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        chute.name = "FuseDropChute";
        chute.transform.SetParent(hall.transform);
        chute.transform.position = new Vector3(cx, WallH - 0.35f, cz + 1.0f);
        chute.transform.localScale = new Vector3(0.65f, 0.35f, 0.65f);
        ApplyColor(chute, new Color(0.18f, 0.18f, 0.2f));
        trial.fuseDropChute = chute.transform;
    }

    // ═════════════════════════════════════════════════════════════════
    // R3c: Зал «Амфитеатр» (Восток, размер 12x12 м, X: 10 .. 22, Z: 28.5 .. 40.5)
    // ═════════════════════════════════════════════════════════════════
    static void BuildR3c_Amphitheater()
    {
        var hall = new GameObject("R3c_Amphitheater_Hall");
        float cx = 16f, cz = 34.5f, w = 12f, d = 12f;
        float pad = 0.3f;

        CreateBox("Floor",   hall.transform, new Vector3(cx, -WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));
        CreateBox("Ceiling", hall.transform, new Vector3(cx, WallH+WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));

        CreateBox("Wall_East",  hall.transform, new Vector3(cx + w/2f + WallT/2f, WallH/2f, cz), new Vector3(WallT, WallH, d + pad));
        CreateBox("Wall_North", hall.transform, new Vector3(cx, WallH/2f, cz + d/2f + WallT/2f), new Vector3(w + pad, WallH, WallT));
        CreateBox("Wall_South", hall.transform, new Vector3(cx, WallH/2f, cz - d/2f - WallT/2f), new Vector3(w + pad, WallH, WallT));

        // Западная стена стыкуется с R2 (X = 10.0)
        float halfD = d / 2f;
        CreateBox("Wall_West_S", hall.transform, new Vector3(10f + WallT/2f, WallH/2f, cz - (halfD + DoorW/2f)/2f), new Vector3(WallT, WallH, halfD - DoorW/2f));
        CreateBox("Wall_West_N", hall.transform, new Vector3(10f + WallT/2f, WallH/2f, cz + (halfD + DoorW/2f)/2f), new Vector3(WallT, WallH, halfD - DoorW/2f));

        // Триггер остановки зачистки на входе
        CreateHallEntryTrigger(hall.transform,
            new Vector3(11.6f, 1.6f, cz),
            new Vector3(2f, 3f, 4f),
            new Vector3(10f, 0f, cz),
            Vector3.right);

        // Освещение зала
        var l = new GameObject("Light_Amphi").AddComponent<Light>();
        l.transform.SetParent(hall.transform);
        l.transform.position = new Vector3(cx, WallH - 0.4f, cz);
        l.type = LightType.Point;
        l.range = 16f;
        l.intensity = 2.2f;
        l.color = new Color(0.7f, 0.7f, 1f);

        // Терминал калибровки доверия (+Charisma)
        var termRoot = new GameObject("AmphiTerminal_Trial");
        termRoot.transform.SetParent(hall.transform);
        termRoot.transform.position = new Vector3(cx, 0f, cz);

        var desk = GameObject.CreatePrimitive(PrimitiveType.Cube);
        desk.name = "Console";
        desk.transform.SetParent(termRoot.transform);
        desk.transform.localPosition = new Vector3(0f, 0.55f, 0f);
        desk.transform.localScale    = new Vector3(1.2f, 1.1f, 0.7f);
        ApplyColor(desk, new Color(0.3f, 0.35f, 0.45f));

        var screen = GameObject.CreatePrimitive(PrimitiveType.Cube);
        screen.name = "Screen";
        screen.transform.SetParent(termRoot.transform);
        screen.transform.localPosition = new Vector3(0f, 1.35f, 0.1f);
        screen.transform.localScale    = new Vector3(0.9f, 0.6f, 0.1f);
        ApplyColor(screen, new Color(0.2f, 0.7f, 0.9f));

        var trial = termRoot.AddComponent<TrialInteractable>();
        trial.statReward        = Stat.Charisma;
        trial.targetDescription = "Терминал связи Амфитеатра";
        trial.prompt            = "Откалибровать частоту доверия (+Харизма)";
        trial.successMessage    = "Амфитеатр: сигнал синхронизирован, голос напарника подтверждён. (+Харизма)";
    }

    // ═════════════════════════════════════════════════════════════════
    // R3d: Зал «Лабиринт» (Север-справа, размер 9x12 м, X: 0.5 .. 9.5, Z: 40.5 .. 52.5)
    // ═════════════════════════════════════════════════════════════════
    static void BuildR3d_Labyrinth()
    {
        var hall = new GameObject("R3d_Labyrinth_Hall");
        float cx = 5.0f, cz = 49.5f, w = 13.5f, d = 18.0f;
        float pad = 0.3f;

        CreateBox("Floor",   hall.transform, new Vector3(cx, -WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));
        CreateBox("Ceiling", hall.transform, new Vector3(cx, WallH+WallT/2f, cz), new Vector3(w + pad, WallT, d + pad));

        // Левая (западная) стена — общая с Трибуналом (R3b), строится в BuildR3b_Tribunal по X=0.
        CreateBox("Wall_Right", hall.transform, new Vector3(cx + w/2f + WallT/2f, WallH/2f, cz), new Vector3(WallT, WallH, d + pad));
        CreateBox("Wall_North", hall.transform, new Vector3(cx, WallH/2f, cz + d/2f + WallT/2f), new Vector3(w + pad, WallH, WallT));

        // Триггер остановки зачистки на входе
        CreateHallEntryTrigger(hall.transform,
            new Vector3(5f, 1.6f, 42.1f),
            new Vector3(3f, 3f, 2f),
            new Vector3(5f, 0f, 40.5f),
            Vector3.forward);

        // Освещение зала
        var l = new GameObject("Light_Lab").AddComponent<Light>();
        l.transform.SetParent(hall.transform);
        l.transform.position = new Vector3(cx, WallH - 0.4f, cz);
        l.type = LightType.Point;
        l.range = 16f;
        l.intensity = 2.2f;
        l.color = new Color(0.4f, 0.95f, 0.7f);

        // Объект 1: Пройти на рефлексах (+Speed)
        var opt1 = GameObject.CreatePrimitive(PrimitiveType.Cube);
        opt1.name = "Option_Speed_Plate";
        opt1.transform.SetParent(hall.transform);
        opt1.transform.position   = new Vector3(cx - 2.0f, 0.6f, cz);
        opt1.transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
        ApplyColor(opt1, new Color(0.9f, 0.75f, 0.2f));

        var trial1 = opt1.AddComponent<TrialInteractable>();
        trial1.statReward        = Stat.Speed;
        trial1.targetDescription = "Подвижная плита Лабиринта";
        trial1.prompt            = "Пройти на рефлексах (+Скорость)";
        trial1.successMessage    = "Лабиринт: мгновенная реакция позволила проскочить смещение плит! (+Скорость)";

        // Объект 2: Проанализировать плиты (+Intellect)
        var opt2 = GameObject.CreatePrimitive(PrimitiveType.Cube);
        opt2.name = "Option_Intellect_Console";
        opt2.transform.SetParent(hall.transform);
        opt2.transform.position   = new Vector3(cx + 2.0f, 0.6f, cz);
        opt2.transform.localScale = new Vector3(1.2f, 1.2f, 1.2f);
        ApplyColor(opt2, new Color(0.2f, 0.5f, 0.9f));

        var trial2 = opt2.AddComponent<TrialInteractable>();
        trial2.statReward        = Stat.Intellect;
        trial2.targetDescription = "Сенсорная панель Лабиринта";
        trial2.prompt            = "Проанализировать алгоритм плит (+Интеллект)";
        trial2.successMessage    = "Лабиринт: последовательность сдвига вычислена досрочно. (+Интеллект)";
    }

    // ═════════════════════════════════════════════════════════════════
    // Вспомогательные методы
    // ═════════════════════════════════════════════════════════════════

    static void BuildWallWithDoor(string prefix, float doorWorldX, float wallWorldZ, float wallW, Transform parent)
    {
        float halfW = wallW / 2f;
        float halfDoor = DoorW / 2f;

        float leftW = (doorWorldX - halfDoor) - (-halfW);
        if (leftW > 0.01f)
            CreateBox(prefix + "_L", parent, new Vector3(-halfW + leftW/2f, WallH/2f, wallWorldZ), new Vector3(leftW, WallH, WallT));

        float rightW = halfW - (doorWorldX + halfDoor);
        if (rightW > 0.01f)
            CreateBox(prefix + "_R", parent, new Vector3(halfW - rightW/2f, WallH/2f, wallWorldZ), new Vector3(rightW, WallH, WallT));

        float lintelH = WallH - DoorH;
        if (lintelH > 0.01f)
            CreateBox(prefix + "_Lintel", parent, new Vector3(doorWorldX, DoorH + lintelH/2f, wallWorldZ), new Vector3(DoorW, lintelH, WallT));
    }

    static Door CreateDoor(string name, Vector3 pos, Quaternion rot, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position   = pos;
        go.transform.rotation   = rot;
        go.transform.localScale = new Vector3(DoorW, DoorH, WallT * 1.2f);
        ApplyColor(go, new Color(0.55f, 0.55f, 0.6f));
        var door = go.AddComponent<Door>();
        door.openOffset = new Vector3(0f, DoorH, 0f);
        return door;
    }

    static Renderer CreateIndicator(string name, Vector3 pos, Transform parent)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position   = pos;
        go.transform.localScale = new Vector3(0.5f, 0.2f, 0.2f);

        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color = new Color(0.5f, 0.08f, 0.08f);
        go.GetComponent<Renderer>().sharedMaterial = mat;
        return go.GetComponent<Renderer>();
    }

    static void CreateSign(string text, Vector3 pos, Quaternion rot, Transform parent)
    {
        var go = new GameObject("Sign_" + text);
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.rotation = rot;
        var tm = go.AddComponent<TextMesh>();
        tm.text = text;
        tm.fontSize = 28;
        tm.characterSize = 0.07f;
        tm.anchor = TextAnchor.MiddleCenter;
        tm.alignment = TextAlignment.Center;
        tm.color = new Color(0.9f, 0.9f, 0.95f);
    }

    static void CreateHallEntryTrigger(Transform parent, Vector3 pos, Vector3 size,
                                       Vector3 doorPosition, Vector3 inwardDirection)
    {
        var trigGo = new GameObject("EntryTrigger");
        trigGo.transform.SetParent(parent);
        trigGo.transform.position = pos;
        var box = trigGo.AddComponent<BoxCollider>();
        box.size = size;
        box.isTrigger = true;
        var trigger = trigGo.AddComponent<HallEntryTrigger>();
        trigger.doorPosition = doorPosition;
        trigger.inwardDirection = inwardDirection;
    }

    static void CreateTribunalBox(Transform parent, string name, Vector3 pos, string label)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = pos;

        var baseGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        baseGo.name = label + "_Base";
        baseGo.transform.SetParent(root.transform);
        baseGo.transform.localPosition = new Vector3(0f, 0.65f, 0f);
        baseGo.transform.localScale = new Vector3(2.2f, 1.3f, 2.0f);
        ApplyColor(baseGo, new Color(0.25f, 0.28f, 0.33f));

        var glass = GameObject.CreatePrimitive(PrimitiveType.Cube);
        glass.name = label + "_MurkyGlass";
        glass.transform.SetParent(root.transform);
        glass.transform.localPosition = new Vector3(0f, 1.8f, -0.65f);
        glass.transform.localScale = new Vector3(1.9f, 2.0f, 0.12f);
        ApplyColor(glass, new Color(0.25f, 0.45f, 0.55f));

        var silhouette = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        silhouette.name = label + "_Silhouette";
        silhouette.transform.SetParent(root.transform);
        silhouette.transform.localPosition = new Vector3(0f, 1.75f, -0.48f);
        silhouette.transform.localScale = new Vector3(0.55f, 0.85f, 0.4f);
        ApplyColor(silhouette, new Color(0.08f, 0.12f, 0.15f));

        var pulse = GameObject.CreatePrimitive(PrimitiveType.Cube);
        pulse.name = label + "_PulseIndicator";
        pulse.transform.SetParent(root.transform);
        pulse.transform.localPosition = new Vector3(0.75f, 2.6f, -0.75f);
        pulse.transform.localScale = new Vector3(0.18f, 0.18f, 0.08f);
        ApplyColor(pulse, new Color(0.1f, 1f, 0.25f));
    }

    static TribunalTerminal CreateTribunalTerminal(Transform parent, string name, Vector3 pos, int index)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position = pos;
        go.transform.localScale = new Vector3(1.0f, 1.5f, 0.65f);
        ApplyColor(go, new Color(0.12f, 0.3f, 0.38f));
        var terminal = go.AddComponent<TribunalTerminal>();
        terminal.terminalIndex = index;
        terminal.prompt = "Локальный терминал досье";
        return terminal;
    }

    static Door FindDoorInScene(string name)
    {
        GameObject doorObject = GameObject.Find(name);
        return doorObject == null ? null : doorObject.GetComponent<Door>();
    }

    static PressValve CreatePressValve(Transform parent, string name, Vector3 pos, int index)
    {
        var root = new GameObject(name);
        root.transform.SetParent(parent);
        root.transform.position = pos;

        var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        stand.name = "Stand";
        stand.transform.SetParent(root.transform);
        stand.transform.localPosition = new Vector3(0f, 0.6f, 0f);
        stand.transform.localScale = new Vector3(0.55f, 0.6f, 0.55f);
        ApplyColor(stand, new Color(0.35f, 0.35f, 0.4f));

        var wheel = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        wheel.name = "ValveWheel";
        wheel.transform.SetParent(root.transform);
        wheel.transform.localPosition = new Vector3(0f, 1.25f, 0f);
        wheel.transform.localScale = new Vector3(0.9f, 0.08f, 0.9f);
        ApplyColor(wheel, new Color(0.8f, 0.2f, 0.15f));

        var indicatorGo = GameObject.CreatePrimitive(PrimitiveType.Cube);
        indicatorGo.name = "PressureIndicator";
        indicatorGo.transform.SetParent(root.transform);
        indicatorGo.transform.localPosition = new Vector3(0f, 1.85f, 0f);
        indicatorGo.transform.localScale = new Vector3(0.35f, 0.22f, 0.12f);
        ApplyColor(indicatorGo, new Color(0.15f, 0.9f, 0.25f));

        var valve = root.AddComponent<PressValve>();
        valve.index = index;
        valve.indicator = indicatorGo.GetComponent<Renderer>();
        return valve;
    }

    static void CreateBox(string name, Transform parent, Vector3 pos, Vector3 size)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent);
        go.transform.position   = pos;
        go.transform.localScale = size;
    }

    static void ApplyColor(GameObject go, Color color)
    {
        var rend = go.GetComponent<Renderer>();
        if (rend == null) return;
        var mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.color = color;
        rend.sharedMaterial = mat;
    }

    static GameObject CreatePlayer(Vector3 position)
    {
        var player = new GameObject("Player");
        player.transform.position = position;

        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.8f;
        cc.radius = 0.35f;
        cc.center = Vector3.zero;

        var fpc = player.AddComponent<FirstPersonController>();

        var pivot = new GameObject("CameraPivot");
        pivot.transform.SetParent(player.transform);
        pivot.transform.localPosition = new Vector3(0f, 0.75f, 0f);

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(pivot.transform);
        camGo.transform.localPosition = Vector3.zero;
        camGo.transform.localRotation = Quaternion.identity;
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView   = 75f;
        cam.nearClipPlane = 0.08f;
        camGo.AddComponent<AudioListener>();
        camGo.AddComponent<Interactor>();

        fpc.cameraPivot = pivot.transform;
        return player;
    }
}
#endif
