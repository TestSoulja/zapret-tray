# Скриншоты Zapret Tray

Кратко — в [README.md](../README.md). В README показан статус версии 1.2.3.

## Версия 1.2.3

Тестовые данные, без подключения и установки. Версии и файлы в диалогах приведены для примера.

![Первый запуск](screenshots/1.2.3/first.png)
![Окно статуса](screenshots/1.2.3/status.png)
![Обновление трея](screenshots/1.2.3/tray.png)
![Обновление Flowseal](screenshots/1.2.3/flow.png)
![Малый экран, модель 200%](screenshots/1.2.3/small.png)

## Архивный снимок окна 1.1.0

![Окно Zapret Tray 1.1.0: зелёный статус «Всё работает», строка «Discord-голос»](screenshots/status-green-110.png)

`status-green-110.png` (796×1482, 100%, PrintWindow, снят 21.12.2026 с рабочего дерева 1.2.0, в футере — версия 1.1.0): зелёный статус «Всё работает», 8 строк «Что проверено», включая «YouTube (сайт, превью, видео)» и «Discord-голос» с пометкой «UDP не проверяется»; в карточке «Действия» уже видны кнопки 1.2.0 «Сохранить диагностику» и «Скопировать». Данные — тестовые заглушки (сеть не опрашивалась, движок не запускался).

## Галерея 0.6.8 (39 PNG)

Все 39 PNG ниже (38 снимков форм и диалогов и лист иконок трея `tray-icons-100.png`) сняты на сборке **0.6.8** (для 1.0.0, 1.1.0 и 1.2.0 не переснимались) и помечены как 0.6.8, в тёмной теме с
прямоугольной геометрией 0 px (PrintWindow, полное окно с заголовком), масштабы 100% / 125%
/ 150%. На всех снимках в заголовках окон и диалогов, в баннерах, в «О программе» и на листе
иконок — чистый зелёный ASCII-енот (иконка приложения и трея), в футере окна статуса и в
«О программе» — версия 0.6.8 на момент съёмки (в сборке 1.2.0 окна показывают версию 1.2.0);
старой иконки нет. Версии, PID, HTTP-коды, время, пути и digest — тестовые заглушки (сеть не
опрашивалась, движок не запускался, задачи планировщика не создавались). Исключение по
способу съёмки — уведомление `chain-done-notification.png`: это настоящий Windows toast,
снятый с экрана и обрезанный по области уведомления (Windows рисует его сам в системном
масштабе 100%, поэтому версии 150% для него нет; сквозь полупрозрачный toast просвечивает
фон рабочего стола).

### Статус, автозапуск и закрепление ALT

| Что показано | 100% | 125% / 150% |
|---|---|---|
| Зелёный «Всё работает» | ![Зелёный 100%](screenshots/status-green-100.png) | [125%](screenshots/status-green-125.png) · [150%](screenshots/status-green-150.png) |
| Зелёный статус: YouTube OK через DoH (`OK (через DoH) · HTTP 200 · 1.4 с`, баннер «YouTube (через DoH): OK»; снимок 0.6.8 до расширенной пробы 1.1.0) | ![Зелёный через DoH 100%](screenshots/status-doh-green-100.png) | |
| Закреплённый ALT: чекбокс «Закрепить этот ALT», строка «Закреплён: ALT 11 — автоподбор его не меняет»; «Пины hosts» с инфо-маркой «i» и подсказкой про удаление | ![Закреплённый ALT 100%](screenshots/status-pinned-100.png) | |
| Жёлтый «YouTube: ограничен» | ![Жёлтый 100%](screenshots/status-yellow-youtube-100.png) | [150%](screenshots/status-yellow-youtube-150.png) |
| Красный «Обход выключен» | ![Красный выключен](screenshots/status-red-off-100.png) | |
| Красный «Discord-медиа не отвечает» | ![Красный Discord](screenshots/status-red-discord-100.png) | |
| Синий «Выполняется… 00:42» | ![Синий](screenshots/status-blue-100.png) | |
| Серый «Не настроено» | ![Серый](screenshots/status-gray-100.png) | |
| Автозапуск выключен, автоподключение включено | ![Автозапуск выключен 100%](screenshots/status-autostart-off-100.png) | [150%](screenshots/status-autostart-off-150.png) |
| Автозапуск и автоподключение включены — оба чекбокса отмечены | ![Автозапуск включён 100%](screenshots/status-autostart-on-100.png) | [150%](screenshots/status-autostart-on-150.png) |
| VPN/TUN с маршрутом по умолчанию: предупреждение «!», баннер зелёный | ![VPN-предупреждение 100%](screenshots/status-vpn-warning-100.png) | [150%](screenshots/status-vpn-warning-150.png) |

### Диалоги, первый запуск и «О программе»

| Что показано | 100% | 150% |
|---|---|---|
| Первый запуск | ![Первый запуск 100%](screenshots/first-run-100.png) | [150%](screenshots/first-run-150.png) |
| О программе (на снимке 0.6.8, логотип — чистый зелёный ASCII-енот без растяжки, жирный 17 px) | ![О программе 100%](screenshots/about-100.png) | [150%](screenshots/about-150.png) |
| Диалог обновления Flowseal | ![Диалог Flowseal 100%](screenshots/dialog-flowseal-100.png) | [150%](screenshots/dialog-flowseal-150.png) |
| Диалог self-update Zapret Tray | ![Диалог Zapret Tray 100%](screenshots/dialog-self-update-100.png) | [150%](screenshots/dialog-self-update-150.png) |
| Перезапуск Discord для автоподбора (`ConfirmDialog`, по умолчанию «Нет») | ![Перезапуск Discord 100%](screenshots/dialog-discord-restart-100.png) | |
| Смена закреплённого ALT (`ConfirmDialog`) | ![Смена закреплённого ALT 100%](screenshots/dialog-pinned-change-100.png) | |
| Ошибка запуска движка (`MessageDialog`, Error). Архивный кадр отредактирован: путь к профилю заменён на `%LOCALAPPDATA%`. | ![Ошибка запуска движка 100%](screenshots/dialog-error-100.png) | |
| Жёлтый итог «YouTube не работает ни на одном конфиге» (`MessageDialog`, Warning) | ![Жёлтый итог автоподбора 100%](screenshots/autoselect-youtube-failed-100.png) | |

### Автоподбор и цепочка

| Что показано | 100% | 150% |
|---|---|---|
| Ход автоподбора: «Автоподбор с YouTube: проверка ALT 2/3 — general (ALT 2).bat · 00:12» и кнопка «Отменить автоподбор» | ![Прогресс автоподбора 100%](screenshots/autoselect-progress-100.png) | |
| Ход цепочки, шаг 2/4 | ![Ход цепочки 100%](screenshots/chain-progress-100.png) | [150%](screenshots/chain-progress-150.png) |
| Отмена цепочки | ![Отмена цепочки 100%](screenshots/chain-cancel-100.png) | [150%](screenshots/chain-cancel-150.png) |

Дополнительно (100%): [шаг 1/4 «Обновления»](screenshots/chain-step1-100.png) ·
[шаг 3/4 «Автоподбор»](screenshots/chain-step3-100.png) ·
[шаг 4/4 «Запуск нужного конфига»](screenshots/chain-step4-100.png) ·
[уведомление об итоге цепочки](screenshots/chain-done-notification.png).

### Иконки трея

Одна и та же иконка для всех 14 статусов — чистый ASCII-енот (64×30, 5 тонов) на тёмной
подложке `#121821`; статус меняет только цвет всего енота: Running `#36CC86`, Busy `#5A9BFF`,
предупреждения `#F5B942`, Off/Conflict/ошибки `#F06565`, NotConfigured `#C6D0DD`. На листе —
все статусы на тёмном (`#0E131B`) и светлом (`#FFFFFF`) фоне, размеры 32 и 16 px, имя статуса
и короткая подпись:

![Лист иконок трея: все статусы на тёмном и светлом фоне, 32 и 16 px](screenshots/tray-icons-100.png)


