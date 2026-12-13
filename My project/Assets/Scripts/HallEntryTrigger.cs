using UnityEngine;

/// <summary>
/// Размещается на триггере у входа в залы испытаний R3a..R3d.
/// При входе игрока останавливает 30-секундный таймер зачистки коридора.
/// </summary>
[RequireComponent(typeof(Collider))]
public class HallEntryTrigger : MonoBehaviour
{
    [Tooltip("Точка в дверном проёме (мировая координата).")]
    public Vector3 doorPosition;

    [Tooltip("Нормализованное направление внутрь зала от двери.")]
    public Vector3 inwardDirection = Vector3.forward;

    [Tooltip("Минимальное смещение игрока внутрь зала от порога, чтобы дверь захлопнулась.")]
    public float minPenetration = 0.85f;

    void Awake()
    {
        var col = GetComponent<Collider>();
        if (col != null)
            col.isTrigger = true;
    }

    bool _playerInside;
    bool _thresholdHandled;

    void OnEnable()
    {
        if (CycleManager.Instance != null)
        {
            CycleManager.Instance.CycleStarted += OnCycleOrRunReset;
            CycleManager.Instance.RunEnded     += OnCycleOrRunReset;
        }
    }

    void OnDisable()
    {
        if (CycleManager.Instance != null)
        {
            CycleManager.Instance.CycleStarted -= OnCycleOrRunReset;
            CycleManager.Instance.RunEnded     -= OnCycleOrRunReset;
        }
    }

    // Телепортация в R0 не всегда генерирует OnTriggerExit → сбрасываем флаги
    // при смене цикла/забега, иначе на 2-м цикле вход в зал не сработает (CARD-009).
    void OnCycleOrRunReset() => OnCycleOrRunReset(0);
    void OnCycleOrRunReset(int cycle)
    {
        _playerInside = false;
        _thresholdHandled = false;
    }

    void Update()
    {
        // Повторная проверка порога: OnTriggerEnter срабатывает на границе объёма один раз,
        // и если в тот момент игрок ещё не прошёл minPenetration внутрь (дверной проём),
        // дверь не закроется до повторного события — отсюда баг «дверь закрывается
        // только при повторном приближении». Пока игрок внутри объёма и порог не обработан,
        // проверяем положение каждый кадр.
        if (_playerInside && !_thresholdHandled)
            TryHandleEntry();
    }

    void OnTriggerEnter(Collider other)
    {
        if (IsPlayer(other))
        {
            _playerInside = true;
            _thresholdHandled = false;
            TryHandleEntry();
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (IsPlayer(other))
        {
            _playerInside = false;
            _thresholdHandled = false;

            // CARD-010: игрок вышел из пройденного зала в коридор R2 — запираем дверь за спиной.
            TryHandleCompletedExit();
        }
    }

    /// <summary>
    /// Если испытание сегодня пройдено и игрок покинул зал именно со стороны коридора R2
    /// (за дверью, а не вглубь зала) — уведомляем CycleManager для запирания двери.
    /// Направление выхода проверяется по нормали двери, инверсно порогу входа.
    /// </summary>
    void TryHandleCompletedExit()
    {
        if (CycleManager.Instance == null)
            return;

        if (!CycleManager.Instance.trialCompletedThisCycle)
            return;

        // Этот триггер должен принадлежать текущему (пройденному) залу.
        if (!CycleManager.Instance.IsHallDoorAt(doorPosition, CycleManager.Instance.currentHall))
            return;

        // Сторона выхода: за дверью (коридор R2), т.е. игрок не ушёл вглубь зала.
        Transform player = CycleManager.Instance.playerTransform;
        if (player == null)
            return;

        Vector3 offset = player.position - doorPosition;
        if (Vector3.Dot(offset, inwardDirection) >= 0f)
            return; // игрок со стороны зала — не запираем (защита от запирания внутри)

        CycleManager.Instance.NotifyCompletedHallExited();
    }

    static bool IsPlayer(Collider other)
    {
        return other.GetComponent<CharacterController>() != null
            || other.CompareTag("Player")
            || other.name == "Player";
    }

    /// <summary>Обрабатывает вход в зал один раз, когда игрок реально пересёк порог.</summary>
    void TryHandleEntry()
    {
        Transform player = CycleManager.Instance != null ? CycleManager.Instance.playerTransform : null;
        if (player == null)
            return;

        if (!HasCrossedThreshold(player.position))
            return;

        _thresholdHandled = true;

        TribunalTrialController tribunal = GetComponentInParent<TribunalTrialController>();
        if (tribunal != null)
            tribunal.BeginTrial();

        PressTrialController press = GetComponentInParent<PressTrialController>();
        if (press != null)
            press.BeginTrial();

        // Ожидающая зачистка не является активной тревогой: она запускается
        // только из NpcDialogue после закрытия последнего диалога.
        if (CycleManager.Instance != null && CycleManager.Instance.IsPurgeActive)
        {
            // CARD-009: вечером после пройденного испытания вход в зал НЕ должен гасить тревогу,
            // даже если дверь почему-то открыта (в т.ч. залы-заглушки R3c/R3d).
            if (CycleManager.Instance.trialCompletedThisCycle)
            {
                Debug.Log("HallEntryTrigger: испытание сегодня уже пройдено — тревога не останавливается.");
                return;
            }

            Debug.Log("HallEntryTrigger: игрок укрылся в зале испытаний. Таймер зачистки остановлен.");
            CycleManager.Instance.StopPurgeTimer();
        }
    }

    bool HasCrossedThreshold(Vector3 playerPosition)
    {
        Vector3 offset = playerPosition - doorPosition;
        return Vector3.Dot(offset, inwardDirection) >= minPenetration;
    }
}
