using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Lab1.Tests
{
    /// <summary>
    /// PlayMode-тести лабораторної 1. Об'єкти створюються прямо в коді,
    /// тому тести не залежать від сцени і префабів (крім останнього, необов'язкового).
    /// </summary>
    public class Lab1PlayModeTests
    {
        private const string SceneName = "Lab1_Workshop";
        private const string ScenePath = "Assets/Lab1/Scenes/Lab1_Workshop.unity";

        private readonly List<GameObject> created = new List<GameObject>();
        private GameManager manager;
        private Scene loadedScene;

        [SetUp]
        public void SetUp()
        {
            manager = Track(new GameObject("TestGameManager")).AddComponent<GameManager>();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (GameObject go in created)
            {
                if (go != null)
                {
                    Object.Destroy(go);
                }
            }
            created.Clear();

            if (loadedScene.IsValid() && loadedScene.isLoaded)
            {
                yield return SceneManager.UnloadSceneAsync(loadedScene);
            }
            loadedScene = default;

            // Destroy виконується в кінці кадру — чекаємо один кадр.
            yield return null;
        }

        // ---------- Допоміжні методи ----------

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        /// <summary>Ставить тег або пропускає тест, якщо тег не створено в Tags and Layers.</summary>
        private static void SetTagOrIgnore(GameObject go, string tag)
        {
            try
            {
                go.tag = tag;
            }
            catch (UnityException)
            {
                LogAssert.ignoreFailingMessages = true;
                Assert.Ignore($"Тег '{tag}' не визначено в Tags and Layers. " +
                              "Спочатку запустіть Lab1.EditorTools.Lab1Builder.BuildAll (він додає теги).");
            }
        }

        /// <summary>Капсула-гравець без гравітації (рух лише по X/Z).</summary>
        private PlayerController CreatePlayer(Vector3 position, bool withCollisionHandler)
        {
            GameObject go = Track(GameObject.CreatePrimitive(PrimitiveType.Capsule));
            go.name = "TestPlayer";
            go.tag = Tags.Player; // вбудований тег, існує завжди
            go.transform.position = position;

            // Rigidbody додасться автоматично завдяки [RequireComponent].
            PlayerController controller = go.AddComponent<PlayerController>();
            Rigidbody rb = go.GetComponent<Rigidbody>();
            rb.useGravity = false;
            rb.freezeRotation = true;

            if (withCollisionHandler)
            {
                go.AddComponent<PlayerCollisionHandler>();
            }
            return controller;
        }

        /// <summary>Чекає фізичні кроки, доки умова не виконається (або до тайм-ауту).</summary>
        private static IEnumerator WaitForCondition(Func<bool> condition, float timeoutSeconds = 3f)
        {
            int maxSteps = Mathf.CeilToInt(timeoutSeconds / Time.fixedDeltaTime);
            for (int i = 0; i < maxSteps && !condition(); i++)
            {
                yield return new WaitForFixedUpdate();
            }
        }

        private CollectibleSpawner CreateSpawner(GameObject prefab, int count, int seed)
        {
            CollectibleSpawner spawner = Track(new GameObject("TestSpawner")).AddComponent<CollectibleSpawner>();
            spawner.spawnOnStart = false; // викликаємо Spawn() вручну
            spawner.prefab = prefab;
            spawner.count = count;
            spawner.seed = seed;
            return spawner;
        }

        private static T FindInScene<T>(Scene scene) where T : Component
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                T found = root.GetComponentInChildren<T>(true);
                if (found != null)
                {
                    return found;
                }
            }
            return null;
        }

        // ---------- Тести ----------

        [UnityTest]
        public IEnumerator PlayerController_MoveInputOverride_MovesAlongPositiveX()
        {
            PlayerController player = CreatePlayer(Vector3.zero, false);
            player.MoveInputOverride = Vector2.right;

            for (int i = 0; i < 25; i++)
            {
                yield return new WaitForFixedUpdate();
            }

            Vector3 position = player.transform.position;
            Assert.Greater(position.x, 0.5f, "Гравець мав зміститися вздовж +X.");
            Assert.AreEqual(0f, position.z, 0.01f, "По Z руху бути не повинно.");
        }

        [UnityTest]
        public IEnumerator Collectible_Trigger_AddsScoreAndDestroysObject()
        {
            GameObject item = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            SetTagOrIgnore(item, Tags.Collectible);
            item.transform.position = new Vector3(2f, 0f, 0f);
            item.GetComponent<SphereCollider>().isTrigger = true;
            item.AddComponent<Collectible>();

            PlayerController player = CreatePlayer(Vector3.zero, true);
            player.MoveInputOverride = Vector2.right;

            yield return WaitForCondition(() => manager.Score > 0);
            player.MoveInputOverride = Vector2.zero;

            Assert.AreEqual(1, manager.Score, "Рахунок мав збільшитися на 1.");

            yield return null; // Destroy спрацьовує в кінці кадру
            Assert.IsTrue(item == null, "Зібрана деталь мала бути знищена.");
        }

        [UnityTest]
        public IEnumerator Hazard_Collision_CountsHitAndRespawnsPlayer()
        {
            GameObject hazard = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            SetTagOrIgnore(hazard, Tags.Hazard);
            hazard.transform.position = new Vector3(3f, 0f, 0f);

            PlayerController player = CreatePlayer(Vector3.zero, true);
            Vector3 spawn = player.SpawnPosition;
            player.MoveInputOverride = Vector2.right;

            yield return WaitForCondition(() => manager.HazardHits > 0);
            player.MoveInputOverride = Vector2.zero;

            Assert.AreEqual(1, manager.HazardHits, "Мало зарахуватися одне падіння в небезпечну зону.");
            Assert.Less(Vector3.Distance(player.transform.position, spawn), 0.5f,
                "Гравець мав повернутися на стартову позицію.");
        }

        [UnityTest]
        public IEnumerator Obstacle_Collision_IncrementsHitCount()
        {
            GameObject crate = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            SetTagOrIgnore(crate, Tags.Obstacle);
            crate.transform.position = new Vector3(3f, 0f, 0f);
            ObstacleReaction reaction = crate.AddComponent<ObstacleReaction>();

            PlayerController player = CreatePlayer(Vector3.zero, true);
            player.MoveInputOverride = Vector2.right;

            yield return WaitForCondition(() => reaction.HitCount > 0);
            player.MoveInputOverride = Vector2.zero;

            Assert.AreEqual(1, reaction.HitCount, "Удар об ящик мав зарахуватися один раз.");
        }

        [UnityTest]
        public IEnumerator Collectible_CollectTwice_AddsScoreOnlyOnce()
        {
            GameObject item = Track(new GameObject("TestDetail"));
            Collectible collectible = item.AddComponent<Collectible>();

            collectible.Collect();
            collectible.Collect();

            Assert.AreEqual(1, manager.Score, "Повторний виклик Collect() не повинен додавати очки.");

            yield return null;
            Assert.IsTrue(item == null, "Деталь мала бути знищена.");
        }

        [Test]
        public void CollectibleSpawner_Spawn_CreatesCountInstancesDeterministically()
        {
            GameObject template = Track(GameObject.CreatePrimitive(PrimitiveType.Sphere));
            template.name = "TestTemplate";
            template.transform.position = new Vector3(0f, -100f, 0f);

            CollectibleSpawner first = CreateSpawner(template, 5, 7);
            first.Spawn();

            Assert.AreEqual(5, first.Spawned.Count);
            foreach (GameObject spawned in first.Spawned)
            {
                Assert.IsNotNull(spawned);
                Assert.AreEqual(first.transform, spawned.transform.parent, "Копії мають бути дочірніми.");
                Vector3 local = spawned.transform.position - first.transform.position;
                Assert.LessOrEqual(Mathf.Abs(local.x), first.areaSize.x / 2f);
                Assert.LessOrEqual(Mathf.Abs(local.z), first.areaSize.y / 2f);
                Assert.AreEqual(first.height, local.y, 0.001f);
            }

            // Другий спавнер з тим самим seed має дати ті самі точки.
            CollectibleSpawner second = CreateSpawner(template, 5, 7);
            second.Spawn();

            Assert.AreEqual(first.Spawned.Count, second.Spawned.Count);
            for (int i = 0; i < first.Spawned.Count; i++)
            {
                float distance = Vector3.Distance(first.Spawned[i].transform.position,
                    second.Spawned[i].transform.position);
                Assert.Less(distance, 0.0001f, $"Позиція #{i} має збігатися при однаковому seed.");
            }
        }

        [UnityTest]
        public IEnumerator Scene_Workshop_HasPlayerManagerAndSpawnedDetails()
        {
            if (SceneUtility.GetBuildIndexByScenePath(ScenePath) < 0)
            {
                Assert.Ignore($"Сцени {ScenePath} немає в Build Settings. Спочатку запустіть Lab1Builder.BuildAll.");
            }

            SceneManager.LoadScene(SceneName, LoadSceneMode.Additive);
            yield return null; // сцена завантажується в наступному кадрі
            yield return null; // тут уже виконано Start (і спавн деталей)

            loadedScene = SceneManager.GetSceneByPath(ScenePath);
            Assert.IsTrue(loadedScene.isLoaded, "Сцена не завантажилась.");

            PlayerController player = FindInScene<PlayerController>(loadedScene);
            Assert.IsNotNull(player, "На сцені немає PlayerController.");
            Assert.IsTrue(player.CompareTag(Tags.Player), "Гравець має тег Player.");

            Assert.IsNotNull(FindInScene<GameManager>(loadedScene), "На сцені немає GameManager.");

            CollectibleSpawner spawner = FindInScene<CollectibleSpawner>(loadedScene);
            Assert.IsNotNull(spawner, "На сцені немає CollectibleSpawner.");
            Assert.AreEqual(8, spawner.Spawned.Count, "Спавнер мав створити 8 деталей.");
        }
    }
}
