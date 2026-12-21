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
        public const string TooltipVpn = "Zapret: работает через VPN";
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
        public const string StatusVpnTitle = "Работает через VPN";
        public const string StatusVpnDescription = "VPN/TUN несёт маршрут по умолчанию. Движок не запускает исправление в этом режиме.";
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
        public const string VpnDefaultFormat = "{0} несёт маршрут по умолчанию";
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
        public const string LaunchCode3Title = "VPN мешает запуску";
        public const string Code3VpnMessage = "VPN/TUN несёт маршрут по умолчанию, поэтому движок ничего не менял.\n\nОтключите VPN или настройте split tunneling для Discord и повторите действие. Автоматически обходить эту проверку трей не будет.\n\nЛог: {0}";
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
        public const string FirstRunHeader = "Выберите папку Flowseal 2.0.0";
        public const string FirstRunDescription = "Нужна папка Flowseal/zapret-discord-youtube 2.0.0: в ней должны быть bin\\winws2.exe и ALT-конфиги general*.bat. Трей не ищет папку по диску.";
        public const string FirstRunDetected = "Трей запущен из папки Flowseal — она уже подставлена. Можно выбрать другую.";
        public const string FirstRunCorruptSettings = "Файл settings.json был повреждён и переименован в settings.json.bad.";
        public const string FirstRunFolderLabel = "Папка Flowseal 2.0.0:";
        public const string FolderBrowserDescription = "Выберите папку Flowseal 2.0.0 (где лежат general.bat и bin\\winws2.exe)";
        public const string FirstRunInvalidTitle = "Неподходящая папка";
        public const string FirstRunInvalidFormat = "В папке нет bin\\winws2.exe или ALT-конфигов general*.bat.\n\n{0}";

        // О программе
        public const string AboutTitle = "О программе Zapret Tray";
        public const string AboutHeaderFormat = "Zapret Tray {0}";
        public const string AboutIndependent = "Независимый трей-менеджер для Flowseal/zapret-discord-youtube 2.0.0. Не является официальным продуктом Flowseal.";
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
        public const string SettingsCorruptLog = "settings.json повреждён: файл переименован в settings.json.bad.";
        public const string SettingsSaveErrorFormat = "Не удалось сохранить settings.json: {0}";
        public const string LaunchActiveSaveFailedMessage = "Bypass запущен, но не удалось сохранить active.json ({0}), поэтому конфиг не подтверждён.\n\nЛог: {1}";
        public const string EngineResultLogFormat = "Движок: {0}; старт={1}; код={2}; процессов winws={3}; лог={4}";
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
        public const string VerdictGreenDescriptionFormat = "Bypass {0} · {1} · Discord-медиа OK · YouTube (сайт) OK";
        public const string VerdictDiscordFailedDescriptionFormat = "Discord-медиа не отвечает: {0}.";
        public const string VerdictDiscordPartialDescriptionFormat = "Discord-медиа отвечает частично: {0}.";
        public const string VerdictEngineErrorCodeDescriptionFormat = "Ошибка движка: код {0}. Откройте лог.";
        public const string VerdictEngineNotStartedDescription = "Ошибка движка: процесс не стартовал. Откройте лог.";
        public const string VerdictBusyDescriptionFormat = "{0} · действия и выход заблокированы до завершения";
        public const string VerdictBusyNoTitle = "Действия и выход заблокированы до завершения операции.";
        public const string VerdictSourceManual = "запущен из трея";
        public const string VerdictSourceAuto = "подобран автоматически";

        // Оговорки и причины (жёлтый/красный баннер)
        public const string RemarkVpnFormat = "включён VPN: {0}";
        public const string RemarkServiceManagedFormat = "управляется службой {0}";
        public const string RemarkServiceInstalledFormat = "служба {0} установлена";
        public const string RemarkUnknownConfig = "конфиг неизвестен";
        public const string RemarkYoutubeLimitedFormat = "YouTube: ограничен — {0}";
        public const string RemarkYoutubeFailedFormat = "YouTube (сайт): не отвечает — {0}";
        public const string RemarkYoutubeErrorFormat = "YouTube (сайт): проверка не удалась — {0}";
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
        public const string CardUpdatesTitle = "Обновления";
        public const string CheckBypass = "Обход";
        public const string CheckConfig = "Конфиг";
        public const string CheckVpn = "VPN/TUN";
        public const string CheckService = "Служба zapret";
        public const string CheckHosts = "Пины hosts";
        public const string CheckDiscord = "Discord-медиа";
        public const string CheckYoutube = "YouTube (сайт)";
        public const string MarkOk = "✓";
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
        public const string CheckHostsFoundFormat = "блок найден: строк {0}, адресов {1}";
        public const string CheckHostsFoundMultipleFormat = "блок найден: блоков {0}, строк {1}, адресов {2}";
        public const string CheckHostsUnavailableFormat = "не удалось прочитать: {0}";
        public const string CheckDiscordOkFormat = "OK · HTTP {0} · {1} с";
        public const string CheckDiscordPartialFormat = "частично · HTTP {0} · {1} с";
        public const string CheckDiscordFailedFormat = "не отвечает ({0}) · HTTP {1} · {2} с";
        public const string CheckProbeErrorFormat = "ошибка: {0}";
        public const string CheckYoutubeOkFormat = "OK · HTTP {0} · {1} с";
        public const string CheckYoutubeLimitedFormat = "ограничен · HTTP {0} · {1} с";
        public const string CheckYoutubeFailedFormat = "не отвечает ({0}) · {1} с";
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
        public const string HintAutoSelect = "Критерий автоподбора — рабочий Discord-медиа; проверка YouTube (сайт) на него не влияет.";
        public const string HintUpdateInstallNextStep = "Установка — в следующем шаге";
        public const string HintStartSwitchFormat = "Запуск заменит работающий bypass на выбранный ALT: {0}.";
        public const string ReasonProbeBusy = "Идёт операция: проверка недоступна до её завершения.";
        public const string ReasonCheckUpdatesBusy = "Идёт операция: проверка обновлений недоступна до её завершения.";
        public const string ConfirmAutoSelectDiscord = "Автоподбор перезапустит открытый Discord и заменит работающий bypass подобранным ALT. Несохранённый текст в Discord может пропасть.\n\nКритерий — рабочий Discord-медиа; YouTube (сайт) на автоподбор не влияет.\n\nПродолжить?";
        public const string ConfirmAutoSelect = "Автоподбор переберёт ALT-конфиги и заменит работающий bypass подобранным ALT.\n\nКритерий — рабочий Discord-медиа; YouTube (сайт) на автоподбор не влияет.\n\nПродолжить?";

        // Операции шага 2
        public const string OpAutoSelect = "Автоподбор конфига";
        public const string OpProbe = "Проверка Discord и YouTube";
        public const string OpCheckUpdates = "Проверка обновлений";
        public const string OperationAutoSelectDisplay = "Автоподбор конфига";
        public const string ProbeSkippedBusyLog = "Проверка пропущена: предыдущая проверка ещё выполняется.";
        public const string ProbeLogFormat = "Проверки: Discord={0}; YouTube={1}; длительность={2} мс; ошибка={3}";

        // Итоги автоподбора
        public const string AutoSelectSuccessTitle = "Конфиг подобран";
        public const string AutoSelectSuccessMessageFormat = "Автоподбор выбрал ALT «{0}». Движок завершился с кодом 0; конфиг сохранён в настройках и active.json.";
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
    }
}
