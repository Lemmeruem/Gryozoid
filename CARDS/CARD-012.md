CARD-012: Вычисляемое поле readyToEscape, dev-оверлей NPC и EditMode-тесты
Цель: Для каждого из пяти NPC динамически вычисляется флаг готовности к побегу readyToEscape по порогам из GameConfig, а в dev-режиме на экране отображается оверлей со списком всех NPC, их статусом, стадией и флагом готовности.
Спека: SPEC_03_NPC_State_and_Tribunal_1.md §3 (readyToEscape), §4 (первая и вторая части формулы; запрет warnedAboutBlast), §8 (п. 2, 5, 6 в части readyToEscape, 8), §9 (только указанные пункты; остальное не трогать).
Зависит от: CARD-011.
Ответ исполнителю по REPORT CARD-011:
 * Обёртку для сериализации Dictionary<NpcId, NpcState> в инспекторе делать не нужно — наблюдаемость всех пяти NPC в рантайме закрывается dev-оверлеем этой карточки.
 * В шапке отчёта явно указывай оба числа компиляции (0 ошибок, 0 предупреждений).
Сделать:
 * Реализовать вычисление readyToEscape строго по формуле SPEC_03.md §4 [✔️]: readyToEscape = (dialogueStage >= requiredStage[id]) && (status != NpcStatus.Condemned), где requiredStage[id] берётся из GameConfig.GetNpcConfig(id) (не зашивать константу 2 в коде).
 * Предусмотреть чистую (без зависимости от сцены и MonoBehaviour) точку вычисления readyToEscape (например, метод на NpcState или статическом хелпере, принимающий requiredStage / GameConfig, плюс удобный метод чтения IsNpcReadyToEscape(NpcId) в CycleManager), чтобы логика проверялась EditMode-тестами без сцены.
 * В CycleManager.cs (OnGUI, внутри dev-режима IsDevMode(), независимо от showDebugHud и без перекрытия существующей подсказки F5–F8 из CARD-008) добавить компактный dev-оверлей со списком всех 5 NPC (Artem, Ruslan, Ilya, Savely, Max): для каждого выводить id, status (InBlock / Condemned), dialogueStage / requiredStage, доступность на текущем цикле и флаг readyToEscape (SPEC_03.md §8 п. 2).
 * Добавить EditMode-тесты (в Assets/Editor/, без зависимости от сцены и без создания .asmdef), проверяющие вычисление readyToEscape (SPEC_03.md §4, §8 п. 5–6):
   * dialogueStage < requiredStage и InBlock → false;
   * dialogueStage == requiredStage и InBlock → true;
   * dialogueStage > requiredStage и InBlock → true;
   * dialogueStage >= requiredStage, но status == Condemned → false (осуждённый NPC никогда не может быть readyToEscape);
   * индивидуальный порог requiredStage из GameConfig для конкретного NpcId действительно влияет на результат.
Не делать (границы):
 * Не добавлять поле warnedAboutBlast и любую логику побега, новостей, психотипа (SPEC_03.md §4, §9).
 * Не трогать TribunalTrialController.cs, DeadLocker.cs, тексты диалогов и stats.Grow в NpcDialogue.cs (SPEC_03.md §6, §9).
 * Не трогать HallDoorsController.cs, HallEntryTrigger.cs, Door.cs и PressTrialController.cs (фикс дверей 2-го цикла выносится отдельно).
 * Не редактировать вручную YAML-файл Assets/GameConfig.asset и не создавать .asmdef.
Критерии готовности (проверяемые):
 * [ ] readyToEscape вычисляется по формуле (dialogueStage >= requiredStage[id]) && (status != Condemned) с порогом из GameConfig, а осуждённый NPC всегда возвращает false (SPEC_03.md §4, §8 п. 5).
 * [ ] В dev-режиме на экране отображается dev-оверлей со всеми 5 NPC, их статусом, dialogueStage/requiredStage и флагом readyToEscape без перекрытия с подсказкой F5–F8 (SPEC_03.md §8 п. 2).
 * [ ] Написаны EditMode-тесты на readyToEscape без зависимости от сцены; все старые (15) и новые тесты проходят (SPEC_03.md §8 п. 6).
 * [ ] Поле warnedAboutBlast отсутствует; числа (requiredStage, appearFromCycle) берутся из GameConfig, не из кода.
 * [ ] Обе сборки (Assembly-CSharp.csproj и Assembly-CSharp-Editor.csproj, включая тесты) компилируются без ошибок и новых предупреждений (dotnet build).
Сценарий ручной проверки (выполняет человек в Unity Editor; агенту — проверить компиляцию через dotnet build и логику тестов по коду, не запускать Play Mode): Открыть Assets/GameConfig.asset в инспекторе, убедиться, что таблица Npc Config заполнена значениями (Artem 1, Ruslan 1, Ilya 2, Savely 2, Max 3; requiredStage = 2) и нажать Ctrl+S → открыть Window → General → Test Runner → EditMode → Run All и убедиться, что все тесты (15 прежних + новые по readyToEscape) зелёные → запустить Play Mode → проверить, что на экране виден dev-оверлей со всеми 5 NPC (у всех readyToEscape = false, stage = 0/2) → провести 2 диалога с Артёмом (или Русланом) до stage = 2/2 и убедиться, что в оверлее у этого NPC флаг readyToEscape стал true.