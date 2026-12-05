using System.Globalization;
using UnityEngine;

namespace Lab6
{
    /// <summary>Усі повідомлення лаби 6 у консолі/лозі починаються з "[Lab6]" — так їх легко знайти й розібрати.</summary>
    public static class Lab6Log
    {
        public static void Info(string message)
        {
            Debug.Log("[Lab6] " + message);
        }

        public static void Warn(string message)
        {
            Debug.LogWarning("[Lab6] " + message);
        }

        /// <summary>Вектор у вигляді (x;y;z) з крапкою як десятковим роздільником — незалежно від мови Windows.</summary>
        public static string V(Vector3 v)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:F2};{1:F2};{2:F2})", v.x, v.y, v.z);
        }
    }
}
