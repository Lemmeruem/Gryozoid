# REPORT CARD-004

## Статус: сделано

**Компиляция:** `dotnet build Assembly-CSharp.csproj` — 0 ошибок, 0 предупреждений. `dotnet build Assembly-CSharp-Editor.csproj` — 0 ошибок, 0 предупреждений.

---

## Что изменено

### 1. CycleManager.cs — конечный автомат тревоги
- **Новый метод `TransitionAlarm(AlarmState newState, string reason)`** (:425–455): единая точка смены `State.alarm.state`. Логирует каждый переход: `[AlarmFSM] OldState -> NewState | причина: ... | remaining: X.X с`. Внутри — побочные эффекты по таблице SPEC_01.md §5 (PendingAfterDialog: сирены нет, remaining=-1; Active: красный свет; Idle: remaining=-1, обычный свет). Переход в то же состояние игнорируется.
- **`UseFreeTimeAction()` (:379):** прямое присваивание → `TransitionAlarm(PendingAfterDialog, "потрачено последнее очко")`.
- **`TriggerPendingPurgeIfReady()` (:442–450):** убран хак «временно Idle» — переход PendingAfterDialog → Active делается одним вызовом StartAlarm.
- **`StartAlarm()` (:452–456):** remaining задаётся до вызова TransitionAlarm, чтобы лог показал корректное значение таймера.
- **`StopPurgeTimer()` (:458–462):** обёртка над TransitionAlarm(Idle).
- **`Update()` (:184–193):** истечение таймера → `TransitionAlarm(Idle, "таймер тревоги вышел")` + CompleteCycleFail.
- Все прямые присваивания `State.alarm.state =` остались **только внутри TransitionAlarm** (проверено поиском: :430).

### 2. CycleManager.cs — UpdateDayPhase (:47–71)
- Убран мёртвый блок-«хак» про Trial; логика вычисления фазы та же.
- Добавлен `<remarks>` с зафиксированным расхождением к таблице §4 (см. «Аудит открытых пунктов»).

### 3. Убран мёртвый код (разрешено карточкой, поведение не менялось)
- **RunState.cs:** удалён метод `Reset()` — нигде не вызывался; CompleteCycleFail/StartNewRun сбрасывают поля напрямую, как в прототипе.
- **CycleManager.cs:** удалён `ResetAllNpcDialogueStages()` — нигде не вызывался; сброс стадий NPC происходит через `RunEnded` → `NpcDialogue.OnRunEnded()` → `SetNpcDialogueStage(id, 0)`.

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| Все изменения State.alarm.state через единый метод с логом (Old -> New, причина) | ✅ ВЫПОЛНЕН | TransitionAlarm (:425); поиск: присваивания только в :430 |
| Крайние случаи §6 сохранены | ✅ СОХРАНЕНЫ (по коду) | Трата очка → Pending (:379) без сирены; закрытие диалога (NpcDialogue:168) → TriggerPendingPurgeIfReady → Active; тревога включается только при очках == 0 |
| В отчёте описано поведение по пунктам [?] §5 и DayPhase.Trial §4 | ✅ ВЫПОЛНЕН | Раздел «Аудит открытых пунктов» |
| Числа из GameConfig, не из кода | ✅ ВЫПОЛНЕН | alarmDurationSeconds:449; freeTimePointsPerPhase:477, 489; dialogueAutoCloseDistance: NpcDialogue:82; maxSameHallInRow: SelectHall |
| Компиляция без ошибок и новых предупреждений | ✅ ВЫПОЛНЕН | dotnet build: 0/0 и 0/0 |

---

## Отклонения от спеки

**нет**

---

## Принятые решения без указания в спеке

1. **Переход в то же состояние не логируется** (ранний return в TransitionAlarm): повторные вызовы StopPurgeTimer при уже выключенной тревоге логов не дают. «Не уверен», нужно ли логировать no-op — в спеке не указано.
2. **remaining задаётся до TransitionAlarm в StartAlarm** — чтобы лог перехода в Active показал актуальный таймер, а не -1.
3. **При истечении таймера лог [AlarmFSM] идёт до CompleteCycleFail** — иначе логи провала перебивали бы переход автомата.

---

## Аудит открытых пунктов [?] (фактическое поведение по коду, не менялось)

### [?] §5: Тревога и двери, если игрок вернулся к залу вечером после завершённого испытания

- **Двери НЕ запираются после завершения испытания.** `HallDoorsController` подписан только на `HallSelected` и `RunEnded` (:31–32). `CompleteHallTrial` (:481–499) **не рассылает ни одного из этих событий** и не вызывает CloseAllDoors — дверь текущего зала остаётся отпертой до конца цикла (до сна или смерти). Запираются все двери только в `AdvanceToNextCycle` (CloseAllDoors, :517) и `CompleteCycleFail` (:551).
- **HallEntryTrigger.OnTriggerEnter срабатывает повторно**: триггер не деактивируется после первого входа; `HasCrossedThreshold` (HallEntryTrigger:51–55) пропускает игрока при пересечении порога внутрь.
- **Повторный вызов `BeginTrial()` нейтрален**: контроллеры стартуют испытание только из состояния Waiting; после Completed не перезапускается.
- **Гасит ли повторный вход вечернюю тревогу: ДА.** `HallEntryTrigger:43–47` проверяет `IsPurgeActive` (только `alarm.state == Active`, :45) — проверки trialCompletedThisCycle нет. Вечером после завершённого испытания игрок может потратить очки, дождаться тревоги, снова зайти в (не запертую) дверь зала — `StopPurgeTimer()` вызывается и **вечерняя тревога гаснет**. Поведение прототипа, не менялось.

### [?] §5 / §7 п. 8: Что сбрасывается и что сохраняется при смерти / провале (CompleteCycleFail :546–562 → StartNewRun)

| Поле / объект | Поведение | Код |
|---|---|---|
| `State.stats` | **Сохраняется**; №1 — фиксированный профиль заново, №2+ — Randomize | StartNewRun:281–290 |
| `State.cycleIndex` | **Сбрасывается в 1** | StartNewRun:270 |
| `State.phase` | **Сбрасывается** (пересчёт в MorningFree) | UpdateDayPhase + ResetFreeTime |
| `State.freeTimePoints` | **Сбрасывается в 2** (из GameConfig) | ResetFreeTime:477 |
| `State.alarm` | **Сбрасывается в Idle/-1** | StopPurgeTimer, CompleteCycleFail:550 |
| `State.trialCompletedThisCycle` | **Сбрасывается в false** | CompleteCycleFail:553 |
| `State.currentHall` | **Выбирается заново** (Shuffle Bag) | StartNewRun → SelectHall |
| `State.hallHistory` | **Очищается** | StartNewRun:273 |
| `State.npc[id].dialogueStage` | **Сбрасывается в 0** (через RunEnded) | RunEnded.Invoke:558 → NpcDialogue.OnRunEnded:126 → SetNpcDialogueStage(id, 0) |
| `_subjectNumber` | **Инкрементируется** | StartNewRun:271 |
| Двери залов | **Запираются и закрываются** | CloseAllDoors:551 → HallDoorsController |
| Позиция игрока | **Телепортация в спавн R0** | TeleportPlayerToSpawn:552 |
| Плашка провала | **4 с** («Пробуждение следующего подопытного») | :555–556 |

Примечание: словарь `State.npc` не очищается (ключи остаются, dialogueStage обнуляются). «Не уверен», важно ли для SPEC_03.

### [?] §4: Расхождение по DayPhase.Trial

- **Фаза `DayPhase.Trial` никогда не выставляется.** `UpdateDayPhase()` (:54–71) выводит фазу только из `alarm.state` и `trialCompletedThisCycle`. Контроллеры испытаний не сообщают CycleManager о старте: `BeginTrial()` вызывается HallEntryTrigger’ом напрямую в контроллер, минуя CycleManager.
- **Фактическое значение во время испытания:** пока игрок в зале и тревога погашена входом (Active → Idle), фаза пересчитывается в `MorningFree`. По таблице §4 должно быть `Trial`, по коду — `MorningFree`. Переход `MorningAlarm → Trial` в State.phase не наблюдается (выключение тревоги есть — лог FSM Active -> Idle, но фаза «прыгает» в MorningFree).
- **`Trial → EveningFree` при завершении зала** — работает корректно: CompleteHallTrial:487 ставит trialCompletedThisCycle = true, следующий UpdateDayPhase выставляет EveningFree (:60–62).
- Расхождение зафиксировано в `<remarks>` UpdateDayPhase (:48–53); поведение не ломалось (контроллеры трогать запрещено).

---

## Что НЕ удалось проверить

1. **Play Mode** — по карточке агенту не положено запускать; проверена только трассировка вызовов по коду.
2. **Логи [AlarmFSM] в консоли Unity** — формат проверен компиляцией, вывод не наблюдён.
3. **Editor.log** — требует запущенного редактора.
4. **Порядок событий при провале** (TransitionAlarm до RunEnded/StartNewRun) — по коду корректен, runtime не проверялся.

---

## Побочные находки (не чинил)

1. **Вечерняя тревога гасится повторным входом в уже пройденный зал** — потенциальная эксплойт-петля «тревога → забежать в зал → тревога погасла». Открытый вопрос [?] SPEC_01 §5; поведение оставлено как есть.
2. **Дверь зала не запирается после CompleteHallTrial** — только при смене цикла/смерти. Открыто для решения дизайнера.
3. **StartAlarm(float duration = 30f)** — параметр по умолчанию 30 остался в сигнатуре для обратной совместимости; фактическое значение всегда из GameConfig (TriggerPendingPurgeIfReady:449). Fallback-поле alarmDuration тоже остаётся.

