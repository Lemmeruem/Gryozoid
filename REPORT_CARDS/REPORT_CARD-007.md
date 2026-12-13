# REPORT CARD-007

## Статус: сделано

**Компиляция:** `Assembly-CSharp.csproj` — 0 ошибок, 0 предупреждений. `Assembly-CSharp-Editor.csproj` (с EditMode-тестами) — 0 ошибок, 0 предупреждений.

**Логика проверена эмпирически:** офлайн-харнесс прогнал реальные `HallSelector.cs` / `RunState.cs` / `PlayerStats.cs` с имитацией `ForceSelectHall` — `ALL CHECKS PASSED` (9 проверок). Харнесс удалён.

---

## Что изменено

### 1. `Assets/Scripts/RunState.cs`
- Новая `[System.Serializable] public struct HallHistoryEntry` с полями `Hall hall` и `bool forced` + конструктор `(Hall h, bool isForced = false)`.
- `hallHistory` переведён с `List<Hall>` на `List<HallHistoryEntry>`.

### 2. `Assets/Scripts/HallSelector.cs`
- Шаг 6 (`:54–56`): запись `new HallHistoryEntry(selected, false)` — автовыбор всегда `forced = false`.
- `CountTrailingSame(List<HallHistoryEntry>, Hall)` — сравнивает только `history[i].hall`, флаг `forced` игнорируется (forced и авто равноправны для правила повторов).
- `FindNextAllowedHall(...)` — параметр истории сменён на `List<HallHistoryEntry>`.

### 3. `Assets/Scripts/CycleManager.cs`
- Поле `bool _forcedHallIsPlaceholder` (:89).
- `ForceSelectHall(Hall)` (:206–225):
  - блокирует выбор зала вне `enabledHalls`, если не dev-режим (`IsHallEnabled` + `IsDevMode`);
  - пишет `new HallHistoryEntry(hall, true)` — **история не очищается**;
  - обновляет `State.currentHall`, выставляет `_forcedHallIsPlaceholder` для HUD;
  - рассылает `HallSelected`.
- `IsHallEnabled(Hall)` (:227–232) — проверка членства в `GameConfig.enabledHalls`.
- `IsDevMode()` (:234–242) — `UNITY_EDITOR` → true, иначе `Debug.isDebugBuild`.
- `SelectHall()` (:326) — сбрасывает `_forcedHallIsPlaceholder = false` при автовыборе.
- HUD (`OnGUI`, :583–597):
  - метка `[DEV: зал-заглушка]` при выборе зала вне `enabledHalls`;
  - строка `[DEV] F5 Пресс · F6 Трибунал · F7 Амфитеатр · F8 Лабиринт` в dev-режиме;
  - высота области HUD увеличена 150 → 170.
- `HandleDebugHallKeys()` — логика F5–F8 и игнорирование при `trialCompletedThisCycle` не менялись.

### 4. `Assets/Editor/HallSelectorTests.cs`
- Все существующие тесты обновлены под `List<HallHistoryEntry>` (проверки `.hall`, `new HallHistoryEntry(...)`).
- В `Select_WritesChoiceIntoHallHistoryAndCurrentHall` добавлена проверка `forced == false` у автозаписи.
- **3 новых теста:**
  - `ForcedEntries_AreRecordedAndRespectedByRepeatRule` — 2 forced(Press) → автовыбор Tribunal, история 2 → 3 записи (не замена), третья запись `forced = false`;
  - `MixedForcedAndAutoEntries_AreTreatedEqually` — forced(Press) + auto(Press) → Tribunal;
  - `CountTrailingSame_IgnoresForcedFlag` — 3 подряд Press в смешанной истории → 3.

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| `hallHistory` хранит `{hall, forced}`; авто пишет `forced = false`, ForceSelectHall — `true` без очистки | ✅ ВЫПОЛНЕН | RunState.cs:60–70, 95; HallSelector:55; CycleManager:218 |
| F7/F8 вне `enabledHalls` → HUD-метка «DEV: зал-заглушка» в редакторе/dev; вне dev-режима выбор заблокирован | ✅ ВЫПОЛНЕН | CycleManager:211–215 (блок), :219 (флаг), :587–588 (HUD) |
| В dev-режиме видна подсказка F5–F8; при пройденном испытании клавиши игнорируются | ✅ ВЫПОЛНЕН | CycleManager:594–595 (подсказка), :193–194 (игнор) |
| EditMode-тесты обновлены + новый тест учёта `forced = true` | ✅ ВЫПОЛНЕН | 15 тестов; 3 новых на forced |
| Числа и `enabledHalls` из GameConfig, не из кода | ✅ ВЫПОЛНЕН | `IsHallEnabled` читает `ResolveGameConfig().enabledHalls`; лимит — из `cfg.maxSameHallInRow` |
| Обе сборки без ошибок и новых предупреждений | ✅ ВЫПОЛНЕН | 0/0 и 0/0 |

---

## Отклонения от спеки

**нет**

---

## Принятые решения без указания в спеке

1. **`IsDevMode()` — отдельный метод.** В спеке режим задан как «UNITY_EDITOR || DEVELOPMENT_BUILD / Debug.isDebugBuild». Реализовал через `#if UNITY_EDITOR return true` → иначе `Debug.isDebugBuild`. Использовал `Debug.isDebugBuild` (runtime-свойство Unity), а не `DEVELOPMENT_BUILD` — оба варианта указаны в карточке как допустимые; `isDebugBuild` работает и без перекомпиляции символов.

2. **`_forcedHallIsPlaceholder` — отдельное поле, а не вычисление в HUD.** `IsHallEnabled(State.currentHall)` в `OnGUI` вызывался бы каждый кадр (поиск по списку + `ResolveGameConfig`); флаг выставляется один раз при ForceSelectHall и сбрасывается при автовыборе.

3. **Блокировка зала вне `enabledHalls` вне dev-режима — молчаливая (с `Debug.LogWarning`), без выхода из метода до записи.** Возврат происходит **до** записи в историю — история не засоряется невалидным выбором.

4. **Дублирующий warning-лог в `HallSelector` не трогал** — это другой случай (все залы заблокированы правилом при единственном enabled).

5. **Высота HUD-области увеличена 150 → 170** — чтобы новая строка подсказки F5–F8 не обрезалась.

---

## Вопросы дизайнеру

1. **`_forcedHallIsPlaceholder` живёт до следующего автовыбора.** Если игрок нажал F7 (Амфитеатр), прошёл его и лёг спать, метка «DEV: зал-заглушка» останется в HUD до `AdvanceToNextCycle` → `SelectHall` (там сбрасывается). Это ожидаемо, или метку надо показывать только пока зал не сменился каким-либо способом (включая смену через ForceSelectHall)?

2. **Блокировка F7/F8 в release-сборке.** Сейчас вне dev-режима нажатие F7/F8 молча логирует warning и ничего не делает. Нужно ли отдельное сообщение на HUD («зал недоступен»)?

---

## Что НЕ удалось проверить

1. **Play Mode / Test Runner** — по карточке агенту запрещено запускать; Unity Editor запущен, CLI-прогон заблокировал бы проект. Проверены компиляция + офлайн-эмуляция логики.
2. **Фактическое отображение HUD-метки и подсказки в игре** — требует Play Mode; код отрисовки прочитан.
3. **`Debug.isDebugBuild` в реальной dev-сборке** — требует сборки плеера.
4. **Предупреждения компилятора Unity** — проверен `dotnet build` (0).

---

## Побочные находки (не чинил)

1. **`State.hallHistory` теперь `List<HallHistoryEntry>` — публичное поле.** Правило SPEC_01 §7 п. 2 («только через методы») по-прежнему не инкапсулировано; любой скрипт может добавить запись напрямую. Наследие CARD-006.

2. **Тесты используют `_cfg.enabledHalls` для проверки «вне enabledHalls»** косвенно (Amphitheater/Labyrinth отсутствуют в списке). Явного теста на `IsHallEnabled` нет, потому что метод — private в MonoBehaviour `CycleManager` (требует сцену для инстанцирования, что нарушило бы «тесты без сцены»).

3. **`ForceSelectHall` в dev-режиме позволяет выбрать зал-заглушку, но `HallEntryTrigger` для него контроллера не найдёт** (R3c/R3d не реализованы) — игрок пройдёт зал через заглушку `TrialInteractable` одним нажатием E. Это известное поведение (CARD-003/STATE_AUDIT), не входило в задачу.

4. **HUD-подсказка рисуется внутри блока `showDebugHud`** — если дизайнер выключит `showDebugHud` в инспекторе, подсказка тоже исчезнет. По спеке подсказка нужна «в dev-режиме»; сейчас она дополнительно зависит от флага `showDebugHud`. Не уверен, требуется ли независимость — не менял, так как `showDebugHud` уже управляет всем отладочным HUD.
