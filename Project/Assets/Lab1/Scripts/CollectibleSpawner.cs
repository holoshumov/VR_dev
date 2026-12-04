using System.Collections.Generic;
using UnityEngine;

namespace Lab1
{
    /// <summary>
    /// Створює копії префаба деталі у випадкових точках прямокутної області.
    /// Використовується System.Random із фіксованим seed, тому розстановка щоразу однакова.
    /// </summary>
    public class CollectibleSpawner : MonoBehaviour
    {
        /// <summary>Префаб, який копіюється.</summary>
        public GameObject prefab;

        /// <summary>Скільки копій створити.</summary>
        public int count = 8;

        /// <summary>Розмір області (X, Z) з центром у позиції спавнера.</summary>
        public Vector2 areaSize = new Vector2(14f, 14f);

        /// <summary>Висота над спавнером, на якій з'являються деталі.</summary>
        public float height = 0.75f;

        /// <summary>Зерно генератора випадкових чисел.</summary>
        public int seed = 42;

        /// <summary>Чи створювати деталі автоматично в Start.</summary>
        public bool spawnOnStart = true;

        /// <summary>Список створених об'єктів.</summary>
        public List<GameObject> Spawned { get; } = new List<GameObject>();

        private void Start()
        {
            if (spawnOnStart)
            {
                Spawn();
            }
        }

        /// <summary>Видаляє попередні копії і створює count нових.</summary>
        public void Spawn()
        {
            if (prefab == null)
            {
                Debug.LogWarning("[Lab1] CollectibleSpawner: не задано prefab.");
                return;
            }

            foreach (GameObject old in Spawned)
            {
                if (old != null)
                {
                    Destroy(old);
                }
            }
            Spawned.Clear();

            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                // NextDouble() дає число 0..1, зсуваємо до -0.5..0.5 і масштабуємо на розмір області.
                float x = (float)(random.NextDouble() - 0.5) * areaSize.x;
                float z = (float)(random.NextDouble() - 0.5) * areaSize.y;
                Vector3 position = transform.position + new Vector3(x, height, z);

                // Останній параметр — батьківський об'єкт: копії стають дочірніми.
                GameObject copy = Instantiate(prefab, position, Quaternion.identity, transform);
                copy.name = prefab.name + "_" + i;
                Spawned.Add(copy);
            }
        }
    }
}
