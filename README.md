# 🐈‍⬛ BunkerVPN for Windows PC (10 / 11)

<p align="center">
  <img src="src/BunkerVPN/Resources/Icons/app_icon.png" width="128" height="128" alt="BunkerVPN Logo" />
</p>

<p align="center">
  <b>Официальный высокоскоростной клиент обхода блокировок для компьютеров и ноутбуков на Windows 10 / 11.</b><br>
</p>

<p align="center">
  <a href="https://github.com/ANT1VEN0M/BunkerVPN-Windows/releases/latest"><img src="https://img.shields.io/github/v/release/ANT1VEN0M/BunkerVPN-Windows?color=00E676&label=%D0%A0%D0%B5%D0%BB%D0%B8%D0%B7_v1.0.25" alt="Release" /></a>
  <img src="https://img.shields.io/badge/Platform-Windows%2010%20%7C%2011%20(x64)-00E5FF" alt="Windows" />
  <img src="https://img.shields.io/badge/.NET-8.0%20WPF-FF8A00" alt=".NET 8" />
  <img src="https://img.shields.io/badge/Core-sing--box%201.11.4-00E676" alt="Sing-box" />
  <a href="https://finance.ozon.ru/apps/sbp/ozonbankpay/01a1daa7-59df-7009-9fee-796763044ce6"><img src="https://img.shields.io/badge/💖_Донат-Озон_Банк_СБП-FF0055?style=flat-square&logo=heart&logoColor=white" alt="Донат по СБП" /></a>
  <a href="https://t.me/BUNKER_K0TA"><img src="https://img.shields.io/badge/💬_Чат-BUNKER__K0TA-7C3AED?style=flat-square&logo=telegram&logoColor=white" alt="Telegram Chat" /></a>
</p>

---

## ⚡ Главные возможности (Версия v1.0.25)

* 🛡️ **Безопасное восстановление прокси:** исходное значение возвращается только если оно всё ещё совпадает со значением, установленным BunkerVPN. Ручные изменения пользователя сохраняются; защита действует и после аварийного завершения.

* 🆕 **Улучшения v1.0.25:** безопасная загрузка подписок с лимитом 10 МБ, атомарная запись настроек и кэша, миграция старой ссылки Bunker MIX, корректный пинг для UDP-протоколов и TLS-рукопожатие, отмена устаревших ping-циклов, защита Connect/CleanUp и обновлённый интерфейс.
* 🛡️ **Защита системного прокси от аварийного завершения:** исходные настройки Windows сохраняются в резервный файл до изменения реестра и автоматически восстанавливаются при следующем запуске, если прошлый процесс завершился аварийно. При штатном отключении настройки также возвращаются.
* 📚 **27 источников подписок:** 8 базовых Bunker Auto Engine, 18 общественных из OnPulse и личная подписка Бункера Кота BL/WL MIX из MosHub.

* 🧩 **Устойчивое декодирование подписок:** стандартный Base64, Base64URL, переносы строк и отсутствующие `=` обрабатываются без потери списка узлов.
* 💾 **Кэш привязан к источнику:** при сбое загрузки показываются только сохранённые серверы выбранной подписки, а не последней удачной чужой.
* 🔎 **Расширенный поиск:** серверы ищутся по названию, протоколу, стране, адресу, SNI и порту.

* 📺 **Выделенный каталог «YouTube 4K Ultra»:**
  * Предустановленная подписка с маршрутами, оптимизированными для видеосервисов. Реальное качество и доступность 4K/2K зависят от узла, маршрута и провайдера.
* 🛡️ **Решение проблемы «Без доступа к Интернету» в трее Windows (NCSI Bypass):**
  * Прямой обход и приоритетное прямое разрешение системных проверок Windows NCSI (`msftconnecttest.com`, `msftncsi.com`).
  * Сетевой значок Windows мгновенно сообщает «Доступ к Интернету» и не блокирует Microsoft Store, OneDrive и Edge.
* 🧭 **Изоляция режимов подключения:** TUN использует виртуальный сетевой интерфейс и не меняет системные настройки прокси Windows; System Proxy управляет системным прокси отдельно.
* 🧠 **Сетевой стек gVisor по умолчанию в TUN:**
  * Переход на user-space стек `gvisor`. Исключает тихий сброс TCP-пакетов модулями WFP, брандмауэром Windows и антивирусами.
* ⚡ **Полноценная поддержка VLESS XUDP (`packet_encoding: xudp`):**
  * Мультиплексирование UDP-трафика для VLESS Reality / TLS. Голосовые каналы Discord Voice, игровой UDP-трафик и DNS-запросы больше не зависают.
* 🇷🇺 **Отказоустойчивые CDN-зеркала обновлений и подписок:**
  * Автоматический перебор зеркал (`ghfast.top`, `ghproxy.net`, `mirror.ghproxy.com`) повышает шанс загрузки подписок и обновлений; доступность зависит от текущей фильтрации и самих зеркал.
* 🚀 **Поддержка xhttp / httpupgrade транспортов:**
  * Корректная обработка современных типов прокси-серверов в подписках.
* 🚀 **Монитор скорости в реальном времени (Speedometer):**
  * В круг подключения встроен аккуратный динамический счётчик скорости (`↓ Скачивание` / `↑ Отдача` в КБ/с и МБ/с).
  * Прямой замер пропускной способности адаптера `bunker-tun` каждую секунду без нагрузки на систему.
* 🩺 **Кнопка самодиагностики «🩺 Тест сети»:**
  * Экспресс-проверка реального сквозного прохождения трафика через туннель по запросу `HTTP 204 No Content` к внешним шлюзам с замером времени ответа в миллисекундах.
* 🔪 **Встроенный оптимизатор Windows (Copilot & AI Bloat Killer):**
  * Переключатель в настройках для блокировки скрытого автозапуска Microsoft Copilot (`DisabledByPolicy` State = 3) и фоновой телеметрии AI, освобождающий 200–500 МБ ОЗУ для игр.
* 🩺 **Сохранение и экспорт логов для диагностики:**
  * Кнопка «💾 В файл» в разделе «Консоль / Логи» — сохранение полного диагностического отчёта в `.txt`.
  * Кнопка «📋 Копировать» — моментальное копирование всех логов в буфер обмена для отправки в Telegram (Ctrl+V).
  * Фоновое непрерывное автосохранение всех системных сообщений и логов sing-box в `bunker_vpn.log` с авторотацией.
* 🛡️ **Устранение ложного TCP-пинга (Real TLS Handshake Ping):**
  * Вместо простого TCP-коннекта используется TLS Handshake с проверкой SNI. Это помогает отсеивать часть недоступных узлов, но не заменяет проверку полноценного туннеля.
* 🛡️ **Полное устранение зависаний при отключении (Anti-Freeze):**
  * Процесс отключения переведён в полностью асинхронный фоновый поток (`Task.Run`). Интерфейс никогда не замирает.
* 🪟 **Свободный ресайз окна:** изменение размера за любые рамки, кнопка максимизации `🗖` и двойной клик по шапке.

---

- 🧪 **Автотесты восстановления прокси:** двенадцать проверок: семь проверок структуры резервной копии и пять проверок защиты от перезаписи пользовательских изменений — отсутствующие значения, дубликаты, посторонние имена реестра, неверные типы и повреждённые данные. Тесты запускаются в Windows CI перед сборкой.

## 📦 Скачать BunkerVPN v1.0.25

| Тип загрузки | Прямая ссылка (GitHub) | Зеркало для РФ (без VPN) | Описание |
| :--- | :---: | :---: | :--- |
| 📥 **Установщик (Setup.exe)** | [**Скачать Setup v1.0.25**](https://github.com/ANT1VEN0M/BunkerVPN-Windows/releases/download/v1.0.25/BunkerVPN-Windows-v1.0.25-Setup.exe) | [**Зеркало РФ (Setup)**](https://ghfast.top/https://github.com/ANT1VEN0M/BunkerVPN-Windows/releases/download/v1.0.25/BunkerVPN-Windows-v1.0.25-Setup.exe) | Рекомендуется. Устанавливает программу, создаёт ярлыки на рабочем столе и автозапуск. |
| 🧰 **Портативная версия (ZIP)** | [**Скачать Portable v1.0.25**](https://github.com/ANT1VEN0M/BunkerVPN-Windows/releases/download/v1.0.25/BunkerVPN-Windows-v1.0.25-Portable.zip) | [**Зеркало РФ (Portable)**](https://ghfast.top/https://github.com/ANT1VEN0M/BunkerVPN-Windows/releases/download/v1.0.25/BunkerVPN-Windows-v1.0.25-Portable.zip) | Не требует установки. Распакуйте архив в любую папку и запустите `BunkerVPN.exe`. |

---

## 🚀 Быстрый старт

1. Скачайте установщик `BunkerVPN-Windows-v1.0.25-Setup.exe` (или распакуйте Portable ZIP).
2. Запустите приложение (при запросе UAC разрешите запуск от имени администратора для работы драйвера WinTUN).
3. Нажмите большую оранжевую кнопку **«ПОДКЛЮЧИТЬ»**.
4. Проверьте задержку серверов на вкладке **«Серверы»** или нажмите **«📶 По пингу»** для автосортировки лучших узлов.

---

## Сборка из исходников

Нужны Windows 10/11 и .NET SDK 8.0.x:

```powershell
dotnet test tests/BunkerVPN.Tests/BunkerVPN.Tests.csproj -c Release
dotnet publish src/BunkerVPN/BunkerVPN.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o publish
```

Полную релизную сборку (с `sing-box` и `wintun.dll` в `publish\core`, установщиком Inno Setup) выполняет GitHub Actions — см. `.github/workflows/build.yml`. Версия проекта сверяется автоматически между `BunkerVPN.csproj`, `UpdateService.cs` и `installer/setup.iss`.

---

## 💖 Поддержка проекта Бункер Кота (Донаты)

Бункер развивается полностью независимо на чистом энтузиазме! Если BunkerVPN помогает вам оставаться на связи на максимальной скорости — поддержите проект:
- 💳 **Перевести по СБП (Озон Банк в 1 клик):** [https://finance.ozon.ru/apps/sbp/ozonbankpay/01a1daa7-59df-7009-9fee-796763044ce6](https://finance.ozon.ru/apps/sbp/ozonbankpay/01a1daa7-59df-7009-9fee-796763044ce6)
- 🚀 **Прокачать канал (Telegram Boost):** [https://t.me/boost/BUNKER_KOTA](https://t.me/boost/BUNKER_KOTA)
- 💎 **Криптовалюта (USDT / TON) и связь:** [@k0tlux](https://t.me/k0tlux)

---

- 🚀 **OnPulse (Android v0.6.6):** [отдельный VPN-клиент на Xray](https://github.com/ANT1VEN0M/OnPulse) — [APK](https://github.com/ANT1VEN0M/OnPulse/releases/download/v0.6.6/OnPulse.apk).
## 👑 Сообщество Бункера Кота

- 💬 **Чат сообщества:** [@BUNKER_K0TA](https://t.me/BUNKER_K0TA)
- 👑 **Создатель:** [@k0tlux](https://t.me/k0tlux)
- 🤖 **Android-клиент (v1.4.16):** [BunkerVPN для Android](https://github.com/ANT1VEN0M/BunkerVPN)
- 📡 **Сетевой монитор:** [Bunker URL Test v1.1.11 Universal](https://github.com/ANT1VEN0M/Bunker-Url-Test)
- 🌐 **Официальный веб-портал:** [Bunker Auto-Engine](https://ant1ven0m.github.io/Bunker-Auto-Engine/)
- 🔌 **Telegram-плагины:** [Bunker Neon Loader & Chat Translator](https://github.com/ANT1VEN0M/Bunker-Auto-Engine/tree/main/plugins)
