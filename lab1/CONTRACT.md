# Lab 1 — спільний контракт коду (для паралельної роботи)

Unity 6000.3.30f1, URP (шаблон Universal 3D), Cinemachine 3.x (`Unity.Cinemachine`), Input System (`UnityEngine.InputSystem`), Unity Test Framework. Rigidbody API Unity 6: `linearVelocity`, `linearDamping`, `angularVelocity`.

Проєкт: `C:\Users\vladh\VR_dev\Project`. Усе для лаби — в `Assets/Lab1/`. Namespace: `Lab1` (runtime), `Lab1.EditorTools` (editor), `Lab1.Tests` (tests).

## Папки та asmdef

| Папка | asmdef name | references |
| --- | --- | --- |
| `Assets/Lab1/Scripts/` | `Lab1.Runtime` | `Unity.InputSystem`, `Unity.Cinemachine` |
| `Assets/Lab1/Editor/` | `Lab1.Editor` (includePlatforms: Editor) | `Lab1.Runtime`, `Unity.Cinemachine`, `Unity.RenderPipelines.Universal.Runtime` |
| `Assets/Lab1/Tests/PlayMode/` | `Lab1.Tests.PlayMode` | `Lab1.Runtime`, `UnityEngine.TestRunner`, `UnityEditor.TestRunner`; `overrideReferences: true`, `precompiledReferences: ["nunit.framework.dll"]`, `autoReferenced: false`, `defineConstraints: ["UNITY_INCLUDE_TESTS"]` |

## Теги (додає Editor-скрипт у TagManager; `Player` — вбудований)

`Player`, `Collectible`, `Hazard`, `Obstacle`. Константи — у runtime-класі `Lab1.Tags`:
```csharp
public static class Tags { public const string Player="Player", Collectible="Collectible", Hazard="Hazard", Obstacle="Obstacle"; }
```

## Runtime-класи (Assets/Lab1/Scripts) — публічний API, який використовують Editor-скрипти й тести

- `GameManager : MonoBehaviour` — `public static GameManager Instance {get;}` (ставиться в Awake, знімається в OnDestroy); `public int Score {get;}`; `public int HazardHits {get;}`; `public event System.Action<int> ScoreChanged;` `public void AddScore(int amount)`; `public void RegisterHazardHit()`; `public void ResetState()`.
- `PlayerController : MonoBehaviour` — `[RequireComponent(typeof(Rigidbody))]`; поля `public float moveSpeed = 5f; public float jumpForce = 5f;` Керування: WASD/стрілки — рух по XZ (A/D вліво-вправо, W/S вперед-назад), Space — стрибок угору (лише на землі, ground check raycast вниз), падіння вниз — гравітація. Читає `Keyboard.current` (null-safe). Для тестів: `public Vector2 MoveInputOverride {get;set;}` (якщо не `Vector2.zero` — використовується замість клавіатури); `public void Jump()`; `public void Respawn()` — повертає на стартову позицію (запам'ятовується в Awake), обнуляє швидкість; `public Vector3 SpawnPosition {get;}`. Рух — у FixedUpdate через `rb.linearVelocity` (Y зберігається).
- `PlayerCollisionHandler : MonoBehaviour` — на гравці. `OnCollisionEnter`: тег `Obstacle` → `GetComponent<ObstacleReaction>()?.Hit()`; тег `Hazard` → `GameManager.Instance?.RegisterHazardHit()` і `PlayerController.Respawn()`. `OnTriggerEnter`: тег `Collectible` → `Collectible.Collect()`.
- `Collectible : MonoBehaviour` — `public int value = 1;` `public void Collect()` → `GameManager.Instance?.AddScore(value)`, потім `Destroy(gameObject)`; захист від подвійного збору (`bool collected`).
- `ObstacleReaction : MonoBehaviour` — `public Color hitColor = Color.red; public float flashTime = 0.3f;` `public int HitCount {get;}`; `public void Hit()` — HitCount++, тимчасово фарбує Renderer через `MaterialPropertyBlock` (`_BaseColor`), потім повертає.
- `Rotator : MonoBehaviour` — анімація: `public Vector3 axis = Vector3.up; public float degreesPerSecond = 90f; public float bobAmplitude = 0f; public float bobFrequency = 1f;` обертання + синусоїдальне погойдування по Y навколо стартової позиції.
- `CollectibleSpawner : MonoBehaviour` — `public GameObject prefab; public int count = 8; public Vector2 areaSize = new(14,14); public float height = 0.75f; public int seed = 42;` у Start інстанціює `count` копій (`Instantiate`) у випадкових точках (детермінований `System.Random(seed)`) як дочірні; `public System.Collections.Generic.List<GameObject> Spawned {get;}`; `public void Spawn()` (викликається зі Start, якщо `spawnOnStart = true`).
- `ScoreUI : MonoBehaviour` — `public UnityEngine.UI.Text label;` підписується на `GameManager.ScoreChanged`, показує `"Деталі: {score}   Падіння в небезпечну зону: {hits}"` (оновлює в Update або по події).

## Ассети, які створює Editor-скрипт

- Матеріали URP Lit (`Universal Render Pipeline/Lit`, колір у `_BaseColor`): `Assets/Lab1/Materials/{Floor,Wall,Wood,Metal,Player,Collectible,Hazard,Obstacle}.mat`.
- Префаби: `Assets/Lab1/Prefabs/Detail.prefab` (деталь: циліндр + куб-«зуб», тег `Collectible`, SphereCollider isTrigger, `Collectible`, `Rotator` з bob), `Assets/Lab1/Prefabs/Crate.prefab` (ящик: тег `Obstacle`, BoxCollider, Rigidbody mass 2, `ObstacleReaction`).
- Сцена `Assets/Lab1/Scenes/Lab1_Workshop.unity` (у Build Settings першою): цех 20×20 — підлога, 4 стіни, Directional Light + 2 Point Light; верстак і стенд з примітивів; 4 ящики `Crate`; небезпечна зона (червона плита, тег `Hazard`, звичайний колайдер); гравець `Player` (капсула, тег `Player`, Rigidbody з freezeRotation, `PlayerController`, `PlayerCollisionHandler`) на (0,1,-6); об'єкт `GameManager`; `CollectibleSpawner` з `Detail` (count 8); Main Camera з `CinemachineBrain`; `CM FollowCamera` з `CinemachineCamera` (Follow+LookAt = Player), `CinemachineFollow` (FollowOffset (0,6,-9)), `CinemachineRotationComposer`; Canvas (Screen Space Overlay) з `Text` (шрифт `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`) + `ScoreUI`; декоративний `Rotator` на вентиляторі/шестерні на стенді.

## Editor-методи (для `-executeMethod`)

- `Lab1.EditorTools.Lab1Builder.BuildAll` — теги → матеріали → префаби → сцена → Build Settings → `AssetDatabase.SaveAssets()`. Ідемпотентний (перезаписує).
- `Lab1.EditorTools.Lab1Screenshots.Capture` — відкриває сцену, рендерить у PNG 1920×1080 у `C:\Users\vladh\VR_dev\lab1\screenshots\` (шлях: `Path.GetFullPath(Path.Combine(Application.dataPath, "../../lab1/screenshots"))`): `01_game_view.png` (камера з позиції Player + FollowOffset, дивиться на гравця), `02_overview.png` (згори під кутом на весь цех), `03_workbench.png` (крупно верстак/стенд з деталями — деталі поставити тимчасово, бо спавн у Start).
- `Lab1.EditorTools.Lab1Build.BuildWindows` — `BuildPipeline.BuildPlayer` сцени у `../Builds/Lab1/Lab1.exe` (StandaloneWindows64); при помилці — `EditorApplication.Exit(1)`.

Помилки в batchmode — кидати виняток / `EditorApplication.Exit(1)`; лог через `Debug.Log("[Lab1] ...")`.
