# REPORT CARD-012

## Статус: сделано

**Компиляция:** `Assembly-CSharp.csproj` — **0 ошибок, 0 предупреждений**. `Assembly-CSharp-Editor.csproj` (включая тесты) — **0 ошибок, 0 предупреждений**.

**Логика проверена эмпирически:** временный офлайн-харнесс прогнал реальные `RunState.cs` / `GameConfig.cs` — 16 проверок, `ALL CHECKS PASSED`. Харнесс удалён.

---

## Что изменено

### 1. `RunState.cs` — вычисление readyToEscape
- `public bool IsReadyToEscape(int requiredStage)` на `NpcState` — `dialogueStage >= requiredStage && status != Condemned`.
- `public static bool ComputeReadyToEscape(int dialogueStage, int requiredStage, NpcStatus status)` — чистая функция для тестов.
- Порог приходит параметром из GameConfig; константа в коде не зашита.

### 2. `CycleManager.cs` — методы и dev-оверлей
- `public bool IsNpcReadyToEscape(NpcId id)` — `requiredStage` из `GetNpcConfig(id)` → `NpcState.IsReadyToEscape`.
- `public int GetNpcRequiredStage(NpcId id)` — для оверлея.
- **`DrawNpcDevOverlay(float topY)`** (:695–723) — 5 NPC: `id | status | dialogueStage/requiredStage | виден/скрыт | READY/-`.
- Вызов внутри `if (IsDevMode())` (:730–732), Y = `showDebugHud ? 213 : 38` — **без перекрытия** с подсказкой F5–F8.
- Новый `GUIStyle _npcOverlayStyle` (:143).

### 3. `Assets/Editor/NpcReadyToEscapeTests.cs` (новый, EditMode)
10 тестов без сцены:
- stage < required + InBlock → false; stage == required → true; stage > required → true;
- Condemned при stage 99 / stage 2 / required 0 → false;
- индивидуальный порог: тот же NPC при пороге 2 → true, при 3 → false;
- requiredStage = 0 + InBlock → true; stage 0 с положительным порогом → false;
- высокий порог (5) не достигнут стадией 2;
- `DefaultNpcConfig()` соответствует SPEC_03 §3;
- рефлексивная проверка отсутствия поля `warnedAboutBlast`.

### 4. Регистрация тестов
- `NpcReadyToEscapeTests.cs.meta` (новый GUID) и `<Compile Include>` в `Assembly-CSharp-Editor.csproj` — чтобы `dotnet build` проверял тесты без запуска редактора.

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| readyToEscape по формуле с порогом из GameConfig; осуждённый всегда false | ✅ ВЫПОЛНЕН | `NpcState.IsReadyToEscape` / `ComputeReadyToEscape`; порог из `GetNpcConfig` |
| В dev-режиме оверлей со всеми 5 NPC, не перекрывает F5–F8 | ✅ ВЫПОЛНЕН | `DrawNpcDevOverlay` внутри `IsDevMode()`, Y = 213/38 |
| EditMode-тесты на readyToEscape без сцены; старые 15 + новые проходят | ✅ НАПИСАНЫ / НЕ ЗАПУЩЕНЫ | 10 новых тестов; прогон — в Test Runner (CLI заблокировал бы проект) |
| Поле `warnedAboutBlast` отсутствует; числа из GameConfig | ✅ ВЫПОЛНЕН | Рефлексивный тест; `DefaultNpcConfig()` — единственный источник |
| Обе сборки без ошибок и новых предупреждений | ✅ ВЫПОЛНЕН | 0/0 в обеих |

---

## Отклонения от спеки

**нет**

---

## Принятые решения без указания в спеке

1. **Две точки вычисления:** метод экземпляра `NpcState.IsReadyToEscape(requiredStage)` + статический `ComputeReadyToEscape(stage, required, status)`. Спека допускала «метод на NpcState или статический хелпер» — сделал оба; статический нужен тестам без создания объекта.

2. **`IsNpcReadyToEscape` не проверяет доступность по циклу.** SPEC_03 §4 определяет формулу только через `dialogueStage` и `status`; доступность — отдельный флаг (`IsNpcAvailable`), выводится в оверлее отдельной колонкой.

3. **Позиция оверлея зависит от `showDebugHud`** (213 или 38) — блоки идут друг под другом, как строка F5–F8.

4. **Рефлексивный тест на отсутствие `warnedAboutBlast`** — прямая проверка границы карточки («не добавлять поле»), не полагаясь на ревью.

5. **Тест фиксирует дефолты `DefaultNpcConfig()`** (1,1,2,2,3; required 2) — защита от случайного изменения конфига.

---

## Вопросы дизайнеру

1. **`readyToEscape` не учитывает `appearFromCycle`.** Если дизайнер поставит `requiredStage = 0` для NPC, который ещё не появился, флаг станет `true` у невидимого NPC. Добавлять `&& IsNpcAvailable(id)` в `IsNpcReadyToEscape`? Спека §4 формулу не расширяет — не менял.

2. **Оверлей показывает `dialogueStage/requiredStage` без подписи колонок.** Формат «`Artem | InBlock | 0/2 | скрыт | -`» компактен, но требует знания. Нужна ли легенда или заголовки?

---

## Что НЕ удалось проверить

1. **Прогон тестов в Unity Test Runner** — Editor открыт, CLI-прогон заблокировал бы проект; карточка допускает проверку «логики тестов по коду».
2. **Play Mode** — запрещено карточкой.
3. **Отображение dev-оверлея на экране** — требует Play Mode; координаты и логика проверены по коду.
4. **Открытие `Assets/GameConfig.asset` в инспекторе** — таблица заполнится через `OnEnable`/`OnValidate`.
5. **25 тестов (15 старых + 10 новых)** — компилируются, не исполнены.

---

## Побочные находки (не чинил)

1. **`NpcDialogue.cs` использует `characterId` (string) для выбора текста**, а `NpcId` — только для состояния. Два источника идентификации сохраняются (отмечено в CARD-011).

2. **`Dictionary<NpcId, NpcState>` не сериализуется инспектором** — закрыто dev-оверлеем этой карточки.

3. **`GameConfig.NpcConfigEntry` — вложенный класс**; в инспекторе без внутренних заголовков. Читаемость средняя, но работает.

4. **`DrawNpcDevOverlay` конкатенирует строку каждый кадр** — для 5 NPC и dev-режима приемлемо; в release блок не выполняется.