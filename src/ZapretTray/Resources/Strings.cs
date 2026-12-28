using System;

namespace ZapretTray
{
    /// <summary>Единственное место для пользовательских строк интерфейса.</summary>
    public static class Strings
    {
        public const string AppTitle = "Zapret Tray";
        public const string AlreadyRunning = "Zapret Tray уже запущен.\n\nНайдите его значок в области уведомлений.";

        // Меню трея
        public const string MenuOpenStatus = "Открыть статус";
        public const string MenuStart = "Запустить";
        public const string MenuStop = "Остановить";
        public const string MenuConfig = "ALT-конфиг";
        public const string MenuNoConfigs = "(конфиги не найдены)";
        public const string MenuRestartDiscord = "Перезапустить Discord";
        public const string MenuRemovePins = "Удалить пины из hosts";
        public const string MenuOpenFolder = "Открыть папку zapret";
        public const string MenuOpenLog = "Открыть лог";
        public const string MenuAbout = "О программе";
        public const string MenuExit = "Выход";
        public const string MenuChooseFolder = "Выбрать папку Flowseal…";

        // Подсказки иконки (лимит Windows — 63 символа)
        public const string TooltipBusyFormat = "Zapret: выполняется… {0}";
        public const string TooltipNotConfigured = "Zapret: не настроено";
        public const string TooltipConflict = "Zapret: конфликт процессов winws";
        public const string TooltipOff = "Zapret: выключен";
        public const string TooltipServiceFormat = "Zapret: управляется службой {0}";
        public const string TooltipServiceInstalledFormat = "Zapret: работает, служба {0} установлена";
        public const string TooltipUnknownConfig = "Zapret: работает, конфиг неизвестен";
        public const string TooltipMediaUnconfirmedFormat = "Zapret: работает, {0}, медиа не подтверждено";
        public const string TooltipEngineCodeFormat = "Zapret: работает, {0}, движок: код {1}";
        public const string TooltipEngineNotStartedFormat = "Zapret: работает, {0}, запуск движка не удался";
        public const string TooltipRestartCheckFormat = "Zapret: работает, {0}, нет данных о запуске";
        public const string TooltipRunningFormat = "Zapret: работает · {0} · запущен";

        // Заголовки и описания состояния
        public const string StatusBusyTitle = "Выполняется операция";
        public const string StatusBusyDescription = "Действия и выход заблокированы до завершения операции.";
        public const string StatusNotConfiguredTitle = "Не настроено";
        public const string StatusNotConfiguredDescription = "Папка Flowseal 2.0.0 не выбрана или не найдена.";
        public const string StatusConflictTitle = "Конфликт процессов winws";
        public const string StatusConflictDescription = "Запущено несколько процессов winws/winws2. Остановите лишние вручную.";
        public const string StatusOffTitle = "Bypass выключен";
        public const string StatusOffDescription = "Процессы winws/winws2 не найдены.";
        public const string StatusVpnTitle = "VPN/TUN: маршрут по умолчанию";
        public const string StatusVpnDescription = "VPN/TUN несёт маршрут по умолчанию. Обход и VPN могут мешать друг другу; трей не блокирует работу из-за VPN.";
        public const string StatusServiceTitleFormat = "Управляется службой {0}";
        public const string StatusServiceDescription = "Трей не останавливает службу и её процессы; ALT и остановка недоступны.";
        public const string StatusUnknownConfigTitle = "Работает, конфиг неизвестен";
        public const string StatusUnknownConfigDescription = "Bypass запущен внешним способом; какой .bat используется — неизвестно.";
        public const string StatusKnownTitleFormat = "Работает: {0}";
        public const string StatusKnownDescription = "Bypass запущен из трея, последний запуск движка завершился с кодом 0.";
        public const string StatusKnownMediaTitleFormat = "Работает: {0} — медиа не подтверждено";
        public const string StatusKnownMediaDescription = "Движок завершился с кодом 2: доступ к медиа Discord не подтверждён, но bypass запущен.";
        public const string StatusKnownCodeTitleFormat = "Работает: {0} — движок, код {1}";
        public const string StatusKnownCodeDescription = "Bypass запущен, но последний запуск движка завершился с ненулевым кодом. Откройте лог.";
        public const string StatusKnownNotStartedTitleFormat = "Работает: {0} — запуск движка не удался";
        public const string StatusKnownNotStartedDescription = "Bypass запущен, но последняя операция движка не стартовала. Откройте лог.";
        public const string StatusKnownRestartTitleFormat = "Работает: {0} — нет данных о запуске";
        public const string StatusKnownRestartDescription = "Конфиг восстановлен из active.json; запуск ALT движком в этой сессии не подтверждён.";
        public const string StatusKnownServiceTitleFormat = "Работает: {0} — служба {1} установлена";
        public const string StatusKnownServiceDescription = "Bypass запущен вручную, но установлена служба zapret. Трей не управляет службой; не допускайте второго bypass.";

        // Поля окна статуса
        public const string StatusWindowTitle = "Zapret Tray — статус";
        public const string StatusWindowTitleFormat = "Zapret Tray {0} — статус";
        public const string GroupState = "Состояние";
        public const string GroupActions = "Действия";
        // Секции шагов 2–3: каркас окна уже содержит их (скрытыми).
        public const string GroupChecks = "Проверки";
        public const string GroupUpdatesAndStartup = "Обновления и запуск";
        public const string GroupChecksPlaceholder = "Проверки Discord и YouTube появятся после шага 2.";
        public const string GroupUpdatesPlaceholder = "Автозапуск, обновления и цепочка появятся после шага 3.";
        public const string LabelProcesses = "Процессы winws/winws2:";
        public const string LabelControl = "Управление:";
        public const string LabelActiveConfig = "Запущенный конфиг:";
        public const string LabelSelectedConfig = "Выбранный ALT:";
        public const string LabelVpn = "VPN/TUN:";
        public const string LabelService = "Служба zapret:";
        public const string LabelHosts = "Пины в hosts:";
        public const string LabelLastRun = "Последний запуск движка:";
        public const string LabelOperation = "Операция:";
        public const string LabelLastLine = "Последняя строка лога:";
        public const string ValueNone = "—";
        public const string ValueNotRunning = "не запущен";
        public const string ValueManual = "вручную";
        public const string ValueServiceFormat = "служба {0}";
        public const string ValueConflict = "конфликт";
        public const string ValueConflictWithServiceFormat = "конфликт (есть процесс службы {0})";
        public const string ValueConfigManualFormat = "{0} (запущен из трея)";
        public const string ValueExternalUnknown = "неизвестен (внешний запуск)";
        public const string ValueConfigUndefined = "не определяется";
        public const string ValueProcessFormat = "{0} (PID {1}, запущен {2:dd.MM.yyyy HH:mm:ss})";
        public const string VpnNone = "не обнаружен";
        public const string VpnIdleFormat = "адаптер {0} активен, но не несёт маршрут по умолчанию";
        // 0.6.1: VPN — только предупреждение (жёлтая пометка «!»), работу не блокирует.
        public const string VpnDefaultWarnFormat = "! {0} — несёт маршрут по умолчанию";
        public const string VpnWarningHintFormat = "! VPN/TUN: {0} — несёт маршрут по умолчанию. Если VPN настроен только на отдельные приложения — обходу это не мешает; если Discord/YouTube не работают — выключите VPN или добавьте Discord/YouTube в исключения VPN-клиента";
        public const string VpnUnknown = "неизвестно (WMI недоступен)";
        public const string ServiceNotInstalled = "не установлена";
        public const string ServiceInstalledStopped = "установлена, остановлена (предупреждение)";
        public const string ServiceInstalledRunningFormat = "установлена, запущена (PID {0})";
        public const string HostsNotFound = "блок не найден";
        public const string HostsFoundFormat = "блок найден: строк с хостами — {0}, адресов — {1}{2}";
        public const string HostsMultipleFormat = " (блоков: {0})";
        public const string HostsNamesFormat = "; имена: {0}";
        public const string HostsErrorFormat = "не удалось прочитать: {0}";
        public const string LastRunNone = "в этой сессии не запускался";
        public const string LastRunFormat = "{0} · {1:dd.MM.yyyy HH:mm:ss} · код {2}";
        public const string LastRunNotStartedFormat = "{0} · {1:dd.MM.yyyy HH:mm:ss} · процесс не стартовал";
        public const string OperationElapsedFormat = "{0} · {1}";
        public const string NoEngineLine = "—";

        // Кнопки
        public const string ButtonStart = "Запустить";
        public const string ButtonStop = "Остановить";
        public const string ButtonRestartDiscord = "Перезапустить Discord";
        public const string ButtonRemovePins = "Удалить пины из hosts";
        public const string ButtonOpenFolder = "Открыть папку";
        public const string ButtonOpenLog = "Открыть лог";
        public const string ButtonChooseFolder = "Выбрать папку…";
        public const string ButtonClose = "Закрыть";
        public const string ButtonOk = "OK";
        public const string ButtonCancel = "Отмена";
        public const string ButtonSave = "Сохранить";
        public const string ButtonBrowse = "Обзор…";
        public const string LabelAltShort = "ALT-конфиг:";

        // Подсказки и причины недоступности
        public const string ReasonBusy = "Идёт операция. Действия и выход заблокированы до её завершения.";
        public const string ReasonNotConfigured = "Сначала выберите папку Flowseal 2.0.0.";
        public const string ReasonNoConfigs = "В папке Flowseal не найдено ни одного ALT-конфига (*.bat).";
        public const string ReasonNoSelected = "ALT-конфиг не выбран.";
        public const string ReasonServiceManagedFormat = "Недоступно: процесс управляется службой {0}.";
        public const string ReasonConflict = "Недоступно: конфликт процессов winws/winws2. Остановите лишние процессы вручную.";
        public const string ReasonStopServiceFormat = "Остановка недоступна: процесс управляется службой {0}. Службу трей не трогает.";
        public const string ReasonStopNoProcess = "Останавливать нечего: процессы winws/winws2 не запущены.";
        public const string ReasonNoPins = "Блок пинов в hosts не найден.";
        public const string ReasonHostsUnavailable = "Файл hosts недоступен для чтения.";
        public const string ReasonRestartDiscordBusy = "Идёт операция: перезапуск Discord недоступен до её завершения.";
        public const string ReasonBusyShort = "Идёт операция движка.";
        public const string StatusHintBusyFormat = "Идёт операция «{0}». Действия и выход заблокированы до завершения.";
        public const string StatusHintNotConfigured = "Выберите папку Flowseal 2.0.0, чтобы управлять bypass.";
        public const string StatusHintServiceFormat = "Остановка и запуск ALT недоступны: процесс управляется службой {0}. Трей не останавливает службу.";
        public const string StatusHintConflict = "Запуск ALT недоступен: обнаружено несколько процессов winws/winws2. Остановите лишние вручную.";
        public const string StatusHintSwitchFormat = "Запуск заменит работающий bypass на выбранный ALT: {0}.";
        public const string StatusHintServiceInstalledFormat = "Предупреждение: установлена служба {0}. Трей её не запускает и не останавливает.";
        public const string StatusHintReady = "Готово к работе.";

        // Подтверждения
        public const string ConfirmTitle = "Zapret Tray";
        public const string ConfirmDiscordRestart = "Открытый Discord будет перезапущен. Несохранённый текст в Discord может пропасть.\n\nПродолжить?";
        public const string ConfirmRestartDiscordButton = "Перезапустить открытый Discord?\n\nНесохранённый текст в Discord может пропасть.";
        public const string ConfirmRemovePins = "Удалить блок пинов из hosts?\n\nДвижок сделает резервную копию файла hosts и перезапустит открытый Discord, если он работает: несохранённый текст может пропасть.";
        public const string ConfirmRemovePinsNoDiscord = "Удалить блок пинов из hosts?\n\nДвижок сделает резервную копию файла hosts.";

        // Операции
        public const string OpLaunchFormat = "Запуск: {0}";
        public const string OpStop = "Остановка bypass";
        public const string OpRestartDiscord = "Перезапуск Discord";
        public const string OpRemovePins = "Удаление пинов из hosts";
        public const string OperationLaunchDisplayFormat = "Запуск ALT «{0}»";
        public const string OperationRemoveDisplay = "Удаление пинов из hosts";

        // Итоги операций
        public const string LaunchSuccessTitle = "Bypass запущен";
        public const string LaunchSuccessMessageFormat = "Выбранный ALT «{0}» запущен. Движок завершился с кодом 0.";
        public const string LaunchNotConfirmedTitle = "Запуск не подтверждён";
        public const string LaunchNotConfirmedNoChangeMessage = "Движок завершился с кодом 0, но набор процессов winws/winws2 не изменился. Выбранный конфиг не подтверждён.\n\nЛог: {0}";
        public const string LaunchNotConfirmedConflictMessage = "Bypass запущен, но конфиг не подтверждён: после запуска обнаружен конфликт процессов или процесс службы.\n\nЛог: {0}";
        public const string LaunchNoProcessTitle = "Bypass не запущен";
        public const string LaunchNoProcessMessage = "Движок завершился с кодом 0, но процесс winws/winws2 не появился. Это не считается успехом.\n\nЛог: {0}";
        public const string LaunchCode2Title = "Медиа Discord не подтверждено";
        public const string LaunchCode2ClaimedMessage = "Движок завершился с кодом 2: доступ к медиа Discord не подтверждён. Bypass запущен с выбранным ALT, но статус — с оговоркой.\n\nЛог: {0}";
        public const string LaunchCode2NoProcessMessage = "Движок завершился с кодом 2: доступ к медиа Discord не подтверждён, bypass не запущен.\n\nЛог: {0}";
        public const string LaunchCode2LiveMessage = "Движок завершился с кодом 2: доступ к медиа Discord не подтверждён. Процесс winws/winws2 запущен, но конфиг не подтверждён.\n\nЛог: {0}";
        public const string LaunchCode3Title = "Движок вернул код 3 (VPN/TUN)";
        public const string Code3VpnMessage = "VPN/TUN несёт маршрут по умолчанию, поэтому движок v1.12.0 вернул код 3 и ничего не менял — это ограничение движка, а не запрет трея.\n\nЕсли Discord/YouTube не работают — выключите VPN или настройте split tunneling для Discord/YouTube в VPN-клиенте и повторите действие. Автоматически обходить эту проверку движка трей не будет.\n\nЛог: {0}";
        public const string LaunchCode1Title = "Ошибка движка (код 1)";
        public const string LaunchCode1Message = "Движок завершился с кодом 1: ошибка аргументов, конфига, прав или записи hosts.\n\nЛог: {0}";
        public const string LaunchOtherCodeTitleFormat = "Ошибка движка (код {0})";
        public const string LaunchOtherCodeMessageFormat = "Движок завершился с кодом {0}.{1}\n\nЛог: {2}";
        public const string LaunchOtherCodeLiveNote = " Процесс winws/winws2 запущен; проверьте фактическое состояние и лог.";
        public const string LaunchStartFailedTitle = "Не удалось запустить движок";
        public const string LaunchStartFailedMessageFormat = "{0}\n\nПроверьте Windows PowerShell 5.1, ExecutionPolicy и AppLocker.\nЛог: {1}";
        public const string RemoveSuccessTitle = "Пины удалены";
        public const string RemoveSuccessMessage = "Блок пинов удалён из hosts. Движок сделал резервную копию и перезапустил открытый Discord, если он работал.";
        public const string RemoveStillPinnedTitle = "Пины остались в hosts";
        public const string RemoveStillPinnedMessage = "Движок завершился с кодом 0, но блок пинов всё ещё найден в hosts. Проверьте лог:\n\n{0}";
        public const string RemoveCode2MessageFormat = "Движок завершился с кодом 2: доступ к медиа Discord не подтверждён. Проверьте состояние hosts и лог.\n\nЛог: {0}";
        public const string StopSuccessTitle = "Bypass остановлен";
        public const string StopSuccessMessage = "Ручные процессы winws/winws2 завершены. Служба, hosts и last-config.txt не изменялись.";
        public const string StopNotRunningTitle = "Bypass уже остановлен";
        public const string StopNotRunningMessage = "Процессы winws/winws2 не запущены; ничего не изменено.";
        public const string StopRefusedServiceTitle = "Остановка недоступна";
        public const string StopRefusedServiceMessageFormat = "Процесс winws/winws2 управляется службой {0}. Трей не останавливает службу и её процессы; ничего не изменено.";
        public const string StopStillRunningTitle = "Не удалось остановить bypass";
        public const string StopStillRunningMessage = "Процессы winws/winws2 всё ещё запущены после ожидания. Завершите их вручную или проверьте права.";
        public const string StopErrorTitle = "Ошибка остановки";
        public const string StopErrorMessageFormat = "Не удалось остановить процессы: {0}";
        public const string DiscordNotRunningTitle = "Discord не запущен";
        public const string DiscordNotRunningMessage = "Среди Stable/PTB/Canary/Development нет запущенных клиентов. Трей не запускает закрытый Discord.";
        public const string DiscordRestartSuccessTitle = "Discord перезапущен";
        public const string DiscordRestartSuccessMessageFormat = "Перезапущены запущенные клиенты: {0}.";
        public const string DiscordRestartPartialTitle = "Discord перезапущен не полностью";
        public const string DiscordRestartAllFailedTitle = "Не удалось перезапустить Discord";
        public const string DiscordRestartPartialMessageFormat = "Перезапущены: {0}.\nНе удалось перезапустить: {1}.\n\n{2}";
        public const string DiscordMissingUpdaterFormat = "Не найден Update.exe для канала {0} — откройте Discord вручную.";
        public const string DiscordStartErrorFormat = "Не удалось запустить Update.exe для канала {0}: {1}";
        public const string DiscordNothingRestartedMessage = "Ни один запущенный клиент Discord не удалось перезапустить.";
        public const string DiscordChannelsListSeparator = ", ";

        // Первый запуск
        public const string FirstRunTitle = "Zapret Tray — первый запуск";
        public const string FirstRunAutostart = "Запускать трей при входе в Windows (создать задачу)";
        public const string FirstRunConnect = "Подключаться автоматически при запуске трея";
        public const string FirstRunSummary = "Автозапуск: {0}. Автоподключение: {1}.";
        public const string FirstRunExistingTask = "Проверьте состояние планировщика: существующие задачи не удалялись.";
        public const string SettingsWriteFailedTitle = "Настройки не сохранены";
        public const string FirstRunHeader = "Выберите папку Flowseal 2.0.0";
        public const string FirstRunDescription = "Нужна папка Flowseal/zapret-discord-youtube 2.0.0: в ней должны быть bin\\winws2.exe и ALT-конфиги general*.bat. Трей не ищет папку по диску.";
        public const string FirstRunDetected = "Трей запущен из папки Flowseal — она уже подставлена. Можно выбрать другую.";
        public const string FirstRunCorruptSettings = "Файл settings.json повреждён; подробности — в журнале приложения.";
        public const string FirstRunCorruptArchivedFormat = "Файл settings.json был повреждён и сохранён как резервная копия: {0}.";
        public const string FirstRunCorruptNotArchived = "Файл settings.json повреждён; сохранить резервную копию не удалось, файл оставлен на месте.";
        public const string FirstRunFolderLabel = "Папка Flowseal 2.0.0:";
        public const string FolderBrowserDescription = "Выберите папку Flowseal 2.0.0 (где лежат general.bat и bin\\winws2.exe)";
        public const string FirstRunInvalidTitle = "Неподходящая папка";
        public const string FirstRunInvalidFormat = "В папке нет bin\\winws2.exe или ALT-конфигов general*.bat.\n\n{0}";

        // О программе
        public const string AboutTitle = "О программе Zapret Tray";
        public const string AboutTitleFormat = "О программе Zapret Tray {0}";
        public const string AboutHeaderFormat = "Zapret Tray {0}";
        public const string AboutIndependent = "Автоматический однокнопочный подбор конфига (Discord + YouTube) для Flowseal/zapret-discord-youtube 2.0.0. Независимый проект, не является официальным продуктом Flowseal.";
        public const string AboutEngineFormat = "Движок: TestSoulja/discord-media-hosts-fix {0} (тег {1}), без изменений.\nСодержимое = v{0} (коммит {2}), вшитый файл с CRLF, sha256 {3}.";
        public const string AboutLicenseLabel = "Лицензия Zapret Tray (MIT) и уведомление движка:";
        public const string AboutResourceMissingFormat = "Не удалось прочитать встроенный ресурс: {0}";
        public const string AboutCombinedSeparator = "\r\n\r\n============================================================\r\n\r\n";

        // Оболочка и файлы
        public const string OpenFolderMissing = "Папка zapret не найдена.";
        public const string OpenLogMissing = "Логи движка ещё не создавались.";
        public const string ShellErrorTitle = "Zapret Tray";
        public const string ShellErrorFormat = "Не удалось открыть: {0}";
        public const string FolderChangedLogFormat = "Папка Flowseal: {0}";
        public const string ConfigSelectedLogFormat = "Выбран ALT: {0}";
        public const string UnexpectedErrorFormat = "Непредвиденная ошибка: {0}";

        // Ошибки движка/файлов
        public const string EnginePowerShellMissingFormat = "Не найден Windows PowerShell 5.1: {0}";
        public const string EngineLaunchFailedFormat = "Не удалось запустить powershell.exe: {0}";
        public const string EngineExtractFailedFormat = "Не удалось подготовить встроенный движок: {0}";
        public const string EngineResourceMissingFormat = "Во встроенных ресурсах нет {0}.";
        public const string EngineLogDirFailedFormat = "Не удалось создать папку логов: {0}";
        public const string EngineExitedNoOutput = "(процесс завершился без вывода)";
        public const string EngineLogHeader = "=== Zapret Tray: запуск движка ===";
        public const string EngineLogCommand = "Команда: {0}";
        public const string EngineLogStarted = "Начало (UTC): {0:o}";
        public const string EngineLogOutput = "--- Вывод (stdout/stderr) ---";
        public const string EngineLogResult = "--- Итог ---";
        public const string EngineLogExitCode = "Код выхода: {0}";
        public const string EngineLogNotStarted = "Код выхода: процесс не стартовал";
        public const string EngineLogFinished = "Окончание (UTC): {0:o}";
        public const string EngineLogDuration = "Длительность, мс: {0}";
        public const string EngineLogError = "Ошибка запуска: {0}";
        public const string EngineLogPrefixOut = "[stdout] ";
        public const string EngineLogPrefixErr = "[stderr] ";

        // Журнал приложения (app.log)
        public const string SettingsCorruptLog = "settings.json повреждён.";
        public const string SettingsCorruptArchivedLogFormat = "settings.json повреждён: файл сохранён как резервная копия — {0}.";
        public const string SettingsCorruptNotArchivedLogFormat = "settings.json повреждён, но сохранить резервную копию не удалось: {0}";
        public const string SettingsUnsupportedSchema = "Версия схемы settings.json не поддерживается этой версией Zapret Tray.";
        public const string SettingsUnsupportedSchemaLog = "settings.json не загружен: версия схемы не поддерживается. Файл оставлен без изменений, используются настройки по умолчанию.";
        public const string SettingsReadErrorFormat = "Не удалось прочитать settings.json: {0}";
        public const string SettingsReadErrorLogFormat = "{0}. Файл не изменён, используются настройки по умолчанию.";
        public const string SettingsArchiveErrorFormat = "Не удалось сохранить повреждённый settings.json в резервную копию: {0}";
        public const string SettingsChanged = "Настройки изменены извне. Перезапустите трей, чтобы загрузить изменения.";
        public const string SettingsCorruptNotArchived = "Повреждённый settings.json не удалось перенести в резервную копию.";
        public const string SettingsSaveErrorFormat = "Не удалось сохранить settings.json: {0}";
        public const string LaunchActiveSaveFailedMessage = "Bypass запущен, но не удалось сохранить active.json ({0}), поэтому конфиг не подтверждён.\n\nЛог: {1}";
        public const string EngineResultLogFormat = "Движок: {0}; старт={1}; код={2}; процессов winws={3}; лог={4}";
        // 0.6.3: при старт=False причина запуска (LaunchError) пишется в app.log.
        public const string EngineResultErrorLogSuffixFormat = "; ошибка={0}";
        public const string EngineLaunchErrorUnknown = "причина не указана";
        public const string StopResultLogFormat = "Остановка: {0}; завершено={1}; осталось={2}; служба={3}; ошибка={4}";
        public const string DiscordResultLogFormat = "Discord: запущены=[{0}]; перезапущены=[{1}]; нет Update.exe=[{2}]; ошибок={3}";

        // ======================= Версия 0.2.0: шаг 2, проверки, автоподбор, обновления =======================

        // Меню трея (шаг 2 и проверка обновлений)
        public const string MenuAutoSelect = "Подобрать автоматически";
        public const string MenuProbe = "Проверить";
        public const string MenuCheckUpdates = "Проверить обновления";
        public const string MenuUpdateInstallNextStep = "Установка — в следующем шаге";

        // Баннер вердикта
        public const string VerdictGreenTitle = "Всё работает";
        public const string VerdictYellowTitle = "Работает, но не всё";
        public const string VerdictRedTitle = "Не работает";
        public const string VerdictBlueTitleFormat = "Выполняется… {0}";
        public const string VerdictGrayTitle = "Не настроено";
        public const string VerdictNotConfiguredDescription = "Папка Flowseal 2.0.0 не выбрана или не найдена.";
        public const string VerdictOffDescription = "Обход выключен: процессы winws/winws2 не найдены.";
        public const string VerdictConflictDescriptionFormat = "Конфликт: запущено несколько процессов winws/winws2 (процессов: {0}). Остановите лишние вручную.";
        public const string VerdictConflictServiceDescriptionFormat = "Конфликт: служба {0} и ручной процесс winws/winws2 работают одновременно.";
        public const string VerdictGreenDescriptionFormat = "Bypass {0} · {1} · Discord-медиа OK · YouTube OK";
        public const string VerdictGreenDescriptionDohFormat = "Bypass {0} · {1} · Discord-медиа OK · YouTube (через DoH): OK";
        public const string VerdictDiscordFailedDescriptionFormat = "Discord-медиа не отвечает: {0}.";
        public const string VerdictDiscordPartialDescriptionFormat = "Discord-медиа отвечает частично: {0}.";
        public const string VerdictEngineErrorCodeDescriptionFormat = "Ошибка движка: код {0}. Откройте лог.";
        public const string VerdictEngineNotStartedDescription = "Ошибка движка: процесс не стартовал. Откройте лог.";
        public const string VerdictBusyDescriptionFormat = "{0} · действия и выход заблокированы до завершения";
        public const string VerdictBusyNoTitle = "Действия и выход заблокированы до завершения операции.";
        public const string VerdictSourceManual = "запущен из трея";
        public const string VerdictSourceAuto = "подобран автоматически";

        // Оговорки и причины (жёлтый/красный баннер)
        public const string RemarkVpnFormat = "VPN/TUN: {0} — несёт маршрут по умолчанию (обход и VPN могут мешать друг другу)";
        public const string RemarkServiceManagedFormat = "управляется службой {0}";
        public const string RemarkServiceInstalledFormat = "служба {0} установлена";
        public const string RemarkUnknownConfig = "конфиг неизвестен";
        public const string RemarkYoutubeLimitedFormat = "YouTube: ограничен — {0}";
        public const string RemarkYoutubePartialFormat = "YouTube: частично — {0}";
        public const string RemarkYoutubeFailedFormat = "YouTube: не отвечает — {0}";
        public const string RemarkYoutubeErrorFormat = "YouTube: проверка не удалась — {0}";
        public const string RemarkDiscordPartialFormat = "Discord-медиа: не отвечает {0} ({1})";
        public const string RemarkEngineCode2 = "движок: код 2 (медиа не подтверждено)";
        public const string RemarkEngineCode3 = "движок: код 3 (VPN)";
        public const string RemarkNoLaunchData = "запуск движка в этой сессии не подтверждён";
        public const string RemarkNotChecked = "проверки не выполнялись";
        public const string RemarkProbeStale = "результаты проверок устарели";
        public const string RemarkDiscordProbeErrorFormat = "проверка Discord не удалась: {0}";
        public const string RemarkYoutubeProbeErrorFormat = "проверка YouTube не удалась: {0}";
        public const string RemarkOffRunning = "обход выключен";
        public const string RemarkConflictProcesses = "конфликт процессов winws/winws2";
        public const string RemarkDiscordFailedFormat = "Discord-медиа не отвечает: {0}";

        // Подписи карточки «Что проверено»
        public const string CardChecksTitle = "Что проверено";
        public const string CardActionsTitle = "Действия";
        public const string CardUpdatesTitle = "Обновления и запуск";
        public const string CheckBypass = "Обход";
        public const string CheckConfig = "Конфиг";
        public const string CheckVpn = "VPN/TUN";
        public const string CheckService = "Служба zapret";
        public const string CheckHosts = "Пины hosts";
        public const string CheckDiscord = "Discord-медиа";
        public const string CheckYoutube = "YouTube (сайт, превью, видео)";
        public const string CheckDiscordVoice = "Discord-голос";
        public const string MarkOk = "✓";
        public const string MarkInfo = "i";
        public const string MarkWarn = "!";
        public const string MarkFail = "✕";
        public const string MarkNone = "—";
        public const string CheckBypassNotRunning = "не запущен";
        public const string CheckBypassNotConfigured = "не настроено";
        public const string CheckBypassSingleFormat = "{0}, PID {1}";
        public const string CheckBypassServiceFormat = "{0}, PID {1} · служба {2}";
        public const string CheckBypassConflictFormat = "конфликт: процессов {0}";
        public const string CheckBypassConflictServiceFormat = "конфликт: процессов {0}, есть процесс службы {1}";
        public const string CheckConfigSourceFormat = "{0} · {1}";
        public const string CheckConfigUnknown = "неизвестен (внешний запуск)";
        public const string CheckConfigNone = "неизвестен";
        public const string CheckConfigSelectedFormat = "выбран: {0}";
        public const string CheckConfigNoSelection = "не выбран";
        public const string CheckVpnNone = "не обнаружен";
        public const string CheckVpnIdleFormat = "{0} — без маршрута по умолчанию";
        public const string CheckVpnDefaultFormat = "{0} — несёт маршрут по умолчанию";
        public const string CheckVpnUnknown = "неизвестно (WMI недоступен)";
        public const string CheckServiceNotInstalled = "не установлена";
        public const string CheckServiceInstalledStopped = "установлена, остановлена";
        public const string CheckServiceInstalledRunningFormat = "установлена, запущена (PID {0})";
        public const string CheckServiceRunningBypassFormat = "управляет обходом (PID {0})";
        public const string CheckHostsNotFound = "блок не найден";
        // 0.5.1: найденный блок пинов — инфо-состояние (синяя «i»), не предупреждение.
        public const string CheckHostsFoundFormat = "блок найден: строк {0}, адресов {1} — можно удалить кнопкой „Удалить пины из hosts“";
        public const string CheckHostsFoundMultipleFormat = "блок найден: блоков {0}, строк {1}, адресов {2} — можно удалить кнопкой „Удалить пины из hosts“";
        public const string CheckHostsUnavailableFormat = "не удалось прочитать: {0}";
        public const string CheckDiscordOkFormat = "OK · HTTP {0} · {1} с";
        public const string CheckDiscordPartialFormat = "частично · HTTP {0} · {1} с";
        public const string CheckDiscordFailedFormat = "не отвечает ({0}) · HTTP {1} · {2} с";
        public const string CheckProbeErrorFormat = "ошибка: {0}";
        public const string CheckYoutubeOkFormat = "OK · HTTP {0} · {1} с";
        public const string CheckYoutubeLimitedFormat = "ограничен · HTTP {0} · {1} с";
        public const string CheckYoutubeFailedFormat = "не отвечает ({0}) · {1} с";
        public const string CheckYoutubeOkDohFormat = "OK (через DoH) · HTTP {0} · {1} с";
        public const string CheckYoutubeLimitedDohFormat = "ограничен (через DoH) · HTTP {0} · {1} с";
        // 1.1.0: строка YouTube с подпробами (сайт, превью, видео) — в статусе видно каждую.
        public const string CheckYoutubeDetailOkFormat = "OK · {0} · {1} с";
        public const string CheckYoutubeDetailOkDohFormat = "OK (через DoH) · {0} · {1} с";
        public const string CheckYoutubeDetailLimitedFormat = "ограничен · {0} · {1} с";
        public const string CheckYoutubeDetailLimitedDohFormat = "ограничен (через DoH) · {0} · {1} с";
        public const string CheckYoutubePartialFormat = "частично ({0}) · {1} с";
        public const string CheckYoutubePartialDohFormat = "частично (через DoH) ({0}) · {1} с";
        // 1.1.0: диагностика голоса Discord (DNS + TCP; UDP не проверяется).
        public const string CheckDiscordVoiceHint = "Проверяются DNS discord.media и TCP-порты 2053, 2083, 2087, 2096, 8443; UDP не проверяется. Только диагностика — на вердикт и автоподбор не влияет.";
        public const string CheckDiscordVoiceOkFormat = "OK · {0} · {1} · UDP не проверяется · {2} с";
        public const string CheckDiscordVoicePartialFormat = "частично · {0}: {1} · UDP не проверяется · {2} с";
        public const string CheckDiscordVoiceFailedDnsFormat = "не отвечает: DNS {0} — {1} · UDP не проверяется · {2} с";
        public const string CheckDiscordVoiceFailedTcpFormat = "не отвечает: {0} ({1}) · UDP не проверяется · {2} с";
        public const string CheckDiscordVoiceErrorFormat = "ошибка: {0} · UDP не проверяется";
        public const string ProbeDnsBothFailed = "DNS не разрешился (системный DNS и DoH)";
        public const string CheckNotRun = "не проверялось";
        public const string CheckStaleFormat = "устарело · было: {0}";
        public const string CheckProbeShortOk = "OK";
        public const string CheckProbeShortPartial = "частично";
        public const string CheckProbeShortFailed = "не отвечает";
        public const string CheckProbeShortLimited = "ограничен";
        public const string CheckProbeShortError = "ошибка";
        public const string CheckTimeCheckedFormat = "проверено {0:HH:mm:ss}";
        public const string CheckTimeStaleFormat = "устарело · {0:HH:mm:ss}";
        public const string CheckTimeNever = "—";

        // Кнопки и подсказки шага 2
        public const string ButtonAutoSelect = "Подобрать автоматически";
        public const string ButtonProbe = "Проверить";
        public const string ButtonCheckUpdates = "Проверить обновления";
        public const string HintAutoSelect = "Подберёт конфиг, где работают Discord и YouTube: кандидат движка, затем остальные ALT по порядку.";
        public const string HintUpdateInstallNextStep = "Установка — в следующем шаге";
        public const string HintStartSwitchFormat = "Запуск заменит работающий bypass на выбранный ALT: {0}.";
        public const string ReasonProbeBusy = "Идёт операция: проверка недоступна до её завершения.";
        public const string ReasonCheckUpdatesBusy = "Идёт операция: проверка обновлений недоступна до её завершения.";
        public const string ConfirmAutoSelectDiscord = "Автоподбор перезапустит открытый Discord и заменит работающий bypass подобранным ALT. Несохранённый текст в Discord может пропасть.\n\nКритерий — рабочий Discord-медиа И YouTube (сайт, превью и видео-хост). Проверяется кандидат движка, затем остальные ALT по порядку; перебор останавливается на первом подходящем.\n\nПродолжить?";
        public const string ConfirmAutoSelect = "Автоподбор переберёт ALT-конфиги и заменит работающий bypass подобранным ALT.\n\nКритерий — рабочий Discord-медиа И YouTube (сайт, превью и видео-хост). Проверяется кандидат движка, затем остальные ALT по порядку; перебор останавливается на первом подходящем.\n\nПродолжить?";

        // Операции шага 2
        public const string OpAutoSelect = "Автоподбор конфига";
        public const string OpProbe = "Проверка Discord и YouTube";
        public const string OpCheckUpdates = "Проверка обновлений";
        public const string OperationAutoSelectDisplay = "Автоподбор конфига";
        public const string ProbeSkippedBusyLog = "Проверка пропущена: предыдущая проверка ещё выполняется.";
        public const string ProbeLogFormat = "Проверки: Discord={0}; YouTube={1}; голос={2}; длительность={3} мс; ошибка={4}";

        // Итоги автоподбора
        public const string AutoSelectSuccessTitle = "Конфиг подобран";
        public const string AutoSelectSuccessMessageFormat = "Автоподбор выбрал ALT «{0}»: Discord-медиа OK и YouTube OK (сайт, превью, видео) (проверено конфигов: {1} из {2}). Конфиг сохранён в настройках и active.json.";
        public const string AutoSelectProgressFormat = "Автоподбор с YouTube: проверка ALT {0}/{1} — {2}";
        public const string AutoSelectProgressCandidate = "Автоподбор с YouTube: подбор кандидата движком…";
        public const string AutoSelectSuccessDiscordNotOkMessageFormat = "Автоподбор выбрал ALT «{0}», но проверка показала: Discord-медиа не OK. Перебор YouTube не запускался. Конфиг сохранён в настройках и active.json.";
        public const string AutoSelectYoutubeFailedTitle = "YouTube не работает ни на одном конфиге";
        public const string AutoSelectYoutubeFailedMessageFormat = "Discord OK, YouTube не работает ни на одном из {0} конфигов (проверено: {1}).\n\nОставлен рабочий Discord-конфиг ALT «{2}».";
        public const string AutoSelectYoutubeFailedRestoreFailedMessageFormat = "Discord OK, YouTube не работает ни на одном из {0} конфигов (проверено: {1}).\n\nВозврат на ALT «{2}» не подтверждён.";
        public const string AutoSelectFallbackNoteFormat = "Discord OK, YouTube не работает ни на одном из {0} конфигов (проверено: {1})";
        public const string AutoSelectCancelledTitle = "Автоподбор отменён";
        public const string AutoSelectCancelledMessageFormat = "Автоподбор отменён: проверено {0} из {1} конфигов ({2}). Оставлен рабочий Discord-конфиг ALT «{3}».";
        public const string AutoSelectCancelledEmptyCheckedMessageFormat = "Автоподбор отменён: проверено {0} из {1} конфигов. Оставлен рабочий Discord-конфиг ALT «{2}».";
        public const string AutoSelectCancelledRestoreFailedMessageFormat = "Автоподбор отменён: проверено {0} из {1} конфигов ({2}). Возврат на ALT «{3}» не подтверждён.";
        public const string AutoSelectCancelledRestoreFailedEmptyCheckedMessageFormat = "Автоподбор отменён: проверено {0} из {1} конфигов. Возврат на ALT «{2}» не подтверждён.";
        public const string AutoSelectCancelledNoWinnerFormat = "Автоподбор отменён: проверено {0} из {1} конфигов ({2}).";
        public const string AutoSelectCancelledNoWinnerEmptyCheckedFormat = "Автоподбор отменён: проверено {0} из {1} конфигов.";
        public const string AutoSelectRestoreFailedNoteFormat = "Не удалось подтвердить возврат на Discord-конфиг ALT «{0}».";
        public const string AutoSelectCancelPending = "Автоподбор: остановка текущей попытки…";
        private static bool EnglishUi
        {
            get { return System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "en"; }
        }
        public static string AutoSelectYoutubeCheck
        {
            get { return EnglishUi ? AutoSelectYoutubeCheckEn : "Учитывать YouTube при автоподборе"; }
        }
        public const string AutoSelectYoutubeCheckEn = "Include YouTube in automatic selection";
        public static string AutoSelectYoutubeSaveError
        {
            get { return EnglishUi ? AutoSelectYoutubeSaveErrorEn : "Не удалось сохранить настройку YouTube в settings.json: {0}"; }
        }
        public const string AutoSelectYoutubeSaveErrorEn = "Could not save the YouTube setting to settings.json: {0}";
        public const string YoutubeIgnored = "не учитывается (отключено в настройках)";
        public const string DiscordHint = "Подберёт первый ALT, где работает Discord-медиа. YouTube " + YoutubeIgnored + ".";
        public const string DiscordConfirm = "Автоподбор заменит работающий bypass подобранным ALT. " + DiscordHint + "\n\nПродолжить?";
        public const string DiscordConfirmRestart = "Открытый Discord будет перезапущен. Несохранённый текст может пропасть.\n\n" + DiscordConfirm;
        public const string DiscordProgress = "Автоподбор: проверка ALT {0}/{1} — {2}";
        public const string DiscordCandidate = "Автоподбор: поиск кандидата…";
        public const string DiscordCandidateLog = "Автоподбор: ALT «{0}» — Discord {1}";
        public const string DiscordSelection = "ALT {0} (Discord-медиа OK, проверено конфигов: {1} из {2})";
        public const string DiscordSaved = "Сохранённый ALT {0} работает (Discord OK) — оставлен";
        public const string DiscordWorking = "Discord-медиа работает";
        public const string DiscordDescription = "Bypass {0} · {1} · Discord-медиа OK";
        public const string AttemptTimeout = "Автоподбор: истекло время попытки";
        public const string AutoSelectCancelNotAvailable = "Отмена недоступна: автоподбор не выполняется.";
        public const string AutoSelectLogCancel = "Автоподбор: запрошена отмена";
        public const string AutoSelectLogStartFormat = "Автоподбор с YouTube: старт, конфигов в папке: {0}";
        public const string AutoSelectLogCandidateFormat = "Автоподбор с YouTube: кандидат движка «{0}» — Discord {1}, YouTube {2}";
        public const string AutoSelectLogEngineFailFormat = "Автоподбор с YouTube: движок не смог применить ALT «{0}»: {1}";
        public const string AutoSelectLogYoutubeFailFormat = "Автоподбор с YouTube: ALT «{0}» — Discord {1}, YouTube {2}";
        public const string AutoSelectLogSuccessFormat = "Автоподбор с YouTube: выбран ALT «{0}» (проверено {1} из {2})";
        public const string AutoSelectLogFallbackFormat = "Автоподбор с YouTube: Discord OK, YouTube не работает ни на одном из {0} конфигов (проверено: {1}); восстановлен ALT «{2}»";
        public const string AutoSelectLogFallbackRestoreFailedFormat = "Автоподбор с YouTube: Discord OK, YouTube не работает ни на одном из {0} конфигов (проверено: {1}); возврат на ALT «{2}» не подтверждён";
        public const string AutoSelectLogCancelledFormat = "Автоподбор с YouTube: отменён, проверено {0} из {1}; оставлен ALT «{2}»";
        public const string AutoSelectLogCancelledRestoreFailedFormat = "Автоподбор с YouTube: отменён, проверено {0} из {1}; возврат на ALT «{2}» не подтверждён";
        public const string ButtonCancelAutoSelect = "Отменить автоподбор";
        public const string AutoSelectNoProcessTitle = "Автоподбор не запустил bypass";
        public const string AutoSelectNoProcessMessage = "Движок завершился с кодом 0, но процесс winws/winws2 не появился. Это не считается успехом.\n\nЛог: {0}";
        public const string AutoSelectNoWinnerTitle = "Победитель автоподбора не подтверждён";
        public const string AutoSelectNoWinnerMessageFormat = "Движок завершился с кодом 0, но в last-config.txt не найден ALT из папки Flowseal ({0}). Фактическое состояние — в окне статуса.\n\nЛог: {1}";
        public const string AutoSelectNotConfirmedTitle = "Автоподбор не подтверждён";
        public const string AutoSelectNoChangeMessage = "Движок завершился с кодом 0, но набор процессов winws/winws2 не изменился — победитель не подтверждён.\n\nЛог: {0}";
        public const string AutoSelectConflictMessage = "Bypass запущен, но победитель не подтверждён: после автоподбора обнаружен конфликт процессов или процесс службы.\n\nЛог: {0}";
        public const string AutoSelectCode2LiveMessage = "Движок завершился с кодом 2: доступ к медиа Discord не подтверждён. Автоподбор не засчитан как успех; проверьте фактическое состояние и лог.\n\nЛог: {0}";
        public const string AutoSelectLastChoiceEmpty = "файл не найден или пуст";

        // Проверка обновлений (только проверка, без установки)
        public const string UpdatesFlowsealName = "Flowseal";
        public const string UpdatesTrayName = "Zapret Tray";
        public const string UpdateFlowsealNotChecked = "Flowseal: ещё не проверялось";
        public const string UpdateTrayNotChecked = "Zapret Tray: ещё не проверялось";
        public const string UpdateUpToDateFormat = "{0}: {1} — актуально";
        public const string UpdateAvailableFormat = "{0}: {1} → доступна {2}";
        public const string UpdateNoReleasesFormat = "{0}: релизов пока нет";
        public const string UpdateInstalledUnknownFormat = "{0}: установленная версия не определена, последняя — {1}";
        public const string UpdateInstalledUnknownNoReleaseFormat = "{0}: установленная версия не определена; релизов пока нет";
        public const string UpdateCheckErrorFormat = "{0}: не удалось проверить — {1}";
        public const string UpdateNetworkErrorFormat = "GitHub недоступен: {0}";
        public const string UpdateHttpErrorFormat = "GitHub ответил HTTP {0}";
        public const string UpdateBadJson = "не удалось разобрать ответ GitHub";
        public const string UpdateVersionUnparseable = "не удалось разобрать версию релиза";
        public const string UpdateCheckNoReleasesShort = "релизов пока нет";
        public const string UpdateDoneTitle = "Проверка обновлений";
        public const string UpdateErrorTitle = "Не удалось проверить обновления";
        public const string UpdateLogFormat = "Обновления: {0} | {1}";
        public const string UpdateTimeNotChecked = "ещё не проверялось";
        public const string UpdateTimeCheckedFormat = "проверено {0:HH:mm:ss}";

        // Оформление (окно статуса, «О программе», первый запуск)
        public const string StatusFooterFormat = "Zapret Tray {0} · движок v{1}";

        // Доступность (AccessibleName)
        public const string AccessibleBackdrop = "Фон окна";
        public const string AccessibleConfigCombo = "Выбранный ALT-конфиг";
        public const string AccessibleOpenLog = "Открыть последний лог движка";
        public const string AccessibleLicenseText = "Текст лицензий Zapret Tray и движка";

        // Подсказки иконки (шаг 2)
        public const string TooltipRunningFullFormat = "Zapret: работает · {0} · Discord OK · YouTube OK";
        public const string TooltipDiscordFailed = "Zapret: Discord медиа не отвечает";
        public const string TooltipDiscordPartial = "Zapret: Discord медиа отвечает частично";
        public const string TooltipNotChecked = "Zapret: работает, не проверено";
        public const string TooltipYoutubeAttention = "Zapret: Discord OK, YouTube требует внимания";
        public const string TooltipEngineNotStarted = "Zapret: запуск движка не удался";
        public const string TooltipEngineErrorFormat = "Zapret: ошибка движка (код {0})";

        // ======================= Шаг 3: автозапуск =======================
        public const string AutostartCheckBox = "Запускать Zapret Tray при входе в Windows (в фоне)";
        public const string MenuAutostart = "Запускать при входе в Windows";
        public const string AutoConnectCheckBox = "Автоподключать всё при старте (проверить/запустить обход, при неудаче автоподбор)";
        public const string AutostartRepairButton = "Пересоздать задачу";
        public const string AutostartStateEnabled = "Автозапуск включён: задача планировщика «Zapret Tray» запускает трей при входе в Windows с цепочкой.";
        public const string AutostartStateEnabledPassive = "Автозапуск включён: задача планировщика «Zapret Tray» запускает трей при входе в Windows без цепочки (только статус).";
        public const string AutostartStateMissingChainMessage = "Задача «Zapret Tray» запускает трей без --chain, хотя автоподключение при старте включено. Нажмите «Пересоздать задачу».";
        public const string AutostartStateUnexpectedChainMessage = "Задача «Zapret Tray» запускает трей с --chain, хотя автоподключение при старте выключено. Нажмите «Пересоздать задачу».";
        public const string AutostartStateOtherArgsFormat = "Задача планировщика «Zapret Tray» запускает трей с неожиданными аргументами: {0}. Нажмите «Пересоздать задачу».";
        public const string AutostartStateDisabled = "Автозапуск выключен.";
        public const string AutostartStateOtherPathFormat = "Задача планировщика указывает на другой путь: {0}. Включите автозапуск, чтобы пересоздать её для текущего exe.";
        public const string AutostartUnknownFormat = "Не удалось определить автозапуск: {0}";
        public const string AutostartNoResponse = "нет ответа от планировщика задач";
        public const string AutostartTimeout = "планировщик задач не ответил вовремя";
        public const string AutostartSchTasksMissingFormat = "не найден планировщик задач: {0}";
        public const string AutostartExitCodeFormat = "планировщик задач завершился с кодом {0}";
        public const string AutostartExitCodeDetailFormat = "планировщик задач завершился с кодом {0}: {1}";
        public const string AutostartXmlErrorFormat = "не удалось разобрать задачу планировщика: {0}";
        public const string AutostartErrorExeMissing = "не найден текущий exe ZapretTray.exe — автозапуск не создан";
        public const string AutostartErrorFormat = "Не удалось изменить автозапуск: {0}";
        public const string AutostartErrorVerifyEnableFormat = "Задача создана, но проверка не подтвердила её: {0}";
        public const string AutostartErrorVerifyDisable = "Не удалось подтвердить удаление задачи планировщика.";
        public const string AutostartEnabledTitle = "Автозапуск включён";
        public const string AutostartEnabledMessage = "Задача планировщика «Zapret Tray» создана: вход в Windows → ZapretTray.exe --chain, наивысшие права.";
        public const string AutostartEnabledPassiveMessage = "Задача планировщика «Zapret Tray» создана: вход в Windows → ZapretTray.exe без --chain (только статус), наивысшие права.";
        public const string AutostartSyncTitle = "Автозапуск обновлён";
        public const string AutostartSyncChainMessage = "Задача планировщика «Zapret Tray» пересоздана: вход в Windows → ZapretTray.exe --chain, наивысшие права.";
        public const string AutostartSyncPassiveMessage = "Задача планировщика «Zapret Tray» пересоздана: вход в Windows → ZapretTray.exe без --chain (только статус), наивысшие права.";
        public const string AutostartDisabledTitle = "Автозапуск выключен";
        public const string AutostartDisabledMessage = "Задача планировщика «Zapret Tray» удалена. Другие задачи и ключи не изменялись.";
        public const string AutostartFailedTitle = "Автозапуск не изменён";
        public const string AutostartLogFormat = "Автозапуск: {0}";
        public const string ReasonAutostartBusy = "Идёт операция: изменить автозапуск нельзя до её завершения.";
        // 0.6.0: настройки запуска по умолчанию и миграция старых settings.json.
        public const string AutoConnectLogFormat = "Автоподключение при старте: {0}";
        // 1.1.0: opt-in watchdog обрывов Discord (по умолчанию выключен; только уведомление, без автоперезапуска).
        public const string DiscordWatchdogCheckBox = "Watchdog обрывов Discord: раз в 7 минут и при смене сети проверять Discord-медиа и голос; только уведомление в трее, без автоперезапуска";
        public const string AccessibleDiscordWatchdogCheck = "Watchdog обрывов Discord: фоновая проверка Discord-медиа и голоса раз в 7 минут и при смене сети; только уведомление, без автоперезапуска";
        public const string ReasonDiscordWatchdogBusy = "Идёт операция: изменить watchdog Discord нельзя до её завершения.";
        public const string DiscordWatchdogToggleLogFormat = "Watchdog Discord: {0}";
        public const string DiscordWatchdogLogFormat = "Watchdog Discord: время={0:HH:mm:ss}; повод={1}; результат={2}; причина={3}; действие={4}";
        public const string DiscordWatchdogDueTimer = "таймер 7 мин";
        public const string DiscordWatchdogDueNetwork = "смена сети";
        public const string DiscordWatchdogResultOk = "ok";
        public const string DiscordWatchdogResultProblem = "проблема";
        public const string DiscordWatchdogActionNone = "не требуется";
        public const string DiscordWatchdogActionAlert = "уведомление в трее: предложено вручную запустить автоподбор или перезапустить обход; автоматических действий нет";
        public const string DiscordWatchdogActionAlertPinned = "уведомление в трее: предложено вручную проверить/перезапустить обход; закреплённый ALT не меняется; автоматических действий нет";
        public const string DiscordWatchdogActionCooldown = "уведомление подавлено (повтор не чаще раза в 30 минут)";
        public const string DiscordWatchdogActionBusy = "уведомление отложено: идёт другая операция";
        public const string DiscordWatchdogAlertTitle = "Discord: возможны обрывы";
        public const string DiscordWatchdogAlertTextFormat = "{0} (время {1:HH:mm}). Откройте Zapret Tray и нажмите «Подобрать автоматически» или «Запустить». Автоперезапуска нет.";
        public const string LaunchMigrationLog = "Настройки запуска: старый settings.json без полей — автозапуск и автоподключение включены по умолчанию.";
        public const string LaunchMigrationNotice = "Настройки запуска обновлены: автозапуск при входе в Windows и автоподключение при старте включены по умолчанию.";
        public const string LaunchDefaultsNotice = "Автозапуск при входе в Windows и автоподключение при старте включены по умолчанию.";
        public const string LaunchTaskCreatedSuffix = "Задача планировщика «Zapret Tray» создана.";
        public const string LaunchTaskPresentSuffix = "Задача планировщика «Zapret Tray» уже настроена.";
        public const string LaunchTaskUnknownSuffix = "Планировщик задач недоступен — задача не проверялась.";

        // ======================= Шаг 3: обновления =======================
        public const string ButtonCheckFlowseal = "Проверить обновление Flowseal";
        public const string ButtonCheckTrayUpdate = "Проверить обновление Zapret Tray";
        public const string ButtonRunChain = "Выполнить цепочку";
        public const string ButtonCancelChain = "Отменить цепочку";
        public const string MenuCheckFlowseal = "Проверить обновление Flowseal";
        public const string MenuCheckTrayUpdate = "Проверить обновление Zapret Tray";
        public const string MenuRunChain = "Выполнить цепочку";
        public const string OpCheckFlowseal = "Проверка обновления Flowseal";
        public const string OpCheckTrayUpdate = "Проверка обновления Zapret Tray";
        public const string OpFlowsealInstallFormat = "Обновление Flowseal: {0} → {1}";
        public const string OpSelfUpdateFormat = "Обновление Zapret Tray до {0}";
        public const string ReasonCheckFlowsealBusy = "Идёт операция: проверка обновления Flowseal недоступна до её завершения.";
        public const string ReasonCheckTrayBusy = "Идёт операция: проверка обновления Zapret Tray недоступна до её завершения.";
        public const string UpdateFlowsealInstalledFormat = "Flowseal: {0} → {1} — обновлено";
        public const string UpdateTrayInstalledFormat = "Zapret Tray: {0} → {1} — обновлено";
        public const string UpdateFlowsealInstalledUnknownFormat = "Flowseal: установленная версия не определена — обновление не предлагается";
        public const string UpdateFlowsealNoZip = "в релизе Flowseal нет .zip-архива";
        public const string UpdateFlowsealManyZipsFormat = "в релизе Flowseal несколько .zip-архивов ({0}) — неясно, какой основной";
        public const string UpdateDigestInvalidFormat = "некорректный digest ассета: {0}";
        public const string UpdateDigestMismatchFormat = "SHA-256 архива не совпадает с digest GitHub (ожидался {0}, получен {1})";
        public const string UpdateAssetUrlNotAllowedFormat = "ссылка на ассет не разрешена: {0}";
        public const string UpdateNoChecksums = "в релизе нет SHA256SUMS.txt — self-update не выполняется";
        public const string UpdateNoTrayExeAsset = "в релизе нет файла ZapretTray.exe";
        public const string UpdateChecksumMissingFormat = "в SHA256SUMS.txt нет суммы для {0}";
        public const string UpdateChecksumMismatchFormat = "SHA-256 {0} не совпадает: ожидался {1}, получен {2}";
        public const string UpdateExeNotPe = "скачанный ZapretTray.exe не является исполняемым файлом PE";
        public const string UpdateExeEmpty = "скачанный файл пуст";
        public const string UpdateFileSizeMismatchFormat = "размер скачанного файла ({0}) не совпадает с размером из релиза ({1})";
        public const string UpdateDownloadCancelled = "загрузка отменена";
        public const string UpdateDownloadHttpErrorFormat = "сервер ответил HTTP {0}";
        public const string UpdateRedirectDisallowedFormat = "редирект на посторонний хост отклонён: {0}";
        public const string UpdateRedirectTooMany = "слишком много редиректов";
        public const string UpdateUrlNotHttpsFormat = "разрешён только HTTPS: {0}";
        public const string UpdateUrlNotAllowedFormat = "хост не входит в список официальных GitHub-хостов: {0}";
        public const string UpdateNetworkErrorDetailFormat = "нет соединения с GitHub: {0}";
        public const string UpdateSizeUnknown = "размер не указан";
        public const string UpdateSizeFormat = "{0:0.0} МБ ({1:N0} Б)";
        public const string UpdateSizeBytesFormat = "{0:N0} Б";
        public const string UpdateFlowsealUpdatedTitle = "Flowseal обновлён";
        public const string UpdateFlowsealUpdatedMessageFormat = "Flowseal обновлён: {0} → {1}. Пользовательские файлы сохранены; бэкап: {2}.";
        public const string UpdateFlowsealWarnTitle = "Flowseal обновлён с замечаниями";
        public const string UpdateFlowsealRolledBackFormat = "Не удалось обновить Flowseal: {0}\n\nПапка Flowseal восстановлена из бэкапа: {1}";
        public const string UpdateFlowsealRollbackFailedFormat = "Не удалось обновить Flowseal: {0}\n\nНе удалось полностью восстановить папку из бэкапа — файлы папки могли остаться в промежуточном состоянии. Бэкап: {1}";
        public const string UpdateFlowsealCancelledTitle = "Обновление Flowseal отменено";
        public const string UpdateFlowsealCancelledMessage = "Ничего не изменено.";
        public const string UpdateFlowsealErrorTitle = "Не удалось обновить Flowseal";
        public const string UpdateFlowsealNotConfigured = "Папка Flowseal не выбрана или не подходит — обновление невозможно.";
        public const string UpdateFlowsealServiceRunningFormat = "обновление отменено: процесс winws/winws2 обслуживается службой {0}; служба не останавливается и не изменяется";
        public const string UpdateFlowsealServiceInstalledWarning = "Служба zapret установлена, но остановлена — обновление продолжается, служба не затрагивается.";
        public const string UpdateFlowsealStopFailedFormat = "не удалось остановить ручной bypass ({0})";
        public const string UpdateFlowsealBackupFailedFormat = "не удалось создать бэкап папки: {0}";
        public const string UpdateFlowsealVerifiedFormat = "Архив проверен, папка заменена; бэкап: {0}";
        public const string UpdateFlowsealRestartOk = "перезапуск bypass выполнен";
        public const string UpdateFlowsealRestartFailedFormat = "папка обновлена, но перезапуск bypass не удался: {0}";
        public const string UpdateFlowsealRestartFallbackFormat = "выбранный ALT исчез после обновления; выбран {0}";
        public const string UpdateFlowsealRestartLogFormat = "Перезапуск bypass после обновления: ALT «{0}»; старт={1}; код={2}; ошибка={3}";
        public const string UpdateTrayCheckTitle = "Проверка обновления Zapret Tray";
        public const string UpdateTrayUpdatedTitle = "Zapret Tray обновлён";
        public const string UpdateTrayUpdatedMessageFormat = "Zapret Tray обновлён до версии {0}. Новый процесс запущен.";
        public const string UpdateTrayHandoffBalloonFormat = "Zapret Tray обновлён до версии {0}";
        public const string UpdateTrayRolledBackFormat = "Не удалось обновить Zapret Tray: {0}\n\nТекущая версия восстановлена: {1}";
        public const string UpdateTrayRollbackFailedFormat = "Не удалось обновить Zapret Tray: {0}\n\nНе удалось вернуть прежний exe. Старый файл: {1}";
        public const string UpdateTrayErrorTitle = "Не удалось обновить Zapret Tray";
        public const string UpdateTrayCancelledTitle = "Обновление Zapret Tray отменено";
        public const string UpdateTrayCancelledMessage = "Текущая версия не изменена.";
        public const string UpdateTrayHandoffTimeout = "новый процесс не подал сигнал готовности вовремя";
        public const string UpdateTrayHandoffExited = "новый процесс завершился до готовности";
        public const string UpdateTrayHandoffStartFailedFormat = "не удалось запустить новый процесс: {0}";
        public const string UpdateTrayOldDeleteFailedFormat = "не удалось удалить старый файл .old: {0}";
        public const string UpdateTrayFolderNotWritableFormat = "папка с exe недоступна для записи: {0}";
        public const string UpdateTrayLeaseMissing = "single-instance мьютекс недоступен для передачи управления";
        public const string UpdateTraySwapFailedFormat = "не удалось заменить exe: {0}";
        public const string UpdateTrayExeMissingFormat = "текущий exe не найден: {0}";
        public const string UpdateTrayRenameOldFailedFormat = "не удалось переименовать текущий exe в .old: {0}";
        public const string UpdateLogFlowsealInstallFormat = "Обновление Flowseal: {0}";
        public const string UpdateLogSelfInstallFormat = "Обновление Zapret Tray: {0}";
        public const string UpdateLogLineFormat = "[{0}] {1}";
        public const string UpdateChangesTitle = "Обновления";
        public const string UpdateStateChangedTitle = "Обновление";
        public const string UpdateRestartTitle = "Bypass перезапущен";

        // ======================= Шаг 3: диалоги подтверждения =======================
        public const string DialogFlowsealUpdateTitle = "Обновление Flowseal";
        public const string DialogSelfUpdateTitle = "Обновление Zapret Tray";
        public const string DialogFlowsealHeader = "Установить обновление Flowseal?";
        public const string DialogSelfUpdateHeader = "Установить обновление Zapret Tray?";
        public const string DialogLabelCurrent = "Текущая версия:";
        public const string DialogLabelNew = "Новая версия:";
        public const string DialogLabelFile = "Файл:";
        public const string DialogLabelSize = "Размер:";
        public const string DialogLabelSource = "Источник:";
        public const string DialogLabelDigest = "SHA-256 (digest):";
        public const string DialogLabelPlan = "Что будет сделано:";
        public const string DialogButtonYes = "Да";
        public const string DialogButtonNo = "Нет";
        public const string DialogDefaultNoHint = "По умолчанию выбрано «Нет»: без вашего согласия ничего не скачивается и не меняется.";
        public const string DialogFlowsealPlan = "1. Скачивание архива Flowseal во временную папку.\n2. Проверка SHA-256 (digest), целостности ZIP, структуры и версии.\n3. Полный бэкап папки Flowseal.\n4. Остановка только ручного bypass (служба не трогается).\n5. Замена файлов с сохранением пользовательских lists\\*-user.txt и last-config.txt.\n6. Перезапуск bypass, если он работал (при отдельном обновлении).";
        public const string DialogSelfUpdatePlan = "1. Скачивание ZapretTray.exe и SHA256SUMS.txt.\n2. Проверка SHA-256 и PE-заголовка.\n3. Замена exe через ZapretTray.exe.old.\n4. Перезапуск трея; при неудаче — возврат прежнего exe.";

        // ======================= Шаг 3: цепочка =======================
        public const string ChainStepUpdates = "Обновления";
        public const string ChainStepChecks = "Проверки Discord и YouTube";
        public const string ChainStepAutoSelect = "Автоподбор";
        public const string ChainStepLaunch = "Запуск нужного конфига";
        public const string OpChain = "Цепочка: обновления → проверки → автоподбор → запуск";
        public const string OpChainStepFormat = "Цепочка · шаг {0}/{1}: {2}";
        public const string ChainProgressFormat = "Шаг {0}/{1}: {2}";
        public const string ChainCancelPending = "Отмена цепочки…";
        public const string ChainLastFormat = "Итог цепочки: {0}";
        public const string ChainDisabledReasonBusy = "Идёт операция: цепочка недоступна до её завершения.";
        public const string ChainDisabledReasonNotConfigured = "Сначала выберите папку Flowseal 2.0.0.";
        public const string ChainCancelNotAvailable = "Отмена недоступна: цепочка не выполняется.";
        public const string ChainFlowsealUpdatedFormat = "обновлён {0} → {1}";
        public const string ChainFlowsealNoChange = "без изменений";
        public const string ChainFlowsealDeclined = "без изменений (отменено пользователем)";
        public const string ChainFlowsealUnavailableFormat = "без изменений ({0})";
        public const string ChainFlowsealErrorFormat = "без изменений (ошибка: {0})";
        public const string ChainTrayUpdatedFormat = "обновлён до {0}";
        public const string ChainAltFormat = "ALT {0}";
        public const string ChainAltNotNeeded = "ALT не менялся";
        public const string ChainAutoSelectBlockedServiceFormat = "служба {0} управляет процессом — автоподбор не запускался";
        public const string ChainAutoSelectBlockedConflict = "конфликт процессов winws/winws2 — автоподбор не запускался";
        public const string VpnWarnLogFormat = "VPN/TUN: {0} — несёт маршрут по умолчанию (предупреждение, не блокирует)";
        public const string ChainAutoSelectFailedFormat = "автоподбор не подтверждён: {0}";
        public const string ChainLaunchDeclined = "запуск выбранного ALT отменён пользователем";
        public const string ChainLaunchFormat = "ALT {0}";
        public const string ChainDiscordOk = "OK";
        public const string ChainDiscordNotOkFormat = "не OK ({0})";
        public const string ChainDiscordUnknown = "не проверено";
        public const string ChainYoutubeOk = "OK";
        public const string ChainYoutubeOkDoh = "OK (через DoH)";
        public const string ChainYoutubeLimitedFormat = "ограничен ({0})";
        public const string ChainReasonYoutubeNotOkFormat = "YouTube (сайт) не работает: {0}";
        public const string ChainAutoSelectYoutubeOkFormat = "ALT {0} (Discord + YouTube OK, проверено конфигов: {1} из {2})";
        public const string ChainAutoSelectYoutubeFailedFormat = "ALT {0} (Discord OK, YouTube не OK ни на одном из {1} конфигов)";
        public const string ChainAutoSelectCancelledFormat = "отменено во время автоподбора (проверено {0} из {1})";
        public const string ChainYoutubeNotOkFormat = "не OK ({0})";
        public const string ChainYoutubeUnknown = "не проверено";
        public const string ChainSummaryFormat = "Flowseal: {0} · Zapret Tray: {1} · {2} · Discord {3} · YouTube {4}";
        public const string ChainCancelledTitle = "Цепочка отменена";
        public const string ChainCancelledMessageFormat = "Цепочка остановлена пользователем. {0}";
        public const string ChainDoneTitle = "Цепочка выполнена";
        public const string ChainDoneWarningTitle = "Цепочка завершена с замечаниями";
        public const string ChainFailedTitle = "Цепочка не выполнена";
        public const string ChainNotConfiguredMessage = "Папка Flowseal не выбрана — цепочка не запускалась.";
        public const string ChainLogFormat = "Цепочка: шаг {0} — {1}";
        public const string ChainLogSummaryFormat = "Цепочка: итог — {0}";
        public const string ChainLogResume = "Цепочка: продолжение после self-update с шага проверок";
        public const string ChainLogCancel = "Цепочка: запрошена отмена";
        public const string ChainLogCorrupt = "Цепочка: chain.json повреждён — файл удалён.";
        public const string ChainLogSaved = "Цепочка: chain.json сохранён (nextStep=checks, selfUpdateDone=true)";
        public const string ChainLogDeleted = "Цепочка: chain.json удалён.";
        public const string ChainReasonAutoSelectCode2 = "движок автоподбора завершился с кодом 2 — Discord-медиа не подтверждён";
        public const string ChainReasonAutoSelectNoProcess = "автоподбор завершился без живого процесса winws/winws2";
        public const string ChainReasonAutoSelectNoWinner = "победитель автоподбора не найден в last-config.txt";
        public const string ChainReasonAutoSelectCode3 = "движок вернул код 3 (VPN/TUN несёт маршрут по умолчанию) — автоподбор остановлен";
        public const string ChainReasonLaunchCode3 = "движок вернул код 3: VPN/TUN несёт маршрут по умолчанию";
        public const string ChainReasonAutoSelectErrorFormat = "ошибка движка автоподбора: {0}";
        public const string ChainReasonAutoSelectStartFailedFormat = "движок автоподбора не запустился: {0}";
        public const string ChainReasonProbeFailedFormat = "проверка Discord/YouTube не выполнена: {0}";
        public const string ChainReasonDiscordNotOkFormat = "Discord-медиа не OK ({0})";
        public const string ChainReasonLaunchFailedFormat = "запуск выбранного ALT не удался: {0}";
        public const string ChainReasonNotConfigured = "папка Flowseal не настроена";
        public const string ChainDiscordRestartConfirmFormat = "Цепочка запустит выбранный ALT «{0}» через движок. Открытый Discord будет перезапущен; несохранённый текст может пропасть.\n\nПродолжить?";
        public const string ChainResumeInfoFormat = "Продолжение после self-update: обновления уже проверены.";
        public const string AccessibleAutostartCheck = "Запускать Zapret Tray при входе в Windows (в фоне)";
        public const string AccessibleAutoConnectCheck = "Автоподключать всё при старте (проверить/запустить обход, при неудаче автоподбор)";

        // ======================= Шаг 3: дополнительные строки сервисов =======================
        public const string AutostartSchedulerUnavailable = "планировщик задач недоступен";
        public const string AutostartBusyTitle = "Изменение автозапуска";
        public const string UpdateFlowsealCheckTitle = "Проверка обновления Flowseal";
        public const string UpdateFlowsealNoChangeTitle = "Обновление Flowseal не требуется";
        public const string UpdateTrayNoChangeTitle = "Обновление Zapret Tray не требуется";
        public const string UpdateFlowsealZipInvalidFormat = "архив Flowseal повреждён или не является ZIP: {0}";
        public const string UpdateFlowsealZipTooBig = "архив Flowseal слишком большой или содержит слишком много файлов";
        public const string UpdateFlowsealZipStructure = "в архиве нет структуры Flowseal (bin\\winws2.exe, service.bat, general*.bat)";
        public const string UpdateFlowsealZipVersionFormat = "версия в архиве ({0}) не совпадает с ожидаемой ({1})";
        public const string UpdateFlowsealVerifyFailedFormat = "проверка после замены не прошла: {0}";
        public const string UpdateFlowsealRollbackFailedDetailFormat = "откат не удался: {0}";
        public const string UpdateFlowsealRestartNoConfigs = "нет ALT-конфигов для перезапуска";
        public const string UpdateFlowsealRestartCodeFormat = "движок завершился с кодом {0}";
        public const string UpdateFlowsealRestartNotStartedFormat = "движок не запустился: {0}";
        public const string UpdateFlowsealRestartLogAltFormat = "Перезапуск bypass после обновления: ALT «{0}»; старт={1}; код={2}; ошибка={3}";
        public const string UpdateErrorUnsafePathFormat = "недопустимый путь: {0}";
        public const string UpdateErrorReparseFormat = "ссылка или точка повторной обработки запрещены: {0}";
        public const string UpdateTraySelfCheckOnly = "Проверка обновления Zapret Tray";
        public const string UpdateCheckedSizeFormat = "Размер: {0}";
        public const string UpdateTrayNoChecksumsFormat = "Zapret Tray: {0} → доступна {1}, но в релизе нет SHA256SUMS.txt — self-update не выполняется";
        public const string UpdateTrayPlanMissing = "обновление Zapret Tray не подготовлено";
        public const string UpdateTrayLeaseReacquireFailed = "не удалось вернуть single-instance мьютекс после отката";
        public const string UpdateLogReadySignaled = "Новый процесс подал сигнал готовности; старый файл .old удаляется.";
        public const string UpdateLogLeaseReleased = "Мьютекс single-instance освобождён перед запуском нового процесса.";
        public const string UpdateLogLeaseReacquired = "Мьютекс single-instance возвращён после отката.";
        public const string UpdateLogRollbackFormat = "Откат: {0}";
        public const string UpdateNoReleasesFormatTray = "Zapret Tray: релизов пока нет";
        public const string UpdateDownloadingFormat = "Скачивание: {0}";
        public const string UpdateDownloadedFormat = "Скачано: {0} ({1} Б)";
        public const string UpdateChecksumVerifiedFormat = "SHA-256 {0} подтверждён: {1}";
        public const string UpdateExeSwapFormat = "Замена exe: {0} → {1} → {2}";
        public const string UpdateLaunchNewFormat = "Запуск нового процесса: {0} {1}";
        public const string UpdateHandoffOkFormat = "Готовность нового процесса получена за {0} мс";
        public const string ChainTrayNoChange = "без изменений";
        public const string ChainTrayDeclined = "без изменений (отменено пользователем)";
        public const string ChainTrayUnavailableFormat = "без изменений ({0})";
        public const string ChainTrayErrorFormat = "без изменений (ошибка: {0})";
        public const string ChainFlowsealCancelled = "без изменений (загрузка отменена)";
        public const string ChainTrayCancelled = "без изменений (загрузка отменена)";
        public const string ChainLaunchFailedFormat = "ALT {0} не запущен: {1}";
        public const string ChainFlowsealResumed = "без изменений (продолжение после self-update)";
        public const string ChainTrayResumedFormat = "обновлён до {0} (продолжение)";
        public const string UpdateChainSaveFailedFormat = "не удалось сохранить chain.json: {0}";
        public const string UpdateTrayConfirmHeader = "Установить обновление Zapret Tray?";
        public const string ChainFlowsealInstalledUnknown = "без изменений (установленная версия не определена)";
        public const string UpdateFlowsealDeclinedMessage = "Обновление Flowseal не установлено: вы выбрали «Нет».";
        public const string UpdateTrayDeclinedMessage = "Обновление Zapret Tray не установлено: вы выбрали «Нет».";
        public const string UpdateFlowsealRestartedOk = "Bypass перезапущен с выбранным ALT.";
        public const string UpdateFlowsealCurrentVersionFormat = "Установленная версия Flowseal: {0}";
        public const string UpdateTrayCurrentVersionFormat = "Текущая версия Zapret Tray: {0}";
        public const string AutostartRepairHint = "Задача планировщика указывает на другой exe или неверные аргументы — нажмите «Пересоздать задачу» для текущего файла и режима запуска.";
        public const string UpdateChainLastSummary = "Последняя цепочка: {0}";
        public const string UpdateTrayRowUpdatedFormat = "Zapret Tray: {0} → {1} — обновлено";
        public const string ChainLaunchConfirmFormat = "Цепочка запустит выбранный ALT «{0}» через движок. Продолжить?";
        public const string UpdateFlowsealRowUpdatedFormat = "Flowseal: {0} → {1} — обновлено";

        // ======================= 0.5.0: автозапуск автоподбора при старте =======================
        public const string OpStartupAutoSelect = "Автозапуск: проверка и автоподбор ALT";
        public const string StartupDiscordNotOkReason = "Discord-медиа не отвечает";
        public const string StartupFlowLogStart = "Автозапуск при старте: начало (закреплённый → сохранённый → автоподбор)";
        public const string StartupFlowLogPrefix = "Автозапуск при старте: ";
        public const string StartupFlowLogPinnedOkFormat = "закреплённый ALT {0} работает (YouTube: {1})";
        public const string StartupFlowLogSavedOkFormat = "сохранённый ALT {0} работает (Discord и YouTube OK) — оставлен";
        public const string StartupPinnedNotFoundFormat = "Закреплённый ALT «{0}» не работает: не найден в папке Flowseal. Автоподбор не запускался.";
        public const string StartupPinnedFailedFormat = "Закреплённый ALT {0} не работает: {1}. Автоподбор не запускался.";
        public const string StartupFlowDeclinedReason = "Автоподбор отменён: перезапуск открытого Discord не подтверждён.";
        public const string StartupSavedFailedNoteFormat = "сохранённый ALT {0} не сработал ({1})";
        public const string StartupFlowCancelledReason = "Автоподбор отменён пользователем.";
        public const string StartupAutoSelectFailedFormat = "Автоподбор не подтверждён: {0}";
        public const string StartupNotConfirmedNotice = "Автоподбор не подтвердил Discord — перебор не запускался.";
        public const string StartupDiscordRestartTitle = "Перезапуск Discord";
        public const string StartupDiscordRestartHeader = "Перезапустить Discord?";
        public const string StartupDiscordRestartQuestion = "Zapret Tray перезапустит Discord, чтобы подобрать/запустить конфиг. Продолжить?";
        public const string StartupDiscordConfigChoiceFormat = "ALT {0}";
        public const string ChainPinnedAlreadyRunningFormat = "закреплённый ALT {0} уже работает — проверен";
        public const string ChainSavedAlreadyRunningFormat = "сохранённый ALT {0} уже работает — проверен";

        // ======================= 0.6.3: живой сохранённый ALT, причины решений =======================
        public const string StartupFlowLogLiveFoundFormat = "найден живой bypass {0} (PID {1}); конфиг: {2}";
        public const string StartupFlowLogNoLiveFormat = "живой bypass winws/winws2 не найден ({0})";
        public const string StartupFlowLogLiveMatchedFormat = "живой процесс {0} (PID {1}) совпал с ALT {2} (источник: {3}) — сначала проверка Discord и YouTube без перезапуска";
        public const string StartupFlowLogLiveProbeFailedRestartFormat = "живой процесс {0} (PID {1}) совпал с ALT {2}, но проверка не OK ({3}) — перезапуск через движок";
        public const string StartupFlowLogLiveProbeFailedAutoFormat = "живой процесс {0} (PID {1}) совпал с ALT {2}, но проверка не OK ({3}) — автоподбор перезапустит bypass через движок";
        public const string StartupYoutubeNotOkReason = "YouTube не отвечает";
        public const string ActiveClearedLogFormat = "active.json сброшен: {0}";
        public const string StartupFlowLogLiveMismatchRunningFormat = "живой процесс {0} (PID {1}) не совпал с ALT {2}: работает ALT {3} (источник: {4}) — перезапуск через движок";
        public const string StartupFlowLogLiveMismatchUnknownFormat = "живой процесс {0} (PID {1}) не совпал с ALT {2}: {3} — перезапуск через движок";
        public const string StartupFlowLogNoLiveRestartFormat = "живой процесс не найден ({1}) — запуск ALT {0} через движок";
        public const string ActiveAlreadyMatchesLogFormat = "active.json уже соответствует живому запуску ALT {0} — оставлен без изменений";
        public const string ActiveRestoredFromLiveLogFormat = "active.json восстановлен для живого ALT {0} — движок не запускался";

        // ======================= 0.5.0: ручная фиксация ALT (pin) =======================
        public const string MenuPinAltFormat = "Закрепить ALT «{0}»";
        public const string MenuUnpinAlt = "Снять закрепление";
        public const string PinCheckBox = "Закрепить этот ALT";
        public const string AccessiblePinCheck = "Закрепить выбранный ALT";
        public const string PinnedLineFormat = "Закреплён: {0} — автоподбор его не меняет";
        public const string PinnedDialogTitle = "Закрепление ALT";
        public const string PinnedQuestionChangeHeader = "Сменить закреплённый ALT?";
        public const string PinnedQuestionChangeFormat = "Сменить закреплённый ALT на «{0}»?";
        public const string PinnedQuestionAutoSelectHeader = "Снять закрепление и подобрать?";
        public const string PinnedQuestionAutoSelectFormat = "ALT {0} закреплён. Снять закрепление и подобрать?";
        public const string PinnedLogSetFormat = "Закреплён ALT: {0}";
        public const string PinnedLogCleared = "Закрепление ALT снято";
        public const string PinNotFoundFormat = "ALT «{0}» не найден в папке Flowseal.";
        public const string PinnedBadgePrefix = "Закреплён: ";

        // ======================= 0.5.0: короткие подписи статуса для tooltip =======================
        public const string TooltipShortBusy = "Выполняется";
        public const string TooltipShortNotConfigured = "Не настроено";
        public const string TooltipShortConflict = "Конфликт";
        public const string TooltipShortOff = "Выключен";
        public const string TooltipShortAttention = "Внимание";
        public const string TooltipShortRunning = "Работает";
        public const string TooltipShortError = "Ошибка";

        // ======================= 0.5.0: собственные тёмные модальные диалоги =======================
        public const string DialogButtonOk = "OK";
        public const string DialogConfirmTitle = "Подтверждение";
        public const string DialogDefaultNoConfirmHint = "По умолчанию выбрано «Нет».";
        public const string DialogDefaultOkHint = "Enter или Esc — закрыть.";
        public const string AccessibleDialogMessage = "Текст сообщения";
        public const string AccessibleDialogHeading = "Заголовок сообщения";
        public const string AccessibleDialogIconError = "Ошибка";
        public const string AccessibleDialogIconWarning = "Предупреждение";
        public const string AccessibleDialogIconInfo = "Сообщение";
        public const string AccessibleDialogIconQuestion = "Вопрос";

        // ======================= 1.1.0: диагностика и починка hosts =======================
        public const string MenuFixHosts = "Исправить hosts";
        public const string MenuRestoreHosts = "Вернуть hosts из резервной копии";
        public const string MenuUpdateHostsFlowseal = "Обновить hosts Flowseal";
        public const string ButtonFixHosts = "Исправить hosts";
        public const string ButtonRestoreHosts = "Вернуть hosts из резервной копии";
        public const string ButtonUpdateHostsFlowseal = "Обновить hosts Flowseal";
        public const string HostsReminderCheckBox = "Больше не напоминать о hosts";
        public const string AccessibleHostsReminderCheck = "Больше не напоминать о записях hosts, которые мешают обновлению Flowseal и пинам Discord";
        public const string HostsFixDialogTitle = "Записи в hosts";
        public const string HostsFixDialogHeading = "Найдены записи в hosts, которые мешают обновлению Flowseal и Discord";
        public const string HostsFixDialogMessageFormat = "Найдено: raw.githubusercontent.com — {0}, чужие/устаревшие пины ytimg/ggpht вне блока движка — {1}.\n\nИсправить? Резервная копия будет сохранена.";
        public const string HostsProblemsShortFormat = "проблемные записи: raw.githubusercontent.com — {0}, пины ytimg/ggpht — {1} — можно исправить кнопкой „Исправить hosts“";
        public const string HostsProblemsNoBlockFormat = "проблемные записи: raw.githubusercontent.com — {0}, пины ytimg/ggpht — {1} — можно исправить кнопкой „Исправить hosts“";
        public const string HostsProblemsDetailFormat = "проблемные записи: raw.githubusercontent.com — {0}, пины ytimg/ggpht — {1}";
        public const string HostsProblemsHint = "Записи raw.githubusercontent.com ломают обновление Flowseal, чужие/устаревшие пины ytimg.com/ggpht.com мешают пинам Discord. Исправление удалит только эти строки вне блока движка и сохранит резервную копию hosts.";
        public const string HostsBlockAndProblemsFormat = "{0}; {1}";
        public const string HostsFixDialogReminderHint = "Галочка «Больше не напоминать о hosts» отключает только это напоминание; предупреждение в окне и кнопка «Исправить hosts» остаются.";
        public const string ReasonHostsNoProblems = "Проблемных записей в hosts не найдено.";
        public const string ReasonHostsNoBackup = "Резервная копия hosts не найдена.";
        public const string ReasonHostsNoBlockForBackup = "";
        public const string OpFixHosts = "Исправление hosts";
        public const string OperationFixHostsDisplay = "Исправление hosts";
        public const string OpRestoreHosts = "Возврат hosts из резервной копии";
        public const string OperationRestoreHostsDisplay = "Возврат hosts из резервной копии";
        public const string OpUpdateHostsFlowseal = "Обновление hosts Flowseal";
        public const string OperationUpdateHostsDisplay = "Обновление hosts Flowseal";
        public const string HostsFixSuccessTitle = "hosts исправлен";
        public const string HostsFixSuccessFormat = "Удалено проблемных строк: {0}. Резервная копия: {1}";
        public const string HostsFixErrorTitle = "Не удалось исправить hosts";
        public const string HostsUnsupportedFormat = "Неподдерживаемый формат hosts: обнаружен UTF-16, UTF-32 или нулевой байт.";
        public const string HostsFixConflict = "Файл hosts изменился во время исправления. Повторите анализ.";
        public const string HostsFixErrorMessageFormat = "{0}";
        public const string HostsFixLogFormat = "Hosts: удалено проблемных строк — {0} (raw.githubusercontent.com: {1}, пины ytimg/ggpht: {2}); резервная копия — {3}; удалённые строки: {4}";
        public const string HostsFixErrorLogFormat = "Hosts: ошибка исправления — {0}";
        public const string HostsRestoreSuccessTitle = "hosts восстановлен";
        public const string HostsRestoreSuccessFormat = "hosts возвращён из резервной копии: {0}";
        public const string HostsRestoreErrorTitle = "Не удалось вернуть hosts из резервной копии";
        public const string HostsRestoreLogFormat = "Hosts: восстановлен из резервной копии — {0}";
        public const string HostsRestoreErrorLogFormat = "Hosts: ошибка восстановления — {0}";
        public const string HostsReminderToggleLogFormat = "Hosts: напоминания {0}";
        public const string HostsReminderSaveErrorFormat = "Не удалось сохранить настройку напоминаний о hosts в settings.json: {0}";
        public const string HostsPromptAnswerLogFormat = "Hosts: напоминание — выбран ответ «{0}»{1}; проблемные строки: {2}";
        public const string HostsPromptFixYes = "Да";
        public const string HostsPromptFixNo = "Нет";
        public const string HostsPromptMutedSuffix = ", «больше не напоминать» включено";
        public const string ConfirmRestoreHostsTitle = "Возврат hosts из резервной копии";
        public const string ConfirmRestoreHostsQuestionFormat = "Вернуть hosts из последней резервной копии?\n\nКопия: {0}\nТекущий hosts будет заменён содержимым копии.";
        public const string ConfirmUpdateHostsTitle = "Обновление hosts Flowseal";
        public const string ConfirmUpdateHostsQuestion = "Обновить hosts штатным движком Flowseal?\n\nДвижок сам проверит пины Discord и при необходимости перепишет блок в hosts, сохранив резервную копию. Обход и Discord не перезапускаются.";
        public const string HostsUpdateSuccessTitle = "hosts обновлён";
        public const string HostsUpdateSuccessMessage = "Движок Flowseal обновил пины в hosts штатным механизмом. Резервную копию при изменении делает сам движок.";
        public const string HostsUpdateLogFormat = "Hosts: обновление штатным движком Flowseal; результат={0}";
        public const string DiscordWatchdogActionOffline = "уведомление не показано: сеть недоступна";

        // ======================= 1.2.0: S10 — диагностика запуска (без действий и без сети) =======================
        public const string DriverConflictWarningFormat = "! Конфликт драйверов: WinDivert (Flowseal) и VPN-драйвер {0}. Возможны обрывы обхода или синий экран; это только текстовое предупреждение — трей ничего не отключает и не меняет.";
        public const string StartupReasonNoWinws2 = "нет bin\\winws2.exe в папке Flowseal";
        public const string StartupHintNoWinws2 = "Проверьте папку Flowseal 2.0.0: файл bin\\winws2.exe отсутствует — антивирус/Defender/античит могли поместить его в карантин или распаковка неполная. Добавьте папку Flowseal (bin\\winws2.exe) и файлы WinDivert в исключения антивируса/Defender/античита и восстановите файл из карантина. Трей сам настройки антивируса не меняет.";
        public const string StartupReasonNotAdmin = "нет прав администратора";
        public const string StartupHintNotAdmin = "ZapretTray.exe запущен без прав администратора: движок, служба и запись hosts могут не сработать. Перезапустите трей от имени администратора (манифест requireAdministrator).";
        public const string StartupReasonZoneBlocked = "bin\\winws2.exe заблокирован Windows (Zone.Identifier)";
        public const string StartupHintZoneBlocked = "Файл bin\\winws2.exe скачан из интернета и помечен Zone.Identifier: откройте свойства файла → «Разблокировать» (или выполните Unblock-File) и повторите запуск. Если файл уже в карантине антивируса/Defender/античита — добавьте папку Flowseal (bin\\winws2.exe) и WinDivert в исключения и восстановите файл. Трей сам настройки антивируса не меняет.";
        public const string StartupReasonUnresponsive = "процесс winws2 есть, но не отвечает";
        public const string StartupHintUnresponsive = "Процесс winws2 запущен, но не отвечает (завис или заблокирован). Завершите его вручную в Диспетчере задач и запустите ALT заново; если повторяется — проверьте исключения антивируса/Defender/античита для папки Flowseal (bin\\winws2.exe) и WinDivert.";
        public const string StartupReasonServiceInstalledNoProcess = "служба zapret установлена, процесса winws2 нет";
        public const string StartupHintServiceInstalledNoProcess = "Служба zapret установлена, но процесса winws2 нет: служба запущена без процесса обхода или процесс завершился. Трей службу не запускает и не останавливает — проверьте её вручную (services.msc).";
        public const string StartupHintServiceInstalledStoppedNoProcess = "Служба zapret установлена, но процесса winws2 нет: служба остановлена. Трей её не запускает и не останавливает — запустите службу вручную или удалите её, чтобы запускать ALT из трея.";
        public const string StartupReasonServiceNotInstalled = "служба zapret не установлена";
        public const string StartupHintServiceNotInstalled = "Служба zapret не установлена — это нормально, если обход запускается вручную из трея; процесс winws2 сейчас не запущен.";
        public const string LaunchNotStartedHint = "Если процесс winws2 не стартует: проверьте исключения антивируса/Defender/античита — добавьте папку Flowseal (bin\\winws2.exe) и WinDivert; при метке Zone.Identifier у bin\\winws2.exe откройте свойства файла → «Разблокировать». Трей сам настройки антивируса не меняет.";
        public const string LaunchPossibleCauseFormat = "\n\nВозможная причина: {0}\n{1}";
        public const string LaunchStartupDiagLogFormat = "Диагностика запуска: {0}; подсказка: {1}";
        public const string CheckBypassUnresponsiveFormat = "{0}, PID {1} — не отвечает";
        public const string CheckBypassNotRunningNoWinws2 = "не запущен: нет bin\\winws2.exe";
        public const string CheckBypassNotRunningNoAdmin = "не запущен: нет прав администратора";
        public const string CheckBypassNotRunningZoneBlocked = "не запущен: bin\\winws2.exe заблокирован (Zone.Identifier)";
        public const string CheckBypassNotRunningServiceStopped = "не запущен: служба zapret установлена, процесса winws2 нет";
        public const string CheckServiceNotInstalledHint = "Служба zapret не установлена — это нормально, если обход запускается вручную из трея.";
        public const string CheckServiceInstalledNoProcessHint = "Служба zapret установлена, но процесса winws2 нет: служба остановлена или не запущена. Трей службу не запускает и не останавливает.";
        public const string LabelStartupDiagnostics = "Диагностика запуска";

        // ======================= 1.2.0: S03 — устаревший блок hosts и причина неудачи обновления =======================
        public const string HostsStaleShortFormat = "блок hosts устарел: IP {0} не отвечает — обновите hosts кнопкой „Обновить hosts Flowseal“";
        public const string HostsStaleHint = "Блок hosts устарел: IP из блока discord-media-pin не отвечает по HTTPS/TCP 443 к media.discordapp.net. Трей сам блок не меняет — нажмите «Обновить hosts Flowseal», чтобы штатный движок Flowseal обновил пины.";
        public const string RemarkHostsStaleFormat = "Блок hosts устарел: IP {0} не отвечает для {1} — обновите hosts кнопкой «Обновить hosts Flowseal».";
        public const string HostsStaleLogFormat = "Hosts: блок устарел — IP {0} не отвечает для {1} ({2}); предложено «Обновить hosts Flowseal».";
        public const string HostsFreshLogFormat = "Hosts: блок отвечает — IP {0} для {1}; предупреждение об устаревании снято.";
        public const string HostsUpdateFailedVpnFormat = "\n\nПричина неудачи: VPN/TUN ({0}) несёт маршрут по умолчанию — движок Flowseal не обновляет hosts при VPN (код 3). Выключите VPN или настройте его только на отдельные приложения и повторите.";
        public const string HostsUpdateFailedRightsFormat = "\n\nПричина неудачи: права/доступ — скрипт движка завершился с кодом 1 (нет прав администратора, ошибка записи hosts или аргументов). Проверьте права и лог.";
        public const string HostsUpdateFailedVpnRightsSuffixFormat = "\nVPN/TUN: {0} — проверьте маршрут по умолчанию.";
        public const string HostsUpdateFailedScriptFormat = "\n\nПричина неудачи: скрипт движка не запустился или не выполнился: {0}";
        public const string HostsUpdateFailedCodeFormat = "\n\nПричина неудачи: скрипт движка завершился с кодом {0}.";
        public const string HostsUpdateFailedReasonVpnLogFormat = "Hosts: причина неудачи обновления — VPN/TUN ({0}) несёт маршрут по умолчанию (код 3)";
        public const string HostsUpdateFailedReasonRightsLogFormat = "Hosts: причина неудачи обновления — права/доступ (код 1)";
        public const string HostsUpdateFailedReasonScriptLogFormat = "Hosts: причина неудачи обновления — скрипт не запустился: {0}";
        public const string HostsUpdateFailedReasonCodeLogFormat = "Hosts: причина неудачи обновления — скрипт завершился с кодом {0}";

        // ======================= 1.2.0: S14 — экспорт диагностики =======================
        public const string MenuSaveDiagnostics = "Сохранить диагностику";
        public const string MenuCopyDiagnostics = "Скопировать диагностику";
        public const string ButtonSaveDiagnostics = "Сохранить диагностику";
        public const string ButtonCopyDiagnostics = "Скопировать";
        public const string AccessibleSaveDiagnostics = "Сохранить текстовую диагностику в файл (без сети)";
        public const string AccessibleCopyDiagnostics = "Скопировать текстовую диагностику в буфер обмена (без сети)";
        public const string HintSaveDiagnostics = "Соберёт текст диагностики (версии, окружение, hosts, сеть, настройки без секретов, последние пробы, хвост app.log) и предложит сохранить файл. Без сети, данные не меняются.";
        public const string HintCopyDiagnostics = "Скопирует текст диагностики в буфер обмена. Без сети, данные не меняются.";
        public const string DiagnosticsSaveDialogTitle = "Сохранить диагностику Zapret Tray";
        public const string DiagnosticsFileFilter = "Текстовый файл (*.txt)|*.txt|Все файлы (*.*)|*.*";
        public const string DiagnosticsSavedTitle = "Диагностика сохранена";
        public const string DiagnosticsSavedFormat = "Файл диагностики сохранён:\n\n{0}";
        public const string DiagnosticsSaveErrorTitle = "Не удалось сохранить диагностику";
        public const string DiagnosticsSaveErrorFormat = "Не удалось записать файл: {0}";
        public const string DiagnosticsCopiedTitle = "Диагностика скопирована";
        public const string DiagnosticsCopiedBalloonFormat = "Текст диагностики ({0} символов) скопирован в буфер обмена. Сеть не использовалась.";
        public const string DiagnosticsCopyErrorTitle = "Не удалось скопировать диагностику";
        public const string DiagnosticsCopyErrorFormat = "Буфер обмена недоступен: {0}. Сохраните диагностику в файл кнопкой «Сохранить диагностику».";
        public const string DiagnosticsDisclaimerYoutube = "YouTube: проверяются сайт (www.youtube.com), превью (i.ytimg.com) и видео-хост (redirector.googlevideo.com); воспроизведение видео, media-чанки и rtmps не проверяются — «тест зелёный» не гарантирует, что видео играет.";
        public const string DiagnosticsDisclaimerVoice = "Голос Discord: проверяются только DNS discord.media и TCP-порты 2053, 2083, 2087, 2096, 8443; UDP и медиа-сессия не проверяются — «тест зелёный» не гарантирует, что звонок работает.";
        public const string DiagnosticsDisclaimerHosts = "hosts: проверяются только блок discord-media-pin, проблемные записи вне блока и (при наличии сети) ответ IP блока по HTTPS/TCP 443 к media.discordapp.net.";
        public const string DiagnosticsDisclaimerNetwork = "Сборка диагностики не делает сетевых запросов: используются уже сохранённые результаты последних проверок и чтение локальных файлов.";
    }
}
