# VR_dev — лабораторні з «Розроблення VR/AR застосунків» (КПІ)

Ти — Claude Code на Windows-ноутбуці студента (Голошумов Владислав, група ІМ-31). Твоє завдання — підготувати середовище і виконувати лабораторні роботи в Unity. Звіти пишуться окремо, в чаті Claude, після того як лабу зроблено. Твоя частина — проєкт, код і нотатки для звіту.

## Правила

- Працюй тільки в теці `%USERPROFILE%\VR_dev`. Це окремий git-репозиторій, не змішуй його з іншим кодом.
- Нічого не встановлюй і не створюй поза цією машиною (MacBook для цього курсу не використовується).
- Перед встановленням програм, видаленням файлів або `git push` — запитай мене.
- Коміть після кожного завершеного кроку з коротким повідомленням українською.
- Якщо методичка лаби лежить у `labN\task\` — спочатку прочитай її і склади план, покажи мені, і лише тоді починай.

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

Що я роблю вручну (нагадай мені, якщо не зроблено):

1. Unity Hub → вхід → Installs → **Unity 6 LTS** (або версія з методички) з модулями: Android Build Support (+ OpenJDK, Android SDK & NDK), Windows Build Support.
2. Visual Studio Installer → workload **Game development with Unity**.
3. Якщо є шолом Quest: застосунок Meta Quest Link + Developer Mode у Meta Horizon на телефоні.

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

Unity-проєкт створюється один раз (у лабі 1) з командного рядка (шлях до Unity.exe знайди в `C:\Program Files\Unity\Hub\Editor\<версія>\Editor\`). Методичка вимагає URP — якщо `-createProject` дає Built-in, перевести проєкт на URP (пакет com.unity.render-pipelines.universal + Pipeline Asset) або попросити мене створити проєкт з шаблону «Universal 3D» у Unity Hub:

```powershell
& "<Unity.exe>" -batchmode -quit -createProject "$env:USERPROFILE\VR_dev\Project"
```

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
