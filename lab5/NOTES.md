# Лабораторна робота 5. Взаємодія з серверами: REST API та телеметрія

Нотатки для звіту й підготовки до захисту. Тема наскрізного проєкту — **симулятор цеху**.

## Мета

Підключити VR-цех до сервера по HTTP:

- мережевий модуль на C# на основі `UnityWebRequest` (GET/POST, JSON, тайм-аут, обробка помилок);
- GET: динамічні дані датчиків верстатів з сервера → дашборд у VR-сцені (World Space UI);
- POST: звіт про проходження візарда-інструктажу з лаби 3 (час, помилки, ідентифікатор) → сервер;
- індикатор мережевого статусу в просторовому UI: завантаження / успіх / помилка (+ повтор);
- усе перевіряється без шолома — з Unity Editor на ПК.

## Середовище

| Що | Версія |
| --- | --- |
| Unity | 6000.3.30f1 (Unity 6.3 LTS), URP 17.3.0 |
| XR Interaction Toolkit / OpenXR / Meta XR Simulator | 3.3.2 / 1.16.1 / 81.0.1 (як у лабах 2–3) |
| uGUI | 2.0.0 (`Text` зі шрифтом `LegacyRuntime.ttf`, як у лабі 3 — кирилиця) |
| `UnityWebRequest`, `JsonUtility` | вбудовані модулі Unity (`com.unity.modules.unitywebrequest`, `jsonserialize`) — **нових Unity-пакетів не додано** |
| Node.js / npm | v26.14.0 / 11.21.3 |
| Express (npm) | **5.3.0** — єдина залежність mock-сервера (`lab5/server/package.json`, `package-lock.json`; `node_modules` не в git) |

Гілка git: `lab-5`. Сцена: `Project/Assets/Lab5/Scenes/Lab5_Telemetry.unity`. Сервер: `lab5/server/`. Збірка: `Builds/Lab5/Lab5.exe` (не в git).

## Що зроблено (за пунктами завдання)

Вимоги — з методички (`docs/labs-methodology.txt`, «Лабораторна робота 5») і з Telegram: «UnityWebRequest, телеметрія/статуси через REST API, відправка JSON-звіту».

| Вимога методички | Як виконано |
| --- | --- |
| Мережевий модуль на C# на основі `UnityWebRequest` | `ApiClient` (корутини `Get<T>` і `Post<TBody,TResponse>`), результат — `ApiResult<T>` з даними **або** типом помилки (`ConnectionError`, `Timeout`, `HttpError`, `ParseError`), HTTP-кодом, текстом, часом запиту. Тайм-аут (`UnityWebRequest.timeout`), заголовки `Content-Type/Accept: application/json`. Адреса — в ассеті `ApiConfig` (ScriptableObject) |
| GET: динамічні дані JSON (локальний mock-сервер з параметрами датчиків) | Node.js + Express у `lab5/server`: `GET /api/machines` і `GET /api/machines/{id}/telemetry` — температура, оберти, вібрація, статус, час. Значення рахуються від поточного часу (синусоїда + шум), тому **щоразу нові**. Додатково (необов'язково) — реальне публічне API НБУ (курси валют) |
| Вивести дані на просторову UI-форму/дашборд у VR-сцені | `TelemetryDashboard` на World Space Canvas 1.6 × 1.0 м ліворуч від старту: список верстатів (кнопки з GET /api/machines), плитки «Температура / Оберти / Вібрація» зі смугами, стан верстата кольором, час вимірювання. **Автооновлення кожні 5 с** (перемикач) + кнопка **«Оновити»**. Біля дашборда — якір телепорту |
| POST: після візарда з лаби 3 сформувати JSON-звіт (час, помилки, ідентифікатор) і надіслати | `ReportSender` підписаний на подію `Lab3.SafetyWizard.Completed`; `ReportBuilder` перетворює `WizardReport` на `ReportPayload` (userId, startedAtUtc, sentAtUtc, durationSeconds, totalQuestions, correctAnswers, mistakes, score, passed, stepLog, source, platform) → `POST /api/reports` → сервер перевіряє поля, зберігає в `lab5/server/data/reports.json`, відповідає **201 Created** з id (`R-0001`). Результат — на дашборді й на планшеті |
| Індикація мережевого статусу (завантаження, успіх, помилка з'єднання) | `NetworkStatus` (скінченний автомат Idle → Loading → Success/Error) + `NetworkStatusView`: сіра / **жовта блимаюча** / **зелена** / **червона** «лампочка», заголовок («ЗАВАНТАЖЕННЯ», «УСПІХ», «НЕМАЄ З'ЄДНАННЯ», «ТАЙМ-АУТ», «ПОМИЛКА HTTP») і текст (код, час, повідомлення сервера). При помилці — кнопка **«Повторити»** / «Надіслати повторно». Три індикатори: GET-дашборд, POST-звіт (на дашборді й у рядку візарда на планшеті), НБУ |
| Тестування без шолома: веб-запити з Unity Editor, результати у вікні емулятора | Сервер на ПК (`npm start`), сцена в Play Mode з XR Interaction Simulator / Meta XR Simulator — інструкція нижче. Плюс **19 тестів Lab5** (з них 6 — з реальним сервером, який тест сам запускає), разом з Lab1–3 — **49/49 пройдено**; 7 тестів сервера (`npm test`) — 7/7. Скріншоти зроблені з реальними запитами з редактора |
| Окрема гілка `lab-N` | `lab-5` (від `main` з лабами 1–3) |

## Mock-сервер (`lab5/server/`)

```
lab5/server/
  package.json        # npm start / npm test, залежність express
  package-lock.json   # точні версії залежностей
  server.js           # Express: маршрути, журнал запитів, ?delay / ?fail, збереження звітів
  telemetry.js        # список верстатів, «датчики», перевірка звіту (чисті функції)
  test/api.test.js    # 7 автотестів (node:test + fetch, без додаткових пакетів)
  data/reports.json   # збережені звіти (створюється сервером, у .gitignore)
```

### Як запустити

```powershell
cd $env:USERPROFILE\VR_dev\lab5\server
npm install      # один раз: завантажує express у node_modules
npm start        # → "Mock API цеху слухає http://localhost:3000"
npm test         # (необов'язково) автотести сервера
```

Перевірити в браузері або консолі: `http://localhost:3000/api/machines/lathe-01/telemetry` (кілька разів — числа змінюються). Порт можна змінити: `$env:PORT=3001; npm start` (тоді змінити й `ApiConfig.baseUrl`). Зупинити — **Ctrl+C**. Кожен запит сервер пише в консоль: час, метод, URL, код, тривалість.

### Специфікація API

| Метод і шлях | Відповідь | Коди |
| --- | --- | --- |
| `GET /api/health` | `{"status":"ok","uptimeSeconds":39,"time":"…"}` | 200 |
| `GET /api/machines` | `{"machines":[{"id":"lathe-01","name":"Токарний верстат ТВ-16","type":"lathe","location":"…"}, …],"count":3,"serverTime":"…"}` | 200 |
| `GET /api/machines/{id}/telemetry` | `{"machineId":"lathe-01","name":"…","temperature":52.7,"rpm":597,"vibration":1.46,"status":"running","timestamp":"2026-12-05T03:54:40.942Z"}` | 200; **404** `{"error":"Верстат 'x' не знайдено"}` |
| `POST /api/reports` (тіло — JSON звіту, `Content-Type: application/json`) | `{"id":"R-0001","receivedAt":"…","message":"Звіт прийнято (1 у базі)","totalReports":1}` + заголовок `Location` | **201**; **400** `{"error":"Некоректний звіт: …","details":[…]}` (порожній userId, від'ємні числа, correctAnswers > totalQuestions, не ISO-дата, stepLog не масив рядків, некоректний JSON) |
| `GET /api/reports` | `{"reports":[…],"count":N}` | 200 |
| будь-який інший шлях | `{"error":"Маршрут … не існує"}` | 404 |
| будь-який запит + `?delay=2000` | відповідь із затримкою 2 с (до 30 с) — для стану «завантаження» і тайм-ауту | — |
| будь-який запит + `?fail=1` / `?fail=503` | `{"error":"Штучна помилка сервера (fail=…)"}` | 500 / 503 |

Верстати: `lathe-01` (токарний), `mill-02` (фрезерний), `press-03` (прес — замість обертів «ходів/хв»). Статус: `running` (працює, ~80 % циклу), `idle` (простій), `warning` (температура ≥ 75 °C або вібрація ≥ 4,5 мм/с).

Чому масив загорнуто в об'єкт `{"machines":[…]}`: `JsonUtility` у Unity не розбирає JSON, що починається з `[`. Для API НБУ (воно повертає масив) клієнт сам загортає відповідь: `JsonParser.WrapArray` → `{"items":[…]}`.

## Сцена `Lab5_Telemetry` (що додано до цеху з Lab3)

Сцену будує `Lab5Builder.BuildAll`: копіює `Lab3_SpatialUI` (цех, XR Origin із симулятором, телепорт, верстат, планшет з формою і візардом) і додає:

- **Lab5 Telemetry Dashboard** (ліворуч-попереду від старту, на стійці): World Space Canvas 1600×1000 px × 0.001 = 1.6 × 1.0 м з `TrackedDeviceGraphicRaycaster` (натискається променем і пальцем, як у лабі 3). Компоненти на корені: `TelemetryDashboard`, `ReportSender`, `ExchangeRatesWidget`.
  - верх: індикатор GET-запитів + «Повторити»;
  - ліворуч: кнопки верстатів, «Оновити»; праворуч: назва верстата, три плитки, стан, час вимірювання, «Автооновлення кожні 5 с»;
  - низ: «Звіт інструктажу → POST /api/reports» — індикатор, «Надіслати повторно», текст результату; рядок «Курси НБУ».
- **Індикатор «Звіт → сервер»** у рядку прогресу на сторінці «Інструктаж» планшета (видно результат POST одразу після «Завершити»).
- **TeleportAnchor_Dashboard** — точка телепорту перед дашбордом.
- Заголовок і текст дошки на стенді змінено на «ЛАБОРАТОРНА 5 — REST API І ТЕЛЕМЕТРІЯ» (лише в сцені Lab5; кнопки дошки — як у лабі 3).
- `Assets/Lab5/Data/ApiConfig.asset`: `baseUrl = http://localhost:3000`, `timeoutSeconds = 5`, `refreshIntervalSeconds = 5`, `debugQuery = ""`.

## Ключові скрипти (`Project/Assets/Lab5/Scripts/`, asmdef `Lab5.Runtime` → посилається на `Lab3.Runtime`, `UnityEngine.UI`; namespace `Lab5`)

### `ApiClient` — мережевий модуль

- Конструктор `(baseUrl, timeoutSeconds, debugQuery)`; `BuildUrl(path)` склеює базову адресу і шлях, додає `debugQuery` (`delay=2000` / `fail=1`) — щоб показати стани без зміни коду.
- `Get<T>(path, onDone, preprocess)` — `UnityWebRequest.Get(url)`; `Post<TBody,TResponse>(path, body, onDone)` — `JsonUtility.ToJson(body)` → байти UTF-8 → `UploadHandlerRaw`, відповідь у `DownloadHandlerBuffer`, заголовок `Content-Type: application/json`.
- Обидва — **корутини**: `yield return request.SendWebRequest()` «засинає» до відповіді, а кадри VR продовжують малюватись. `using` звільняє нативні ресурси запиту.
- `ToResult<T>(request)` — розбір результату: `Result.Success` → `JsonUtility.FromJson<T>` (помилка розбору → `ParseError`); `ProtocolError` (4xx/5xx) → `HttpError` з текстом з поля `"error"` відповіді; `ConnectionError` → `Timeout` (якщо `error` містить «timeout») або `ConnectionError` (сервер вимкнено, connection refused, DNS).
- Кожен запит пишеться в Console: `[Lab5][HTTP] GET http://localhost:3000/api/machines → 200 OK, 19 мс`.

### `ApiResult<T>`, `JsonParser`, `ApiModels`

- `ApiResult<T>`: `Success`, `Data`, `ErrorKind`, `StatusCode`, `ErrorMessage`, `RawText`, `ElapsedMs`, `Describe()` — текст для UI українською.
- `JsonParser.TryParse` — `JsonUtility.FromJson` без винятків (масив на верхньому рівні, порожній текст, HTML → помилка, а не крах). `WrapArray` — обхід для масивів.
- `ApiModels.cs` — `[Serializable]` класи з **публічними полями** (вимога `JsonUtility`): `MachineInfo`, `MachineListResponse`, `TelemetryData`, `HealthResponse`, `ReportPayload`, `ReportCreatedResponse`, `ErrorResponse`, `NbuRate`, `NbuRateList`. Імена полів = ключі JSON.

### `ApiConfig` (ScriptableObject)

Адреса сервера, тайм-аут, період оновлення, `debugQuery`. Один ассет на дашборд і відправку звіту; змінюється в Inspector без перекомпіляції. `CreateClient()` створює `ApiClient` з цими налаштуваннями.

### `NetworkStatus` і `NetworkStatusView` — індикатор

- `NetworkStatus` — **чистий C#** скінченний автомат: `Begin(operation)` → Loading; `Succeed` → Success; `Fail(kind, msg)` → Error; `Complete(ApiResult)`. `Begin` під час Loading повертає `false` (немає двох паралельних запитів), `Succeed/Fail` поза Loading ігноруються (запізніла відповідь). Рахує спроби (повтор після помилки — «спроба 2»). Подія `Changed`.
- `NetworkStatusView` — `Bind(status)` підписується на `Changed` і малює колір лампочки, заголовок, повідомлення; кнопка «Повторити» видима лише в Error. Під час Loading лампочка «дихає» (`Update`), щоб було видно, що застосунок не завис.

### `TelemetryDashboard` — GET і дашборд

- `Start` → `Initialize` (кнопки, індикатор) → `RequestRefresh`.
- `RefreshRoutine` (корутина): `Status.Begin` → якщо список верстатів ще порожній — `GET /api/machines` → `ApplyMachines` (тексти кнопок, зайві слоти сховані, перший верстат обрано) → `GET /api/machines/{id}/telemetry` → `ApplyTelemetry` (числа, смуги `localScale.x`, колір стану) → `Status.Succeed` або `Status.Complete(помилка)` + «Дані застарілі».
- `Update`: якщо ввімкнено автооновлення і минуло `refreshIntervalSeconds` — новий запит. Кнопка верстата → `SelectMachine` → одразу оновлення. Натиснули під час запиту → оновлення ставиться в чергу (`refreshQueued`).

### `ReportBuilder` і `ReportSender` — POST

- `ReportBuilder.FromWizard(WizardReport, passThreshold, sentAtUtc)` — **чиста функція**: копіює поля звіту лаби 3, обрізає пробіли в userId (порожній → `anonymous`, бо сервер відхилить), округлює тривалість до 0.1 с, рахує `score` і `passed` (той самий `WizardStateMachine.IsPassed`, що й лаба 3), копіює журнал кроків, додає `sentAtUtc`, `source`, `platform`.
- `ReportSender`: у `OnEnable` підписка `wizard.Completed += OnWizardCompleted`, у `OnDisable` — відписка. Подія → `Send(payload)` → корутина `SendRoutine`: `Begin("POST /api/reports")` → `client.Post` → 201: «Звіт R-0001 прийнято…»; помилка: «Звіт НЕ надіслано…» + «Надіслати повторно» (`Retry` повторює **той самий** пакет).
- **Файли лаби 3 не змінювались** — використано готовий контракт: подія `Completed`, `LastReport`, `passThreshold`.

### `ExchangeRatesWidget` — друге джерело (необов'язкове)

Кнопка «Курси НБУ» → `GET https://bank.gov.ua/NBUStatService/v1/statdirectory/exchange?json` (без ключа) → масив, загорнутий у `{"items":[…]}` → «USD 45.11 грн • EUR 48.74 грн (НБУ на 07.12.2026)». Потрібен інтернет; без нього — свій червоний індикатор, на дашборд не впливає.

### `LocalMockServer` — запуск сервера з коду (тести, скріншоти)

Шукає `node.exe` у PATH, запускає `node server.js` у `lab5/server` з `PORT` і `REPORTS_FILE` (тимчасовий файл), збирає консольний вивід, чекає, поки порт відкриється, `Dispose` вбиває процес. У грі не використовується.

### Editor-скрипти (`Assets/Lab5/Editor/`, asmdef `Lab5.Editor`)

- `Lab5Builder.BuildAll` (меню **Lab5 → Build All**) — сцена (див. вище), `ApiConfig.asset`; **додає** сцену в Build Settings (Lab1–3 лишаються). Ідемпотентний. UI створюється тими самими хелперами `Lab3Ui` (з `Lab3.Editor`), що й у лабі 3.
- `Lab5Screenshots.Capture` (меню **Lab5 → Capture Screenshots**) — сам запускає сервер на порту 3000 і робить 12 скріншотів з **реальними** запитами: корутини виконуються синхронно через `EditorRequestRunner` (у редакторі без Play Mode корутини не крутяться). Журнал сервера — `Logs/lab5-server-screenshots.log`.
- `Lab5Build.BuildWindows` (меню **Lab5 → Build Windows**) → `Builds/Lab5/Lab5.exe`.
- `EditorRequestRunner` — виконує корутину до кінця, чекаючи `AsyncOperation.isDone` (лише для редактора: у грі це заблокувало б кадр).
- `Lab5Reimport.ReimportLabs` — службовий примусовий реімпорт тек лаб (див. «Проблеми»).

## Перевірка

PlayMode-тести (Unity Test Framework). Запуск усіх тестів проєкту — **49/49 пройдено** (7 Lab1 + 8 Lab2 + 15 Lab3 + **19 Lab5**), `Logs/lab5-tests.xml`:

`Lab5UnitTests` (без сервера):

| Тест | Що перевіряє |
| --- | --- |
| `Json_Telemetry_ParsesServerResponse` | JSON сервера → `TelemetryData` (кирилиця, числа, зайві ключі ігноруються) |
| `Json_MachineList_WrapperParses_TopLevelArrayIsRejected` | обгортка `{machines:[…]}` розбирається; масив/порожнє/HTML → помилка без винятку; `WrapArray` для відповіді НБУ і формат курсів |
| `Json_ReportPayload_RoundTrip_HasAllFieldsForServer` | `ToJson` містить усі поля, які перевіряє сервер, `List<string>` → JSON-масив, `FromJson` повертає те саме; розбір 201 і `{"error":…}` |
| `ReportBuilder_CopiesWizardReport_ComputesScoreAndPassed` | поля, округлення, score, passed за порогом, anonymous, обмеження correctAnswers, копія журналу, null → виняток |
| `ReportBuilder_FromRealWizardRun_MatchesStateMachine` | справжній `WizardStateMachine` лаби 3 (1 помилка) → правильний звіт |
| `NetworkStatus_Transitions_IdleLoadingSuccessErrorRetry` | усі переходи автомата, заборона паралельного запиту, ігнор запізнілих відповідей, лічильник спроб, послідовність подій |
| `NetworkStatus_CompleteFromApiResult_AndTitles` | `Complete` з `ApiResult`, тексти «ТАЙМ-АУТ», «НЕМАЄ З'ЄДНАННЯ», «ПОМИЛКА HTTP»… |
| `NetworkStatusView_ColorsTextAndRetryFollowState` | колір лампочки/заголовка і видимість «Повторити» в кожному стані |
| `ApiClient_BuildUrl_BaseTrimmed_DebugQueryAppended` | склеювання адрес, `?`/`&`, абсолютні адреси, мінімальний тайм-аут |
| `ApiClient_WrongPort_ReturnsConnectionError` | **помилковий шлях**: порт 1 → `ConnectionError`, код 0, без винятку |
| `Dashboard_WrongPort_ShowsErrorStateAndRetry` | дашборд з неправильним портом → червоний «НЕМАЄ З'ЄДНАННЯ», «Повторити» → спроба 2 |
| `ReportSender_WizardCompleted_StartsPost_ErrorWhenServerDown` | завершення `SafetyWizard` (лаба 3) **одразу** запускає POST (Loading, пакет з тими ж числами); сервер недоступний → Error, «НЕ надіслано» |

`Lab5ServerIntegrationTests` (тест сам запускає `node server.js` на порту 3057 з тимчасовим файлом звітів; якщо Node.js або `npm install` відсутні — `Assert.Ignore`):

| Тест | Що перевіряє |
| --- | --- |
| `Get_Health_MachinesAndTelemetry_RealServer` | реальні GET: health, 3 верстати, телеметрія в межах, другий запит — новий timestamp |
| `Get_UnknownMachine_Http404_WithServerMessage` | 404 → `HttpError`, повідомлення з JSON сервера |
| `DebugQuery_Fail503_IsHttpError_Delay_IsTimeout` | `?fail=503` → `HttpError 503`; `?delay=4000` при тайм-ауті 1 с → `Timeout`, клієнт не чекає 4 с |
| `Dashboard_RefreshesFromServer_ShowsTelemetryAndSwitchesMachine` | дашборд після `Start` заповнює кнопки й плитки; кнопка «Фрезерний» → телеметрія mill-02, підсвітка кнопки |
| `Post_Report_Returns201_StoredOnServer` | реальний POST через `ReportSender` → 201, id `R-NNNN`; звіт є в `GET /api/reports` і у файлі |
| `Post_InvalidReport_Http400_WithValidationMessage` | некоректний звіт → 400 з переліком помилок |

`Lab5SceneTests.Scene_Lab5_HasDashboardReportSenderAndStatusIndicators` — у сцені один XR Origin, дашборд з `ApiConfig`, 4 слоти, «Оновити», автооновлення, індикатор з «Повторити»; `ReportSender` посилається саме на `SafetyWizard` цієї сцени й на той самий `ApiConfig`; обидва індикатори звіту прив'язані до статусу; усі Canvas — World Space з `TrackedDeviceGraphicRaycaster`; якір телепорту.

Сервер: `npm test` — **7/7** (health, список, динаміка телеметрії, 404, POST 201 + GET, POST 400, `?fail`/`?delay`).

Збірка `Builds/Lab5/Lab5.exe` — успішна (110 МБ). Додатково зібраний exe запущено з `-batchmode -nographics` при запущеному `npm start`: у `Player.log` — `GET /api/machines → 200`, далі телеметрія **кожні 5 с** (видно і в консолі сервера, `lab5/api-log.txt`). Тобто HTTP до `localhost` працює і в збірці без зміни Player Settings.

## Скріншоти для звіту (`lab5/screenshots/`)

Зроблені `Lab5Screenshots.Capture` з **реальними запитами** до запущеного сервера (1920×1080, вид з голови користувача).

| Файл | Що показує |
| --- | --- |
| `01_dashboard_live_lathe.png` | дашборд з живими даними токарного верстата, зелений «УСПІХ» (код і час запиту), курси НБУ |
| `02_dashboard_mill_selected.png` | обрано фрезерний верстат (кнопка підсвічена), інші числа |
| `03_dashboard_press_selected.png` | прес — «ход/хв» |
| `04_status_loading.png` | жовтий «ЗАВАНТАЖЕННЯ… GET /api/machines/lathe-01/telemetry» |
| `05_status_http_error_503.png` | червоний «ПОМИЛКА HTTP 503: Штучна помилка сервера», «Повторити», «Дані застарілі» |
| `06_status_timeout.png` | «ТАЙМ-АУТ» (сервер затримує 7 с, клієнт чекає 2 с) |
| `07_status_connection_refused.png` | сервер зупинено: «НЕМАЄ З'ЄДНАННЯ (Cannot connect to destination host)» |
| `08_status_retry_success.png` | сервер знову запущено, повтор → зелений «УСПІХ» |
| `09_tablet_wizard_report_sent.png` | планшет: результат інструктажу «ДОПУЩЕНО ДО РОБОТИ» і «Звіт → сервер: УСПІХ» |
| `10_dashboard_report_post_success.png` | розділ POST на дашборді: «Звіт R-0001 збережено (HTTP 201…)», дані звіту |
| `11_report_post_error.png` | POST при вимкненому сервері: червоний «НЕМАЄ З'ЄДНАННЯ», «Звіт НЕ надіслано…», «Надіслати повторно» |
| `12_overview.png` | загальний план цеху: дашборд ліворуч, стенд і верстат праворуч |

Журнал запитів для звіту (замість скріншота Postman): **`lab5/api-log.txt`** — `curl -i` на кожен ендпоїнт (заголовки й тіла відповідей, 200/201/400/404/503, тайм-аут, connection refused), консоль сервера під час curl і під час роботи `Lab5.exe`, рядки `[Lab5][HTTP]` з консолі Unity і консоль сервера під час скріншотів.

Що студенту варто додати вручну (за бажанням): скріншот Play Mode з вікном Game/симулятора і Console з рядками `[Lab5][HTTP]`; скріншот консолі `npm start`; запит у Postman/браузері.

## Як запустити і протестувати в редакторі

1. **Сервер:** PowerShell → `cd $env:USERPROFILE\VR_dev\lab5\server` → `npm install` (перший раз) → `npm start`. Вікно не закривати — у ньому журнал запитів.
2. **Unity:** відкрити `Assets/Lab5/Scenes/Lab5_Telemetry.unity` (якщо її немає — меню **Lab5 → Build All**).
3. **Play** (XR Interaction Simulator, як у лабах 2–3). Через секунду дашборд ліворуч заповниться, у Console — `[Lab5][HTTP] GET … → 200 OK`, у консолі сервера — ті самі запити. Кожні 5 с числа оновлюються.
4. Підійти до дашборда: телепорт на білий диск перед ним (правий стік / **I** у симуляторі) або повернутися ліворуч. Керування симулятора — як у лабі 3: **]** правий контролер, права кнопка миші — повернути, **T** — Trigger.
5. Навести промінь на «Фрезерний верстат ФВ-32» → **T** — дані іншого верстата. «Оновити» — запит одразу. Зняти «Автооновлення» — числа перестануть змінюватися.
6. **Стани індикатора:**
   - помилка з'єднання — зупинити сервер (**Ctrl+C**) → за ≤ 5 с червоний «НЕМАЄ З'ЄДНАННЯ» і «Повторити»; знову `npm start` → «Повторити» → зелений;
   - завантаження і тайм-аут — у ассеті `Assets/Lab5/Data/ApiConfig` поле **Debug Query** = `delay=3000` (жовтий 3 с) або `delay=7000` (тайм-аут 5 с). Поле читається при створенні клієнта — змінювати **до** Play;
   - HTTP-помилка — **Debug Query** = `fail=503`. Після демонстрації — очистити поле.
7. **POST:** відкрити планшет (**U** або Menu лівого контролера) → «Інструктаж» → пройти тест → «Завершити». Справа вгорі на планшеті «Звіт → сервер: УСПІХ»; на дашборді — «Звіт R-0001 прийнято…»; у консолі сервера `POST /api/reports -> 201` і рядок звіту; файл `lab5/server/data/reports.json`; `http://localhost:3000/api/reports` у браузері. Без сервера — «НЕ надіслано», після `npm start` — «Надіслати повторно».
8. **НБУ:** «Курси НБУ» (потрібен інтернет).
9. Meta XR Simulator — як у лабі 3 (Meta → Meta XR Simulator → Activate, вимкнути XR Interaction Simulator).

**Тести:** Window → General → Test Runner → PlayMode → Run All (сервер запускати не треба — інтеграційні тести піднімають власний на порту 3057). Або batchmode: `Unity.exe -batchmode -projectPath …\Project -runTests -testPlatform PlayMode -testResults …\Logs\tests.xml`.

## Можливі питання на захисті

- **Що таке REST?** Стиль API поверх HTTP: ресурси мають адреси (`/api/machines/lathe-01/telemetry`), дія задається методом (GET — прочитати, POST — створити, PUT/PATCH — змінити, DELETE — видалити), стан передається в тілі (тут JSON), сервер не пам'ятає клієнта між запитами (stateless).
- **Чим GET відрізняється від POST?** GET лише читає, без тіла, параметри в URL, безпечний і ідемпотентний (повтор нічого не змінює), може кешуватися. POST несе тіло (наш JSON-звіт) і створює новий ресурс — повтор створить ще один звіт (тому «Надіслати повторно» лише після помилки).
- **Які HTTP-коди використано?** 200 OK, 201 Created (звіт створено, + заголовок `Location`), 400 Bad Request (невалідний звіт / JSON), 404 Not Found (невідомий верстат або маршрут), 500/503 (помилка сервера, через `?fail`). 2xx — успіх, 4xx — помилка клієнта, 5xx — помилка сервера.
- **Як працює `UnityWebRequest`?** Створюємо запит (`UnityWebRequest.Get` або `new UnityWebRequest(url, "POST")` з `UploadHandlerRaw` і `DownloadHandlerBuffer`), задаємо заголовки й `timeout`, `SendWebRequest()` повертає `AsyncOperation` — мережа працює у фоновому потоці Unity, головний потік не блокується. Після завершення — `result` (Success / ConnectionError / ProtocolError / DataProcessingError), `responseCode`, `downloadHandler.text`. Запит треба `Dispose` (у нас `using`).
- **Чому корутина, а не звичайний метод?** Синхронне очікування заблокувало б головний потік — у VR кадр «замерз би», а це нудота. Корутина (`IEnumerator` + `StartCoroutine`) виконується частинами: на `yield return request.SendWebRequest()` вона призупиняється, Unity малює кадри, а коли відповідь прийшла — продовжує з того ж місця. Альтернативи: `async/await` з `Awaitable` (Unity 6) або `Task`; корутина обрана як найпростіша і найпоширеніша в Unity, і її легко показати в тестах (`yield return client.Get(...)`).
- **Корутина — це потік?** Ні. Вона виконується в головному потоці, просто «по шматочках» між кадрами. Тому з неї можна змінювати UI. Справжня робота мережі — всередині рушія.
- **Як серіалізується JSON?** `JsonUtility.ToJson(obj)` / `FromJson<T>(text)`: класи з `[Serializable]` і публічними полями (або `[SerializeField]`). Не підтримує: масив на верхньому рівні (обхід — обгортка `{"items":[…]}`), `Dictionary`, властивості, `null` для простих типів, поліморфізм. Для складних випадків є `Newtonsoft.Json` (пакет `com.unity.nuget.newtonsoft-json`) — тут не потрібен.
- **Як відрізнити типи помилок?** `ConnectionError` — відповіді немає зовсім (сервер вимкнено → connection refused; немає мережі; тайм-аут — `error = "Request timeout"`). `ProtocolError` — відповідь є, але код 4xx/5xx. Невалідний JSON — `ParseError` (наш тип). Для кожного — свій текст і колір.
- **Навіщо тайм-аут?** Без нього запит до «завислого» сервера чекав би дуже довго, а індикатор вічно показував би «завантаження». `UnityWebRequest.timeout = 5` → через 5 с — помилка і можна повторити.
- **Що таке скінченний автомат статусу і навіщо?** Явні стани Idle/Loading/Success/Error і дозволені переходи. Не дає запустити два запити одночасно, не дає запізнілій відповіді «перефарбувати» індикатор, легко тестується без Unity.
- **CORS — чи потрібен?** Ні. CORS — правило **браузерів** для JavaScript з іншого домену. Unity-застосунок на ПК/Quest — не браузер, він CORS не перевіряє. Знадобився б лише для збірки WebGL (тоді сервер має віддавати `Access-Control-Allow-Origin`).
- **HTTP чи HTTPS?** Mock-сервер локальний, тому HTTP. Unity 6 за замовчуванням забороняє незахищений HTTP (*Player Settings → Allow downloads over HTTP = Not allowed*), але для `localhost` дозволено — збірка Lab5.exe працює з `http://localhost:3000` (перевірено). Для іншої машини в мережі (наприклад, Quest → ПК за IP) треба або HTTPS, або змінити цей параметр на *Always allowed*. API НБУ — HTTPS.
- **Як шолом Quest достукається до сервера?** `localhost` на шоломі — це сам шолом. Треба запустити сервер на ПК, вказати в `ApiConfig.baseUrl` IP ПК у Wi-Fi (`http://192.168.x.x:3000`), дозволити порт у брандмауері Windows і HTTP у Player Settings (див. вище). Через Quest Link (застосунок працює на ПК) `localhost` підходить.
- **Як працює звіт від візарда?** `SafetyWizard` (лаба 3) після «Завершити» викликає подію `Completed(WizardReport)`. `ReportSender` підписаний у `OnEnable` (`+=`) і відписується в `OnDisable` (`-=`, інакше — витік і виклики знищеного об'єкта). Обробник → `ReportBuilder` → `POST`. Лаба 3 нічого не знає про мережу — слабке зв'язування через подію.
- **Як сервер генерує «датчики»?** `телеметрія = база + амплітуда·sin(2π·t/період) + шум`; 80 % періоду — робота, 20 % — простій (оберти 0, вібрація ~0). Перевищення порогу → `warning`. Дані залежать від часу сервера, тому кожен запит — нові значення.
- **Як сервер перевіряє звіт?** `validateReport`: userId — непорожній рядок, числа ≥ 0, цілі для лічильників, correctAnswers ≤ totalQuestions, дата ISO, stepLog — масив рядків. Помилки → 400 з переліком. Звіти — у JSON-файлі (замість БД), id `R-0001`… за максимальним наявним.
- **Навіщо `?delay` і `?fail`?** Щоб на захисті показати стани «завантаження», «тайм-аут», «помилка HTTP» без зміни коду (через поле `Debug Query` в `ApiConfig`), і щоб тести перевіряли ці гілки.
- **Як тести запускають сервер?** `LocalMockServer` → `System.Diagnostics.Process` з `node server.js`, `PORT=3057`, `REPORTS_FILE` у Temp; чекаємо, поки порт відкриється; після тестів процес вбивається. Немає Node.js — тест не падає, а позначається Ignored.

## Проблеми і як вирішено

- **Скопійована тека Library «губила» скрипти лаб** (як у лабі 3): `Lab5Builder` не бачив `SafetyWizard` у сцені Lab3 (MonoScript без класу, у лозі навіть немає попередження). Вирішено службовим `Lab5Reimport.ReimportLabs` — примусовий реімпорт `Assets/Lab1`, `Lab2`, `Lab3`, `Lab5`, `Samples` (файли проєкту не змінюються). У звичайному клоні цього не буде.
- **`JsonUtility` не розбирає масив на верхньому рівні** → сервер віддає `{"machines":[…]}`; для НБУ — `JsonParser.WrapArray`.
- **Корутини не працюють у редакторі без Play Mode** (потрібні для скріншотів у batchmode) → `EditorRequestRunner` виконує ту саму корутину синхронно. Відправку звіту в скріншотах запущено тим самим `SendRoutine` (у грі її запускає подія `Completed`).
- **curl у Git Bash псував кирилицю в `-d '…'`** (аргументи командного рядка Windows не в UTF-8) → тіло POST для журналу передано файлом `--data-binary @report.json`.
- Збірка торкалася `ProjectSettings`/`Settings` (лише перезапис без змін вмісту) — ці файли відновлено з git, у коміт не потрапили.

## Зміни поза `Assets/Lab5` і `lab5/`

- `Project/ProjectSettings/EditorBuildSettings.asset` — **додано** сцену `Assets/Lab5/Scenes/Lab5_Telemetry.unity` (сцени Lab1–3 на місці).
- Файли лаб 1–3 **не змінювались**. Нових Unity-пакетів немає (`Packages/manifest.json` без змін).

## Що не перевірено (чесно)

- **Інтерактивний Play Mode руками** (промінь симулятора по кнопках дашборда, проходження візарда в Play Mode з реальною відправкою по події) не проганявся — усе робилось у batchmode. Ланцюжок «`Completed` → POST» перевірено тестом (`ReportSender_WizardCompleted_StartsPost…`), реальний POST — інтеграційним тестом і скріншотами, натискання кнопок — через `onClick.Invoke()` у тестах.
- **Meta XR Simulator** і **шолом** — не запускались (шолома немає).
- **Збірка `Lab5.exe` у VR-режимі** не запускалась; запущено лише `-batchmode -nographics` для перевірки HTTP (запити йдуть, автооновлення кожні 5 с).
- Робота з шолома Quest по Wi-Fi (IP ПК, брандмауер, *Allow downloads over HTTP*) — лише описано.
- Стан «завантаження» на скріншоті `04` виставлено викликом `Status.Begin` (синхронно «зловити» момент очікування неможливо); у грі він видно при `Debug Query = delay=3000`.
- Курси НБУ на скріншотах — реальна відповідь на момент зйомки; без інтернету цей рядок буде червоним.
