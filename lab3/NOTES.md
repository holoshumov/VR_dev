# Лабораторна робота 3. Просторові інтерфейси (Spatial UI) та покрокові форми

Нотатки для звіту й підготовки до захисту. Тема наскрізного проєкту — **симулятор цеху**.

## Мета

Додати у VR-цех з лаби 2 інтерфейс у 3D-просторі:

- планшет оператора (World Space Canvas), що відкривається за кнопкою меню перед користувачем;
- натискання UI двома способами: променем (Ray) і дотиком контролера (Poke);
- спливаючі картки обладнання при наведенні/виборі 3D-об'єктів;
- форму з перемикачами, слайдерами, полем введення, кнопками «Зберегти» і «Скинути»;
- покроковий візард (state machine) — інструктаж з охорони праці з перевіркою відповідей і результатом.

## Середовище

Як у лабі 2 (нових пакетів **не додано**):

| Що | Версія |
| --- | --- |
| Unity | 6000.3.30f1 (Unity 6.3 LTS), URP 17.3.0, Input System 1.20.1 |
| XR Interaction Toolkit | 3.3.2 + семпли *Starter Assets* і *XR Interaction Simulator* |
| OpenXR Plugin / XR Plug-in Management | 1.16.1 / 4.6.1 |
| Meta XR Simulator | 81.0.1 |
| uGUI (`com.unity.ugui`) | 2.0.0 — Canvas, Button, Toggle, Slider, InputField, Dropdown |

Текст — стандартний UGUI `Text` зі шрифтом `LegacyRuntime.ttf` (як у Lab1). TextMeshPro не використано: для нього треба імпортувати *TMP Essential Resources* у `Assets/TextMesh Pro`, а стандартний SDF-шрифт не містить кирилиці. `LegacyRuntime.ttf` — динамічний шрифт, кирилицю бере із системних шрифтів.

Гілка git: `lab-3`. Сцена: `Project/Assets/Lab3/Scenes/Lab3_SpatialUI.unity`. Збірка: `Builds/Lab3/Lab3.exe` (не в git).

## Що зроблено (за пунктами завдання)

Вимоги — з методички (`docs/labs-methodology.txt`, «Лабораторна робота 3») і з Telegram: «World-Space UI, інформаційні картки обладнання, візард покрокових інструкцій».

| Вимога методички | Як виконано |
| --- | --- |
| World-Space Canvas у вигляді панелі/планшета перед користувачем, відкривається за запитом (кнопка меню контролера) | **Планшет оператора** (`Lab3 Tablet`): Canvas у режимі World Space, 1000×700 px × 0,0005 = **0,5 × 0,35 м**. `SpatialPanel` відкриває/закриває його кнопкою **Menu** лівого контролера (також Menu/**B** правого), запасна клавіша **U**. Панель стає на 0,5 м перед головою, на 15 см нижче очей, повернута до користувача. **Lazy follow** (власна реалізація): панель наздоганяє погляд, лише якщо відвернутися більш ніж на 35° або відійти на 0,4 м (перемикач «Слідувати» в шапці). Друга панель — **дошка на стенді** (1,5 × 1 м) з кнопками «Відкрити планшет» і «Пройти інструктаж» |
| Взаємодія з UI: дистанційний вказівник (Ray Interactor) і прямий дотик (Direct Poke) | На кожному Canvas — **Tracked Device Graphic Raycaster**, на EventSystem — **XR UI Input Module**. Промінь — **Near-Far Interactor** контролерів Starter Assets (у XRI 3.x він замінив XR Ray Interactor: дальній режим — це промінь, Enable UI Interaction ✔). Дотик — **XR Poke Interactor** на кожному контролері (Enable UI Interaction ✔). Планшет на відстані руки, тому працюють обидва способи; дошку на стенді (3–4 м) — променем |
| Спливаючі картки обладнання при наведенні/виділенні 3D-об'єкта | Одна спільна картка `InfoCard` (World Space Canvas 0,72 × 0,46 м). `InfoCardTrigger` на **верстаті**, **верстаку** і 4 **деталях** (шестерня, болт, ключ, корпус): hover → картка над об'єктом, обличчям до користувача; hover exit → ховається; **Trigger на верстаті — закріпити** картку; деталь у руці — картка видна, поки тримаєш. Дані — **ScriptableObject `EquipmentInfo`** (назва, опис, характеристики, колір) — 6 ассетів у `Assets/Lab3/Data/` |
| Заповнення форми: toggles, слайдери, поля введення, кнопки збереження/скидання | Вкладка «Налаштування»: поле **«Ім'я оператора»**, перемикачі **«Верстат увімкнено»**, **«Сигнальна лампа»**, **«Інформаційні картки»**, слайдери **«Оберти шпинделя»** (0–1000 об/хв) і **«Освітлення цеху»** (20–150 %), випадний список **«Матеріал заготовки»**, кнопки **«Зберегти»** / **«Скинути»**. Зміни одразу видно у сцені (`WorkshopController`): обертання шпинделя, табло верстата, яскравість світла, маячок, колір заготовки, вимкнення карток. «Зберегти» → JSON у **PlayerPrefs**, при наступному запуску значення відновлюються. «Скинути» → типові значення, збережене видаляється |
| Покроковий візард (Wizard / State Machine) з перевіркою відповідей і фіксацією результату | Вкладка «Інструктаж»: `SafetyWizard` + чистий C#-клас **`WizardStateMachine`**. 5 екранів (вступ + 4 питання з техніки безпеки на токарному верстаті) + екран результату. Неправильна відповідь — червона кнопка, помилка зараховується, можна спробувати ще; «Далі» активна лише після правильної відповіді; «Назад». Результат: оператор, правильних з першої спроби, помилок, час, «ДОПУЩЕНО / ПОТРІБНО ПРОЙТИ ЩЕ РАЗ» (поріг 75 %). Звіт **`WizardReport`** — подія `Completed`, JSON у Console і у файл `lab3_wizard_report.json` (`Application.persistentDataPath`) — для лаби 5 |
| Тестування без шолома: наведення і кліки через промінь симулятора | XR Interaction Simulator (Play Mode) і Meta XR Simulator — покроково нижче. Плюс **15 тестів Lab3** (разом з Lab1–2 — **30/30 пройдено**) |

## Сцена `Lab3_SpatialUI` (що додано до цеху з Lab2)

Сцена — копія `Lab2_VR` (XR Origin, телепортація, віньєтка, деталі, сокет), до якої `Lab3Builder` додає:

```
Machine                 токарний верстат ТВ-16: станина, бабки, супорт; XRSimpleInteractable + InfoCardTrigger
  Spindle               MachineSpindle (патрон, кулачки, Workpiece — заготовка)
  Display               TextMesh-табло: «ПРАЦЮЄ / 400 об/хв / Сталь»
  Beacon                сигнальна лампа: помаранчеве світло, що обертається
Teleport Anchors / TeleportAnchor_Machine   нова точка телепорту перед верстатом
InfoCard                InfoCard; InfoCardCanvas (World Space + TrackedDeviceGraphicRaycaster)
Workshop Controller     WorkshopController (світло, шпиндель, маячок, заготовка, табло, картки)
Lab3 Tablet             SpatialPanel + SettingsForm + SafetyWizard (завжди активний)
  TabletCanvas          World Space Canvas: шапка, вкладки, Page_Settings / Page_Wizard / Page_Help
Stand / StandBoardCanvas  дошка на стенді з двома кнопками (замість 3D-тексту Lab2)
Workbench               + InfoOnlyInteractable + InfoCardTrigger
Gear, Bolt, Wrench, Housing   + InfoCardTrigger
```

## Ключові скрипти (`Project/Assets/Lab3/Scripts/`, asmdef `Lab3.Runtime`, namespace `Lab3`)

### `SpatialPanel` — планшет перед головою

- `toggleAction` — дія Input System (`InputActionProperty`) з 4 прив'язками: `<XRController>{LeftHand}/{MenuButton}`, `{RightHand}/{MenuButton}`, `{RightHand}/{SecondaryButton}` (B), `<Keyboard>/u`. У `XRI Default Input Actions` дії Menu немає, тому дія вбудована в компонент (видно і редагується в Inspector).
- `Update`: `action.WasPressedThisFrame()` → `Toggle()`. Якщо зараз вводять текст у `InputField`, клавіша U ігнорується.
- `PlaceInFrontOfHead()`: напрям погляду в горизонтальній площині (`forward.y = 0`), позиція = голова + напрям × 0,5 м + 0,15 м вниз. Поворот `LookRotation(панель − голова)`: вісь +Z Canvas дивиться **від** користувача (Canvas читається з боку −Z), панель трохи нахилена до очей.
- `FollowHead()` (lazy follow): поки кут між поглядом і панеллю < 35° і зсув < 0,4 м — панель стоїть. Інакше вона плавно наздоганяє ціль (`Lerp/Slerp` з `t = 1 − e^(−speed·dt)`, незалежно від FPS) і зупиняється, коли наздогнала. Нахил голови під час натискання пальцем не зсуває панель.
- `ShowPage(i)` — вкладки (активна синя). Кнопки вкладок, «X» і «Слідувати» підписуються в коді (`onClick.AddListener`). Кнопки на дошці стенду підключені «як в Inspector» — persistent listener `OnClick → SpatialPanel.OpenPage(0/1)`.

### `EquipmentInfo` (ScriptableObject) і `InfoCard` / `InfoCardTrigger` — картки

- `EquipmentInfo` — ассет з даними: `equipmentName`, `description`, `specs` (список «назва — значення»), `accentColor`; `FormatSpecs()` дає текст «• Назва: значення». Створення вручну: *Create → Lab3 → Equipment Info*.
- `InfoCard` — одна картка на сцену. `Show(info, anchor, offset, owner)` заповнює тексти і вмикає Canvas; `LateUpdate` тримає її над об'єктом і повертає до голови (лише навколо вертикалі). `Owner` — хто відкрив: `HideIfOwner` не дає виходу з попереднього об'єкта закрити картку нового.
- `InfoCardTrigger` підписується на `hoverEntered/hoverExited/selectEntered/selectExited` інтерактивного об'єкта (як `GrabHighlight` у Lab2):
  - hover → `ShowCard()`; картка над найвищою точкою об'єкта (межі всіх `Renderer`);
  - hover exit → ховає, якщо об'єкт більше ніхто не наводить, не тримає і картку не закріплено;
  - select нерухомого об'єкта (Trigger) → закріпити/відкріпити; select деталі (Grip) → картка видна, поки деталь у руці;
  - події від `XRSocketInteractor` (SnapZone з Lab2) ігноруються.
- `InfoOnlyInteractable` — `XRSimpleInteractable` з `IsSelectableBy → false`. Стоїть на верстаку: деталі лежать на стільниці, і звичайний Simple Interactable «перехоплював» би Grip. Верстак лише «наводиться» (картка), а хапаються деталі.

### `WorkshopSettings`, `SettingsForm`, `WorkshopController` — форма

- `WorkshopSettings` — `[Serializable]` клас зі значеннями форми, межами (`MinRpm…MaxLight`), `Defaults()`, `Clamp()`, `ToJson()/FromJson()` (пошкоджений JSON → типові значення). `SettingsStorage` — `PlayerPrefs.SetString(key, json)` + `PlayerPrefs.Save()`, `Load`, `Clear`.
- `SettingsForm` (на завжди активному об'єкті, тож працює і при закритому планшеті):
  - `Start → Initialize()`: підписка на `onValueChanged` усіх елементів і кнопок, потім `LoadSaved()`;
  - будь-яка зміна → `ReadFromUI()` → `workshop.Apply(...)` (живий попередній перегляд) + статус «Є незбережені зміни»;
  - `SetValues()` виставляє UI через `SetValueWithoutNotify` / `SetIsOnWithoutNotify`, щоб не спрацювали власні події;
  - «Зберегти» → `SettingsStorage.Save`; «Скинути» → `Clear` + `Defaults()`.
- `WorkshopController.Apply`: яскравість кожного світла = базова × множник; `spindle.rpm` (0, якщо верстат вимкнено); маячок `SetActive`; матеріал заготовки; текст табло; `InfoCard.SetCardsEnabled`.
- `MachineSpindle`: `transform.Rotate(вісь, rpm × 6 °/с × visualScale × dt)`. 1 об/хв = 6 °/с. Візуально сповільнено в 10 разів, бо 400 об/хв на 72–90 Гц дали б стробоскоп-ефект.

### `WizardStateMachine` і `SafetyWizard` — візард

- `WizardStateMachine` — **чистий C#** (без MonoBehaviour), тому тестується звичайними `[Test]`. Стани `NotStarted → InProgress → Finished`.
  - `Start(userId)` — обнуляє лічильники, засікає час (годинник передається в конструктор → у тестах детермінований).
  - `Submit(i)` → `Correct / Wrong / Ignored`. Неправильна: `mistakes++`, варіант запам'ятовується (червоний). Правильна: крок пройдено; якщо без помилок на цьому кроці — `correctAnswers++`.
  - `Next()` — лише якщо крок інформаційний або на питання відповіли правильно; з останнього кроку — `Finish()`. `Back()` — на попередній крок (відповіді збережено).
  - `Finish()` будує `WizardReport` (`startedAtUtc` у форматі ISO 8601 `2026-12-05T09:00:00Z`, `durationSeconds`, `stepLog` з мітками часу `[mm:ss]`) і викликає подію `Finished`.
- `SafetyWizard` — «клей» між автоматом і UI. Кнопки варіантів (замикання з копією індексу `int index = i`), «Назад», «Далі»/«Завершити», «Почати»/«Пройти знову»; `Render()` перемальовує екран. Ім'я оператора береться з форми (`settingsForm`), інакше `userId = "operator"`.
- **Контракт для лаби 5** (namespace `Lab3`): `WizardReport { userId, startedAtUtc, durationSeconds, totalQuestions, correctAnswers, mistakes, stepLog }`; `SafetyWizard { event Action<WizardReport> Completed; WizardReport LastReport; StartWizard(); bool SubmitAnswer(int); Next(); Back(); int CurrentStep; bool IsFinished; }`. Лаба 5 підписується на `Completed` і відправляє `JsonUtility.ToJson(report)` POST-запитом.

### Editor-скрипти (`Assets/Lab3/Editor/`, asmdef `Lab3.Editor`)

- **`Lab3Builder.BuildAll`** (меню *Lab3 → Build All*): матеріали → 6 ассетів `EquipmentInfo` (оновлюються на місці, GUID не змінюється) → копія `Lab2_VR.unity` (якщо її немає — спершу `Lab2Builder.BuildAll`) → верстат, точка телепорту, картка, контролер цеху, планшет, дошка → **додає** сцену в Build Settings (Lab1 і Lab2 лишаються).
- **`Lab3Ui`** — створення UGUI-елементів через `DefaultControls` (те саме, що меню *GameObject → UI*), більші розміри для VR, World Space Canvas з `TrackedDeviceGraphicRaycaster`.
- **`Lab3Screenshots.Capture`** — скріншоти (рендер камери в RenderTexture, як у Lab2). Стан UI виставляється тими самими публічними методами, що й у грі.
- **`Lab3Build.BuildWindows`** — `Builds/Lab3/Lab3.exe`.

### Компоненти XRI для UI, які треба вміти пояснити

- **World Space Canvas** — Canvas як об'єкт у 3D (позиція, поворот, масштаб). Screen Space Overlay у VR не працює: шолом рендерить дві камери-ока, а overlay малюється «поверх екрана», якого в шоломі немає.
- **Tracked Device Graphic Raycaster** (замість `GraphicRaycaster`) — перевіряє перетин **3D-променя** контролера (або точки пальця для poke) з UI-елементами Canvas. Звичайний `GraphicRaycaster` працює лише з 2D-позицією миші на екрані.
- **XR UI Input Module** (на EventSystem замість `InputSystemUIInputModule`) — перетворює стан XR-інтеракторів (промінь, натиск Trigger, poke) у звичайні події UGUI (`PointerEnter`, `PointerClick`, `Drag`). Тому `Button`, `Slider`, `Toggle` працюють без змін.
- **Near-Far Interactor** (XRI 3.x) — один інтерактор на контролер: «близько» хапає предмети, «далеко» — промінь (як XR Ray Interactor). `Enable UI Interaction` дозволяє промені натискати UI; UI Press = Trigger.
- **XR Poke Interactor** — точка на кінчику контролера/пальця. Коли вона «протикає» площину Canvas, це натискання; рух уздовж площини — перетягування слайдера.
- **Interaction Layers** як у Lab2: верстат, верстак, деталі на шарі Default (їх бачать руки/промінь), телепорт-промінь — лише шар Teleport.

## Перевірка

PlayMode-тести (`Assets/Lab3/Tests/PlayMode/Lab3PlayModeTests.cs`, asmdef `Lab3.Tests.PlayMode`). Запуск усіх тестів проєкту — **30/30 пройдено** (7 Lab1 + 8 Lab2 + 15 Lab3, `Logs/lab3-tests.xml`):

1. `Wizard_DefaultSteps_HaveIntroAndFourQuestions` — 5 кроків, 4 питання, до старту відповіді ігноруються.
2. `Wizard_NextIsBlockedUntilCorrectAnswer_BackReturns` — «Далі» заблоковано до правильної відповіді, «Назад» зберігає відповіді.
3. `Wizard_AnswerChecking_CountsFirstTryCorrectAndMistakes` — 2 помилки на 1-му питанні → правильних з першої спроби 3, помилок 2; поріг 75 %.
4. `Wizard_Report_HasAllFieldsAndSerializesToJson` — усі поля звіту, `startedAtUtc`, журнал, подія рівно один раз, JSON туди-назад.
5. `Wizard_Restart_ResetsCounters`.
6. `SafetyWizard_ButtonsDriveWizard_AndCompletedFiresWithReport` — проходження кнопками UI, червоний/зелений варіант, `Completed`, `LastReport`, екран «ДОПУЩЕНО».
7. `SafetyWizard_TakesUserIdFromSettingsForm`.
8. `SettingsForm_UIChanges_AffectSceneImmediately` — слайдери/перемикачі змінюють оберти, світло, маячок.
9. `SettingsForm_SaveAndRestore_ThenReset` — «Зберегти» → PlayerPrefs; нова форма відновлює значення в UI і сцені; «Скинути» → типові, ключ видалено.
10. `WorkshopSettings_JsonRoundTripAndBrokenJson` — межі значень, пошкоджений JSON.
11. `EquipmentInfo_FormatSpecs_OneLinePerSpec`.
12. `InfoCard_HoverShowsAndHides_SelectPins` — hover показує/ховає, select закріплює/відкріплює.
13. `InfoCard_GrabbedDetail_VisibleWhileHeld_IgnoresSocket_AndCanBeDisabled`.
14. `SpatialPanel_OpensInFrontOfHead_TogglesAndLazyFollows` — позиція перед головою, поворот на 20° панель не рухає, на 90° — наздоганяє.
15. `Scene_Lab3_HasXRUIRaycastersInputModuleWizardAndCards` — усі кореневі Canvas World Space з `TrackedDeviceGraphicRaycaster` і Event Camera, один EventSystem з `XRUIInputModule`, Near-Far і Poke з UI Interaction, планшет закритий і має прив'язки Menu + U, форма, візард (≥3 питання), ≥6 тригерів карток з даними.

Збірка: `Builds/Lab3/Lab3.exe` зібрано без помилок (110 МБ, ~6 хв; `Logs/Lab3Build.BuildWindows.log`). Без OpenXR-рантайму XR не стартує (див. «Що не перевірено»).

## Скріншоти для звіту (`lab3/screenshots/`)

Зроблено автоматично (`Lab3Screenshots.Capture`):

| Файл | Що показує |
| --- | --- |
| `01_overview.png` | загальний план цеху: верстат, стенд з дошкою, верстак |
| `02_stand_board_ray_ui.png` | дошка на стенді — далекий World Space Canvas для променя |
| `03_tablet_settings_form.png` | планшет відкрито перед головою, форма з типовими значеннями |
| `04_machine_default.png` | верстат: 400 об/хв, сталь, маячок вимкнено |
| `05_machine_settings_applied.png` | після зміни форми: 900 об/хв, латунна заготовка, маячок, світло 45 % |
| `06_tablet_form_changed.png` | форма зі зміненими значеннями на тлі верстата |
| `07_info_card_machine.png`, `08_info_card_gear.png`, `09_info_card_workbench.png` | картки обладнання (верстат, деталь, верстак) |
| `10_wizard_not_started.png` … `14_wizard_result.png` | візард: старт → вступ → неправильна відповідь (червона) → правильна (зелена + пояснення) → результат |
| `15_tablet_help.png` | вкладка «Довідка» |

**Що зняти вручну** (у Play Mode, бо промінь і реальне натискання видно лише в грі):

1. Промінь контролера (XR Interaction Simulator) наведено на кнопку планшета — кнопка підсвічена.
2. Натискання пальцем/контролером (poke) кнопки або перетягування слайдера.
3. Картка, що з'явилася при наведенні променя на верстат, і відкритий випадний список «Матеріал заготовки».
4. Console з JSON-звітом візарда (`[Lab3] Інструктаж завершено. Звіт: …`).
5. Inspector: `Canvas` (Render Mode = World Space) + `Tracked Device Graphic Raycaster`; `EventSystem` + `XR UI Input Module`; ассет `EquipmentInfo`; `SpatialPanel` з прив'язками дії Toggle Tablet.

## Як запустити і протестувати в редакторі

Відкрити `Assets/Lab3/Scenes/Lab3_SpatialUI.unity`. Якщо сцени немає — меню **Lab3 → Build All**.

### Варіант А. XR Interaction Simulator (працює одразу)

1. Перевірити: **Project Settings → XR Plug-in Management → XR Interaction Toolkit → Use XR Interaction Simulator in scenes** ✔ (налаштовано в Lab2).
2. **Play**. Керування симулятора — як у Lab2: **H / [ / ]** — голова / лівий / правий контролер, **W A S D Q E** — рух вибраного пристрою, права кнопка миші + рух — поворот, **T** — Trigger, **G** — Grip, **M** — Menu, **1 / 2** — A / B.
3. **Відкрити планшет:** **[** (лівий контролер) → **M** (Menu). Або просто **U** на клавіатурі. Планшет з'явиться перед камерою. Ще раз — закрити.
4. **Промінь (Ray):** **]** (правий контролер), повернути його мишею (права кнопка) на кнопку планшета — кнопка світлішає (hover). **T** — натиснути. Слайдер: навести на ручку, затиснути **T** і повертати контролер мишею.
5. **Poke:** вибрати контролер, **W** (вперед) підсунути його до планшета, поки кінчик не торкнеться кнопки — натискання без Trigger.
6. **Форма:** змінити оберти, освітлення, матеріал, маячок — подивитися на верстат праворуч (табло, заготовка, лампа; світло цеху тьмянішає). Поле «Ім'я оператора»: навести промінь, **T**, набрати на клавіатурі (у цей час клавіші WASD теж рухають контролер — це особливість симулятора). **Зберегти**, вийти з Play, знову Play — значення відновлено. **Скинути** — типові.
7. **Картки:** навести промінь правого контролера на верстат (праворуч у цеху), верстак або деталь — з'явиться картка. **T** на верстаті — закріпити картку, ще раз — відкріпити. Взяти деталь (**G**) — картка над деталлю, поки вона в руці.
8. **Візард:** вкладка «Інструктаж» → «Почати» → «Далі» → обирати варіанти. Неправильний — червоний, правильний — зелений з поясненням. Після 4-го питання «Завершити» → результат; у Console — JSON-звіт.
9. **Lazy follow:** з відкритим планшетом повернути голову (**H**, миша) більш ніж на 35° — панель плавно перелетить перед погляд. Зняти «Слідувати» — панель лишається на місці.
10. **Дошка на стенді:** телепорт ближче (правий стік **I** як у Lab2) або навести промінь здалеку на «Відкрити планшет» / «Пройти інструктаж» → **T**.

### Варіант Б. Meta XR Simulator

1. **Meta → Meta XR Simulator → Activate** (перший запуск завантажує симулятор, див. Lab2). Вимкнути *Use XR Interaction Simulator in scenes*.
2. Синтетична кімната: **Edit → Preferences → Meta XR → Meta XR Simulator → Selected Environment**.
3. **Play** → вікно Meta XR Simulator. Керування контролерами — за підказками у вікні симулятора (миша рухає вибраний контролер, кнопки миші/клавіші — Trigger і Grip; підтримується геймпад Xbox).
4. **Меню:** кнопка Menu лівого контролера Quest (у симуляторі — відповідна кнопка контролера в панелі *Input*) або **U** на клавіатурі, якщо фокус у Game view.
5. Далі як у варіанті А: промінь + Trigger на кнопках планшета і дошки, наведення на верстат → картка, форма, візард.
6. Після тестів — **Meta → Meta XR Simulator → Deactivate** і знову ввімкнути XR Interaction Simulator.

## Можливі питання на захисті

- **Чому World Space, а не Screen Space Overlay?** У VR немає «екрана»: шолом рендерить сцену двома камерами. Overlay не видно в шоломі (і не рендериться в камеру — тому скріншоти теж робляться лише для World Space). World Space Canvas — звичайний 3D-об'єкт, до нього можна підійти, торкнутися, навести промінь.
- **Як промінь «натискає» кнопку?** Near-Far Interactor випускає промінь → `XRUIInputModule` для кожного UI-інтерактора викликає `TrackedDeviceGraphicRaycaster` усіх Canvas → знайдений елемент отримує `PointerEnter` (підсвітка); Trigger (UI Press) → `PointerDown/Up/Click` → `Button.onClick`.
- **Як працює poke?** `XRPokeInteractor` — сфера на кінчику контролера. Перетин з площиною Canvas у напрямку «всередину» = натискання, вихід = відпускання. Для UGUI це ті самі події, тому кнопки не треба змінювати.
- **Навіщо Event Camera на Canvas?** `TrackedDeviceGraphicRaycaster` переводить точку перетину в «екранні» координати камери, щоб UGUI визначив, у який прямокутник влучили. Без камери Unity бере `Camera.main` з попередженням.
- **Як відкривається меню?** Дія Input System `Toggle Tablet` з прив'язками `<XRController>{LeftHand}/{MenuButton}` (Menu на Quest), B правого контролера і `<Keyboard>/u`. `{MenuButton}` — *usage*, тобто «кнопка з роллю меню» будь-якого контролера (Oculus Touch, симулятор XRI), а не конкретний пристрій.
- **Що таке lazy follow і навіщо?** Панель, «прибита» до голови (head-locked), викликає дискомфорт і її неможливо натиснути пальцем — вона тікає разом з головою. Lazy follow тримає панель у світі й переносить її лише при великому відхиленні погляду (> 35°). В XRI є готовий компонент `LazyFollow`; тут написано своє, щоб було просто пояснити й протестувати.
- **ScriptableObject — що це і чому для карток?** Клас даних, який зберігається як ассет (`.asset`), а не як компонент на об'єкті. Дані відокремлені від логіки: текст картки правиться в Inspector, одна картка може бути на кількох об'єктах, у пам'яті — один екземпляр.
- **Hover vs Select у XRI?** Hover — інтерактор «бачить» об'єкт (промінь наведено / рука поруч). Select — інтерактор «вибрав» його (Grip/Trigger). `InfoCardTrigger` слухає UnityEvent-и `hoverEntered/hoverExited/selectEntered/selectExited`.
- **Чому верстак — `InfoOnlyInteractable`?** Деталі лежать на стільниці; рука вибрала б найближчий об'єкт — верстак — і Grip «хапав» би верстак. Перевизначено `IsSelectableBy → false`: верстак лише наводиться.
- **Як зберігаються налаштування?** `JsonUtility.ToJson(settings)` → рядок у `PlayerPrefs` (Windows — реєстр `HKCU\Software\<company>\<product>`, Android — xml у теці застосунку). При старті `Load` → `FromJson` → `SetValues` (без подій) → `Apply`.
- **Навіщо `SetValueWithoutNotify`?** Інакше при завантаженні значень у UI спрацювали б `onValueChanged` → форма знову читала б UI → зайві виклики і статус «незбережені зміни».
- **Що таке скінченний автомат у візарді?** Набір станів (не розпочато / крок i / завершено) і дозволених переходів між ними (Start, Next, Back, Submit). Логіка в окремому класі без Unity, тому її тестують звичайними юніт-тестами; UI лише відображає стан (`Render`).
- **Як рахуються бали?** `correctAnswers` — питання, на які відповіли правильно **з першої спроби**; `mistakes` — усі неправильні натискання. Допуск — ≥ 75 % правильних з першої спроби.
- **Навіщо `int index = i` перед лямбдою?** Лямбда захоплює змінну, а не значення. Без копії всі кнопки після циклу отримали б однакове i = 4.
- **Чому оберти шпинделя візуально сповільнені?** 400 об/хв = 2400 °/с ≈ 30° за кадр при 80 Гц; три кулачки з кроком 120° давали б стробоскоп-ефект (здавалося б, що патрон стоїть або крутиться назад).

## Проблеми і як вирішено

- **Starter Assets не мають дії Menu.** У `XRI Default Input Actions` немає кнопки меню. Дію `Toggle Tablet` вбудовано в `SpatialPanel` (`InputActionProperty`) з прив'язками через *usage* `{MenuButton}`, B і клавішею U.
- **Верстак перехоплював Grip.** Simple Interactable на верстаку був би ближчою ціллю, ніж деталь. Рішення — `InfoOnlyInteractable` (не вибирається).
- **Кирилиця в TextMeshPro.** Стандартний SDF-шрифт TMP без кирилиці і потребує імпорту TMP Essentials поза `Assets/Lab3`. Використано UGUI `Text` + динамічний `LegacyRuntime.ttf`.
- **Порядок подій XRI.** Інтерактор видаляється зі списку `interactorsHovering` ще до виклику `hoverExited`, тому в обробнику достатньо перевірити, чи список порожній (з урахуванням сокетів).
- **Скріншоти: збій GPU (d3d12) на `ReadPixels` з MSAA RenderTexture**, коли паралельно працювали інші екземпляри Unity. Прибрано MSAA — як у Lab2.
- **Скопійована тека Library давала «missing script»** у сценах Lab1/Lab2 (MonoScript без класу) — Lab1/Lab2 сценові тести падали в цьому робочому дереві. Вирішено примусовим реімпортом `Assets/Lab1`, `Assets/Lab2`, `Assets/Samples` (файли проєкту не змінювались), після чого всі 30 тестів пройшли. У звичайному клоні з «чистою» Library цієї проблеми не буде.
- **Build Settings.** `Lab1Builder`/`Lab2Builder` перезаписують список сцен. `Lab3Builder` лише **додає** свою сцену; після повторного запуску Lab1/Lab2-білдерів запустіть `Lab3 → Build All` ще раз.

## Що не перевірено (чесно)

- **Інтерактивна гра в Play Mode** (промінь симулятора, poke, перетягування слайдера, відкритий Dropdown, набір тексту в полі) руками не проганялась — усе робилось у batchmode. Логіку перевірено тестами (кнопки викликаються через `onClick.Invoke()`, XRI-події — через `XRInteractionManager`), наявність XR-компонентів — тестом сцени, вигляд — скріншотами.
- **Кнопка Menu**: прив'язки задано за *usage* `{MenuButton}` (є і в OpenXR-профілі Oculus Touch, і в симуляторі XRI), але натискання на реальному контролері чи в Meta XR Simulator не перевірено.
- **Meta XR Simulator** не активовано (потрібні GUI й завантаження, як у Lab2).
- **Поле введення у шоломі**: у симуляторі текст набирається з фізичної клавіатури. На Quest без системної/віртуальної клавіатури ввести текст не вийде (можна додати семпл XRI *Spatial Keyboard*).
- **`Lab3.exe`** зібрано, але без OpenXR-рантайму XR не стартує; без XR кнопки світових Canvas мишею не натискаються (на Canvas лише Tracked Device Graphic Raycaster).
- **Справжній шолом Quest** — немає.
