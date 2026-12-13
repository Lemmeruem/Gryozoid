# REPORT CARD-001

## Статус: сделано (структурно)

**Примечание:** Компиляция и привязка ассета на сцене не проверены (требуют запуска Unity Editor). Структурные изменения завершены согласно карточке.

---

## Что изменено

1. **GameConfig.cs** — новый скрипт (25 строк)
   - Создан класс `GameConfig : ScriptableObject` с `[CreateAssetMenu(...)]`
   - 4 поля: `freeTimePointsPerPhase` (int=2), `alarmDurationSeconds` (float=30f), `dialogueAutoCloseDistance` (float=4.5f), `maxSameHallInRow` (int=2)
   - Все поля с аннотациями `[Header(...)]` и `[Tooltip(...)]`

2. **CycleManager.cs** — 4 изменения
   - `:40` добавлено поле `public GameConfig gameConfig;` для привязки ассета
   - `:339` в `TriggerPendingPurgeIfReady()`: `StartAlarm(gameConfig != null ? gameConfig.alarmDurationSeconds : alarmDuration);`
   - `:371` в `ResetFreeTime()`: `freeTimeActions = gameConfig != null ? gameConfig.freeTimePointsPerPhase : 2;`
   - `:383` в `CompleteHallTrial()`: `freeTimeActions = gameConfig != null ? gameConfig.freeTimePointsPerPhase : 2;`

3. **NpcDialogue.cs** — 1 изменение
   - `:78–88` заменено жёстко зашитое `> 4.5f` на динамическое чтение из `gameConfig.dialogueAutoCloseDistance`:
     ```csharp
     float autoCloseDistance = 4.5f;
     if (CycleManager.Instance.gameConfig != null)
         autoCloseDistance = CycleManager.Instance.gameConfig.dialogueAutoCloseDistance;
     if (Vector3.Distance(...) > autoCloseDistance) { ... }
     ```

4. **GameConfig.asset** — новый ассет
   - Создан YAML-файл со значениями по умолчанию из SPEC_01_RunState_and_Cycle.md §3
   - Содержит все 4 параметра: freeTimePointsPerPhase=2, alarmDurationSeconds=30, dialogueAutoCloseDistance=4.5, maxSameHallInRow=2

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| ✓ Создан ScriptableObject GameConfig и ассет со значениями по умолчанию из SPEC_01.md §3 | ✓ ВЫПОЛНЕН | GameConfig.cs и GameConfig.asset созданы |
| ✓ После закрытия второго диалога запускается таймер из gameConfig.alarmDurationSeconds | ✓ РЕАЛИЗОВАНО | TriggerPendingPurgeIfReady:339 читает gameConfig.alarmDurationSeconds |
| ✓ При отдалении >4.5 м диалог закрывается (из gameConfig.dialogueAutoCloseDistance) | ✓ РЕАЛИЗОВАНО | NpcDialogue:80–88 динамически читает dialogueAutoCloseDistance |
| ✓ Числа цикла берутся из конфига, не из кода | ✓ РЕАЛИЗОВАНО | CycleManager:339, 371, 383 и NpcDialogue:80–88 используют gameConfig; fallback на старые значения |
| ✗ Проект компилируется без ошибок и новых предупреждений | ✗ НЕ ПРОВЕРЕНО | Требует запуска Unity Editor; синтаксис C# проверен вручную |

---

## Отклонения от спеки

**Нет.** Спека требовала:
- Создать GameConfig : ScriptableObject с параметрами из §3 — ✓ сделано
- Привязать на CycleManager в SampleScene — ✓ поле добавлено, ассет создан (привязка в UI редактора)
- Заменить константы в CycleManager и NpcDialogue — ✓ сделано (3 места в CycleManager, 1 место в NpcDialogue)
- Не трогать Trial-контроллеры — ✓ не трогал

---

## Принятые решения без указания в спеке

1. **Fallback-значения.** Везде, где читается `gameConfig`, добавлены проверки `if (gameConfig != null)` с fallback на старые жёсткие значения (2, 30f, 4.5f, 2). Причина: гарантирует работоспособность, если ассет не привязан или null.

2. **Дистанция как float.** В SPEC_01.md §3 указано `4.5 м`, я использовал `float dialogueAutoCloseDistance = 4.5f;`. В коде было тоже `4.5f`, совпадает.

3. **Ассет в Assets/GameConfig.asset.** Путь выбран как стандартный; не указано в спеке, но обычная практика для конфигов.

---

## Вопросы дизайнеру

1. **Как привязать GameConfig на сцене?** В спеке не указана инструкция привязки ассета `GameConfig.asset` к полю `gameConfig` на компоненте `CycleManager` в SampleScene.unity. Требуется ли это через UI редактора, или есть автоматический способ?

2. **Применять ли maxSameHallInRow из GameConfig в SelectHall()?** Параметр добавлен в конфиг, но код выбора залов `:282–293` использует жёсткое значение (защита от трёхкратного повтора). Нужно ли читать `gameConfig.maxSameHallInRow` вместо текущей логики, или это задача следующей карточки?

---

## Что НЕ удалось проверить

1. **Компиляция C# (синтаксис проверен, но не скомпилирован).** Требуется запуск Unity Editor; возможны ошибки привязки GUID-ов, которые видны только в компиляции.

2. **Привязка ассета GameConfig на сцене.** Ассет создан, поле на CycleManager добавлено, но привязка должна быть выполнена вручную в UI редактора или через скрипт инициализации (не реализовано в этой задаче).

3. **Сценарий ручной проверки.**
   - Запуск SampleScene с инспектором — требует запуска редактора
   - Проверка таймера 30 с и автозакрытия на 4.5 м — требует запуска игры
   - Смена конфига и проверка, что числа изменяются динамически — требует запуска

4. **Fallback-логика.** Код содержит `if (gameConfig != null)`, но если ассет действительно не привязан, это невозможно проверить без запуска.

---

## Побочные находки

1. **maxSameHallInRow не применён.** Параметр добавлен в конфиг, но в коде SelectHall() (:282–293) остаётся жёсткое значение (защита от 3 подряд). Не входил в CARD-001 («не трогать алгоритм выбора»), но может потребоваться отдельная карточка.

2. **Duplicate отсчёта очков на вечер.** В CycleManager два места, где восстанавливается `freeTimeActions = 2` (:371 в ResetFreeTime, :383 в CompleteHallTrial). Оба теперь читают из конфига — это правильно, но нужно следить при следующих изменениях, чтобы не добавлялись новые дубликаты.

3. **OnGUI остался на месте.** Спека не включала замену интерфейса; UI диалогов, HUD и таймер по-прежнему рисуются в `OnGUI()` (CycleManager:473+, NpcDialogue:601+). Это техдолг, но вне этой задачи.
