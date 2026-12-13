using UnityEngine;

/// <summary>
/// Хранит ссылки на четыре двери шлюза R2 и цветные индикаторы над ними.
/// Подписывается на CycleManager.HallSelected и:
///   • отпирает дверь выбранного зала, запирает и закрывает остальные;
///   • окрашивает индикаторы: зелёный — открытая, тускло-красный — запертые.
/// </summary>
public class HallDoorsController : MonoBehaviour
{
    [Header("Двери R2 (назначить через PrologueSceneBuilder)")]
    public Door doorPress;        // R3a
    public Door doorTribunal;     // R3b
    public Door doorAmphitheater; // R3c
    public Door doorLabyrinth;    // R3d

    [Header("Индикаторы над дверями (Renderer цветного куба)")]
    public Renderer indicatorPress;
    public Renderer indicatorTribunal;
    public Renderer indicatorAmphitheater;
    public Renderer indicatorLabyrinth;

    void Awake()
    {
        // CARD-010: подписи «(занято)» выставляются до Start контроллеров испытаний,
        // чтобы их _originalLockedPrompt захватил уже правильный текст.
        ApplyHallDoorPrompts();
    }

    void Start()
    {
        if (CycleManager.Instance == null)
        {
            Debug.LogError("HallDoorsController: CycleManager не найден на сцене!");
            return;
        }

        CycleManager.Instance.HallSelected += OnHallSelected;
        CycleManager.Instance.RunEnded     += OnRunEnded;
        CycleManager.Instance.CompletedHallExited += OnCompletedHallExited;
        CycleManager.Instance.RegisterHallDoors(this);

        ApplyHallDoorPrompts();

        // Применяем текущее состояние сразу
        OnHallSelected(CycleManager.Instance.currentHall);
    }

    void OnDestroy()
    {
        if (CycleManager.Instance != null)
        {
            CycleManager.Instance.HallSelected -= OnHallSelected;
            CycleManager.Instance.RunEnded     -= OnRunEnded;
            CycleManager.Instance.CompletedHallExited -= OnCompletedHallExited;
        }
    }

    /// <summary>CARD-010: принудительно выставляем подпись «(занято)» всем 4 дверям R2 в рантайме,
    /// чтобы сохранённая сцена (со старым «(заперто)» или дефолтом «Заперто») не требовала пересборки.
    /// Двери вне R2 (Door_R0toR1, Door_R1toR2) не затрагиваются — у них нет ссылок в этом компоненте.</summary>
    public void ApplyHallDoorPrompts()
    {
        ApplyPrompt(doorPress,        Hall.Press);
        ApplyPrompt(doorTribunal,     Hall.Tribunal);
        ApplyPrompt(doorAmphitheater, Hall.Amphitheater);
        ApplyPrompt(doorLabyrinth,    Hall.Labyrinth);
    }

    void ApplyPrompt(Door door, Hall hall)
    {
        if (door == null)
            return;

        door.lockedPrompt = HallTitle(hall) + " (занято)";
        door.prompt = HallTitle(hall);
    }

    static string HallTitle(Hall hall)
    {
        switch (hall)
        {
            case Hall.Press:        return "Пресс";
            case Hall.Tribunal:     return "Трибунал";
            case Hall.Amphitheater: return "Амфитеатр";
            case Hall.Labyrinth:    return "Лабиринт";
            default:                return "Зал";
        }
    }

    /// <summary>Игрок вышел из пройденного зала в коридор R2 — запираем его дверь (CARD-010).</summary>
    void OnCompletedHallExited(Hall hall)
    {
        LockHall(hall);
    }

    /// <summary>При смерти подопытного запираем и закрываем все двери залов (сброс в начальное состояние).</summary>
    void OnRunEnded()
    {
        LockAllHallDoors();
    }

    /// <summary>Зал текущего испытания: запереть и закрыть дверь, погасить индикатор (CARD-009).</summary>
    public void LockHall(Hall hall)
    {
        SetDoor(GetDoorFor(hall), false);
        SetIndicator(GetIndicatorFor(hall), false);
        Debug.Log("HallDoorsController: дверь зала " + hall + " заперта после испытания.");
    }

    /// <summary>Дверь указанного зала (или null).</summary>
    public Door GetDoorFor(Hall hall)
    {
        switch (hall)
        {
            case Hall.Press:        return doorPress;
            case Hall.Tribunal:     return doorTribunal;
            case Hall.Amphitheater: return doorAmphitheater;
            case Hall.Labyrinth:    return doorLabyrinth;
            default:                return null;
        }
    }

    /// <summary>Индикатор указанного зала (или null).</summary>
    public Renderer GetIndicatorFor(Hall hall)
    {
        switch (hall)
        {
            case Hall.Press:        return indicatorPress;
            case Hall.Tribunal:     return indicatorTribunal;
            case Hall.Amphitheater: return indicatorAmphitheater;
            case Hall.Labyrinth:    return indicatorLabyrinth;
            default:                return null;
        }
    }

    void LockAllHallDoors()
    {
        SetDoor(doorPress, false);
        SetDoor(doorTribunal, false);
        SetDoor(doorAmphitheater, false);
        SetDoor(doorLabyrinth, false);

        SetIndicator(indicatorPress, false);
        SetIndicator(indicatorTribunal, false);
        SetIndicator(indicatorAmphitheater, false);
        SetIndicator(indicatorLabyrinth, false);
    }

    /// <summary>Получили выбранный зал — обновляем двери и индикаторы.</summary>
    void OnHallSelected(Hall hall)
    {
        SetDoor(doorPress,        hall == Hall.Press);
        SetDoor(doorTribunal,     hall == Hall.Tribunal);
        SetDoor(doorAmphitheater, hall == Hall.Amphitheater);
        SetDoor(doorLabyrinth,    hall == Hall.Labyrinth);

        SetIndicator(indicatorPress,        hall == Hall.Press);
        SetIndicator(indicatorTribunal,     hall == Hall.Tribunal);
        SetIndicator(indicatorAmphitheater, hall == Hall.Amphitheater);
        SetIndicator(indicatorLabyrinth,    hall == Hall.Labyrinth);

        Debug.Log("HallDoorsController: открыта дверь зала " + hall);
    }

    // Отпирает или запирает дверь; если запирается — закрывает её
    static void SetDoor(Door door, bool unlocked)
    {
        if (door == null) return;
        door.SetLocked(!unlocked);
        if (!unlocked)
            door.Close(true);
    }

    // Окрашивает индикатор: зелёный если зал открыт, тускло-красный если заперт.
    static void SetIndicator(Renderer rend, bool isOpen)
    {
        if (rend == null || rend.sharedMaterial == null) return;
        rend.sharedMaterial.color = isOpen
            ? new Color(0.1f, 0.85f, 0.15f)   // ярко-зелёный
            : new Color(0.5f, 0.08f, 0.08f);   // тускло-красный
    }
}
