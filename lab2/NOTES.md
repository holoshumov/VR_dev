# Лабораторна робота 2. VR-сцена: пересування в просторі та маніпуляція об'єктами

Нотатки для звіту й підготовки до захисту. Тема наскрізного проєкту — **симулятор цеху**.

## Мета

Перенести сцену цеху у VR:

- налаштувати XR (XR Plug-in Management + OpenXR) і симулятор шолома;
- додати XR Rig із відстеженням голови та контролерів;
- реалізувати пересування: телепортацію і плавний рух із віньєткою (Comfort Vignette);
- реалізувати взаємодію з предметами: взяти, тримати, кинути;
- додати зону точного розміщення (Socket Interactor / Snap Zone).

## Середовище

| Що | Версія |
| --- | --- |
| Unity | 6000.3.30f1 (Unity 6.3 LTS), URP 17.3.0, Input System 1.20.1 |
| XR Interaction Toolkit (`com.unity.xr.interaction.toolkit`) | **3.3.2** + семпли *Starter Assets* і *XR Interaction Simulator* |
| OpenXR Plugin (`com.unity.xr.openxr`) | **1.16.1** (фічі Oculus Touch / Meta Quest Touch Plus Controller Profile, Meta Quest Support для Android) |
| XR Plug-in Management (`com.unity.xr.management`) | **4.6.1** |
| XR Core Utilities (`com.unity.xr.core-utils`) | 2.6.0 (залежність XRI) |
| XR Legacy Input Helpers | 2.1.13 (залежність OpenXR) |
| XR Hands (`com.unity.xr.hands`) | **1.7.3** (поки не використовується, знадобиться в лабах 3–4) |
| Meta XR Simulator (`com.meta.xr.simulator`) | **81.0.1** зі scoped registry `https://npm.developer.oculus.com` (scope `com.meta.xr`) |
| Shader Graph | 17.3.0 (потрібен Starter Assets) |
| Test Framework | 1.6.0 |

Версії XRI, OpenXR, XR Management і XR Hands — ті, що Unity 6.3 рекомендує для цього редактора: вони лежать у самому редакторі (`Editor/Data/Resources/PackageManager/Editor`) і позначені як *released for 6000.3*. Новіші XRI 3.7 / OpenXR 1.19 у реєстрі є, але навмисно не взяті: для лаби важлива стабільність. Meta XR Simulator 81.0.1 — остання версія в реєстрі Meta.

Гілка git: `lab-2` (злита в `main`). Сцена: `Project/Assets/Lab2/Scenes/Lab2_VR.unity`. Збірка: `Builds/Lab2/Lab2.exe` (не в git).

### Чому XRI + OpenXR, а не Meta XR All-in-One SDK

Методичка дозволяє обидва варіанти: «Meta XR All-in-One SDK (або Unity XRI)».

- **XRI + OpenXR** — відкритий стандарт. Та сама сцена працює з Quest (через Link або нативно на Android), з іншими шоломами і з симуляторами.
- **Meta XR Simulator** сам є OpenXR-рантаймом, тому теж працює з Unity OpenXR. Пакет `com.meta.xr.simulator` у проєкті є (вимога викладача).
- Для запасного тестування є **XR Interaction Simulator** зі семплів XRI. Він працює у звичайному Play Mode без жодного рантайму.

## Що зроблено (за пунктами завдання)

Вимоги взято з методички (`docs/labs-methodology.txt`, розділ «Лабораторна робота 2») і з уточнення викладача в Telegram: Meta XR Simulator, пересування, **телепортація**, базове захоплення.

| Вимога методички | Як виконано |
| --- | --- |
| Додати нову сцену для VR | `Assets/Lab2/Scenes/Lab2_VR.unity`, будує `Lab2Builder.BuildAll`. У Build Settings є і Lab1, і Lab2 |
| Імпортувати Meta XR All-in-One SDK **або Unity XRI** | XRI 3.3.2 + Starter Assets. OpenXR 1.16.1 + XR Plug-in Management: провайдер OpenXR для Windows і Android |
| Налаштувати Meta XR Simulator, вибрати синтетичну кімнату (Synthetic Room) | Пакет Meta XR Simulator 81.0.1 додано з реєстру Meta. Меню **Meta → Meta XR Simulator → Activate**. Кімната обирається в **Edit → Preferences → Meta XR → Meta XR Simulator → Selected Environment** (покроково — нижче). ⚠ Перший запуск качає сам симулятор і потребує GUI, тому зробити його має студент (див. «Що не перевірено») |
| XR Rig / OVRCameraRig: огляд і відстеження голови | `XR Origin (XR Rig)` зі Starter Assets: `XROrigin`, `Camera Offset`, Main Camera з `TrackedPoseDriver` (позиція й поворот голови), лівий/правий контролери з моделями Quest |
| Пересування: телепортація (Teleportation Area / Anchor) | **Teleportation Area** на всій підлозі + **3 Teleportation Anchor** (біля верстака, біля стенда, біля входу). Якір повертає користувача обличчям до об'єкта (`MatchOrientation.TargetUpAndForward`). Телепорт-промінь — правий стік уперед |
| …або плавний рух із затіненням периферії (Comfort Vignette) | Зроблено **обидва** варіанти. Лівий стік — плавний рух (`DynamicMoveProvider`), правий стік — снеп-поворот на 45° (`SnapTurnProvider`). **Tunneling Vignette** на камері реагує на рух, поворот, телепорт, grab-move і climb |
| Брати 3D-об'єкти контролерами, утримувати, кидати | 4 деталі на верстаку: шестерня, болт, гайковий ключ, корпус. На кожній `XRGrabInteractable` + `Rigidbody`: Velocity Tracking, **Throw On Detach**, Dynamic Attach. Взяти — Grip. Кинути — відпустити Grip під час руху контролера. `GrabHighlight` підсвічує деталь, `ReturnToStart` повертає її, якщо кинули за межі цеху |
| Зона точного розміщення (Socket Interactor / Snap Zone) на робочій поверхні | `SnapZone` на правому краю верстака: `XRSocketInteractor` + тригер-сфера + `AttachPoint`. Відпущена поруч деталь «примагнічується» і фіксується. `SnapZoneFeedback` фарбує плитку: жовта — порожньо, синя — деталь поруч, зелена — встановлено |
| Тестування без шолома (миша + клавіші) | 1) Meta XR Simulator (інструкція нижче). 2) XR Interaction Simulator: вмикається автоматично в Play Mode у редакторі. 3) 8 PlayMode-тестів Lab2 + 7 тестів Lab1 — **15/15 пройдено** |
| Окрема гілка `lab-N` → merge у `main` | Гілка `lab-2`, merge `--no-ff` у `main` |

## Сцена `Lab2_VR` (ієрархія)

```
Directional Light, Point Light (Workbench), Point Light (Hall)
Workshop          Floor (BoxCollider + TeleportationArea), Wall_North/South/East/West  — цех 14×14 м, стіни 3 м
Workbench         Top, Shelf, Leg_1..4, Label_Workbench (3D-текст)                    — стільниця на висоті 0,975 м
Stand             Base, Post, Panel, Label_Stand (підказка з керуванням)
Crates            Crate_1..3 — префаб Crate з Lab1 (перевикористання)
XR Interaction Manager
EventSystem       EventSystem + XRUIInputModule (для UI в Lab3)
XR Origin (XR Rig)                                         — префаб зі Starter Assets, старт (0, 0, −4)
  Camera Offset / Main Camera (+ TunnelingVignette)
  Camera Offset / Left Controller, Right Controller        — Near-Far Interactor, Teleport Interactor, Poke…
  Locomotion / Turn, Move, Grab Move, Teleportation, Climb, Gravity, Jump
Teleport Anchors  TeleportAnchor_Workbench, TeleportAnchor_Stand, TeleportAnchor_Entrance
Grabbables        Gear, Bolt, Wrench, Housing             — XRGrabInteractable + Rigidbody + GrabHighlight + ReturnToStart
SnapZone          XRSocketInteractor + SphereCollider (trigger) + SnapZoneFeedback; Indicator, AttachPoint, Label_SnapZone
```

## Ключові скрипти (`Project/Assets/Lab2/Scripts/`, asmdef `Lab2.Runtime`, namespace `Lab2`)

### `SnapZoneFeedback` — візуальний відгук сокета

- Поле `socket` (`XRSocketInteractor`) і `indicator` (`Renderer` плитки), три кольори.
- В `OnEnable` підписується на події сокета: `hoverEntered`, `hoverExited`, `selectEntered`, `selectExited` (`AddListener`). В `OnDisable` відписується, щоб вимкнений об'єкт не отримував подій.
- **Hover** — деталь увійшла в тригер, але ще не зафіксована: плитка синя.
- **Select** — сокет «захопив» деталь: плитка зелена, `IsOccupied = true`, `SnapCount++`, у лог пишеться назва деталі.
- **Select Exit** — деталь забрали рукою: плитка знову жовта (або синя, якщо деталь ще в тригері — `socket.hasHover`).
- Колір змінюється через `MaterialPropertyBlock` (`_BaseColor`), як в `ObstacleReaction` у Lab1. Так змінюється лише цей об'єкт, а матеріал-ассет лишається без змін.

### `GrabHighlight` — підсвічування деталі

- Підписується на ті самі події, але на `XRGrabInteractable` деталі.
- Hover (на деталь навели руку/промінь) → світло-жовтий відтінок.
- Select рукою → блакитний.
- Відпустили → колір матеріалу (`SetPropertyBlock(null)`).
- Перевірка `args.interactorObject is XRSocketInteractor`: деталь у сокеті теж «вибрана», але це не рука, тому вона не підсвічується як «у руці».

### `ReturnToStart` — деталь не губиться після кидка

- В `Awake` запам'ятовує стартову позицію й поворот.
- У `FixedUpdate` перевіряє `IsLost()`: деталь нижче `minHeight = −2 м` або далі `maxDistance = 25 м` від старту.
- Якщо так, `ResetToStart()` обнуляє `linearVelocity` / `angularVelocity` і ставить деталь на місце.

### Editor-скрипти (`Assets/Lab2/Editor/`)

Це допоміжні скрипти для відтворюваності, як у Lab1. Вони роблять те саме, що руками в редакторі.

- **`Lab2XRSetup.Configure`** (меню *Lab2 → Configure XR*):
  - `XRGeneralSettingsPerBuildTarget`: для Standalone і Android призначено OpenXR Loader і ввімкнено *Initialize XR on Startup*;
  - OpenXR: увімкнено Oculus Touch і Meta Quest Touch Plus Controller Profile, для Android ще й *Meta Quest Support*;
  - увімкнено *Use XR Interaction Simulator in scenes* (лише в редакторі);
  - матеріали Starter Assets переведено на шейдери URP;
  - Android: IL2CPP, ARM64, мінімум API 32 (для майбутнього тесту на Quest).
- **`Lab2Builder.BuildAll`** (*Lab2 → Build All*): налаштування XR → матеріали → сцена → Build Settings.
- **`Lab2Screenshots.Capture`** — скріншоти для звіту.
- **`Lab2Build.BuildWindows`** — `Builds/Lab2/Lab2.exe`.

### Компоненти XRI, які треба вміти пояснити

- **XR Origin** — «тіло» гравця у VR. `Camera Offset` піднімає камеру на висоту очей. Камера рухається за шоломом через **Tracked Pose Driver** (Input System), контролери — за руками.
- **XR Interaction Manager** — «диспетчер». Щокадру він вирішує, який інтерактор (рука, промінь, сокет) з яким інтерактивним об'єктом взаємодіє, і викликає події Hover/Select.
- **Interactor / Interactable**:
  - інтерактор — той, хто взаємодіє (Near-Far Interactor на руці, Teleport Interactor, Socket Interactor);
  - інтерактивний об'єкт — з ким взаємодіють (`XRGrabInteractable`, `TeleportationArea`, `TeleportationAnchor`).
- **Interaction Layers** — як шари фізики, тільки для XRI:
  - підлога і якорі мають шар **Teleport** (№31), тому їх «бачить» лише телепорт-промінь;
  - деталі й сокет мають шар **Default**, тому рука не може «схопити» підлогу, а промінь телепорту не хапає деталь.
- **Teleportation Provider** виконує сам телепорт (переміщує XR Origin).
  - **Teleportation Area** — можна в будь-яку точку колайдера.
  - **Teleportation Anchor** — лише у фіксовану точку з фіксованим поворотом.
- **Dynamic Move Provider** (плавний рух лівим стіком, напрямок — куди дивиться голова), **Snap Turn Provider** (поворот стрибком на 45° правим стіком).
- **Tunneling Vignette** — напівсфера навколо камери, що звужує поле зору під час руху/повороту. Мозок отримує менше конфліктного руху на периферії, тож менше заколисування (motion sickness).
- **XRGrabInteractable**:
  - Movement Type = **Velocity Tracking**: деталь рухається за рукою через фізику (`Rigidbody.velocity`), тому вдаряється в інші предмети. Instantaneous пройшла б крізь стіни;
  - **Throw On Detach**: після відпускання деталь зберігає швидкість руки, тобто кидок;
  - **Dynamic Attach**: деталь береться там, де її торкнулися, а не за центр.
- **XRSocketInteractor** — інтерактор без руки. Усе, що потрапляє в його тригер і не тримається рукою, він сам «вибирає» і ставить у `AttachPoint`. Під час наведення показує напівпрозорий «привид» деталі (*Show Interactable Hover Meshes*).

## Перевірка

PlayMode-тести (`Assets/Lab2/Tests/PlayMode/`, asmdef `Lab2.Tests.PlayMode`). Запуск разом із тестами Lab1 — **15/15 пройдено** (7 Lab1 + 8 Lab2, `Logs/lab2-tests.xml`):

1. `SnapZone_SelectEnterAndExit_ChangesIndicatorColor` — `XRInteractionManager.SelectEnter/SelectExit`: зона зайнята/вільна, плитка зелена/жовта, `SnapCount`, ім'я деталі.
2. `SnapZone_HoverEnterAndExit_ShowsHoverColor` — наведення робить плитку синьою, вихід — жовтою.
3. `SnapZone_DetailDroppedInsideTrigger_IsSnappedByPhysics` — «живий» сценарій без ручних викликів. Деталь з'являється в тригері, фізика й XRI самі фіксують її в сокеті.
4. `GrabHighlight_HandSelect_TintsAndClears` — `XRDirectInteractor` («рука») бере деталь: блакитна, відпустили — без підсвітки.
5. `GrabHighlight_SelectedBySocket_IsNotHeld` — деталь у сокеті не вважається «в руці».
6. `ReturnToStart_FallenBelowFloor_ReturnsToStart`.
7. `ReturnToStart_ThrownTooFar_ReturnsToStart`.
8. `Scene_Lab2VR_HasXROriginTeleportGrabAndSocket` — сцена містить:
   - рівно 1 XR Origin з камерою;
   - Continuous Move, Snap Turn і Teleportation Provider;
   - віньєтку, прив'язану до ≥3 провайдерів;
   - TeleportationArea;
   - ≥2 TeleportationAnchor на шарі Teleport;
   - ≥3 XRGrabInteractable з Rigidbody і Throw On Detach;
   - XRSocketInteractor з SnapZoneFeedback.

Збірка: `Builds/Lab2/Lab2.exe` зібрано без помилок (109 МБ, ~7 хв; `Logs/Lab2Build.BuildWindows.log`). Без OpenXR-рантайму (Link / Meta XR Simulator) .exe відкриється як звичайне вікно, але XR не стартує. Це очікувано.

## Скріншоти для звіту (`lab2/screenshots/`)

Зроблено автоматично (`Lab2Screenshots.Capture`, рендер у RenderTexture):

- `01_overview.png` — загальний план цеху: верстак, стенд, 3 точки телепорту (білі диски), ящики з Lab1.
- `02_xr_view_start.png` — вигляд з камери XR Origin на старті (висота очей 1,6 м).
- `03_xr_view_workbench.png` — вигляд після телепорту до верстака: контролери Quest, 4 деталі, жовта зона сокета.
- `04_snap_zone_empty.png` — сокет порожній (жовтий).
- `05_snap_zone_occupied.png` — шестерня встановлена в сокет (зелений). Стан відтворено в редакторі тим самим кольором, який ставить `SnapZoneFeedback`.

**Що зняти вручну** (бажано для звіту, бо автоматично без GUI це неможливо):

1. **Project Settings → XR Plug-in Management**: вкладки Windows і Android, позначено OpenXR. Підвкладка **OpenXR**: Interaction Profiles = Oculus Touch / Meta Quest Touch Plus, для Android — Meta Quest Support.
2. **Меню Meta → Meta XR Simulator → Activate** і вікно Meta XR Simulator у Play Mode із **синтетичною кімнатою** (Living Room тощо) — головна вимога методички.
3. **Play Mode**: промінь телепорту (дуга) на підлогу або якір, потім вигляд після телепорту.
4. **Play Mode**: деталь у руці (блакитна підсвітка); деталь над сокетом («привид» + синя плитка); деталь у сокеті (зелена плитка).
5. Hierarchy з розгорнутим `XR Origin (XR Rig)` і Inspector компонентів `XRGrabInteractable` (Gear), `XRSocketInteractor` + `SnapZoneFeedback` (SnapZone), `TeleportationAnchor`, `TunnelingVignetteController`.

## Як запустити і протестувати в редакторі

Спершу: Unity Hub → відкрити `VR_dev\Project` → у Project відкрити `Assets/Lab2/Scenes/Lab2_VR.unity`. Якщо сцени немає або вона зламалась — меню **Lab2 → Build All**.

### Варіант А. XR Interaction Simulator (працює одразу, без шолома й без завантажень)

1. Переконатися, що симулятор увімкнено: **Edit → Project Settings → XR Plug-in Management → XR Interaction Toolkit → Use XR Interaction Simulator in scenes** ✔ (`Lab2XRSetup` уже ввімкнув).
2. Натиснути **Play**. У сцені з'явиться `XR Interaction Simulator`, унизу ліворуч — панель з підказками.
3. Керування (з `XR Interaction Simulator Controls.inputactions`):

| Дія | Клавіші |
| --- | --- |
| Що рухаємо: голову / лівий / правий контролер | **H** / **[** / **]**, або **Tab** — по колу |
| Перемістити вибраний пристрій | **W A S D** (вперед/вліво/назад/вправо), **Q / E** (вниз/вгору) |
| Повернути (огляд) | затиснути **праву кнопку миші** і рухати мишею (або стрілки) |
| Стік вибраного контролера | **I J K L** |
| Grip (взяти) / Trigger | **G** / **T** |
| Кнопки A/B (X/Y) / Menu | **1** / **2** / **M** |
| Скинути пози | **R** |

4. **Телепортація:**
   - **]** (правий контролер), повернути його мишею на підлогу або на білий диск-якір;
   - затиснути **I** (стік уперед) — з'явиться дуга;
   - відпустити — телепорт, на мить спрацює віньєтка.
5. **Поворот:** правий контролер, **J** / **L** — снеп-поворот на 45°.
6. **Плавний рух:** **[** (лівий контролер), **I J K L** — рух у напрямку погляду. Під час руху видно затемнення країв (віньєтка).
7. **Взяти/кинути:**
   - підвести контролер до деталі на верстаку (WASD/QE) — деталь стане світло-жовтою (hover);
   - **G** — деталь у руці (блакитна);
   - щоб **кинути**, швидко рухати контролер (W або миша) і відпустити **G**.
8. **Сокет:** з деталлю в руці підвести її до жовтої плитки справа на верстаку — плитка стане синьою, з'явиться «привид». Відпустити **G** — деталь стане на місце, плитка зелена. У Console: `[Lab2] Деталь встановлено в зону: Gear`. Взяти знову — плитка жовта.

### Варіант Б. Meta XR Simulator (вимога методички)

Meta XR Simulator — окремий OpenXR-рантайм від Meta. Пакет `com.meta.xr.simulator` 81.0.1 лише керує ним, а сам симулятор (`SIMULATOR.dll`, синтетичні кімнати) завантажується при першій активації в `%LOCALAPPDATA%\MetaXR\MetaXrSimulator\<версія>\`. Потрібен інтернет. Окремо встановлювати Meta Quest Link не потрібно.

1. Unity → меню **Meta → Meta XR Simulator → Activate**.
   - При першому запуску з'явиться прогрес «Meta XR Simulator Installer» (завантаження zip у `Downloads` і розпакування) — дочекатися.
   - Після активації пункт *Activate* стає з галочкою. Пакет прописує змінну `XR_RUNTIME_JSON`, тож OpenXR у Play Mode під'єднується саме до симулятора.
2. **Вимкнути XR Interaction Simulator**, щоб два симулятори не конфліктували: Project Settings → XR Plug-in Management → XR Interaction Toolkit → зняти *Use XR Interaction Simulator in scenes*. Після тестування увімкнути назад.
3. **Синтетична кімната (Synthetic Room)**:
   - **Edit → Preferences → Meta XR → Meta XR Simulator** → блок *Servers* → **Selected Environment** — вибрати кімнату (за замовчуванням `LivingRoom`; список залежить від завантаженої версії, напр. Living Room / Bedroom / Game Room);
   - *Automatic servers* залишити ввімкненим — сервер кімнати стартує сам при Play;
   - або вручну: **Meta → Meta XR Simulator → Synthetic Environment Server → Start Environment Server** → вибрати кімнату у вікні *Environment Servers*.
4. Переконатися, що в Project Settings → XR Plug-in Management (вкладка Windows) позначено **OpenXR**, а в OpenXR є профіль **Oculus Touch Controller**. Це вже налаштовано.
5. Натиснути **Play**. Відкриється вікно **Meta XR Simulator**: зображення з «шолома», панелі пристроїв (Headset, Left/Right Controller) та синтетична кімната.
6. Керування в Meta XR Simulator (за документацією Meta; точні клавіші показано в самому вікні симулятора, розділ *Input* / *Keyboard & Mouse*):
   - огляд головою — затиснути праву кнопку миші й рухати мишею;
   - переміщення шолома — **W A S D**, вгору/вниз — **Q / E**;
   - керування контролерами — перемкнути режим керування на контролер (у панелі симулятора), далі миша рухає контролер, кнопки миші/клавіші — Trigger і Grip;
   - підтримується геймпад Xbox: стіки мапляться на стіки контролерів Quest. Так найзручніше перевіряти рух (лівий стік), телепорт і поворот (правий стік).
7. Перевірити: телепорт на підлогу і на 3 якорі; плавний рух із віньєткою; снеп-поворот; взяти деталь (Grip), кинути, поставити шестерню в сокет (плитка зелена).
8. Після тестування — **Meta → Meta XR Simulator → Deactivate** (повертає попередній OpenXR-рантайм).

### Варіант В. Збірка

- Меню **Lab2 → Build Windows** → `Builds\Lab2\Lab2.exe`.
- Запускати при активному OpenXR-рантаймі: Meta Quest Link з підключеним шоломом або Meta XR Simulator, призначений системним рантаймом.

## Можливі питання на захисті

- **Що таке XR Origin і навіщо Camera Offset?**
  - XR Origin — точка відліку трекінгу, «тіло» гравця.
  - Шолом повідомляє позицію голови відносно підлоги/центру ігрової зони. XR Origin переносить цю зону у світ гри.
  - Camera Offset піднімає камеру на висоту очей, якщо пристрій не дає висоти.
  - Телепорт рухає саме XR Origin, а не камеру.
- **Як камера рухається за головою?** Компонент **Tracked Pose Driver** (Input System) щокадру бере позицію й поворот пристрою XR HMD і записує в transform камери. Для контролерів — те саме з позами лівого/правого контролера.
- **Що таке OpenXR і XR Plug-in Management?**
  - OpenXR — відкритий стандарт API між застосунком і VR-рантаймом: Quest Link, SteamVR, Meta XR Simulator.
  - XR Plug-in Management вибирає, який провайдер (loader) ініціалізувати на кожній платформі.
  - Interaction Profile (Oculus Touch) описує кнопки контролера.
- **Teleportation Area vs Anchor?** Area — телепорт у будь-яку точку поверхні (підлога). Anchor — у фіксовану точку з фіксованим поворотом (біля верстака, обличчям до нього).
- **Чому телепорт-промінь не «хапає» деталі, а рука не хапає підлогу?** Interaction Layers: підлога/якорі на шарі *Teleport*, з ним працює лише Teleport Interactor. Деталі на *Default* — з ними працює Near-Far Interactor руки.
- **Навіщо віньєтка (Comfort/Tunneling Vignette)?**
  - Штучний рух (стік) при нерухомому тілі дає конфлікт між зором і вестибулярним апаратом, а це заколисування.
  - Затемнення периферії зменшує сприйняття руху.
  - Тут вона реагує на провайдери руху, повороту й телепорту.
- **Телепорт чи плавний рух — що комфортніше?** Телепорт майже не викликає заколисування, але менш «природний». Плавний рух потребує віньєтки й снеп-повороту замість плавного.
- **Як працює кидок?** `XRGrabInteractable.throwOnDetach = true`: XRI усереднює швидкість руки за останні кадри, а при відпусканні Grip записує її в `Rigidbody` деталі. Далі деталь летить під дією фізики.
- **Velocity Tracking vs Instantaneous vs Kinematic?**
  - Instantaneous — деталь «телепортується» за рукою щокадру, проходить крізь стіни.
  - Kinematic — рух через `MovePosition`, плавніше, але без реакції на зіткнення.
  - Velocity Tracking — рух через швидкість Rigidbody, деталь зіштовхується з іншими об'єктами.
- **Як працює Socket Interactor?**
  - Це інтерактор без контролера з тригер-колайдером.
  - Деталь, що потрапила в тригер, стає ціллю наведення (hover). Коли рука її відпускає, сокет робить select, і деталь переноситься в `attachTransform`.
  - Щоб забрати деталь, її знову хапають рукою: рука «відбирає» select у сокета.
- **Як `SnapZoneFeedback` дізнається, що деталь встановлено?** Підписка на UnityEvent сокета `selectEntered` / `selectExited` (а для наведення — `hoverEntered` / `hoverExited`) у `OnEnable` через `AddListener`.
- **Чому `MaterialPropertyBlock`, а не `renderer.material.color`?** `renderer.material` створює копію матеріалу на кожен об'єкт (витік пам'яті, ламає батчинг). Property block змінює значення лише для цього рендерера.
- **Чому у шестерні MeshCollider, а не CapsuleCollider?** Для плаского циліндра Unity ставить капсулу, а капсула з висотою меншою за діаметр стає кулею, і шестерня котилася б. Опуклий (`convex`) MeshCollider повторює форму, а `convex` обов'язковий для Rigidbody.
- **Як тестувати без шолома?**
  - Meta XR Simulator — рантайм OpenXR із синтетичною кімнатою; керування мишею/клавіатурою/геймпадом.
  - XR Interaction Simulator з XRI — емулює шолом і контролери в Play Mode.
  - Плюс автоматичні PlayMode-тести.

## Проблеми і як вирішено

- **Meta XR Simulator 81 — «тонкий» пакет.** Пакет із реєстру Meta (~300 КБ) містить лише Editor-скрипти. Сам симулятор він завантажує при першій активації (меню *Meta → Meta XR Simulator → Activate*) у `%LOCALAPPDATA%\MetaXR\MetaXrSimulator`. Це поза репозиторієм і потребує GUI, тому активацію не виконано. Пакет встановлено, скомпільовано без помилок, інструкція — вище. Без Meta XR Core SDK пакет працює з Unity OpenXR. Тулбар-кнопки Meta немає (вона з'являється лише з `com.meta.xr.sdk.core`), тому використовується меню *Meta*.
- **Рожеві матеріали Starter Assets.** Контролери й диски телепорту мали стандартний шейдер Built-in. `MaterialPipelineHandler` зі семпла підміняє шейдер на URP при відкритті редактора, але в batchmode зміни не записувалися на диск. Виправлено в `Lab2XRSetup.ApplyStarterAssetsShaders`: кожен матеріал зі списку handler-а примусово переводиться на URP і зберігається (`AssetDatabase.SaveAssetIfDirty`).
- **Шестерня-«куля».** Для плаского циліндра стандартна капсула стає сферою. Замінено на опуклий `MeshCollider`.
- **Порівняння кольорів у тестах.** Колір, прочитаний з `MaterialPropertyBlock`, відрізнявся в останніх знаках float. Додано порівняння з допуском (`AssertColor`).
- **OpenXR без рантайму.** У Play Mode / тестах у лозі є `xrCreateInstance: XR_ERROR_RUNTIME_UNAVAILABLE`: на ноутбуці немає OpenXR-рантайму (ні Quest Link, ні активованого Meta XR Simulator). XR просто не стартує, тести не падають. Для керування в редакторі є XR Interaction Simulator.
- **Gravity/Jump у віньєтці.** Віньєтка підключена до всіх провайдерів локомоції, крім Gravity і Jump. Це не «штучний» рух, а гравітація могла б тримати віньєтку постійно ввімкненою.
- **Build Settings.** `Lab1Builder.BuildAll` перезаписує Build Settings лише сценою Lab1. Якщо його запускати повторно, потім треба запустити `Lab2Builder.BuildAll`: він ставить у Build Settings обидві сцени.

## Що не перевірено (чесно)

- **Meta XR Simulator у дії** (активація, завантаження рантайму, синтетична кімната, клавіші): потрібні GUI редактора й завантаження поза репозиторієм. Клавіші описано за документацією Meta, їх треба звірити з вікном симулятора.
- **Інтерактивна гра в Play Mode** з XR Interaction Simulator руками не проганялась: усе робилося в batchmode. Логіку сокета, підсвітки й повернення деталей перевірено PlayMode-тестами, наявність і налаштування всіх компонентів — тестом сцени. Відчуття руху, віньєтку й дугу телепорту треба побачити самому в Play Mode.
- **Справжній шолом Quest** — немає. Android-збірка не робилась: налаштування OpenXR/Meta Quest для Android виставлено, але APK не збирався.
- **`Lab2.exe`** зібрано, але без OpenXR-рантайму XR не стартує, тому VR-режим .exe не перевірено.
