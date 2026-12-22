# Zapret Tray

Один `ZapretTray.exe` — автоматический однокнопочный подбор рабочего конфига (Discord + YouTube) для Flowseal/zapret-discord-youtube 2.0.0: трей, автозапуск, обновления, цепочка.

- **Один раз запустил — дальше сам:** проверяет Discord и YouTube, подбирает рабочий ALT и включает обход; автозапуск и автоподключение при старте уже включены.
- **Работает в фоне, без консольного окна:** окно статуса открывается по левому клику на значке трея, по клику на уведомлении или через «Открыть статус».
- **Лёгкий:** на версии 1.1.0 — 0,14 % одного ядра, ~66 МБ (замер 21.12.2026, окно скрыто).
- **Windows 10 1903+ / Windows 11, .NET Framework 4.8, Flowseal 2.0.0.**

![Окно Zapret Tray 1.1.0: зелёный статус «Всё работает», 8 строк проверок, включая «Discord-голос»](docs/screenshots/status-green-110.png)

[Схема работы](docs/zapret-tray-overview.svg) · [Как работает](docs/how-it-works.md) · [Все возможности](docs/features.md) · [Скриншоты](docs/screenshots.md) · [Ручной чек-лист](docs/checklists.md) · [История версий](CHANGELOG.md)

## Быстрый старт

1. Скачай Flowseal/zapret-discord-youtube и распакуй, например, в `C:\zapret` — рядом должны лежать `general.bat`, `service.bat` и `bin\winws2.exe`.
2. Скачай `ZapretTray.exe` из GitHub Release и положи в эту же папку (можно в подпапку — найдёт).
3. Запусти `ZapretTray.exe` и подтверди UAC (нужны права администратора).
4. На первом запуске подтверди папку Flowseal или выбери её кнопкой «Выбрать папку…».
5. Если Discord открыт — разреши его перезапуск, чтобы применить обход.
6. Дождись зелёного баннера «Всё работает» — дальше трей сам проверяет, подбирает и включает обход при старте.

Красный баннер — «Открыть лог» (причина) или «Подобрать автоматически» (повтор).

## Что проверяет

В окне статуса в разделе «Обновления и запуск» можно снять галочку **«Учитывать YouTube при автоподборе»**. Тогда достаточно первого ALT с рабочим Discord-медиа. Настройка сохраняется сразу. По умолчанию проверяются оба сервиса. «Проверить» и проверка закреплённого ALT всегда проверяют оба.

«Отменить автоподбор» прерывает текущую попытку. Если уже найден рабочий ALT для Discord, трей попробует его вернуть. Лимит на запуск и проверку одного кандидата — 120 секунд.

- **Discord-медиа** — `media.discordapp.net` и `cdn.discordapp.com` через системный `curl.exe` с `--resolve`.
- **YouTube** — три подпробы: сайт `youtube.com`, превью `i.ytimg.com` и видео-хост `redirector.googlevideo.com`; **воспроизведение видео не проверяется**.
- **Discord-голос** — только диагностика: DNS `discord.media` и TCP-порты 2053/2083/2087/2096/8443; **UDP и медиа-сессия не проверяются**, на вердикт и автоподбор не влияет.
- **Пины `hosts`** — блок Discord-медиа, проблемные строки и свежесть IP блока (read-only HTTPS к `media.discordapp.net`); устаревший блок — предупреждение и предложение штатного обновления.
- **Окружение запуска** — права администратора, `bin\winws2.exe`, `Zone.Identifier`, конфликт драйверов WinDivert/VPN: только диагностика и подсказки.
- **VPN/TUN** — только предупреждение, работа не блокируется.

Подробности — [docs/features.md](docs/features.md) и [docs/how-it-works.md](docs/how-it-works.md).

## Нагрузка в простое

| Процесс | CPU в простое | Память: рабочий набор | Приватная |
|---|---|---|---|
| `ZapretTray.exe` | 0,14 % одного ядра (0,50 с за 360 с) | 66,2–66,6 МБ | 36,5–36,9 МБ |
| `winws2.exe` (Flowseal, не трей) | ≈0,89 % одного ядра (+3,20 с за 360 с) | 15,9 МБ | 9,0 МБ |

Замер на 1.1.0: 360 с, 21.12.2026, окно скрыто, обход работает, метод `Get-Process` (read-only: `TotalProcessorTime`, `WorkingSet64`, `PrivateMemorySize64`). `winws2.exe` — процесс обхода Flowseal, его цифры не смешиваются с треем.

## Возможности

Полный список — [docs/features.md](docs/features.md): однокнопочный автоподбор ALT при старте и по кнопке, закрепление ALT, фоновый запуск без консольного окна, тёмный трей и окно, VPN только предупреждение, автозапуск и автоподключение по умолчанию, диагностика и починка `hosts`, watchdog обрывов Discord (opt-in), обновление Flowseal и self-update, цепочка запуска, диагностика окружения запуска и экспорт текстовой диагностики.

Ручной чек-лист — [docs/checklists.md](docs/checklists.md), галерея скриншотов — [docs/screenshots.md](docs/screenshots.md).

## Решение проблем

- **Красный баннер** — «Открыть лог»: причина в `%LOCALAPPDATA%\ZapretTray\logs\app.log` и `engine-*.log`.
- **Обход не запускается** — проверь права администратора и папку Flowseal с `general.bat` и `bin\winws2.exe`. При антивирусе/Defender добавь папку Flowseal и WinDivert в исключения, а для `winws2.exe` с `Zone.Identifier` нажми «Разблокировать» в свойствах файла (трей сам настройки антивируса не меняет). Служба `zapret` не управляется и блокирует запуск — останови её вручную.
- **Жёлтый «Работает, но не всё»** — YouTube не OK ни на одном ALT (включи Secure DNS в браузере или обнови Flowseal), частичный Discord или устаревшие проверки (нажми «Проверить»). Устаревший блок `hosts` — нажми «Обновить hosts Flowseal»; если не помогло, причина (VPN, права, скрипт) показана в окне и в логе.
- **Код `3` движка** — ограничение движка v1.12.0 (VPN/TUN); трей сам VPN не отключает.
- **Зелёный тест — не гарантия:** проверяются сайт, превью и видео-хост YouTube (не воспроизведение), а для голоса — только DNS/TCP (не UDP и не медиа-сессия).
- **Отчёт без сети:** «Сохранить диагностику» открывает диалог записи текстового файла. «Скопировать» (в трее — «Скопировать диагностику») помещает текст в буфер обмена. Перед передачей проверь отчёт: в конце журнала могут быть пути, адреса и текст удалённых записей.
- **Требования:** Windows 10 1903+ или Windows 11, .NET Framework 4.8, Windows PowerShell 5.1, системный `curl.exe`; для автозапуска — планировщик задач. GitHub — только по кнопке или шагу цепочки.
- **Сборка и тесты:** `powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1` → `dist\ZapretTray.exe` (1.2.2, in-box `csc.exe`, без NuGet); движок v1.12.0 не изменён. `powershell -NoProfile -ExecutionPolicy Bypass -File tests\run-tests.ps1` → **3457 проверок**, 0 падений, 0 SKIP.

## Статус

**1.2.2** — текущая версия (релиз [`v1.2.2`](https://github.com/TestSoulja/zapret-tray/releases/tag/v1.2.2)); **1.2.1** — предыдущая (релиз [`v1.2.1`](https://github.com/TestSoulja/zapret-tray/releases/tag/v1.2.1)); **1.2.0** — релиз [`v1.2.0`](https://github.com/TestSoulja/zapret-tray/releases/tag/v1.2.0); **1.1.0** — релиз [`v1.1.0`](https://github.com/TestSoulja/zapret-tray/releases/tag/v1.1.0), коммит `e27918f`; **1.0.0** — первый публичный релиз [`v1.0.0`](https://github.com/TestSoulja/zapret-tray/releases/tag/v1.0.0). В каждом релизе — `ZapretTray.exe` и `SHA256SUMS.txt`. Шаблон заметок Release — [docs/release-notes-template.md](docs/release-notes-template.md): нужен только `ZapretTray.exe`, `SHA256SUMS.txt` вручную скачивать не нужно (он для self-update). Архивные требования и релиз — [docs/history/build-and-release.md](docs/history/build-and-release.md).

## Ссылки

- [CHANGELOG.md](CHANGELOG.md) · [История версий и архив](docs/history/README.md)
- [docs/features.md](docs/features.md) · [docs/how-it-works.md](docs/how-it-works.md) · [docs/checklists.md](docs/checklists.md) · [docs/screenshots.md](docs/screenshots.md)
- Схемы: [обзорная](docs/zapret-tray-overview.svg) · [как работает](docs/how-it-works.svg)
- [Flowseal/zapret-discord-youtube](https://github.com/Flowseal/zapret-discord-youtube) 2.0.0 · [TestSoulja/discord-media-hosts-fix](https://github.com/TestSoulja/discord-media-hosts-fix) (движок v1.12.0, sha256 `9b1547a5…f0f1`, [MIT](THIRD-PARTY-NOTICES.txt))
- [Лицензия MIT](LICENSE) · [Уведомления сторонних компонентов](THIRD-PARTY-NOTICES.txt)
- Это не официальный продукт Flowseal и не часть `discord-media-hosts-fix`; названия указаны только для совместимости.
