# Лабораторна робота 4. Природні взаємодії руками (Hand Tracking)

Нотатки для звіту й підготовки до захисту. Тема наскрізного проєкту — **симулятор цеху**: у цеху з лабораторної 2 користувач без контролерів збирає вузол «вал + підшипник + шестерня», натискає кнопки й тумблери пальцем, а табло показує розпізнані жести рук.

## Мета

- перевести введення на відстеження рук (Hand Tracking) замість контролерів;
- показати синтетичні руки й обробити позиції суглобів пальців (жести);
- брати предмети щипком (Pinch-to-Grab) без кнопок контролера;
- натискати пальцем об'ємні кнопки, тумблери, слайдер (Poke Interaction);
- зробити сценарій збирання/розбирання вузла з правильними монтажними пазами і зворотним зв'язком;
- тестувати без шолома (XR Interaction Simulator у режимі рук, Meta XR Simulator «Hands»).

## Середовище

| Що | Версія |
| --- | --- |
| Unity | 6000.3.30f1 (Unity 6.3 LTS), URP 17.3.0, Input System 1.20.1 |
| XR Interaction Toolkit | **3.3.2** + семпли *Starter Assets*, *XR Interaction Simulator* (з Lab2) і **нові** *Hands Interaction Demo* |
| XR Hands (`com.unity.xr.hands`) | **1.7.3** (був у manifest з Lab2) + **новий** семпл *HandVisualizer* (моделі рук `LeftHand.fbx`/`RightHand.fbx`, без нього префаби рук з Hands Interaction Demo не мають мешу) |
| OpenXR Plugin | 1.16.1. **Нові фічі** для Windows і Android: *Hand Tracking Subsystem*, *Meta Hand Tracking Aim*, *Hand Interaction Profile* |
| Meta XR Simulator | 81.0.1 (з Lab2) |

Нових пакетів у `manifest.json` **не додавалося**. Семпли скопійовано з `Library/PackageCache/.../Samples~` (як у Lab2) у:

- `Assets/Samples/XR Interaction Toolkit/3.3.2/Hands Interaction Demo/`
- `Assets/Samples/XR Hands/1.7.3/HandVisualizer/`

Гілка: `lab-4`. Сцена: `Project/Assets/Lab4/Scenes/Lab4_Hands.unity`. Збірка: `Builds/Lab4/Lab4.exe` (не в git).

## Що зроблено (за пунктами методички)

Вимоги — з `docs/labs-methodology.txt` (розділ «Лабораторна робота 4») і з Telegram (викладач: Hand Tracking, Pinch, сокети фіксації деталей — Snap Interactor).

| Вимога методички | Як виконано |
| --- | --- |
| Перевести систему вводу в режим відстеження рук | `Lab4XRSetup.Configure`: увімкнено OpenXR-фічі **Hand Tracking Subsystem** (дає 26 суглобів кожної руки через `XRHandSubsystem`), **Meta Hand Tracking Aim** (промінь руки + щипок як «кнопка» select), **Hand Interaction Profile** — для Windows і Android. У сцені замість контролерного XR Origin стоїть **XR Origin Hands (XR Rig)** із семпла *Hands Interaction Demo*: `XRInputModalityManager` сам перемикає руки ↔ контролери, залежно від того, що відстежується |
| Синтетичні руки й обробка позицій пальців | Моделі рук (`XRHandSkeletonDriver` + меш із семпла HandVisualizer) рухаються за суглобами. Власний **`HandGestureReader`** щокадру читає суглоби з `XRHandSubsystem`, рахує **силу щипка** (відстань кінчиків великого і вказівного) і **жест** (`HandGestureMath`: відкрита долоня, кулак, «великий палець вгору», вказівний палець, щипок). **Табло жестів** показує жест і силу щипка кожної руки, лампа має колір жесту, смужка — сила щипка, на «клас» спалахує зелений знак **OK!** |
| Захоплення об'єктів щипком (Pinch-to-Grab) / долонею без кнопок | Деталі (вал, підшипник, шестерня) — `XRGrabInteractable` + `Rigidbody`. Їх бере **Near-Far Interactor** руки: select = щипок (pinch) або хапання (grasp) — кнопки контролера не потрібні |
| Фізична взаємодія пальцями: тумблери, слайдери, об'ємні кнопки (Poke) | **Пульт** біля верстака: 3 об'ємні кнопки (СТАРТ / СТОП двигуна, РОЗІБРАТИ вузол), 2 тумблери (СВІТЛО — лампа над пультом, ВЕНТИЛЯТОР), слайдер ШВИДКІСТЬ ДВИГУНА. Натискає **XR Poke Interactor** на кінчику вказівного пальця. На кожному елементі `XRPokeFilter` (натискати лише згори вниз, вісь −Y, кут ≤ 45°), у кнопок ще `XRPokeFollowAffordance` — ковпачок опускається за пальцем на ≤ 12 мм |
| Збирання/розбирання вузла: взяти деталь рукою, встановити в правильний паз, візуальний зворотний зв'язок | **Монтажна плита** з 3 пазами (`PartSocketInteractor` — нащадок `XRSocketInteractor`, приймає лише деталь з потрібним `partId`). Кільце паза: жовте — порожньо, синє — піднесли правильну деталь, **червоне** — неправильну (вона не фіксується, «привид» теж червоний, звучить низький сигнал), **зелене зі світінням** — зафіксовано (звук «дзень»). Табло «**Зібрано N/M**», лампа станції помаранчева → зелена і «ВУЗОЛ ЗІБРАНО!». **Розбирання**: взяти деталь з паза щипком (прогрес зменшується) або кнопкою РОЗІБРАТИ (усі деталі повертаються на лоток) |
| Тестування без шолома: Meta XR Simulator «Hands», жести гарячими клавішами | Покрокові інструкції нижче: XR Interaction Simulator (режим рук, клавіші N/M/K/L/O/P) і Meta XR Simulator. Плюс **48 PlayMode-тестів** (7 Lab1 + 8 Lab2 + 33 Lab4) — усі пройдено |
| Окрема гілка | `lab-4` (від `main` з Lab1–2) |

## Сцена `Lab4_Hands` (ієрархія)

Сцену будує `Lab4Builder.BuildAll`: відкриває `Lab2_VR.unity`, прибирає з неї контролерний XR Origin, деталі й сокет Lab2 та зберігає **копію** як `Lab4_Hands.unity` (файл Lab2 не змінюється). Цех, верстак, стенд, ящики Lab1, точки телепорту — з Lab2.

```
Workshop, Workbench, Stand, Crates, Teleport Anchors, lights        — з Lab2
XR Interaction Manager, EventSystem                                  — з Lab2
XR Origin Hands (XR Rig)       (-1.8, 0, 1.95)                       — семпл Hands Interaction Demo
  Camera Offset / Main Camera
  Camera Offset / Left Hand, Right Hand   Near-Far Interactor (щипок), Poke Interactor (вказівний), модель руки
  Camera Offset / Left Controller, Right Controller (вмикаються, коли беруть контролери)
  XRInputModalityManager, Locomotion ...
PartsTray / Tray, Label_Tray                                         — лоток на верстаку
Parts / Shaft, Bearing, Gear     AssemblyPart + Rigidbody + XRGrabInteractable + GrabHighlight + ReturnToStart (Lab2)
AssemblyStation                  AssemblyStation + AudioSource
  FixturePlate
  Slot_Shaft, Slot_Bearing, Slot_Gear   PartSocketInteractor + SphereCollider(trigger) + AssemblySlot; Indicator, AttachPoint, Label
  ProgressBoard / Panel, Label_Progress, StatusLamp
PokeConsole                      Pedestal, Desk, Backboard, Fan (SpinningPart)
  Controls / Button_Start, Button_Stop, Button_Disassemble   XRSimpleInteractable + XRPokeFilter + XRPokeFollowAffordance + PokeButton
  Controls / Toggle_Light, Toggle_Fan                         XRSimpleInteractable + XRPokeFilter + PokeToggleSwitch
  Controls / Slider_Speed                                     PokeSlider + XRPokeFilter
  Controls / Motor / Rotor                                    SpinningPart
ConsoleLamp                      LampSwitch + Point Light
HandGestureReaders / Left Hand Gestures, Right Hand Gestures  HandGestureReader
GestureBoard                     GestureDisplay; Panel, Label_Gestures, LeftLamp, RightLamp, Left/RightPinchBar, OkSign
```

Зв'язки «кнопка → дія» — **persistent UnityEvent** (видно в Inspector, поле *On Pressed* / *On Toggled* / *On Value Changed*): СТАРТ → `SpinningPart.StartRotation`, СТОП → `StopRotation`, РОЗІБРАТИ → `AssemblyStation.DisassembleAll`, СВІТЛО → `LampSwitch.SetOn(bool)`, ВЕНТИЛЯТОР → `SpinningPart.SetRunning(bool)`, слайдер → `SpinningPart.SetSpeed01(float)`.

## Ключові скрипти (`Project/Assets/Lab4/Scripts/`, asmdef `Lab4.Runtime`, namespace `Lab4`)

### `HandGestureMath` — математика жестів (чистий C#)

- Без `MonoBehaviour` і без XR, тому тестується на синтетичних позах.
- **Сила щипка** `PinchStrength(thumbTip, indexTip)`: відстань ≤ 1 см → 1, ≥ 6 см → 0, між ними лінійно.
- **Випрямленість пальця** `FingerExtension(wrist, proximal, tip)` = скалярний добуток одиничних векторів «зап'ястя → основа пальця» і «основа → кінчик» (тобто cos кута). Прямий палець ≈ 1, зігнутий під 90° ≈ 0, загнутий до долоні < 0. Не залежить від розміру руки й від того, як рука повернута.
- **Класифікація** `Classify(joints, up)` — перевірки від специфічного до загального:
  1. **Великий палець вгору**: чотири пальці зігнуті (кожен < 0.2, середнє < −0.2), великий прямий (> 0.8) і дивиться вгору (cos з «вгору» > 0.6);
  2. **Щипок**: сила щипка ≥ 0.95 (кінчики ближче ~1.25 см);
  3. **Вказівний палець**: вказівний > 0.7, решта зігнуті;
  4. **Відкрита долоня**: усі чотири > 0.7, великий прямий, щипка немає;
  5. **Кулак**: чотири зігнуті;
  6. інакше — «—» (None).
- Пороги підібрано на записаних позах XR Interaction Simulator (Open / Thumb / Poke / Pinch / Fist / Grab) — тест перевіряє їх для обох рук.
- `HandJointPositions` — 12 потрібних суглобів; `FromJointArray` бере їх з масиву 26 суглобів у порядку `XRHandJointID` (Wrist = 0, Palm = 1, ThumbMetacarpal = 2, …).

### `HandGestureReader` — читання суглобів з XR Hands

- Знаходить запущений `XRHandSubsystem` (`SubsystemManager.GetSubsystems`) — це або реальний OpenXR Hand Tracking, або симулятор (XR Interaction Simulator реєструє власний hand subsystem).
- Щокадру: `subsystem.leftHand/rightHand` → `hand.GetJoint(XRHandJointID.IndexTip).TryGetPose(out Pose)` для 12 суглобів → `ApplyJoints`.
- Пози задані відносно XR Origin, тому «вгору» = `Vector3.up`.
- Властивості `IsTracked`, `PinchStrength`, `CurrentGesture`; подія `GestureChanged` — лише коли жест змінився.

### `GestureDisplay` — табло жестів

- Підписується на `GestureChanged` обох рук; на «великий палець вгору» показує знак **OK!** на 2 с.
- Щокадру оновлює текст («Ліва: Щипок (0.97)»), колір ламп (`GestureColor`: синій — долоня, зелений — «клас», жовтий — щипок, білий — вказівний, червоний — кулак) і довжину смужок сили щипка (масштаб по X).

### `AssemblyLogic` — логіка збирання (чистий C#)

- Словники «паз → яку деталь приймає» і «паз → яка деталь стоїть».
- `TryInstall(slotId, partId)` → `Installed` / `WrongPart` / `SlotOccupied` / `UnknownSlot`; `Remove(slotId)` — розбирання; `CheckPart` — перевірка деталі, яку піднесли.
- Події `PartInstalled`, `PartRemoved`, `PartRejected`, `Completed` (усі пази заповнено), `ProgressChanged`; `ProgressText` = «Зібрано N/M».

### `PartSocketInteractor` — паз, що приймає лише свою деталь

- Нащадок `XRSocketInteractor` з полем `acceptedPartId`.
- `CanSelect` = базова перевірка **і** `AssemblyPart.partId == acceptedPartId`. Тому неправильну деталь сокет «бачить» (hover), але не фіксує.
- `GetHoveredInteractableMaterial` для неправильної деталі повертає червоний матеріал «привида».

### `AssemblySlot` і `AssemblyStation`

- `AssemblySlot` слухає події свого сокета (`hoverEntered/Exited`, `selectEntered/Exited`), фарбує кільце через `MaterialPropertyBlock` (`_BaseColor` + `_EmissionColor` — світіння) і повідомляє станцію.
- `AssemblyStation` створює `AssemblyLogic` з пазів, оновлює табло й лампу, грає звуки (`ToneGenerator` генерує синусоїду кодом — аудіофайли не потрібні). `DisassembleAll`: кожен сокет відпускає деталь (`interactionManager.SelectExit`), деталь повертається на лоток (`AssemblyPart.ReturnToTray`), а пази на 1 с вимикаються (`socketActive = false`), щоб деталь не «примагнітилась» назад.
- `AssemblyPart` — «паспорт» деталі (`partId`, назва) і стартова позиція на лотку.

### Пульт: `PokeButton`, `PokeToggleSwitch`, `PokeSlider`

- **`PokeButton`**: слухає `selectEntered` свого `XRSimpleInteractable`. Select настає, коли палець втиснув кнопку достатньо глибоко — це вирішує `XRPokeFilter`. Тоді `PressCount++`, ковпачок підсвічується, викликається `onPressed`.
- **`PokeToggleSwitch`**: кожне натискання перемикає `isOn`, важіль нахиляється (±30°), лампочка тумблера зелена/темна, подія `onToggled(bool)`.
- **`PokeSlider`**: власний інтерактивний об'єкт (нащадок `XRBaseInteractable`). Поки його вибрано пальцем (poke) або щипком, у `ProcessInteractable` ручка йде за точкою інтерактора: значення = проєкція точки на відрізок start–end (`ValueFromPoint`, обмежено 0..1). Подія `onValueChanged(float)`.
- `SpinningPart` (двигун, вентилятор) і `LampSwitch` (лампа) — прості «виконавці» команд пульта.

### Editor-скрипти (`Assets/Lab4/Editor/`, asmdef `Lab4.Editor`)

- **`Lab4XRSetup.Configure`** (*Lab4 → Configure XR (Hands)*): викликає `Lab2XRSetup.Configure` (Lab2 не змінено), потім вмикає три фічі рук OpenXR для Standalone і Android і переводить матеріали семпла HandVisualizer на URP. Ідемпотентний.
- **`Lab4Builder.BuildAll`** (*Lab4 → Build All*): налаштування XR → матеріали `Assets/Lab4/Materials` → сцена → **додає** сцену в Build Settings (Lab1 і Lab2 лишаються).
- **`Lab4Screenshots.Capture`** — скріншоти; **`Lab4Build.BuildWindows`** — `Builds/Lab4/Lab4.exe`.

### Компоненти XRI / XR Hands, які треба вміти пояснити

- **XRHandSubsystem** (XR Hands) — джерело даних рук: 26 суглобів на руку (зап'ястя, долоня, по 4–5 суглобів на палець), кожен з позою (позиція + поворот) відносно XR Origin.
- **XRHandSkeletonDriver** — рухає кістки моделі руки за суглобами; **XRHandTrackingEvents** — події «рука з'явилась/зникла/оновилась».
- **XRInputModalityManager** — вмикає об'єкти рук, коли відстежуються руки, і контролери, коли взяли контролери.
- **Near-Far Interactor** на руці — бере предмети зблизька (сфера біля долоні) і здалеку (промінь); select для рук = щипок (через Meta Hand Tracking Aim / Hand Interaction Profile).
- **XR Poke Interactor** — точка на кінчику вказівного пальця; взаємодіє лише з об'єктами з `XRPokeFilter` (*Require Poke Filter*).
- **XRPokeFilter** — визначає напрям натискання (у нас −Y, тобто згори вниз) і допустимий кут; поки палець не пройшов потрібну глибину, select немає. **XRPokeFollowAffordance** — візуально «втискає» кнопку за пальцем.
- **XRSocketInteractor** — інтерактор-паз: деталь, відпущена в його тригері, переноситься в `attachTransform` і фіксується.

## Перевірка

PlayMode-тести (`Assets/Lab4/Tests/PlayMode/`, asmdef `Lab4.Tests.PlayMode`). Запуск усіх тестів проєкту — **48/48 пройдено** (7 Lab1 + 8 Lab2 + 33 Lab4, `Logs/lab4-tests.xml`).

`Lab4GestureTests` (19):

1. `PinchStrength_TouchingTips_IsOne`, `PinchStrength_FarTips_IsZero`, `PinchStrength_Midway_IsLinear` — формула сили щипка.
2. `FingerExtension_StraightIsOne_CurledIsNegative`.
3. `Classify_OpenPalm`, `Classify_ThumbsUp`, `Classify_ThumbsDown_IsNotThumbsUp`, `Classify_Fist`, `Classify_Point`, `Classify_Pinch` — синтетичні пози, побудовані в коді.
4. `FromJointArray_UsesXRHandJointOrder` — індекси відповідають `XRHandJointID`.
5. `Reader_ApplyJoints_UpdatesGestureAndRaisesEventOnce` — подія лише при зміні жесту.
6. `GestureDisplay_ThumbsUp_ShowsOkSign`.
7. `Classify_SimulatorCaptures_BothHands` (6 випадків) — **записані пози рук XR Interaction Simulator**: Open → долоня, Thumb → «клас», Poke → вказівний, Pinch → щипок, Fist → кулак, Grab → «—».

`Lab4PlayModeTests` (14):

1. `Logic_CorrectPart_IsInstalledAndProgressGrows`, `Logic_WrongPart_IsRejected`, `Logic_OccupiedSlot_CannotTakeSecondPart`, `Logic_AllParts_CompletesOnce_ThenDisassembly` — логіка збирання і події.
2. `Socket_CanSelect_OnlyMatchingPartId`.
3. `Station_WrongPartRejected_CorrectPartInstalled_ThenDisassembled` — «живий» сценарій через фізику: шестерня в пазі підшипника не фіксується (червоний індикатор), підшипник фіксується (зелений, «Зібрано 1/1»), `DisassembleAll` повертає його на лоток.
4. `PokeButton_Select_PressesAndInvokesEvent`, `PokeToggle_TwoPresses_OnThenOff`, `Slider_ValueFromPoint_ProjectsAndClamps`, `Slider_SelectedByHand_FollowsFingerAndRaisesEvent`, `SpinningPart_And_Lamp_ReactToControls`.
5. `PokeInteractor_FingerPushesButtonDown_PressesButton` — **справжній `XRPokeInteractor`** опускається крізь кнопку з `XRPokeFilter`, натискання визначає сам XRI (без ручних викликів).
6. `Scene_Lab4Hands_HasHandsRigSocketsAndPokeControls` — у сцені: 1 XR Origin, `XRInputModalityManager` з лівою/правою рукою, у кожної руки Poke і Near-Far інтерактори, ≥ 2 `XRHandSkeletonDriver`; два `HandGestureReader` і табло; 3 пази з різними ID і відповідні деталі; ≥ 3 кнопки, ≥ 2 тумблери, слайдер — усі з `XRPokeFilter` і під'єднаними подіями.
7. `OpenXR_HandTrackingFeatures_EnabledForWindowsAndAndroid`.

Збірка: `Builds/Lab4/Lab4.exe` зібрано без помилок (112 МБ; `Logs/Lab4Build.BuildWindows.log`). Без OpenXR-рантайму (Link / Meta XR Simulator) XR не стартує — це очікувано.

## Скріншоти для звіту (`lab4/screenshots/`)

Зроблено автоматично (`Lab4Screenshots.Capture`, рендер у RenderTexture; стани відтворено тими самими методами, що й у грі):

- `01_overview.png` — загальний план: верстак з лотком і монтажною плитою, пульт, табло жестів і табло монтажу.
- `02_hands_rig_view.png` — вигляд з голови XR Origin Hands: руки над верстаком.
- `03_assembly_before.png` — деталі на лотку, пази порожні (жовті), «Зібрано 0/3».
- `04_assembly_wrong_part.png` — шестерня над пазом підшипника: червоний індикатор, «Не та деталь».
- `05_assembly_after.png` — усі деталі в пазах (зелене світіння), «Зібрано 3/3 — ВУЗОЛ ЗІБРАНО!».
- `06_poke_panel.png` — пульт: кнопки СТАРТ/СТОП/РОЗІБРАТИ, тумблери (СВІТЛО увімкнено), слайдер, двигун.
- `07_gesture_board.png` — табло жестів: ліва рука — щипок 0.97, права — «великий палець вгору», знак OK.

**Що зняти вручну** (без GUI автоматично неможливо):

1. **Project Settings → XR Plug-in Management → OpenXR** (Windows і Android): позначені *Hand Tracking Subsystem*, *Meta Hand Tracking Aim*, у списку Interaction Profiles — *Hand Interaction Profile*.
2. **Play Mode з XR Interaction Simulator у режимі рук**: руки в кадрі; деталь у руці після щипка (M); палець натискає кнопку (кнопка втиснута, двигун крутиться); табло жестів реагує на L (великий палець вгору) — знак OK.
3. Hierarchy з розгорнутим `XR Origin Hands (XR Rig)` → Left Hand (Near-Far Interactor, Poke Interactor) і Inspector `PartSocketInteractor` + `AssemblySlot`, `XRPokeFilter` + `PokeButton`.
4. За можливості — вікно Meta XR Simulator у режимі Hands.

## Як запустити і протестувати в редакторі

Unity Hub → відкрити `VR_dev\Project` → `Assets/Lab4/Scenes/Lab4_Hands.unity`. Якщо сцени немає — меню **Lab4 → Build All**.

### Варіант А. XR Interaction Simulator у режимі рук (працює одразу)

Симулятор з'являється сам у Play Mode (*Use XR Interaction Simulator in scenes* увімкнено ще в Lab2). Клавіші взято з `XR Interaction Simulator Controls.inputactions` і `XR Interaction Hand Controls.inputactions`:

| Дія | Клавіші |
| --- | --- |
| Вибрати лівий / правий пристрій / голову | **[** / **]** / **H** (або **Tab** по колу) |
| **Перемкнути контролер ↔ рука** | натиснути **[** (або **]**) **ще раз**, коли цей пристрій уже вибрано. **[** і **]** разом — обидві руки, ще раз разом — перемкнути режим для обох |
| Рухати вибрану руку/голову | **W A S D** (вперед/вліво/назад/вправо), **Q / E** (вниз/вгору) |
| Повертати | затиснути **праву кнопку миші** і рухати мишею (або стрілки) |
| Жести руки (перемикач: натиснути — жест, ще раз — назад) | **M** — щипок (Pinch), **N** — вказівний палець (Poke), **K** — хапання (Grab), **L** — великий палець вгору (Thumb), **O** — відкрита долоня (Open), **P** — кулак (Fist) |
| Швидкий жест / виконати | **`** (тильда) — вибрати по колу, **Пробіл** — виконати |
| Скинути пози | **R** |

Сценарій перевірки:

1. **Play**. Натиснути **]**, потім ще раз **]** — права рука перейде в режим руки (у панелі симулятора іконка руки; у сцені замість контролера з'явиться модель руки). Так само **[** для лівої.
2. **Жести**: з вибраною правою рукою натиснути **L** — на табло жестів «Права: Великий палець вгору», зелена лампа і знак **OK!**. **O** — «Відкрита долоня» (синя), **P** — кулак (червона), **M** — щипок (жовта, смужка заповнена).
3. **Pinch-to-Grab**: підвести руку до деталі на лотку (W/A/S/D, Q/E; деталь підсвітиться) → **M** (щипок) — деталь у руці → перенести до паза → **M** ще раз — відпустити. Правильний паз: кільце синє → зелене зі світінням, звук, «Зібрано 1/3». Неправильний: кільце червоне, деталь не фіксується.
4. **Розбирання**: щипком узяти деталь з паза (прогрес зменшиться) або натиснути пальцем **РОЗІБРАТИ**.
5. **Poke**: **N** (вказівний палець), підвести руку над кнопкою пульта і опустити **Q** — кнопка втиснеться: СТАРТ — двигун крутиться, СТОП — зупиняється; тумблери СВІТЛО / ВЕНТИЛЯТОР — так само; слайдер — натиснути ручку зверху і, не піднімаючи пальця, вести **A / D**.

### Варіант Б. Meta XR Simulator, режим «Hands» (вимога методички)

1. **Meta → Meta XR Simulator → Activate** (перший раз качає рантайм, див. Lab2 NOTES). Зняти *Use XR Interaction Simulator in scenes* (Project Settings → XR Plug-in Management → XR Interaction Toolkit), щоб симулятори не конфліктували.
2. **Play** — відкриється вікно Meta XR Simulator. У панелі введення (*Input*) перемкнути пристрій з **Controllers** на **Hands** (режим відстеження рук).
3. Рух рук і жести — гарячими клавішами/мишею симулятора (вони показані у вікні симулятора в розділі керування): керування вибраною рукою мишею, щипок і вказівний жест — призначеними клавішами. Сцена отримує руки через OpenXR **Hand Tracking Subsystem** (ті самі суглоби, що читає `HandGestureReader`), а щипок — через **Meta Hand Tracking Aim**.
4. Перевірити те саме, що у варіанті А: табло жестів, щипок деталі, пази, натискання кнопок пальцем.
5. Після тестування — **Meta → Meta XR Simulator → Deactivate** і повернути галочку XR Interaction Simulator.

## Можливі питання на захисті

- **Звідки програма знає, де пальці?** OpenXR-рантайм (Quest або симулятор) віддає 26 суглобів кожної руки; пакет XR Hands перетворює їх на `XRHandSubsystem`. Фіча OpenXR *Hand Tracking Subsystem* це вмикає.
- **Як розпізнається щипок?** Відстань між кінчиками великого (`ThumbTip`) і вказівного (`IndexTip`) пальців: ≤ 1 см — сила 1, ≥ 6 см — 0. Сам захват робить XRI: Near-Far Interactor руки отримує select від Meta Hand Tracking Aim / Hand Interaction Profile, коли рантайм бачить щипок.
- **Як працює «великий палець вгору»?** Чотири пальці зігнуті (кінчик загнутий назад до долоні — cos кута < 0.2), великий палець прямий і його напрям близький до «вгору» (cos > 0.6, тобто кут < ~53°). Для «пальця вниз» cos від'ємний — це кулак, а не «клас» (є тест).
- **Чому скалярний добуток, а не відстань?** cos кута не залежить від розміру руки, а напрям пальця щодо долоні — від повороту руки.
- **Що таке Poke Interactor і Poke Filter?** Poke Interactor — точка на кінчику пальця. Poke Filter на кнопці каже: select лише якщо палець рухається вздовж −Y (згори вниз) під кутом ≤ 45° і пройшов глибину кнопки. Збоку чи знизу кнопку не натиснеш.
- **Як паз відрізняє правильну деталь?** У кожної деталі `AssemblyPart.partId`; `PartSocketInteractor.CanSelect` дозволяє select лише при збігу з `acceptedPartId`. Hover дозволено всім, тому неправильну деталь видно (червоне кільце), але вона не фіксується.
- **Чому логіка збирання окремим класом без MonoBehaviour?** Її можна перевірити звичайними тестами без сцени, а MonoBehaviour-и (`AssemblySlot`, `AssemblyStation`) лише передають події XRI в логіку і показують результат.
- **Як працює розбирання кнопкою?** `XRInteractionManager.SelectExit(socket, деталь)` — сокет відпускає деталь, вона повертається на лоток; пази на 1 с неактивні, щоб деталь не «примагнітилась» назад.
- **Руки й контролери одночасно?** `XRInputModalityManager` вмикає об'єкти рук, коли відстежуються руки, і контролери — коли їх узяли.
- **Як тестувати без шолома?** XR Interaction Simulator у режимі рук (жести клавішами), Meta XR Simulator у режимі Hands, плюс автоматичні тести з записаними позами рук симулятора.

## Проблеми і як вирішено

- **Моделі рук із Hands Interaction Demo посилаються на меш із семпла XR Hands «HandVisualizer»** (`LeftHand.fbx`). Тому імпортовано обидва семпли з тими самими `.meta` (GUID збігаються).
- **Матеріали HandVisualizer** мають власний `MaterialPipelineHandler` (інший клас, ніж у Starter Assets) — `Lab4XRSetup` переводить їх на URP так само, як `Lab2XRSetup` робить для Starter Assets.
- **Неправильна деталь і hover.** Якщо заборонити і hover, і select, сокет «не бачить» деталь і не може показати помилку. Тому заборонено лише select (`CanSelect`), а hover лишився — для червоного індикатора і звуку.
- **Деталь «примагнічувалась» назад після кнопки РОЗІБРАТИ** (тест це виявив) — додано паузу пазів 1 с (`socketActive = false`).
- **«Missing script» у сценах Lab1/Lab2 у тестах** — це був застарілий кеш `Library` (його скопіювали з основної теки). Примусовий реімпорт скриптів (ForceUpdate) виправив; файли проєкту не змінювалися.
- **Ліцензія Unity в batchmode** раз відмовила («Access token is unavailable») — допоміг запуск Unity Hub (він оновив токен).

## Що не перевірено (чесно)

- **Інтерактивна гра руками в Play Mode** (XR Interaction Simulator, режим рук) не проганялась: усе робилося в batchmode без GUI. Логіку жестів, щипка (як сили), пазів, кнопок, тумблера, слайдера й справжнього Poke Interactor перевірено тестами; наявність і налаштування компонентів сцени — тестом сцени. Відчуття щипка-захоплення і натискання кнопок треба побачити самому.
- **Чи справді щипок симулятора (M) запускає select Near-Far Interactor** у семпловому риґу рук — очікувано так (так працює Hands Interaction Demo), але в Play Mode не перевірялось.
- **Орієнтація руки в симуляторі**: «великий палець вгору» перевіряє напрям відносно «вгору» XR Origin. На записаній позі симулятора тест проходить, але якщо в Play Mode руку повернути (права кнопка миші), жест може не розпізнатися — це очікувано.
- **Meta XR Simulator у режимі Hands**: потрібні GUI і завантаження рантайму; точні клавіші треба звірити з вікном симулятора.
- **Справжній шолом Quest** — немає; Android-збірка не робилась (фічі для Android увімкнено). `Lab4.exe` зібрано, але VR-режим .exe без OpenXR-рантайму не перевірено.
- **Моделі рук на скріншоті 02** розставлено вручну в режимі редагування (без трекінгу кисті мають позу «за замовчуванням»).
