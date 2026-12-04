# Лабораторна робота 1. Знайомство з Unity: 3D-сцена, префаби, скрипти та фізика зіткнень

Нотатки для звіту й підготовки до захисту. Тема наскрізного проєкту — **симулятор цеху**.

## Мета

Освоїти редактор Unity, роботу з об'єктами й компонентами, C#-скрипти, фізику (Rigidbody, колайдери, тригери), префаби, теги та камеру Cinemachine.

## Середовище

| Що | Версія |
| --- | --- |
| Unity | 6000.3.30f1 (Unity 6.3 LTS), шаблон Universal 3D (URP) |
| URP | 17.3.0 |
| Cinemachine | 3.1.4 |
| Input System | 1.20.1 (Active Input Handling = Input System) |
| Test Framework | 1.6.0 |
| IDE | Visual Studio 2022 Community (workload «Game development with Unity»), VS Code |

Гілка git: `lab-1`. Сцена: `Project/Assets/Lab1/Scenes/Lab1_Workshop.unity`. Збірка: `Builds/Lab1/Lab1.exe` (не в git).

## Що зроблено (за пунктами завдання)

Вимоги взято з методички (`docs/Лабораторні роботи.pdf`) і з повідомлення викладача в Telegram від 01.09.

| Вимога | Як виконано |
| --- | --- |
| Установка Unity Hub та Unity | Unity Hub 4.0.2, Unity 6000.3.30f1 з Android і Windows Build Support |
| Створення проєкту (URP) | Проєкт `Project/` із шаблону Universal 3D |
| Налаштувати Unity + VS / VS Code | Встановлено VS 2022 з workload для Unity і пакет `com.unity.ide.visualstudio` |
| Сцена приміщення/цеху з 3D-об'єктами та світлом | Цех 20×20 м: підлога, 4 стіни (3 м), верстак, стенд, ящики, небезпечна зона. Світло: Directional Light + 2 Point Light |
| Скрипт анімації об'єкта | `Rotator` — обертання + погойдування (шестерня на стенді, деталі) |
| Керування об'єктом з клавіатури | `PlayerController` — WASD/стрілки, Space — стрибок |
| Переміщення вправо-вліво, вгору-вниз | A/D — вліво/вправо, W/S — вперед/назад, Space — вгору (стрибок), вниз — гравітація |
| Камера CinemachineCamera | `CM FollowCamera`: `CinemachineCamera` + `CinemachineFollow` (відступ (0, 9, −5)) + `CinemachineRotationComposer`; на Main Camera — `CinemachineBrain` |
| Фізика: Rigidbody, колайдери, гравітація, перешкоди | Гравець і ящики мають Rigidbody; ящики можна штовхати |
| Виявлення зіткнень (OnCollisionEnter) | `PlayerCollisionHandler.OnCollisionEnter` |
| Тригер-зони (OnTriggerEnter) | Деталі — тригери; `PlayerCollisionHandler.OnTriggerEnter` збирає їх |
| Теги і різні дії залежно від тегу | `Obstacle` → ящик блимає червоним; `Hazard` → гравець повертається на старт, лічильник падінь +1; `Collectible` → деталь зібрана, рахунок +1 |
| Щонайменше один Prefab | `Detail.prefab` (деталь-шестерня) і `Crate.prefab` (ящик) |
| Розставити префаб на сцені | 4 ящики розставлені в сцені; 8 деталей створює `CollectibleSpawner` через `Instantiate` під час запуску |
| UI з лічильником (план курсу) | `ScoreUI`: «Деталі: N   Падіння в небезпечну зону: M» |
| Тестування без шолома | Звичайне вікно Game / збірка під Windows, клавіатура |

## Ключові скрипти (`Project/Assets/Lab1/Scripts/`)

- **`Tags`** — константи імен тегів, щоб не писати рядки вручну в кількох місцях.
- **`PlayerController`** — рух гравця.
  - Клавіші читаються через новий Input System (`Keyboard.current`), бо в Unity 6 старий `Input` вимкнено.
  - Натискання Space ловимо в `Update`, а фізику застосовуємо у `FixedUpdate`, бо фізика рахується з фіксованим кроком.
  - Рух — зміною `rb.linearVelocity` по X і Z. Y не чіпаємо, щоб працювала гравітація.
  - `normalized` — щоб по діагоналі не рухатися швидше.
  - Стрибок — `AddForce(..., ForceMode.Impulse)`, тільки якщо `IsGrounded()`, тобто промінь `Physics.Raycast` униз досягає землі.
  - `Respawn()` повертає на стартову позицію.
- **`PlayerCollisionHandler`** — реакції на зіткнення за тегом.
  - `OnCollisionEnter` спрацьовує при ударі об звичайний колайдер: це ящики (`Obstacle`) і небезпечна зона (`Hazard`).
  - `OnTriggerEnter` спрацьовує при вході в колайдер з `isTrigger = true`: це деталі (`Collectible`).
  - Тег перевіряється через `CompareTag`: він швидший і не створює зайвих рядків.
- **`GameManager`** — одиночка (`Instance`), зберігає рахунок і кількість падінь. Подія `ScoreChanged` повідомляє UI.
- **`Collectible`** — `Collect()` додає очки й знищує деталь (`Destroy`). Прапорець `collected` захищає від подвійного зарахування.
- **`ObstacleReaction`** — ящик на 0,3 с стає червоним через `MaterialPropertyBlock`. Так змінюється колір лише цього об'єкта, без копіювання матеріалу.
- **`Rotator`** — анімація кодом: `transform.Rotate` кожен кадр з урахуванням `Time.deltaTime`, плюс погойдування за синусом.
- **`CollectibleSpawner`** — у `Start` створює 8 копій префабу `Detail` через `Instantiate` у випадкових точках. Генератор `System.Random(seed)` дає однакові позиції при кожному запуску.
- **`ScoreUI`** — виводить рахунок у `UnityEngine.UI.Text`.

Editor-скрипти (`Assets/Lab1/Editor/`) — допоміжні, для відтворюваності. Вони потрібні не для гри, а щоб будувати проєкт без ручної роботи:

- `Lab1Builder.BuildAll` будує сцену, матеріали, префаби й теги;
- `Lab1Screenshots.Capture` робить скріншоти;
- `Lab1Build.BuildWindows` збирає `.exe`.

## Перевірка

PlayMode-тести (`Assets/Lab1/Tests/PlayMode/`) — **7/7 пройдено**:

- рух по +X;
- збір деталі тригером;
- падіння в небезпечну зону з поверненням на старт;
- удар об ящик;
- захист від подвійного збору;
- детермінований спавн префабів;
- наявність об'єктів у сцені.

Збірка `Lab1.exe` запускається без помилок у лозі.

## Скріншоти для звіту (`lab1/screenshots/`)

- `01_game_view.png` — вигляд з камери Cinemachine за гравцем.
- `02_overview.png` — увесь цех згори.
- `03_workbench.png` — верстак і стенд з деталями (префаб `Detail`) та шестернею, що обертається.

Що ще варто зняти вручну з відкритим редактором (бажано для звіту):

- **Hierarchy + Inspector** гравця: компоненти Rigidbody, PlayerController, PlayerCollisionHandler, тег Player.
- **Inspector `CM FollowCamera`**: CinemachineCamera, Follow, Rotation Composer.
- **Project → Prefabs** (Detail, Crate) і **Tags & Layers** з тегами Collectible / Hazard / Obstacle.
- **Play Mode**: лічильник «Деталі: 3» після збору кількох деталей.

## Як запустити

- **Редактор:** Unity Hub → Add → `VR_dev\Project` → відкрити `Assets/Lab1/Scenes/Lab1_Workshop.unity` → Play.
- **Готова гра:** `Builds\Lab1\Lab1.exe`. Перед цим зібрати через меню **Lab1 → Build Windows**.
- **Керування:** WASD / стрілки — рух, Space — стрибок.

## Можливі питання на захисті

- **Update і FixedUpdate — у чому різниця?** Update викликається щокадру, частота плаває. FixedUpdate викликається з фіксованим кроком (0,02 с) і призначений для фізики.
- **Колайдер і тригер — у чому різниця?** Звичайний колайдер фізично зупиняє об'єкт і викликає `OnCollision*`. Тригер (`isTrigger`) пропускає крізь себе і викликає `OnTrigger*`. Щоб ці події взагалі спрацювали, хоча б в одного з двох об'єктів має бути Rigidbody.
- **Що таке префаб?** Шаблон об'єкта з компонентами. Зміни в префабі застосовуються до всіх його копій, а `Instantiate` створює копії під час гри.
- **Навіщо Cinemachine?** Камера налаштовується компонентами, без коду: за ким стежити (Follow), куди дивитися (LookAt / Rotation Composer), з яким відступом.
- **Навіщо `Time.deltaTime` у `Rotator`?** Щоб швидкість обертання не залежала від FPS.
- **Чому `linearVelocity`, а не `velocity`?** У Unity 6 властивість `velocity` перейменували на `linearVelocity`.

## Проблеми і як вирішено

- **Камера за стіною.** З відступом (0, 6, −9) камера опинялася за передньою стіною, і стіна закривала кадр. Відступ змінено на (0, 9, −5), старт гравця — на (0, 1, −4).
- **Старий `Input.GetAxis` не працює.** У шаблоні Unity 6 Active Input Handling = Input System, тому використано `Keyboard.current`.
