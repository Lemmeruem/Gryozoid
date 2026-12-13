# REPORT CARD-010

## Статус: сделано

**Компиляция:** `Assembly-CSharp.csproj` — 0 ошибок, 0 предупреждений. `Assembly-CSharp-Editor.csproj` — 0 ошибок, 0 предупреждений.

---

## Что изменено

### 1. `CycleManager.cs` — снятие софтлока + событие вместо FindObjectsByType
- **Удалён `LockCurrentHallDoor()`** и его вызов из `CompleteHallTrial()` (:538–539: только комментарий, что запирание произойдёт при выходе).
- **`FindObjectsByType<HallDoorsController>` удалён**; вместо него `RegisterHallDoors(HallDoorsController)` (:88–91) и поле `_hallDoors` (:101).
- **Новое событие `public event Action<Hall> CompletedHallExited`** (:96).
- **`NotifyCompletedHallExited()`** (:94–102) — при `trialCompletedThisCycle == true` логирует и рассылает событие.
- **`IsHallDoorAt(Vector3, Hall, float tolerance = 2f)`** (:104–119) — сравнение по **XZ**.

### 2. `HallEntryTrigger.cs` — запирание после выхода в R2
- `OnTriggerExit()` вызывает `TryHandleCompletedExit()`.
- **`TryHandleCompletedExit()`** (:94–115):
  1. только при `trialCompletedThisCycle == true`;
  2. `IsHallDoorAt(doorPosition, currentHall)` — триггер принадлежит текущему залу;
  3. `Dot(player.position - doorPosition, inwardDirection) >= 0f` → **return** (игрок со стороны зала — не запираем);
  4. `NotifyCompletedHallExited()`.
- **Сохранено:** фикс задержки (`Update` + `TryHandleEntry`) и инвариант вечерней тревоги (ранний `return` до `StopPurgeTimer`).

### 3. `HallDoorsController.cs` — подписка и runtime-подписи «занято»
- `Awake()` (:23–28) вызывает `ApplyHallDoorPrompts()` — **до** `Start()` контроллеров испытаний.
- В `Start()`: подписка на `CompletedHallExited`, `RegisterHallDoors(this)`, повторный `ApplyHallDoorPrompts()`.
- `OnDestroy()` отписывается от нового события.
- **`ApplyHallDoorPrompts()`** (:55–61), `ApplyPrompt()` (:63–70), `HallTitle()` (:72–89): выставляет `lockedPrompt = "<Название> (занято)"` и `prompt = "<Название>"` для 4 дверей R2 — в сохранённой сцене, без пересборки. Двери вне R2 не затрагиваются.
- `OnCompletedHallExited(Hall)` → `LockHall(hall)` (:91–95).

---

## Критерии готовности

| Критерий | Статус | Заметка |
|---|---|---|
| После завершения испытания дверь не запирает внутри; выход в R2 свободен | ✅ ВЫПОЛНЕН | `CompleteHallTrial` больше не запирает; `CompleteTrial()` вызывает `UnlockEntryDoor()` |
| Внутри зала дверь не запирается; при выходе в R2 закрывается, запирается, индикатор тускло-красный | ✅ ВЫПОЛНЕН (по коду) | `TryHandleCompletedExit` + проверка стороны; `LockHall` |
| Вечерняя тревога не гасится входом при `trialCompletedThisCycle == true` | ✅ ВЫПОЛНЕН | Инвариант CARD-009 сохранён |
| Тот же зал на 2-м цикле: дверь отпирается по `HallSelected`, закрывается при входе, `Waiting`, `phase == Trial` | ✅ ВЫПОЛНЕН (по коду) | Сбросы CARD-009 + `NotifyTrialStarted` |
| В сохранённой сцене двери R2 показывают «занято»; вне R2 не затронуты | ✅ ВЫПОЛНЕН | `ApplyHallDoorPrompts` в `Awake`/`Start`; ссылок на R0/R1 нет |
| В CycleManager нет `FindObjectsByType` для `HallDoorsController`; числа из GameConfig | ✅ ВЫПОЛНЕН | Поиск: остался только `FindObjectsByType<Door>` в `CloseAllDoors()` — другая сущность |
| Обе сборки без ошибок и новых предупреждений | ✅ ВЫПОЛНЕН | 0/0 и 0/0 |

---

## Отклонения от спеки

**нет**

---

## Принятые решения без указания в спеке

1. **`IsHallDoorAt` сравнивает по XZ, а не по XYZ.** У триггера `doorPosition = (-10, 0, 34.5)`, у двери `y ≈ 1.1` (половина высоты). Проверка по 3D с допуском 2 м прошла бы, но при другой `DoorH` могла бы не пройти. XZ устойчивее.

2. **`ApplyHallDoorPrompts()` вызывается и в `Awake`, и в `Start`.** В `Awake` — чтобы перекрыть старое значение из сцены до того, как контроллеры испытаний сохранят `_originalLockedPrompt`. В `Start` — повторно после возможного изменения ссылок.

3. **`ApplyPrompt` меняет и `prompt`, и `lockedPrompt`.** Спека требовала «занято» для запертого состояния; `prompt` (подсказка открытой двери) тоже привёл к «<Название>» — единообразие с `PrologueSceneBuilder`.

4. **`NotifyCompletedHallExited()` сам проверяет `trialCompletedThisCycle`** — защита на уровне CycleManager от будущих вызовов из других мест.

5. **`TryHandleCompletedExit` только в `OnTriggerExit`, без `Update`.** Выход из объёма всегда генерирует событие (в отличие от входа, где порог мог не быть пройден) — задержки быть не может.

---

## Вопросы дизайнеру

1. **`CloseAllDoors()` в CycleManager по-прежнему использует `FindObjectsByType<Door>`** (:329). Это не `HallDoorsController`, критерий карточки выполнен; но если правило «без Find*» распространяется на все двери — нужна отдельная карточка.

2. **Точка `doorPosition` триггера Трибунала и Амфитеатра/Лабиринта в сохранённой сцене не сверена.** Для Пресса код задаёт `(-10, 0, 34.5)` — совпадает с X/Z двери. Если в сцене у трибунального триггера `doorPosition` смещён от двери больше чем на `tolerance` (2 м), `IsHallDoorAt` вернёт false и дверь не заперётся. Подтвердить значения или увеличить допуск.

3. **Если у зала появится второй выход**, запирание сработает только по этому триггеру. Ожидаемо для прототипа?

---

## Что НЕ удалось проверить

1. **Play Mode** — запрещено карточкой; проверены компиляция и трассировка вызовов.
2. **Фактические `doorPosition`/`inwardDirection` триггеров в сохранённой сцене** — требуют инспектора. Проверено только то, что задаёт код (`PressTrialController.EnsureEntryTrigger`).
3. **Геометрия триггеров** (размер `BoxCollider`, перекрытие с залом) — не сверялась.
4. **15 EditMode-тестов** — не менялись в этой карточке.
5. **Порядок `Awake` между `HallDoorsController` и контроллерами испытаний** — `_originalLockedPrompt` пишется только в `LockEntryDoor()` (вызов из `BeginTrial`, т.е. после `Start`), поэтому проблемы нет; но 100% гарантии без запуска нет.

---

## Побочные находки (не чинил)

1. **`ApplyHallDoorPrompts` перезапишет ручные правки подписи в инспекторе** — кастомный текст для двери R2 будет перетёрт в рантайме. Возможно, нужен флаг «не перезаписывать».

2. **`OnRunEnded` → `LockAllHallDoors()`** ставит тускло-красный всем дверям, включая выбранный зал. Ожидаемо (смерть = сброс); после респавна `HallSelected` восстановит зелёный.

3. **`TrialInteractable`-заглушки R3c/R3d**: если у них есть `HallEntryTrigger` с корректным `doorPosition`, запирание сработает так же; если триггера нет — дверь останется открытой. Наличие триггеров у R3c/R3d в сцене не проверял.

4. **`FindObjectsByType<Door>` в `CloseAllDoors()`** вызывается при каждой смене цикла/смерти — незначительная нагрузка, но при росте числа дверей стоит перейти на зарегистрированный список.
