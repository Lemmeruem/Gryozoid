# REPORT CARD-009

## Статус: сделано

**Компиляция:** `Assembly-CSharp.csproj` — 0 ошибок, 0 предупреждений. `Assembly-CSharp-Editor.csproj` — 0 ошибок, 0 предупреждений.

---

## Что изменено

### 1. `HallEntryTrigger.cs` — инвариант вечерней тревоги + фикс задержки двери
- **Инвариант:** при `trialCompletedThisCycle == true` вход в зал **не вызывает** `StopPurgeTimer()` — только логирует и выходит.
- **Фикс задержки (корневая причина):** старый код обрабатывал вход **только** в `OnTriggerEnter`. Если в момент первого события игрок ещё не прошёл `minPenetration` (0.85 м) внутрь — `return`, и повторного события нет, пока игрок не выйдет и не войдёт снова. Именно это наблюдалось как «дверь закрывается только при повторном приближении». Теперь:
  - `OnTriggerEnter` запоминает `_playerInside`, вызывает `TryHandleEntry()`;
  - `Update()` повторяет `TryHandleEntry()`, пока игрок внутри объёма и порог не обработан;
  - `OnTriggerExit` сбрасывает флаги;
  - `TryHandleEntry()` при успехе ставит `_thresholdHandled = true` (однократность).
- **Сброс при смене цикла/забега:** подписка на `CycleStarted` и `RunEnded`. Причина: телепортация в R0 (`CharacterController.enabled = false`) не всегда генерирует `OnTriggerExit` → на 2-м цикле вход в тот же зал мог не сработать.

### 2. `CycleManager.cs` — DayPhase.Trial и запирание двери
- **`_trialActive`** + **`public void NotifyTrialStarted()`** (:79–85).
- **`UpdateDayPhase()`** (:52–77): при `_trialActive` фаза = `DayPhase.Trial`, выход (приоритет над прочими выводами).
- **`CompleteHallTrial()`** (:499): `_trialActive = false` → `EveningFree`; плюс `LockCurrentHallDoor()`.
- **`LockCurrentHallDoor()`** (:517–523): находит `HallDoorsController`, вызывает `LockHall(State.currentHall)`.
- **`AdvanceToNextCycle()`** (:539) и **`CompleteCycleFail()`** (:579): `_trialActive = false`.

### 3. `HallDoorsController.cs` — API запирания зала
- `public void LockHall(Hall)` (:54–59): запирает и закрывает дверь, гасит индикатор.
- `public Door GetDoorFor(Hall)` (:62), `public Renderer GetIndicatorFor(Hall)` (:75).

### 4. `Door.cs`
- `public void RestoreLockedPrompt(string)` (:75–78) — возврат исходной подписи после временных надписей испытания.

### 5. `PressTrialController.cs` / `TribunalTrialController.cs`
- `BeginTrial()` вызывает `NotifyTrialStarted()` (Press :504–505, Tribunal :179–180).
- `LockEntryDoor()` запоминает исходный `lockedPrompt`; `UnlockEntryDoor()` восстанавливает его (иначе подпись навсегда оставалась «Испытание идёт — дверь заперта»).
- **Tribunal `OnCycleStarted()`** (:564–592) — полный сброс: `trialTimer`, `requestsRemaining`, `consecutiveSuccesses`, `activeTerminal`, `readingTerminal/Tab`, `readTimer`, `verdictOpen`, статусы, `terminalALocked/BLocked`, `pendingRead*`, `locked*`, `UnlockEntryDoor()`. Раньше не сбрасывались блокировки терминалов и счётчик гаранта сбоя → повторный Трибунал на 2-м цикле стартовал с застрявшим состоянием.

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| Тот же зал на 1-м и 2-м циклах: дверь закрывается, испытание стартует с чистого Waiting | ✅ ВЫПОЛНЕН (по коду) | Сброс флагов HallEntryTrigger по событиям цикла + полный сброс Tribunal `OnCycleStarted`; Press уже имел `ResetTrial` |
| После `CompleteHallTrial()` дверь зала запирается; вход при `trialCompletedThisCycle == true` не останавливает вечернюю тревогу | ✅ ВЫПОЛНЕН | `LockCurrentHallDoor()`; ранний `return` до `StopPurgeTimer` |
| Во время испытания `State.phase == DayPhase.Trial`, после — `EveningFree`; внешние скрипты не пишут в State | ✅ ВЫПОЛНЕН | `NotifyTrialStarted()` / `_trialActive` |
| В отчёте зафиксирована причина бага закрытия двери | ✅ ВЫПОЛНЕН | Раздел 1: только `OnTriggerEnter` + порог 0.85 м |
| Числа цикла из GameConfig | ✅ ВЫПОЛНЕН | Не менялись |
| Обе сборки без ошибок и новых предупреждений | ✅ ВЫПОЛНЕН | 0/0 и 0/0 |

---

## Отклонения от спеки

**нет**

---

## Принятые решения без указания в спеке

1. **Исправление задержки двери — в `HallEntryTrigger`, не в `BeginTrial()`.** Причина бага не в вызове закрытия (он корректен), а в том, что событие входа не повторялось до выхода из триггера. `Update()`-проверка — минимальное исправление без перестройки сцены.

2. **Сброс флагов `HallEntryTrigger` через события цикла** — телепортация с отключением `CharacterController` может не дать `OnTriggerExit`; без сброса на 2-м цикле вход не срабатывал бы.

3. **`LockHall` гасит индикатор** — по SPEC_02 §5 «занято» = тускло-красный; после завершения зал закрыт, индикатор красный.

4. **`LockCurrentHallDoor()` ищет `HallDoorsController` через `FindObjectsByType`** — прямая ссылка не назначена, её добавление потребовало бы правки сцены.

5. **Восстановление `lockedPrompt`** — без него подпись двери после первого испытания оставалась «Испытание идёт — дверь заперта» навсегда, что ломало CARD-008.

---

## Вопросы дизайнеру

1. **`LockCurrentHallDoor()` использует `FindObjectsByType`** при завершении испытания. Однократный вызов, но правило SPEC_01 §8 касалось `GameObject.Find`. Оставить или добавить поле-ссылку на `HallDoorsController` в `CycleManager` (правка сцены)?

2. **Press-контроллер не имеет полного сброса, аналогичного Tribunal** — в `ResetTrial()` (:587–610) он сбрасывает плиту/вентили/клин/manual-input, чего достаточно. Отдельного дефекта не нашёл; подтвердите, что Press-сброса достаточно.

3. **`NotifyTrialStarted()` вызывается вручную из `BeginTrial()`** — если появится третий зал, легко забыть. Нужен ли автоматический способ (событие в HallEntryTrigger)?

---

## Что НЕ удалось проверить

1. **Play Mode** — запрещено карточкой; проверены компиляция и трассировка вызовов.
2. **Реальное поведение двери при входе** — исправление основано на анализе кода; исчезновение задержки требует Play Mode.
3. **Геометрия триггеров в сцене** — если `minPenetration` не согласован с `BoxCollider.size`, проверка в `Update` всё равно сработает, но момент закрытия может отличаться.
4. **15 EditMode-тестов** — не менялись, прогоняются человеком.
5. **Лог `[AlarmFSM]` без перехода Active → Idle** — проверяется в Play Mode.

---

## Побочные находки (не чинил)

1. **`TryHandleEntry()` работает каждый кадр**, пока порог не пройден — при большом числе триггеров в сцене стоит учесть (нагрузка ничтожна: одна операция Dot).

2. **`CompleteHallTrial()` запирает дверь, затем `AdvanceToNextCycle()` вызывает `CloseAllDoors()`** — двойное закрытие безвредно, но избыточно.

3. **`LockCurrentHallDoor()` не сработает при отсутствии `HallDoorsController`** — тихо пропускает (лог не пишется); возможно, стоит `Debug.LogWarning`.

4. **`TrialInteractable`-заглушки R3c/R3d** при вечернем входе завершат «испытание» повторно? Нет: `TrialInteractable.CanInteract` проверяет `trialCompletedThisCycle` и возвращает false. Проверено по коду, не в Play Mode.

5. **`Door.lockedPrompt` по умолчанию — «Заперто»** (Door.cs:12). Двери R0/R1 его используют; после унификации R2 он остаётся только у них — семантически корректно, но текст «Заперто» вне R2 может не соответствовать финальной лексике (вне задачи).

