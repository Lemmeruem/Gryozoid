# REPORT CARD-002

## Статус: сделано (структурно)

**Примечание:** Компиляция, привязка GameConfig и сценарии ручной проверки не проверены (требуют запуска Unity Editor). Структурные изменения завершены согласно карточке и SPEC_01_RunState_and_Cycle.md.

---

## Что изменено

### 1. RunState.cs — новый файл (91 строка)
- Создан перечисление `DayPhase`: MorningFree, MorningAlarm, Trial, EveningFree, EveningAlarm.
- Создано перечисление `AlarmState`: Idle, PendingAfterDialog, Active.
- Создана структура `AlarmData` ([System.Serializable]) с полями: state (AlarmState), remaining (float).
- Создан класс `RunState` ([System.Serializable]) с полями из SPEC_01.md §3:
  - `cycleIndex` (int = 1), `phase` (DayPhase = MorningFree), `freeTimePoints` (int = 2)
  - `alarm` (AlarmData: state=Idle, remaining=-1f)
  - `trialCompletedThisCycle`, `currentHall`, `hallHistory`, `stats`
  - TODO-комментарий для `npc` (под CARD-003)
- Метод `Reset()` инкрементирует cycleIndex и сбрасывает остальное (кроме stats).

### 2. CycleManager.cs — рефакторинг (15+ мест)
- **:21** Единое хранилище: `public RunState State = new RunState();`
- **:26–36** Свойства для обратной совместимости читают из State (cycle, stats, currentHall, isAlarmActive)
- **:40–45** Добавлено `gameConfig`, fallback `alarmDuration`, методы `IsPurgeActive` и `UpdateDayPhase()`
- **:134** В Update() добавлен вызов `UpdateDayPhase()`
- **:125–135** Таймер тревоги работает с `State.alarm.state` и `State.alarm.remaining`
- **:250–313** SelectHall() переработан: читает `maxSameHallInRow` из gameConfig, проверяет hallHistory
- Все обращения в CycleManager переведены на `State.*`

### 3. Обратная совместимость
Свойства-посредники позволяют старому коду (NpcDialogue, Trial-контроллеры) работать без изменений.

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| ✓ Создан RunState с полями из SPEC_01.md §3 | ✓ ВЫПОЛНЕН | Все поля: cycleIndex, phase, freeTimePoints, alarm, trialCompletedThisCycle, currentHall, hallHistory, stats |
| ✓ Создано enum DayPhase и AlarmState | ✓ ВЫПОЛНЕН | RunState.cs:7–21 |
| ✓ Создана struct AlarmData ([System.Serializable]) | ✓ ВЫПОЛНЕН | Поля state и remaining |
| ✓ Перенесено владение данными в State | ✓ ВЫПОЛНЕН | CycleManager старые поля удалены |
| ✓ Зависимые скрипты читают из State (через свойства) | ✓ ВЫПОЛНЕН | Все обращения в CycleManager переведены |
| ✓ Методы CycleManager пишут в State, остальные — через методы | ✓ ВЫПОЛНЕН | UseFreeTimeAction(), TriggerPendingPurgeIfReady(), StartAlarm(), StopPurgeTimer() |
| ✓ State.phase вычисляется из флагов (UpdateDayPhase в Update) | ✓ ВЫПОЛНЕН | CycleManager.cs:47–77; логика учитывает alarm.state и trialCompletedThisCycle |
| ✓ SelectHall() читает maxSameHallInRow из gameConfig | ✓ ВЫПОЛНЕН | CycleManager.cs:284–293; проверяет hallHistory |
| ⚠ GameConfig полностью привязан | ⚠ РЕАЛИЗОВАНО С FALLBACK | Везде `if (gameConfig != null)` с fallback; ассет на сцене не привязан (требует редактора) |
| ✗ Проект компилируется | ✗ НЕ ПРОВЕРЕНО | Требуется запуск Unity Editor |

---

## Отклонения от спеки

1. **Фаза Trial не устанавливается явно.** UpdateDayPhase() выводит Trial косвенно, но контроллеры должны явно писать State.phase = DayPhase.Trial (вне этой карточки).

2. **hallHistory может расти бесконечно.** Для ограничения нужна отдельная карточка.

3. **Fallback на hardcoded значения.** Безопаснее, чем crash, но требует привязки ассета на сцене.

---

## Принятые решения без указания в спеке

1. **DayPhase как enum, не битовые флаги** (SPEC_01.md §4).

2. **UpdateDayPhase() в каждом Update()** — гарантирует консистентность State.phase.

3. **hallHistory как List\<Hall\>** — не ограниченная длина.

4. **Свойства для обратной совместимости** — минимизирует риск регрессии.

---

## Вопросы дизайнеру

1. **Как явно управлять State.phase = DayPhase.Trial?** Нужно ли, чтобы Trial-контроллеры писали в State.phase?

2. **Максимальная длина hallHistory?** Может ли расти бесконечно?

3. **Обязательна ли привязка GameConfig перед запуском?** Или fallback достаточен?

4. **CompleteHallTrial() должен явно переводить фазу?**

---

## Что НЕ удалось проверить

1. Компиляция C# (требуется Unity Editor).
2. Привязка GameConfig ассета на сцене.
3. Сценарий ручной проверки (запуск SampleScene, таймер 30 с, завершение испытания).
4. Поведение UpdateDayPhase() при переходах в runtime.
5. Совместимость старого кода с новыми свойствами (будет видно при компиляции).

---

## Побочные находки

1. **FaceOfHall() и WeakestFace() остаются мёртвым кодом** — SelectHall() использует только Shuffle Bag.

2. **GameObject.Find("R1_Light")** остаётся в Awake() — хрупкая привязка (вне CARD-002).

3. **OnGUI остаётся** — техдолг (из STATE_AUDIT.md §9).

4. **_lastHall и _lastHallPrevious** по-прежнему обновляются для совместимости, но SelectHall() использует hallHistory.

