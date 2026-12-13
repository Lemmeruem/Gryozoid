CARD-007: Починка dev-панели (F5–F8), структура HallHistoryEntry с forced и HUD-подсказки
Цель: Разработчик может принудительно переключать залы клавишами F5–F8 с видимой подсказкой на экране и предупреждением для залов-заглушек, не сбрасывая при этом историю ротации.
Спека: SPEC_02_Hall_Selection_1.md (Версия: 2026-11-18) §3.2, §4 (п. 1–3), §7 (п. 2, 5, 7), §8; уточнение дизайнера к §4.1 (структура записи hallHistory с полями hall и forced) (только указанные пункты; остальное не трогать).
Зависит от: CARD-006.
Сделать:
 * В RunState.cs ввести сериализуемую структуру HallHistoryEntry ([System.Serializable]) с полями Hall hall и bool forced, и перевести RunState.hallHistory с List<Hall> на List<HallHistoryEntry> (согласно решению дизайнера по SPEC_02 §4.1).
 * Обновить HallSelector.cs так, чтобы при проверке повторов (CountTrailingSame и шаг 5 из SPEC_02 §3.2) читалось только поле entry.hall (записи с forced = true и forced = false для ротации равноправны), а шаг 6 добавлял запись с forced = false.
 * В CycleManager.ForceSelectHall(Hall hall) реализовать требования SPEC_02 §4 [✔️]:
   * Не сбрасывать историю ротации, а записывать принудительный выбор в State.hallHistory с forced = true (и обновлять State.currentHall + событие HallSelected).
   * Принудительный выбор зала, отсутствующего в GameConfig.enabledHalls (F7 Амфитеатр / F8 Лабиринт), разрешить только в редакторе или dev-сборке (UNITY_EDITOR || DEVELOPMENT_BUILD / Debug.isDebugBuild); при выборе такого зала показывать на HUD метку «DEV: зал-заглушка».
   * В dev-режиме (редактор / dev-сборка) вывести на HUD подсказку клавиш: F5 Пресс, F6 Трибунал, F7 Амфитеатр, F8 Лабиринт.
   * Игнорирование принудительного выбора при trialCompletedThisCycle == true оставить без изменений.
 * Обновить существующие EditMode-тесты в Assets/Editor/HallSelectorTests.cs под HallHistoryEntry и добавить явный тест для критерия SPEC_02 §7 п. 2: принудительная запись с forced = true сохраняется в hallHistory и учитывается при следующем вызове HallSelector.Select (включая запрет 3-го зала подряд после двух forced/смешанных записей).
Не делать (границы):
 * Не менять подписи дверей R2 («заперто» → «занято») — это CARD-008 (SPEC_02 §5).
 * Не трогать контроллеры испытаний (PressTrialController, TribunalTrialController), HallEntryTrigger, Door и не чинить баг повторного запуска зала на 2-м цикле — это вынесено в CARD-009.
* Не редактировать вручную YAML-файл Assets/GameConfig.asset и не создавать .asmdef.
Критерии готовности (проверяемые):
 * [ ] RunState.hallHistory хранит записи { hall, forced }; автоматический выбор пишет forced = false, ForceSelectHall пишет forced = true без очистки истории (SPEC_02 §4.1).
 * [ ] При выборе зала вне GameConfig.enabledHalls (F7/F8) в редакторе/dev-сборке на HUD отображается метка «DEV: зал-заглушка»; вне dev-режима выбор отключённого зала заблокирован (SPEC_02 §4.2).
 * [ ] В dev-режиме на экране видна подсказка клавиш F5 Пресс, F6 Трибунал, F7 Амфитеатр, F8 Лабиринт, а при пройденном сегодня испытании клавиши F5–F8 по-прежнему игнорируются (SPEC_02 §4.3).
 * [ ] Все EditMode-тесты в Assets/Editor/HallSelectorTests.cs (включая новый тест учёта forced = true в hallHistory) обновлены и проходят.
 * [ ] Числа и список enabledHalls берутся из GameConfig, не из кода.
 * [ ] Проект (Assembly-CSharp.csproj и Assembly-CSharp-Editor.csproj) компилируется без ошибок и новых предупреждений (dotnet build).
Сценарий ручной проверки (выполняет человек в Unity Editor; агенту — проверить компиляцию через dotnet build и логику тестов по коду, не запускать Play Mode): Запустить Window → General → Test Runner → EditMode → Run All (все тесты зелёные) → нажать Play → убедиться, что на HUD видна подсказка F5–F8 → нажать F5 (Пресс) и проверить в инспекторе CycleManager.State.hallHistory, что добавлена запись Press с forced = true без стирания предыдущей записи → нажать F7 (Амфитеатр) и убедиться, что на HUD появилась метка «DEV: зал-заглушка» → вернуть F5, пройти зал и проверить, что после завершения испытания нажатия F5–F8 игнорируются.
Если в спеке чего-то не хватает: остановись и верни вопрос в отчёте, не придумывай решение сам.