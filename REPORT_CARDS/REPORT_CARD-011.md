# REPORT CARD-011

## Статус: сделано

**Компиляция:** `Assembly-CSharp.csproj` — 0 ошибок. `Assembly-CSharp-Editor.csproj` (включая 15 EditMode-тестов) — 0 ошибок.

---

## Что изменено

### 1. `RunState.cs` — NpcId, NpcStatus, расширенный NpcState
- `public enum NpcId { Artem, Ruslan, Ilya, Savely, Max }`.
- `public enum NpcStatus { InBlock, Condemned }`.
- `NpcState` расширен полями из SPEC_03 §3: `id` (NpcId), `appearFromCycle` (int), `status` (NpcStatus = InBlock), `dialogueStage` (int). Конструктор по умолчанию + параметризованный.
- `RunState.npc` переведён с `Dictionary<string, NpcState>` на `Dictionary<NpcId, NpcState>`.

### 2. `GameConfig.cs` — таблица NPC
- Вложенный `[System.Serializable] class NpcConfigEntry { NpcId id; int appearFromCycle = 1; int requiredStage = 2; }`.
- `public List<NpcConfigEntry> npcConfig = DefaultNpcConfig();`
- `DefaultNpcConfig()` — значения SPEC_03 §3: Artem 1, Ruslan 1, Ilya 2, Savely 2, Max 3; `requiredStage = 2`.
- `GetNpcConfig(NpcId)` — ищет строку, при отсутствии добавляет дефолтную.
- `EnsureNpcConfig()` — страховка от старого ассета: пустой список → дефолты, недостающие NpcId → добавляются. Вызов из `OnEnable()` и `OnValidate()`. YAML ассета не редактировался.

### 3. `CycleManager.cs` — NPC по NpcId
- `EnsureNpc(NpcId)` — ленивая инициализация записи с `appearFromCycle` из GameConfig.
- `SyncNpcStatesFromConfig()` — синхронизирует `appearFromCycle` всех 5 NPC из конфига; вызывается в `StartNewRun()` **до** `CycleStarted.Invoke`.
- `GetNpcConfig(NpcId)` — проброс к GameConfig с fallback.
- `GetNpcDialogueStage(NpcId)` / `SetNpcDialogueStage(NpcId, int)` — переведены на NpcId.
- `GetNpcStatus(NpcId)` / `SetNpcStatus(NpcId, NpcStatus)` — новые.
- `IsNpcAvailable(NpcId)` — `Condemned` → false (приоритетнее цикла); иначе `cycleIndex >= appearFromCycle`.
- `IsNpcCondemned(NpcId)`.

### 4. `NpcDialogue.cs` — маппинг и доступность
- `public NpcId NpcId { get; }` — маппинг `characterId` → NpcId, регистронезависимо, с `Trim()`. Неизвестное → `Artem` + `Debug.LogWarning`.
- `appearFromCycle` стало **read-only свойством**, читающим GameConfig (поле сцены удалено).
- `currentStage` — свойство-посредник через `GetNpcDialogueStage(NpcId)` / `SetNpcDialogueStage(NpcId, ...)`.
- `UpdateVisibility(cycle)` и `IsVisible()` → `CycleManager.Instance.IsNpcAvailable(NpcId)` (учитывает цикл и `Condemned`).
- `CanInteract()` возвращает `IsVisible()` → недоступный NPC не открывает диалог, очко времени не тратится.
- Тексты диалогов, проверки статов, вызовы `stats.Grow` — **не изменены**.

### 5. `Assets/Editor/PrologueSceneBuilder.cs`
- Удалён `diag.appearFromCycle = fromCycle;` (свойство read-only; источник правды — GameConfig). Параметр метода сохранён и явно «погашен» (`_ = fromCycle;`).

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| `RunState.npc` = `Dictionary<NpcId, NpcState>`; NpcId (5), NpcStatus (InBlock/Condemned), поля id/appearFromCycle/status/dialogueStage | ✅ ВЫПОЛНЕН | RunState.cs :44–80, :124–125 |
| Все 5 NPC сопоставлены NpcId, читают/пишут dialogueStage через CycleManager; тексты и Grow не изменены | ✅ ВЫПОЛНЕН | Маппинг :19–35; тексты не тронуты |
| Недоступный NPC (цикл < appearFromCycle или Condemned, включая осуждение до появления) скрыт, диалог не открывается, очко не тратится | ✅ ВЫПОЛНЕН (по коду) | `IsNpcAvailable`: Condemned → false до проверки цикла |
| appearFromCycle (1,1,2,2,3) и requiredStage (2) из GameConfig | ✅ ВЫПОЛНЕН | `DefaultNpcConfig()` + `GetNpcConfig` |
| Обе сборки (включая 15 тестов) без ошибок и новых предупреждений | ✅ ВЫПОЛНЕН | Обе — errors=0 |

---

## Отклонения от спеки

1. **`PrologueSceneBuilder` больше не задаёт `appearFromCycle` в сцене.** Карточка требует значения из GameConfig (§3), а поле сцены этому противоречило. Параметр `fromCycle` сохранён (сигнатура), но не используется.

2. **`appearFromCycle` в `NpcDialogue` — свойство, а не поле.** Иначе сцена хранила бы и перезаписывала старое значение, размывая источник правды. Единственное место записи (`PrologueSceneBuilder`) обновлено.

---

## Принятые решения без указания в спеке

1. **Свойство `NpcDialogue.NpcId` совпадает по имени с типом `NpcId`** — в C# это допустимо, но читается неоднозначно. Альтернативу (`CurrentNpcId`) отклонил, чтобы имя совпадало с сущностью спеки.

2. **`SyncNpcStatesFromConfig()` вызывается в `StartNewRun` до события `CycleStarted`** — иначе `NpcDialogue.OnCycleChanged` увидел бы старые `appearFromCycle`.

3. **`EnsureNpcConfig()` дополняет и частично заполненную таблицу** — если в ассете 2 записи из 5, остальные 3 добавляются дефолтами. Иначе «NPC без записи = всегда с 1-го цикла», что расходится со спекой.

4. **Неизвестный `characterId` → `Artem` с warning.** Исключение уронило бы сцену. Все 5 значений в сцене соответствуют маппингу (проверено по `PrologueSceneBuilder`).

5. **`requiredStage` добавлен в GameConfig, но пока не используется** — вычисление `readyToEscape` вынесено в CARD-012 (граница карточки).

---

## Вопросы дизайнеру

1. **`Dictionary<NpcId, NpcState>` не сериализуется инспектором.** `State.npc` не виден в инспекторе (в CARD-003 вы подтвердили, что обёртка не нужна). Ручная проверка «на цикле 2 появились Илья и Савелий» — по рендерерам в сцене, не по инспектору. Dev-список запланирован в CARD-012. Подтвердите.

2. **`NpcDialogue.appearFromCycle` стал read-only свойством.** Если в сохранённой сцене уже записано поле `appearFromCycle: N`, Unity может сообщить о неиспользуемом сериализованном поле при обновлении сцены. 100% гарантии без редактора нет.

3. **NPC, осуждённый в середине цикла, исчезнет только при следующем `UpdateVisibility`** (вызывается из `OnCycleChanged`), т.е. со сменой цикла. Нужно ли немедленное скрытие? В карточке не было — не реализовывал.

---

## Что НЕ удалось проверить

1. **Play Mode** — запрещено карточкой; проверены компиляция и трассировка.
2. **Открытие `Assets/GameConfig.asset` в инспекторе** — требует редактора; таблица NPC появится после `OnValidate`/`OnEnable`.
3. **15 EditMode-тестов** — не менялись и не запускались (CLI-прогон заблокировал бы открытый проект).
4. **Сохранённая сцена `SampleScene.unity`** — содержит ли поле `appearFromCycle` у `NpcDialogue`; менял только код.
5. **Фактическое скрытие NPC на цикле 1** — порядок `Start` относительно `StartNewRun` в рантайме не проверен.

---

## Побочные находки (не чинил)

1. **`OnRunEnded` пишет `currentStage = 0`** — теперь через `SetNpcDialogueStage`, т.е. сбрасывает `dialogueStage`, но **не** `status`. Осуждённый NPC после смерти останется `Condemned`. Карточка требует не менять сброс (SPEC_03 §7) — оставлено; стоит подтвердить, что «новый забег» подразумевает и сброс статусов.

2. **`GetGreeting()` / `GetOptionsForCharacter()` переключаются по `characterId`**, а не по `NpcId` — два источника идентификации. Работает, но при добавлении NPC легко рассинхронизировать.

3. **`State.npc` не очищается при `CompleteCycleFail`** — записи остаются (dialogueStage сбрасывается через `OnRunEnded`, status — нет). Наследие CARD-004.

4. **`GameConfig.NpcConfigEntry` — вложенный класс** без `[Header]` внутри строки; в инспекторе читаемость средняя. При желании — вынести в отдельный файл.

