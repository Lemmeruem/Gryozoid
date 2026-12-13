### REPORT HOTFIX-002 — Готово
- **Сборка:** 0 err / 0 warn (`dotnet build Assembly-CSharp.csproj --no-restore`; `dotnet build Assembly-CSharp-Editor.csproj --no-restore`), тесты: не добавлялись.
- **Изменено:** `My project/Assets/Scripts/PressTrialController.cs` — сброс испытания на `CycleStarted` восстанавливает временную подпись двери, не снимая блокировку.
- **Изменено:** `My project/Assets/Scripts/TribunalTrialController.cs` — аналогично для `CycleStarted`.
- **Причина:** `AdvanceToNextCycle()` вызывает `HallSelected`, затем `CycleStarted`; первый обработчик закрывает/запирает невыбранные залы, а сброс обоих контроллеров безусловно вызывал `UnlockEntryDoor()` после выбора, рассинхронизируя дверь с индикатором.
- **Вечерняя тревога:** не менялась; `HallEntryTrigger` намеренно не вызывает `StopPurgeTimer()` при `trialCompletedThisCycle == true` (CARD-009).
- **Отклонения / принятые техрешения:** при сбросе контроллеры больше не владеют замком; состояние двери задаётся `HallDoorsController` через `HallSelected`.
- **Риски для сцены / побочные находки:** фактический сценарий 3-го цикла не запускался; в коде порядок вызовов подтверждён.
- **Вопросы (только блокирующие):** нет.