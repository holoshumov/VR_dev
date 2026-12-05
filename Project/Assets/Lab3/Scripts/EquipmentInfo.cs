using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Lab3
{
    /// <summary>
    /// Дані для інформаційної картки обладнання (верстат, верстак, деталь).
    /// ScriptableObject — це ассет-файл з даними (.asset), а не об'єкт сцени:
    /// одну картку можна підключити до кількох об'єктів і правити текст у Inspector без зміни коду.
    /// Створити вручну: Project → Create → Lab3 → Equipment Info.
    /// </summary>
    [CreateAssetMenu(fileName = "EquipmentInfo", menuName = "Lab3/Equipment Info")]
    public class EquipmentInfo : ScriptableObject
    {
        /// <summary>Одна характеристика: «Потужність» — «1,5 кВт».</summary>
        [Serializable]
        public class Spec
        {
            public string name;
            public string value;

            public Spec() { }

            public Spec(string name, string value)
            {
                this.name = name;
                this.value = value;
            }
        }

        [Tooltip("Назва, яку видно в заголовку картки")]
        public string equipmentName = "Обладнання";

        [Tooltip("Короткий опис: що це і для чого")]
        [TextArea(2, 5)]
        public string description = "";

        [Tooltip("Технічні характеристики (назва — значення)")]
        public List<Spec> specs = new List<Spec>();

        [Tooltip("Колір смужки зліва на картці (тип обладнання)")]
        public Color accentColor = new Color(0.20f, 0.60f, 1.00f);

        /// <summary>Характеристики одним текстом: кожна з нового рядка «• Назва: значення».</summary>
        public string FormatSpecs()
        {
            var sb = new StringBuilder();
            foreach (Spec spec in specs)
            {
                if (spec == null || string.IsNullOrEmpty(spec.name))
                    continue;
                if (sb.Length > 0)
                    sb.Append('\n');
                sb.Append("• ").Append(spec.name).Append(": ").Append(spec.value);
            }
            return sb.ToString();
        }
    }
}
