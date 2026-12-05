# Лабораторна робота 6 (варіант 6.А). Багатокористувацький хаб: мережевий цех

Нотатки для звіту й підготовки до захисту. Тема наскрізного проєкту — **симулятор цеху**.

## Мета

Перетворити VR-цех з лаби 2 на спільний простір для кількох користувачів:

- підключення до «лобі» і приєднання кількох клієнтів до однієї сесії (кімнати);
- мережевий аватар (голова + дві руки), що в реальному часі повторює рухи шолома й контролерів;
- спільні деталі: коли один користувач бере деталь, інший бачить, як вона рухається;
- тестування без шолома: дві копії на одному ПК (Editor + Standalone build).

## Чому Netcode for GameObjects, а не Photon Fusion

- Методичка називає Photon Fusion (або PUN), але викладач у групі курсу (повідомлення з переліком лаб, 08.09) дозволив для 6.А **Unity Netcode for GameObjects** (NGO). Студент обрав NGO.
- NGO — офіційний пакет Unity, без облікового запису, App ID і хмарного сервера Photon: хост працює прямо на ПК студента, а друга копія під'єднується по IP (127.0.0.1 або локальна мережа). Нічого не треба реєструвати, тож усе відтворюється і перевіряється автоматично.
- Поняття ті самі, що й у Photon: сесія/кімната, хост, мережевий об'єкт, власник (State Authority у Fusion ↔ Owner у NGO), RPC, синхронізовані змінні (`[Networked]` у Fusion ↔ `NetworkVariable` у NGO), синхронізація трансформа (`NetworkTransform` в обох).

## Середовище

| Що | Версія |
| --- | --- |
| Unity | 6000.3.30f1 (Unity 6.3 LTS), URP 17.3.0 |
| **Netcode for GameObjects** (`com.unity.netcode.gameobjects`) | **2.14.0** — нове в лабі 6 |
| **Unity Transport** (`com.unity.transport`) | **2.7.5** — нове в лабі 6 (UDP-транспорт для NGO) |
| Залежності, що підтягнулися автоматично | Collections 2.7.1, Burst 1.8.31, Mono.Cecil 1.11.6 (вже були в проєкті як непрямі залежності) |
| XR Interaction Toolkit / OpenXR / Meta XR Simulator | 3.3.2 / 1.16.1 / 81.0.1 — з лаби 2 без змін |

Версії NGO 2.14.0 і Transport 2.7.5 — саме ті, що лежать у самому редакторі 6000.3.30f1 (`Editor/Data/Resources/PackageManager/Editor/*.tgz`), тобто рекомендовані для цієї версії Unity. Пакет `com.unity.multiplayer.playmode` (Multiplayer Play Mode — віртуальні гравці в редакторі) **не додавався**: він потребує GUI редактора, а перевірку двох копій зроблено збіркою (див. нижче).

Гілка git: `lab-6`. Сцена: `Project/Assets/Lab6/Scenes/Lab6_Multiplayer.unity`. Збірка: `Builds/Lab6/Lab6.exe` (не в git, ~111 МБ).

## Що зроблено (за пунктами завдання)

| Вимога методички | Як виконано |
| --- | --- |
| Інтегрувати мережевий фреймворк у VR-проєкт | NGO 2.14.0 + Unity Transport 2.7.5. У сцені `NetworkManager` + `UnityTransport` + власний `NetworkSessionManager`. Сцена — копія VR-цеху з лаби 2 (XR Origin, телепорт, віньєтка, деталі) |
| Підключення до лобі та приєднання кількох клієнтів до однієї сесії/кімнати | **Панель лобі** у світовому просторі (World Space Canvas перед гравцем): поля «Адреса хоста», «Порт», «Кімната», «Ім'я гравця», кнопки **Створити (Host)**, **Приєднатися**, **Вийти** (натискаються XR-променем або мишею; дубль клавішами F1/F2/F3). Клієнт надсилає серверу «квиток» `кімната|ім'я`; сервер у **Connection Approval** пускає лише з тією самою назвою кімнати і не більше 4 гравців. Назву кімнати й кількість гравців бачать усі (`SessionInfo`, `NetworkVariable`). Для збірки — аргументи `-host`, `-client <ip>`, `-server`, `-port N`, `-room`, `-name`, `-autotest` |
| Спавн мережевого аватара, синхронізація голови й рук у реальному часі | Префаб `PlayerAvatar` = **Player Prefab** у NetworkManager: сервер створює його кожному гравцю автоматично. Голова (сфера з «візором») і дві руки, на кожній частині **`NetworkTransform` з AuthorityMode = Owner** (власник надсилає свою позу, решта лише приймає й інтерполює). Власник щокадру копіює в аватар позиції камери й контролерів свого XR Origin. Кожен гравець має свій **колір** (за номером клієнта) і **підпис з ім'ям** над головою |
| Синхронізація спільних предметів: один бере деталь — інший бачить її рух | 4 деталі на верстаку (шестерня, болт, ключ, корпус) — **мережеві об'єкти сцени** (`NetworkObject` + `NetworkTransform` Owner + `NetworkGrabbable`). Коли гравець бере деталь (`XRGrabInteractable.selectEntered`), викликається **RPC на сервер**; сервер перевіряє, що деталь вільна, і робить гравця **власником** (`ChangeOwnership`). Далі позицію розсилає власник. Хто тримає — у `NetworkVariable HolderClientId`. Фізику рахує лише власник (у решти `Rigidbody` кінематичний) |
| Тестування без шолома: дві копії на одному ПК (Editor + Standalone build) | 1) Інструкція для студента: Editor з XR Interaction Simulator як хост + `Lab6.exe -client 127.0.0.1`. 2) **Автотест двох копій збірки** (`lab6/run-autotest.ps1`): хост і клієнт у batchmode, клієнт «рухає головою», бере шестерню, носить її по колу й кладе — **обидві копії PASS** (логи нижче). 3) 16 EditMode + 2 PlayMode тести Lab6 (+15 тестів Lab1/Lab2) — **усе пройдено** |
| Окрема гілка | `lab-6` (merge у `main` робить координатор) |

## Мережева архітектура

```
              Хост (сервер + гравець 0)                     Клієнт (гравець 1)
  ┌──────────────────────────────────────┐        ┌─────────────────────────────────┐
  │ NetworkManager + UnityTransport (UDP)│◄──────►│ NetworkManager + UnityTransport │
  │ ConnectionApproval: кімната == ?     │  7777  │ ConnectionData = "Цех-1|Влад"   │
  │                                      │        │                                 │
  │ Аватар 0 (власник 0) ── NT Owner ───►│───────►│ Аватар 0 (лише приймає)         │
  │ Аватар 1 (лише приймає)    ◄─────────│◄───────│◄── NT Owner ── Аватар 1 (власник)│
  │                                      │        │                                 │
  │ Gear: RequestGrabRpc ◄───────────────│◄───────│ XRGrab selectEntered → RPC      │
  │   CanTakeOwnership? → ChangeOwnership(1), HolderClientId = 1                     │
  │ Gear (приймає позицію)   ◄───────────│◄───────│ Gear рухає власник 1 (фізика)   │
  │ SessionInfo.RoomName / PlayerCount ──│───────►│ панель лобі показує їх           │
  └──────────────────────────────────────┘        └─────────────────────────────────┘
```

- **Топологія — клієнт-сервер з хостом** (Host = сервер + гравець в одній програмі). Можна й окремий сервер без гравця (`-server`).
- **Транспорт** — Unity Transport (UDP), порт 7777 за замовчуванням. Хост слухає `0.0.0.0` (усі мережеві карти — можна грати по LAN), в автотесті — лише `127.0.0.1`.
- **Хто чим володіє (authority):**
  - XR Origin (камера, контролери, локомоція) — **не мережевий**, у кожної копії свій;
  - аватар гравця — власник гравець (owner-authoritative `NetworkTransform`, аналог `ClientNetworkTransform` з прикладів Unity);
  - деталь — власник той, хто останнім її взяв (передача через сервер); коли власник виходить, деталь лишається (`DontDestroyWithOwner`) і повертається серверу;
  - `SessionInfo` (назва кімнати, кількість гравців) — пише лише сервер.
- **RPC** (`[Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]`): `RequestGrabRpc` (прошу деталь), `ReleaseRpc` (відпустив). `Everyone` — бо викликає не власник деталі. Сервер дізнається, хто викликав, з `RpcParams.Receive.SenderClientId`.
- **NetworkVariable**: `PlayerAvatar.PlayerName` (FixedString32Bytes), `NetworkGrabbable.HolderClientId` (ulong), `SessionInfo.RoomName` (FixedString64Bytes), `SessionInfo.PlayerCount` (int). Право запису — Server, читання — Everyone. Значення автоматично отримує і гравець, що приєднався пізніше.
- **Scene Management увімкнено**: клієнт отримує від сервера «синхронізацію сцени»; сцена Lab6 у нього вже відкрита (перша в збірці), тому NGO її не перезавантажує, а лише зіставляє мережеві об'єкти сцени (деталі, `SessionInfo`) за `GlobalObjectIdHash`.

## Сцена `Lab6_Multiplayer` (що додано до цеху з Lab2)

```
(усе з Lab2_VR: світло, Workshop, Workbench, Stand, Crates, XR Interaction Manager, EventSystem, Teleport Anchors)
XR Origin (XR Rig)    + LocalXRRig (head = Main Camera, leftHand/rightHand = контролери)
NetworkManager        NetworkManager (PlayerPrefab = PlayerAvatar, ConnectionApproval, SceneManagement, TickRate 30)
                      UnityTransport (127.0.0.1:7777), NetworkSessionManager
SessionInfo           NetworkObject + SessionInfo
Gear, Bolt, Wrench, Housing   (винесені в корінь сцени) XRGrabInteractable + Rigidbody + GrabHighlight + ReturnToStart (з Lab2)
                      + NetworkObject (DontDestroyWithOwner, AutoObjectParentSync = off) + NetworkTransform (Owner) + NetworkGrabbable
LobbyCanvas           Canvas (World Space, 0,9 × 0,72 м) + GraphicRaycaster + TrackedDeviceGraphicRaycaster + LobbyUI
AutoTest              Lab6AutoTest (працює лише з аргументом -autotest)
```

- **SnapZone (сокет) з Lab2 прибрано**: у мережі кожна копія «хапала» б деталь своїм сокетом незалежно, і копії розходилися б. Підписи на верстаку й стенді замінено на інструкції лаби 6.
- `Assets/Lab6/Prefabs/PlayerAvatar.prefab`: `NetworkObject` + `PlayerAvatar`; `Head` (Skull, Visor, NameLabel), `LeftHand`, `RightHand` (Palm + Knuckle) — кожен з `NetworkTransform` (Owner, без синхронізації масштабу). Колайдерів немає — аватар не штовхає деталі.
- `Assets/Lab6/Network/Lab6NetworkPrefabs.asset` — список мережевих префабів (аватар).

## Скрипти (`Project/Assets/Lab6/Scripts/`, asmdef `Lab6.Runtime`, namespace `Lab6`)

### `NetworkSessionManager` — «лобі»

- Стоїть поруч із `NetworkManager`. У `Awake` розбирає командний рядок (`Lab6LaunchArgs`), у `Start` за потреби сам запускає хост/клієнт/сервер.
- `StartHost()` / `StartClient()` / `StartServer()` / `Leave()` — їх викликають кнопки лобі.
- `Configure()`: `UnityTransport.SetConnectionData(адреса, порт, listen)` і `NetworkConfig.ConnectionData = "кімната|ім'я"` (UTF-8).
- `ApproveConnection` — **Connection Approval** на сервері: розбирає «квиток», перевіряє `Lab6Rules.ApproveConnection` (та сама кімната, не більше 4 гравців). Якщо ні — `response.Approved = false` і `Reason` (клієнт побачить причину в `DisconnectReason`). Якщо так — `CreatePlayerObject = true` (з'явиться аватар) і запам'ятовує ім'я.
- Події `OnClientConnectedCallback` / `OnClientDisconnectCallback`: лог `[Lab6]`, свій гравець переноситься в точку появи (`LocalXRRig.MoveTo`, щоб гравці не стояли один в одному).
- `DescribeStatus()` — рядок стану для панелі лобі.

### `SessionInfo` — спільна інформація про кімнату

- `NetworkBehaviour` на мережевому об'єкті сцени. `RoomName` і `PlayerCount` — `NetworkVariable` з правом запису Server.
- Сервер у `OnNetworkSpawn` записує назву кімнати, в `Update` — кількість під'єднаних. Клієнти просто читають.

### `PlayerAvatar` — мережевий аватар

- `OnNetworkSpawn`: додає себе в `All`, сервер записує `PlayerName` (з даних під'єднання), фарбує частини в колір `Lab6Rules.AvatarColor(OwnerClientId)` через `MaterialPropertyBlock`, підписує ім'я. **Свій** аватар ховається (`hideOwnAvatar`) — інакше голова закривала б камеру.
- `LateUpdate`: якщо `IsOwner` — копіює позу камери й контролерів з `LocalXRRig` у `head`, `leftHand`, `rightHand`. `NetworkTransform` (Owner) бачить зміну й розсилає її (з інтерполяцією на інших копіях). Підпис з ім'ям повертається до камери (білборд).

### `NetworkGrabbable` — спільна деталь

- Підписується на `selectEntered` / `selectExited` у `XRGrabInteractable`.
- Взяли (не сокет) → `RequestGrabRpc()` на сервер. Сервер: `Lab6Rules.CanTakeOwnership(holder, sender)` — вільну деталь може взяти будь-хто, деталь у чужій руці — ні. Якщо можна: `NetworkObject.ChangeOwnership(sender)` + `HolderClientId = sender`.
- Відпустили → `ReleaseRpc()`: `HolderClientId = NoHolder`. **Власником лишається той, хто відпустив**, тож падіння/кидок після відпускання рахує він і розсилає іншим.
- `OnHolderChanged`: якщо деталь уже тримає інший, а ми теж «схопили» її локально (сервер відмовив) — відпускаємо примусово (`interactionManager.SelectExit`).
- `OnOwnershipChanged` → `ApplyPhysicsAuthority()`: у власника `Rigidbody` звичайний, у решти — кінематичний (його позицію задає `NetworkTransform`, і гравітація не «тягне» деталь униз). Поки деталь у руці, `Rigidbody` налаштовує сам XRI — не втручаємось. `ReturnToStart` з Lab2 працює лише у власника.

### `LobbyUI` — панель лобі

- Поля `InputField` і кнопки `Button` (uGUI) на World Space Canvas. `GraphicRaycaster` — для миші, `TrackedDeviceGraphicRaycaster` — для XR-променів контролерів (через `XRUIInputModule` з лаби 2).
- Кнопки переносять значення полів у `NetworkSessionManager` і викликають `StartHost` / `StartClient` / `Leave`. Клавіші F1/F2/F3 — те саме (Input System).
- Щокадру оновлює стан і вмикає/вимикає кнопки (поки під'єднані — Host/Join неактивні).

### `LocalXRRig`, `Lab6Rules`, `Lab6LaunchArgs`, `Lab6Log`

- `LocalXRRig` — мітка на XR Origin: звідки аватар бере голову й руки; `MoveTo` переносить гравця (з вимкненням `CharacterController` на час переносу).
- `Lab6Rules` — «чисті» правила без мережі (тому покриті юніт-тестами): палітра кольорів, точки появи, `CanTakeOwnership` / `CanRelease`, кодування «квитка», `ApproveConnection`, обрізання імені під `FixedString32Bytes`.
- `Lab6LaunchArgs` — розбір аргументів командного рядка.
- `Lab6Log` — усі повідомлення з префіксом `[Lab6]` і вектори у форматі `(x;y;z)` (незалежно від мови Windows) — щоб лог легко розбирався.

### `Lab6AutoTest` — автоматична перевірка двох копій (лише з `-autotest`)

- Вимикає `TrackedPoseDriver` (шолома немає) і сам рухає камеру й контролери: голова ходить по колу, руки погойдуються.
- Клієнт: через 2,5 с після під'єднання підводить праву руку до шестерні, створює невидиму «руку» `XRDirectInteractor` з ручною кнопкою (`selectInput` у режимі `ManualValue`), «натискає Grip» і робить `SelectEnter` — рівно те, що робить XRI, коли користувач натискає Grip. 7 с носить деталь по колу на 0,4 м над верстаком, 1 с тримає нерухомо й відпускає.
- Щосекунди пише в лог: кількість гравців, позиції голови/рук чужого аватара, власника й позицію шестерні. В кінці — `AUTOTEST RESULT ... PASS/FAIL` і вихід з кодом 0/1.

### Editor-скрипти (`Assets/Lab6/Editor/`, asmdef `Lab6.Editor`)

- **`Lab6Builder.BuildAll`** (меню *Lab6 → Build All*): вимикає автогенерацію `Assets/DefaultNetworkPrefabs.asset` у налаштуваннях Netcode → матеріали аватара → префаб `PlayerAvatar` → `Lab6NetworkPrefabs` → копія сцени Lab2 з доробками (див. вище) → перерахунок `GlobalObjectIdHash` мережевих об'єктів сцени → **додає** сцену в Build Settings (сцени Lab1/Lab2 лишаються).
- **`Lab6Screenshots.Capture`** — скріншоти з тимчасової камери в RenderTexture.
- **`Lab6Build.BuildWindows`** (*Lab6 → Build Windows*) — `Builds/Lab6/Lab6.exe`; сцена Lab6 у збірці **перша** (з неї стартує .exe), за нею решта сцен з Build Settings.

## Перевірка

### Юніт- і PlayMode-тести

- `Assets/Lab6/Tests/EditMode/Lab6LogicTests.cs` (asmdef `Lab6.Tests.EditMode`) — **16/16**: аргументи (`-host -port -autotest -duration`, `-client ip -room -name`, некоректний порт, null), кольори аватарів (різні, циклічні), точки появи не перетинаються, імена за замовчуванням, правила володіння (вільна / в чужій руці / в своїй), відпускання лише тим, хто тримає, «квиток» з кирилицею і `|` в імені, перевірка кімнати (регістр/пробіли, чужа кімната, повна кімната), обрізання імені під `FixedString32Bytes`.
- `Assets/Lab6/Tests/PlayMode/Lab6PlayModeTests.cs` (asmdef `Lab6.Tests.PlayMode`) — **2/2**:
  1. `Scene_HasNetworkManagerTransportAvatarAndSharedDetails` — рівно один `NetworkManager`, `UnityTransport` вибрано транспортом, Connection Approval; Player Prefab = `PlayerAvatar` з голова/руки + `NetworkTransform` (Owner) і зареєстрований у `NetworkPrefabsList`; ≥2 мережеві деталі (`XRGrabInteractable` + `NetworkObject` з `DontDestroyWithOwner` + `NetworkTransform` Owner) з ненульовими й унікальними хешами; `SessionInfo`, World Space лобі, `LocalXRRig`.
  2. `Host_SpawnsAvatarAndDetails_GrabSetsHolder` — у тесті справді запускається хост (порт 7795): з'являється аватар з ім'ям «Тестер», кімната «Тест», усі деталі заспавнені; рука (`XRDirectInteractor`) бере шестерню → `HolderClientId = 0`, хост — власник; відпустила → деталь вільна, `Rigidbody` не кінематичний.
- Разом з тестами лаб 1–2: **PlayMode 17/17** (7 Lab1 + 8 Lab2 + 2 Lab6), **EditMode 16/16** (`Logs/lab6-playmode.xml`, `Logs/lab6-editmode.xml`).

### Автотест двох копій збірки (головна перевірка мультиплеєра)

Запуск: `powershell -ExecutionPolicy Bypass -File lab6\run-autotest.ps1`. Скрипт стартує `Lab6.exe -batchmode -nographics -host -port 7790 -room Цех-1 -name Хост-ПК -autotest -duration 34`, через 4 с — `Lab6.exe ... -client 127.0.0.1 -port 7790 -room Цех-1 -name Гравець-2 -autotest -duration 28`, чекає завершення і складає рядки `[Lab6]` у `lab6/autotest/host.log` і `lab6/autotest/client.log`.

**Результат: обидві копії PASS (коди виходу 0/0).**

```
HOST:   [Lab6] AUTOTEST RESULT role=Host PASS players=2 remoteHeadShift=1.00m remoteSamples=28 detailOwnedByClient=True detailShift=1.07m
CLIENT: [Lab6] AUTOTEST RESULT role=Client PASS players=2 remoteHeadShift=0.40m remoteSamples=28 becameOwner=True grabbed=True released=True
Exit codes: host=0 client=0
```

Уривок логу **хоста** (`lab6/autotest/host.log`; рядки «деталь лежить на місці» пропущено):

```
[Lab6] approve client=0 room='Цех-1' name='Хост-ПК'
[Lab6] server started room='Цех-1' port=7790 host=True
[Lab6] Створено кімнату «Цех-1», порт 7790
[Lab6] approve client=1 room='Цех-1' name='Гравець-2'
[Lab6] avatar spawned owner=1 name='Гравець-2' local=False
[Lab6] client connected id=1 connectedClients=2
[Lab6] AUTOTEST t=5 role=host clients=2
[Lab6]   remote avatar owner=1 name='Гравець-2' head=(1.84;1.60;-3.64) left=(1.20;1.29;-3.60) right=(1.80;1.11;-3.60)
[Lab6] AUTOTEST t=6 role=host clients=2
[Lab6]   remote avatar owner=1 name='Гравець-2' head=(1.99;1.60;-4.10) left=(1.20;1.03;-3.60) right=(1.80;0.92;-3.60)
[Lab6] AUTOTEST t=8 role=host clients=2
[Lab6]   remote avatar owner=1 name='Гравець-2' head=(1.21;1.60;-4.40) left=(1.20;1.29;-3.60) right=(-3.55;1.00;2.85)
[Lab6] Gear: owner 0 -> 1 (local client 0)
[Lab6] Gear: holder nobody -> 1
[Lab6] Gear: server gave ownership to client 1
[Lab6] AUTOTEST t=9 role=host clients=2
[Lab6]   remote avatar owner=1 name='Гравець-2' head=(1.00;1.60;-3.97) left=(1.20;1.08;-3.60) right=(-3.35;1.39;3.17)
[Lab6]   detail Gear owner=1 holder=1 pos=(-3.37;1.39;3.16)
[Lab6]   detail Gear owner=1 holder=1 pos=(-2.81;1.40;3.20)      (t=10)
[Lab6]   detail Gear owner=1 holder=1 pos=(-2.56;1.40;2.79)      (t=11)
[Lab6]   detail Gear owner=1 holder=1 pos=(-2.94;1.40;2.46)      (t=12)
[Lab6]   detail Gear owner=1 holder=1 pos=(-3.46;1.40;2.63)      (t=13)
[Lab6]   detail Gear owner=1 holder=1 pos=(-3.45;1.40;3.09)      (t=14)
[Lab6]   detail Gear owner=1 holder=1 pos=(-2.80;1.40;3.19)      (t=16)
[Lab6] Gear: holder 1 -> nobody
[Lab6] Gear: released by client 1, owner stays 1
[Lab6]   detail Gear owner=1 holder=nobody pos=(-2.79;1.00;3.19)  (t=17: впала на верстак)
...
[Lab6] avatar despawned owner=1
[Lab6] Gear: owner 1 -> 0 (local client 0, I am owner now)
[Lab6] client disconnected id=1
```

Уривок логу **клієнта** (`lab6/autotest/client.log`):

```
[Lab6] Під'єднання до 127.0.0.1:7790, кімната «Цех-1»...
[Lab6] avatar spawned owner=0 name='Хост-ПК' local=False
[Lab6] room name from server: 'Цех-1'
[Lab6] avatar spawned owner=1 name='Гравець-2' local=True
[Lab6] connected to host as client id=1
[Lab6]   remote avatar owner=0 name='Хост-ПК' head=(-0.08;1.60;-3.82) left=(-0.30;0.95;-3.60) right=(0.30;1.23;-3.60)
[Lab6]   remote avatar owner=0 name='Хост-ПК' head=(0.11;1.60;-3.83) left=(-0.30;1.28;-3.60) right=(0.30;1.18;-3.60)
[Lab6]   remote avatar owner=0 name='Хост-ПК' head=(0.20;1.60;-4.00) left=(-0.30;1.10;-3.60) right=(0.30;0.91;-3.60)
[Lab6] Gear: local grab by client 1, requesting ownership
[Lab6] AUTOTEST client grabbed Gear at (-3.55;1.00;2.85)
[Lab6] Gear: owner 0 -> 1 (local client 1, I am owner now)
[Lab6] Gear: holder nobody -> 1
[Lab6]   detail Gear owner=1 holder=1 pos=(-3.23;1.40;3.22)
[Lab6]   detail Gear owner=1 holder=1 pos=(-2.68;1.40;3.12)
[Lab6] Gear: local release by client 1 pos=(-2.79;1.40;3.19)
[Lab6] Gear: holder 1 -> nobody
[Lab6]   detail Gear owner=1 holder=nobody pos=(-2.79;1.00;3.19)
```

Що це доводить:

1. **Лобі/кімната**: сервер перевірив кімнату й ім'я кожного гравця (`approve client=1 room='Цех-1' name='Гравець-2'`), клієнт отримав назву кімнати з `NetworkVariable` (`room name from server: 'Цех-1'`), обидві копії бачать 2 гравці.
2. **Аватари**: у кожній копії з'явилися два аватари (свій `local=True` і чужий з правильним ім'ям). Хост бачить, як голова клієнта ходить по колу радіусом 0,5 м біля його точки появи (x≈1,5), клієнт — голову хоста (радіус 0,2 м біля x≈0). Руки теж рухаються.
3. **Спільна деталь і передача власності**: клієнт узяв шестерню → на сервері `server gave ownership to client 1`, `owner 0 -> 1`, `holder nobody -> 1`. Хост щосекунди бачить нову позицію шестерні на висоті 1,39 м (піднята на 0,4 м) — вона рухається по колу, хоча хост її не чіпає. Після відпускання `holder 1 -> nobody`, власник лишається 1, шестерня падає на верстак (y = 1,00) і в хоста теж.
4. **Вихід гравця**: коли клієнт завершився, деталь не зникла, власність повернулася серверу (`owner 1 -> 0 ... I am owner now`).

## Скріншоти (`lab6/screenshots/`)

Зроблено автоматично (`Lab6Screenshots.Capture`):

- `01_lobby_ui.png` — панель лобі очима гравця: адреса, порт, кімната, ім'я, кнопки Host / Join / Вийти, рядок стану («Хост | кімната «Цех-1» | гравців: 2»).
- `02_host_view_remote_avatars.png` — вигляд хоста: два віддалені аватари (помаранчевий «Гравець 1» з шестернею в руці біля верстака і зелений «Оператор 2» біля стенда).
- `03_remote_avatar_with_detail.png` — крупно: аватар «Гравець 1» (голова з візором, руки, підпис) тримає шестерню над верстаком.
- `04_overview.png` — загальний план цеху.

Аватари на скріншотах поставлено Editor-скриптом (екземпляри того самого префаба, пофарбовані тим самим `ApplyAppearance`, що й у грі): без GUI неможливо зняти кадр з двох живих вікон. Що справжня синхронізація працює — доведено логами автотесту.

**Що зняти вручну для звіту** (бажано):

1. Два вікна поруч: Editor у Play Mode (хост) і `Lab6.exe` (клієнт) — у кожному видно аватар іншого.
2. Inspector `NetworkManager` (Player Prefab, Network Prefabs Lists, Connection Approval, Unity Transport).
3. Inspector деталі `Gear`: `NetworkObject`, `NetworkTransform` (Authority Mode = Owner), `NetworkGrabbable`; і префаба `PlayerAvatar`.
4. Консоль з рядками `[Lab6] Gear: owner 0 -> 1`.

## Як запустити вручну (Editor + збірка на одному ПК)

1. Unity Hub → відкрити `VR_dev\Project` → `Assets/Lab6/Scenes/Lab6_Multiplayer.unity`. Якщо сцени немає — меню **Lab6 → Build All**. Збірка: **Lab6 → Build Windows** (`Builds\Lab6\Lab6.exe`, ~4 хв першого разу).
2. **Перша копія — Editor (хост).** Натиснути **Play** (працює XR Interaction Simulator з лаби 2). Ліворуч перед гравцем — панель лобі. Натиснути **F1** або навести промінь контролера на «Створити (Host)» і натиснути Trigger (**T** у симуляторі; також можна мишею). У рядку стану: «Хост | кімната «Цех-1» | гравців: 1».
   - Windows може спитати дозвіл брандмауера для Unity — дозволити (для гри по локальній мережі).
3. **Друга копія — збірка (клієнт).** У PowerShell: `Builds\Lab6\Lab6.exe -client 127.0.0.1 -name Друга -screen-fullscreen 0 -screen-width 1280 -screen-height 720`. Або запустити .exe без аргументів і натиснути **F2** («Приєднатися»; адреса 127.0.0.1 і кімната «Цех-1» уже заповнені). Без OpenXR-рантайму вікно збірки показує сцену зі статичної камери — для клієнта цього достатньо, щоб побачити аватар хоста й деталі.
4. Перевірити:
   - в обох копіях «гравців: 2», у хоста в Console `[Lab6] client connected id=1`;
   - у вікні збірки видно синій аватар хоста; рухати в редакторі голову/контролери симулятора (**WASD**, права кнопка миші, **[** / **]**) — аватар у збірці рухається так само;
   - у редакторі підвести контролер до шестерні і взяти (**G**) — у збірці шестерня рухається; у Console `Gear: owner ...`.
   - Навпаки (клієнт бере, хост дивиться): запустити ще одну копію `Lab6.exe -host` + Editor як клієнт (F2), або просто `lab6\run-autotest.ps1 -Graphics` (два вікна, все робиться само).
5. **Інша кімната**: у клієнта ввести «Цех-2» → сервер відмовить, у стані «Від'єднано: Невірна кімната ...».
6. **Meta XR Simulator** замість XR Interaction Simulator — як у лабі 2 (меню *Meta → Meta XR Simulator → Activate*), мультиплеєр від цього не залежить.

## Можливі питання на захисті

- **Чим Host відрізняється від Server і Client?** Server — лише сервер (світ «правди», без гравця). Client — гравець, що під'єднався до сервера. Host = Server + Client в одній програмі (у хоста `IsServer` і `IsClient` обидва true, його clientId = 0).
- **Що таке NetworkObject і NetworkBehaviour?** `NetworkObject` — компонент, що робить GameObject мережевим (має NetworkObjectId, власника, спавниться на всіх). `NetworkBehaviour` — як `MonoBehaviour`, але знає `IsServer`, `IsOwner`, `OwnerClientId`, має `OnNetworkSpawn` і може мати `NetworkVariable` і RPC.
- **Що таке власник (Owner) і навіщо ChangeOwnership?** Власник — клієнт, який «керує» об'єктом. З `NetworkTransform` (AuthorityMode = Owner) лише власник може рухати об'єкт, а інші отримують його позицію. Щоб рухати деталь, клієнт має стати її власником; змінити власника може тільки сервер (`NetworkObject.ChangeOwnership`), тому клієнт просить про це через RPC.
- **Server-authoritative vs owner-authoritative NetworkTransform?** Server — позицію задає лише сервер, клієнт мав би надсилати команди «рухни мене» (затримка відгуку). Owner (у старих версіях — `ClientNetworkTransform`) — позицію задає власник: голова й руки у VR мають рухатися миттєво, тому для аватара й деталі в руці обрано Owner.
- **Що таке RPC?** Remote Procedure Call — виклик методу на іншій машині. `[Rpc(SendTo.Server)]` — клієнт викликає, виконується на сервері. `InvokePermission = Everyone` — викликати можна не лише власнику об'єкта. Хто викликав — `RpcParams.Receive.SenderClientId`.
- **NetworkVariable vs RPC?** `NetworkVariable` — стан (хто тримає деталь, ім'я, назва кімнати): синхронізується автоматично, і гравець, що прийшов пізніше, одразу отримує поточне значення. RPC — подія/команда (прошу деталь), «пропущену» подію пізній гравець не отримає.
- **Чому `FixedString32Bytes`, а не `string`?** `NetworkVariable` синхронізує лише типи без керованої пам'яті (value types). `FixedString` — рядок фіксованого розміру (32 байти UTF-8, кирилиця — 2 байти на літеру), тому ім'я обрізається `Lab6Rules.ClampName`.
- **Як працює кімната (лобі) без Photon?** Кімната = конкретний хост (IP + порт) + назва. Клієнт надсилає назву в `ConnectionData`, сервер у `ConnectionApprovalCallback` порівнює її зі своєю і відмовляє, якщо не збігається або кімната повна. Назву й кількість гравців усім показує `SessionInfo`.
- **Як з'являється аватар?** `PlayerAvatar` вказано як Player Prefab. Після схвалення під'єднання (`CreatePlayerObject = true`) сервер сам створює екземпляр, робить гравця власником і спавнить на всіх.
- **Чому XR Origin не мережевий?** Камерою й контролерами керує локальний шолом кожного гравця. Якби XR Origin був мережевим, у сцені було б кілька камер і кілька наборів контролерів. Тому мережевий лише «аватар-маска», яка копіює позу локального XR Origin.
- **Чому свій аватар прихований?** Голова-сфера стоїть рівно в позиції камери і закривала б огляд; свої руки користувач бачить як моделі контролерів.
- **Що буде, якщо двоє схоплять деталь одночасно?** Обидва запити прийдуть на сервер по черзі. Перший стане власником (`HolderClientId` = він), другий отримає відмову (`CanTakeOwnership` = false), а його клієнт, побачивши, що `HolderClientId` — не він, сам відпустить деталь.
- **Чому у не-власника Rigidbody кінематичний?** Позицію деталі там задає `NetworkTransform`. Якби фізика теж працювала, гравітація і зіткнення «тягнули» б деталь, і копії розходилися б (стрибки). Фізику рахує одна машина — власник.
- **Що буде з деталлю, якщо власник вийде?** `DontDestroyWithOwner = true` — деталь не знищується, власником стає сервер (видно в автотесті: `owner 1 -> 0`).
- **Що таке in-scene placed NetworkObject і GlobalObjectIdHash?** Деталі й `SessionInfo` не спавняться з префаба, а вже лежать у сцені в обох копіях. Netcode зіставляє «ту саму» деталь на хості й клієнті за `GlobalObjectIdHash` (рахується з GUID сцени і ID об'єкта). Тому обидві копії мають бути з однієї збірки/сцени.
- **Навіщо Scene Management?** Сервер повідомляє клієнту, які сцени завантажені, і клієнт зіставляє мережеві об'єкти сцени. Без нього NGO знищує об'єкти сцени на клієнті й чекає їх як префаби (на це наткнулися — див. «Проблеми»).
- **Інтерполяція.** Пакети приходять 30 разів/с (TickRate 30), а кадрів більше. `NetworkTransform` на не-власниках плавно інтерполює між станами, тому аватар рухається без ривків (ціна — невелика затримка).
- **Порівняння з Photon Fusion.** Runner/NetworkRunner ↔ NetworkManager; Shared/Host mode ↔ Host; State Authority ↔ Owner; `RequestStateAuthority()` ↔ наш `RequestGrabRpc` + `ChangeOwnership`; `[Networked]` ↔ `NetworkVariable`; `[Rpc]` ↔ `[Rpc]`; кімнату/лобі в Photon дає хмара (Photon Cloud), тут — хост і Connection Approval.

## Проблеми і як вирішено

- **Netcode створював `Assets/DefaultNetworkPrefabs.asset` у корені проєкту.** Вимкнено в налаштуваннях Netcode (`ProjectSettings/NetcodeForGameObjects.asset`: Generate Default Network Prefabs = off, шлях — `Assets/Lab6/Network/Lab6NetworkPrefabs.asset`); власний список створює `Lab6Builder`.
- **Клієнт не бачив деталей і назви кімнати.** Спершу Scene Management було вимкнено. Тоді NGO на клієнті знищує мережеві об'єкти сцени й очікує їх як префаби — деталі зникали. Увімкнено Scene Management: клієнт не перезавантажує вже відкриту сцену, а зіставляє об'єкти за хешем.
- **`GlobalObjectIdHash` об'єктів сцени.** Хеш залежить від GUID сцени й ID об'єкта, тому `Lab6Builder` після збереження сцени викликає `NetworkObject.OnValidate` для кожного мережевого об'єкта й зберігає сцену ще раз. Тест перевіряє, що хеші ненульові й унікальні. Сцена при повторному `Build All` перезаписується на місці (GUID зберігається).
- **XRI змінює батька деталі під час захоплення**, а NGO не дозволяє клієнту міняти батька мережевого об'єкта. Деталі винесено в корінь сцени, `AutoObjectParentSync = false`, `retainTransformParent = false`.
- **Автотест: «Interactor is not registered».** `XRInputModalityManager` зі Starter Assets вимикає об'єкти контролерів, коли шолом їх не відстежує (у batchmode завжди). Тестову «руку» зроблено окремим об'єктом, що повторює позицію контролера, з кінематичним `Rigidbody` (щоб тригер «відчував» деталь).
- **Автотест: деталь після відпускання відлітала в кут цеху.** У `-nographics` гра йде тисячами кадрів за секунду, і швидкість кидка (`throwOnDetach`) рахувалась некоректно. Обмежено `targetFrameRate = 60`, а останню секунду рука тримає деталь нерухомо — деталь кладуть на верстак.
- **Скопійована тека Library (робоче дерево git) мала застарілі дані скриптів**: у Lab1/Lab2 сцени «втратили» скрипти (`The referenced script ... is missing`), і два тести Lab1/Lab2 падали. Це не помилка коду: `MonoScript.GetClass()` повертав null для 33 скриптів. Виправлено примусовим реімпортом скриптів (`AssetDatabase.ImportAsset(..., ForceUpdate)`), після чого всі тести пройшли. У звичайній теці проєкту (`VR_dev\Project`) цієї проблеми немає.
- **OpenXR без рантайму** в batchmode/збірці: `XR_ERROR_RUNTIME_UNAVAILABLE` у лозі — очікувано, мультиплеєр від цього не залежить.

## Що не перевірено (чесно)

- **Живий сценарій Editor + збірка з GUI** (два вікна, XR Interaction Simulator / Meta XR Simulator) не проганявся — усе робилось у batchmode. Мережеву логіку (лобі, аватари, передача власності, рух деталі) доведено автотестом двох копій збірки, але натискання кнопок лобі променем/мишею і «відчуття» інтерполяції треба побачити самому.
- **Панель лобі в VR**: введення тексту в поля без клавіатури (віртуальна клавіатура XRI не додавалась) — у шоломі змінити адресу можна лише аргументами або з клавіатури ПК; значення за замовчуванням (127.0.0.1, 7777, «Цех-1») уже заповнені.
- **Гра по локальній мережі між двома ПК** не перевірялась (лише 127.0.0.1). Може знадобитися дозвіл брандмауера Windows для UDP-порту 7777.
- **Справжній шолом Quest** — немає; Android-збірка з мультиплеєром не робилась.
- **Більше двох гравців** — логіка розрахована на 4 (тест кольорів/точок появи), але живцем запускались лише 2 копії.
