# REPORT CARD-006

## Статус: сделано

**Компиляция:** `Assembly-CSharp.csproj` — 0 ошибок, 0 предупреждений. `Assembly-CSharp-Editor.csproj` (включая EditMode-тесты) — 0 ошибок, 0 предупреждений.

**Логика проверена эмпирически:** временный офлайн-харнесс прогнал реальные `HallSelector.cs` / `PlayerStats.cs` / `RunState.cs` с имитацией `SelectHall()` из CycleManager — `ALL CHECKS PASSED`. Харнесс удалён.

---

## Что изменено

### 1. `Assets/Scripts/CycleManager.cs`

**Удалён Shuffle Bag полностью:**
- Поля `List<Hall> _shuffleBag`, `int _bagIndex` (:87–88) удалены.
- Метод `SelectHall()` переписан: массив `readyHalls`, Fisher–Yates, дозаполнение мешка, старая проверка повторов — всё удалено.
- `ForceSelectHall()` — убраны `_shuffleBag.Clear()` / `_bagIndex = 0` (:209–210).
- `StartNewRun()` — убраны `_shuffleBag.Clear()` / `_bagIndex = 0` (:264–265).
- Поиск по файлу подтверждает: `_shuffleBag`, `_bagIndex`, `readyHalls`, `Fisher` — **0 вхождений**.

**Новый выбор зала:**
- `SelectHall()` (:290–302): `GameConfig cfg = ResolveGameConfig();` → `Hall selected = HallSelector.Select(State, cfg, _rng);` → лог → `HallSelected.Invoke(State.currentHall)` для дверей.
- В `StartNewRun()` выбор по-прежнему после `State.hallHistory.Clear()` и после установки статов (профиль подопытного влияет на выбор — SPEC_02 §3.4).
- В `AdvanceToNextCycle()` вызов `SelectHall()` не менялся.

**Хранение RNG и безопасная передача конфига:**
- `System.Random _rng = new System.Random();` (:87) — один экземпляр, передаётся в `HallSelector.Select`.
- `GameConfig _fallbackConfig` (:88).
- `ResolveGameConfig()` (:304–319): возвращает привязанный `gameConfig`, если не null; иначе создаёт **временный** `ScriptableObject.CreateInstance<GameConfig>()` со значениями по умолчанию + `EnsureEnabledHalls()` + предупреждение. Привязанный ассет не подменяется.

### 2. `GameConfig.cs`, `HallSelector.cs`, `PlayerStats.cs`
Не изменялись в этой карточке (созданы в CARD-005).

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| В CycleManager нет полей/кода Shuffle Bag; выбор через `HallSelector.Select(State, ...)` | ✅ ВЫПОЛНЕН | Поиск: `_shuffleBag`/`_bagIndex`/`readyHalls` — 0 вхождений; SelectHall :296 |
| `enabledHalls` и `maxSameHallInRow` из GameConfig, не из кода | ✅ ВЫПОЛНЕН | Читаются в `HallSelector.Select`; в CycleManager нет констант залов |
| При `{Press, Tribunal}` выбор по слабой грани, никогда Amphitheater/Labyrinth, не больше 2 подряд | ✅ ВЫПОЛНЕН | Офлайн-прогон: Might=5/Res=2 → Tribunal; 5 циклов — только Press/Tribunal, без 3 подряд |
| `ForceSelectHall()` (F5–F8) компилируется и не ломается после удаления Shuffle Bag | ✅ ВЫПОЛНЕН | :205–215; пишет в `State.currentHall`/`hallHistory`, рассылает `HallSelected` |
| Обе сборки (включая EditMode-тесты) без ошибок и новых предупреждений | ✅ ВЫПОЛНЕН | 0/0 и 0/0 |

---

## Отклонения от спеки

**нет**

---

## Принятые решения без указания в спеке

1. **`ResolveGameConfig()` как отдельный метод.** Спека требует «безопасную передачу GameConfig... при null — временный конфиг». Вынес в метод, чтобы `SelectHall()` оставался читаемым и fallback был явным. Временный конфиг кэшируется в `_fallbackConfig`, чтобы не создавать новый SO каждый цикл (иначе утечка ScriptableObject'ов).

2. **Лог SelectHall печатает `selected` вместо `State.currentHall`.** Значения эквивалентны (HallSelector их синхронизирует), но так видно именно возвращённое значение функции — полезнее при отладке.

3. **`_rng` — `System.Random`, не `UnityEngine.Random`.** Требование спеки (сигнатура `HallSelector.Select(..., System.Random rng)`); даёт независимость от глобального состояния Unity.

---

## Вопросы дизайнеру

1. **Детерминизм по seed.** `_rng` создаётся без seed (`new System.Random()` → seed от времени). Значит ничьи (Might == Resolve) разрешаются по-разному между запусками. Это ожидаемо, или нужен настраиваемый seed для воспроизводимости (для QA)?

2. **`hallHistory` растёт без ограничения** (наследие CARD-002). Если будет сохранение, список может стать большим. Ограничивать (например, последние 20), или история нужна целиком для будущих систем (SPEC_03)?

---

## Что НЕ удалось проверить

1. **Play Mode / Test Runner** — по карточке агенту запрещено запускать; Unity Editor запущен, CLI-прогон заблокировал бы проект. Проверены компиляция и эмуляция цепочки вызовов офлайн-харнессом.
2. **Фактическое открытие двери нужного зала в сцене** — требует Play Mode; по коду `HallSelected.Invoke` вызывается после выбора, `HallDoorsController.OnHallSelected` подписан (:31).
3. **Сохранение `Assets/GameConfig.asset` (Ctrl+S) с полем Enabled Halls** — действие человека в редакторе.
4. **Предупреждения компилятора Unity** — проверен `dotnet build`.

---

## Побочные находки (не чинил)

1. **Порядок `Start()` в Unity недетерминирован.** `HallDoorsController.Start()` вызывает `OnHallSelected(CycleManager.Instance.currentHall)` (:35). Если `HallDoorsController.Start` выполнится раньше `CycleManager.Start` (где `StartNewRun` → `SelectHall`), индикаторы на кадр покажут зал по умолчанию (`Hall.Press`), затем `HallSelected` поправит. Визуальный блик, не логическая ошибка.

2. **`FaceOfHall()` / `StatsFor()`** остаются в CycleManager для устаревшего `CompleteHallTrial()` без параметров (:467–475). Не тронуто (вне карточки).

3. **`State.hallHistory` — публичный `List<Hall>`**: единая точка записи соблюдается по факту (HallSelector + ForceSelectHall), но **технически любой скрипт может писать напрямую**. Правило SPEC_01 §7 п. 2 («только через методы») для hallHistory не инкапсулировано.

4. **Fallback-конфиг создаётся в runtime и не уничтожается** (`ScriptableObject.CreateInstance`) — в билде живёт до конца сессии. Один экземпляр, приемлемо, но при выходе из Play Mode стоит `Destroy` в `OnDestroy` (не делал, вне задачи).

