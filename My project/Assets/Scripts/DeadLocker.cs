using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Шкафчик вещей мертвецов (ниша R4).
/// Сохраняет постоянный список вещей и временные записи вещей осуждённых NPC.
/// Осмотр полностью БЕСПЛАТЕН и не тратит очки свободного времени.
/// </summary>
public class DeadLocker : Interactable
{
    [Header("Предметы по §5 техядра")]
    public string[] items = new string[]
    {
        "Обручальное кольцо со стёртой гравировкой",
        "Потрёпанный шарф ручной вязки",
        "Бирка с номером и датой поступления",
        "Самодельные чётки из гаек",
        "Детский рисунок, сложенный вчетверо",
        "Початая фляга с самогоном"
    };

    [Header("Текущий прогресс осмотра")]
    public int currentIndex = 0;
    readonly List<string> _verdictItems = new List<string>();
    CycleManager _subscribedCycleManager;

    void OnEnable()
    {
        SubscribeToCycleManager();
    }

    void Start() => SubscribeToCycleManager();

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
        _subscribedCycleManager.RunEnded += OnRunEnded;
        _subscribedCycleManager.CycleStarted += OnCycleStarted;
        _subscribedCycleManager.NpcStatusChanged += OnNpcStatusChanged;
    }

    void UnsubscribeFromCycleManager()
    {
        if (_subscribedCycleManager == null)
            return;
        _subscribedCycleManager.RunEnded -= OnRunEnded;
        _subscribedCycleManager.CycleStarted -= OnCycleStarted;
        _subscribedCycleManager.NpcStatusChanged -= OnNpcStatusChanged;
        _subscribedCycleManager = null;
    }

    void OnNpcStatusChanged(NpcId id, NpcStatus status)
    {
        if (status != NpcStatus.Condemned)
            return;
        string item = ItemForNpc(id);
        if (!string.IsNullOrEmpty(item) && !_verdictItems.Contains(item))
        {
            _verdictItems.Add(item);
            currentIndex = 0;
        }
    }

    string ItemForNpc(NpcId id)
    {
        // Только существующие предметы; Илье соответствует заданный угольный рисунок.
        int index;
        switch (id)
        {
            case NpcId.Ilya: index = 4; break;
            case NpcId.Savely: index = 5; break;
            case NpcId.Ruslan: index = 1; break;
            case NpcId.Max: index = 3; break;
            case NpcId.Artem: index = 0; break;
            default: return null;
        }
        return items != null && index < items.Length ? items[index] : null;
    }

    void OnRunEnded()
    {
        currentIndex = 0;
        _verdictItems.Clear();
    }

    void OnCycleStarted(int cycle)
    {
        // Вещи приговорённых показываются раньше постоянного антуража.
        currentIndex = 0;
    }

    string GetItemAt(int index)
    {
        if (index < _verdictItems.Count)
            return _verdictItems[index];
        return items[index - _verdictItems.Count];
    }

    int TotalItemCount => (items != null ? items.Length : 0) + _verdictItems.Count;

    public override string GetPrompt()
    {
        if (currentIndex < TotalItemCount)
            return "Обыскать шкафчик мертвецов";
        return "Осмотреть пустой шкафчик мертвецов";
    }

    public override void Interact(GameObject who)
    {
        if (!CanInteract()) return;

        if (currentIndex < TotalItemCount)
        {
            string item = GetItemAt(currentIndex);
            currentIndex++;

            string msg = "[Шкафчик мертвецов " + currentIndex + "/" + TotalItemCount + "]: " + item;
            Debug.Log(msg);

            if (CycleManager.Instance != null)
                CycleManager.Instance.ShowScreenMessage(msg, 6f);
        }
        else
        {
            string msg = "[Шкафчик мертвецов]: Все оставшиеся вещи предыдущих подопытных уже осмотрены.";
            Debug.Log(msg);

            if (CycleManager.Instance != null)
                CycleManager.Instance.ShowScreenMessage(msg, 5f);
        }
    }
}
