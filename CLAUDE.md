# VR_dev — лабораторні з «Розроблення VR/AR застосунків» (КПІ)

Ти — Claude Code на Windows-ноутбуці студента (Голошумов Владислав, група ІМ-31). Твоє завдання — підготувати середовище і виконувати лабораторні роботи в Unity. Звіти пишуться окремо, в чаті Claude, після того як лабу зроблено. Твоя частина — проєкт, код і нотатки для звіту.

## Правила

- Працюй тільки в теці `%USERPROFILE%\VR_dev`. Це окремий git-репозиторій, не змішуй його з іншим кодом.
- Нічого не встановлюй і не створюй поза цією машиною (MacBook для цього курсу не використовується).
- **Працюй автономно (рішення від 2026-12-05):** не питай мене про дрібниці. Сам встановлюй потрібні для лаб інструменти (winget, Unity CLI) і Unity-пакети, сам приймай технічні рішення в межах методички й записуй їх у `labN/NOTES.md`.
- Питай мене лише про те, що можу зробити тільки я: вхід в акаунти й ліцензії (Unity, Photon, Meta), тест на фізичному шоломі, видалення моїх файлів поза репозиторієм. Листи не надсилай ніколи.
- GitHub: приватний репозиторій https://github.com/holoshumov/VR_dev (`origin`). Після merge кожної лаби відправляй `main` і `lab-N` (`git push origin main lab-N`) — дозволено.
- Build Settings: Editor-скрипт кожної лаби **додає** свою сцену до `EditorBuildSettings.scenes`, не видаляючи сцени інших лаб.
- Коміть після кожного завершеного кроку з коротким повідомленням українською.
- Методички: `docs/Лабораторні роботи.pdf` (офіційна, має пріоритет), `docs/labs-plan.md` (робочий план), `labN/task/`. Перед лабою прочитай вимоги, запиши план у `labN/NOTES.md` і виконуй без очікування підтвердження.

## Крок 0. Перевірка і встановлення середовища

Перевір, що є (`where` / `--version`), і встанови відсутнє через winget (запитай перед встановленням):

| Що | winget id |
| --- | --- |
| Unity Hub | Unity.UnityHub |
| Git (+ Git LFS) | Git.Git |
| GitHub CLI (опційно) | GitHub.cli |
| VS Code | Microsoft.VisualStudioCode |
| Visual Studio 2022 Community | Microsoft.VisualStudio.2022.Community |
| Node.js LTS (для лаби 5) | OpenJS.NodeJS.LTS |

Після встановлення онови PATH у поточній сесії:

```powershell
$env:Path = [Environment]::GetEnvironmentVariable("Path","Machine") + ";" + [Environment]::GetEnvironmentVariable("Path","User")
```

**Стан (2026-12-05):** встановлено Git 2.56 + LFS, Unity Hub 4.0.2 (MSIX), VS Code, VS 2022 Community (+ workload Game development with Unity), Node.js.

- **Unity CLI** 1.3.0: `%LOCALAPPDATA%\Unity\bin\unity.exe` (у PATH користувача). Unity Hub 4 більше не має `--headless`; редактори й модулі ставити через `unity install <версія> -m <модулі> --cm --accept-eula --non-interactive`, список — `unity editors`.
- **Редактор:** Unity **6000.3.30f1** (Unity 6.3 LTS), модулі Android (OpenJDK, SDK, NDK) і Windows IL2CPP. Шлях: `C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe` (видно в Unity Hub). Unity CLI не може сам підняти права з сесії Claude Code — запускай його через `Start-Process powershell -Verb RunAs` (студент підтверджує UAC), лог у `Logs/`.

Що робить тільки студент (нагадай, якщо не зроблено):

1. Вхід в акаунт Unity в Unity Hub і Personal-ліцензія — без неї редактор не запускається навіть у batchmode.
2. Якщо є шолом Quest: Meta Quest Link + Developer Mode у Meta Horizon на телефоні.

## Як працювати з Unity без GUI

Редактор запускай у batchmode (проєкт не має бути відкритий у GUI одночасно):

```powershell
$unity = "C:\Program Files\Unity\Hub\Editor\6000.3.30f1\Editor\Unity.exe"
& $unity -batchmode -quit -projectPath "$env:USERPROFILE\VR_dev\Project" -executeMethod <Клас.Метод> -logFile "$env:USERPROFILE\VR_dev\Logs\unity.log"
```

- **Сцени, префаби, матеріали** створюй Editor-скриптами в `Project/Assets/Editor/` (`EditorSceneManager`, `PrefabUtility`, `AssetDatabase`) і запускай через `-executeMethod`. Так зміни відтворювані й видно в git.
- **Пакети** — правкою `Project/Packages/manifest.json`; Unity розв'яже їх при наступному запуску.
- **Компіляція** — перевіряй лог на `error CS` після кожного запуску.
- **Тести** — Unity Test Framework: `-runTests -testPlatform PlayMode -testResults <xml>` (без `-quit`).
- **Скріншоти** — Editor-метод, що рендерить камеру в `RenderTexture` і зберігає PNG у `labN/screenshots/` (не використовуй `-nographics`).
- **Збірка під Windows** — `BuildPipeline.BuildPlayer` в Editor-скрипті, вихід у `Builds/` (ігнорується git).

## Крок 1. Структура репозиторію

```
VR_dev/
  .gitignore        # Unity: Library/, Temp/, Obj/, Build/, Builds/, Logs/, UserSettings/, *.csproj, *.sln, .vs/, *.apk
  .gitattributes    # Git LFS: *.fbx *.png *.jpg *.psd *.wav *.mp3 *.mp4 *.pdf
  docs/             # загальні методички курсу
  Project/          # ОДИН Unity-проєкт (URP) на весь курс
  lab1/ ... lab6/   # тільки матеріали лаби (не Unity-проєкт)
    task/           # методичка (кладу я)
    NOTES.md        # твої нотатки для звіту
  reports/          # готові звіти
```

**Гілки (вимога методички):** кожна лаба робиться в окремій гілці `lab-1`, `lab-2`, …, створеній від `main`. Після готовності лаби — merge у `main` (не пуш без мого дозволу). Кожна наступна лаба додає нову сцену в той самий проєкт.

Якщо репозиторію ще немає: `git init -b main`, `git lfs install`, перевір `git config user.name/user.email` (якщо порожньо — запитай мене), перший коміт.

Unity-проєкт створюється один раз (у лабі 1) з командного рядка (Unity.exe — див. «Стан» вище). Методичка вимагає URP — якщо `-createProject` дає Built-in, перевести проєкт на URP (пакет com.unity.render-pipelines.universal + Pipeline Asset) або попросити мене створити проєкт з шаблону «Universal 3D» у Unity Hub:

```powershell
& "<Unity.exe>" -batchmode -quit -createProject "$env:USERPROFILE\VR_dev\Project"
```

## Рішення студента (2026-12-05)

- Тема всіх лаб: **симулятор цеху**.
- Лаба 6: **6.А на Unity Netcode for GameObjects** (викладач дозволив замість Photon).
- Шолома Quest **немає** — усе тестується в симуляторі.
- Працювати вночі автономно, без апрувів: лаби поступово (гілка `lab-N` → merge у `main`), незалежні частини — паралельними агентами. Матеріали кожної лаби — у `labN/` (NOTES.md, screenshots, CONTRACT.md).
- Захист усний: викладач перевіряє, що студент розуміє код (не ШІ). Тому код простий, з коментарями українською, а NOTES.md пояснює кожен скрипт і можливі питання на захисті.

## Лабораторні

1. **Основи Unity** — сцена, об'єкти, компоненти, C#-скрипти, фізика.
2. **VR** — XR Plugin Management + OpenXR, XR Interaction Toolkit, XR Origin, локомоція, взаємодія з об'єктами.
3. **Просторовий UI** — World Space Canvas, взаємодія з UI через XR-промені.
4. **Відстеження рук** — XR Hands, жести, взаємодія руками.
5. **REST API** — UnityWebRequest, JSON, відображення даних у сцені; за потреби — mock-сервер на Node.js у `lab5/server`.
6. **На вибір (вирішу пізніше):** 6.А Photon Fusion (мультиплеєр) або 6.Б Mixed Reality (passthrough). Запитай мене перед стартом.

Конкретні вимоги беруться з методички (`labN/task` або `docs/`). Якщо методички немає — запитай, не вигадуй.

## Після кожної лаби

Заповни `labN/NOTES.md`:

- мета і що зроблено (по пунктах завдання);
- версії Unity і пакетів;
- ключові скрипти з коротким поясненням;
- які скріншоти потрібні для звіту (я зроблю їх або ти через Unity);
- проблеми і як вирішено.

Цей файл я передам у чат Claude для написання звіту.

## Здача звіту (довідково)

Лист на amons.oleksandr@edu.kpi.ua, тема: `[VR_dev] ІМ-31 Голошумов Владислав: Лабораторна N`. Листи не надсилай — це роблю я.
