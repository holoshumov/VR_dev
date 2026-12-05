using System.Text;
using UnityEngine;

namespace Lab6
{
    /// <summary>
    /// «Правила гри» мультиплеєра, винесені в чисті статичні методи (без мережі),
    /// щоб їх можна було перевірити юніт-тестами: колір аватара, точка появи,
    /// хто може взяти деталь, які дані клієнт надсилає при під'єднанні.
    /// </summary>
    public static class Lab6Rules
    {
        /// <summary>Значення «деталь ніхто не тримає».</summary>
        public const ulong NoHolder = ulong.MaxValue;

        /// <summary>Максимум гравців у кімнаті (разом із хостом).</summary>
        public const int MaxPlayers = 4;

        /// <summary>Палітра аватарів: кожен клієнт отримує свій колір за номером (clientId).</summary>
        public static readonly Color[] AvatarPalette =
        {
            new Color(0.20f, 0.55f, 1.00f), // синій — хост (clientId 0)
            new Color(1.00f, 0.45f, 0.10f), // помаранчевий
            new Color(0.25f, 0.80f, 0.30f), // зелений
            new Color(0.85f, 0.25f, 0.75f), // фіолетовий
            new Color(0.95f, 0.85f, 0.15f), // жовтий
            new Color(0.10f, 0.80f, 0.80f), // бірюзовий
        };

        /// <summary>Колір аватара за clientId (по колу палітри).</summary>
        public static Color AvatarColor(ulong clientId)
        {
            return AvatarPalette[(int)(clientId % (ulong)AvatarPalette.Length)];
        }

        /// <summary>Ім'я за замовчуванням, якщо гравець його не ввів.</summary>
        public static string DefaultPlayerName(ulong clientId)
        {
            return clientId == 0 ? "Хост" : "Гравець " + clientId;
        }

        /// <summary>Точка появи XR Origin для клієнта: гравці стають у ряд біля входу, а не один в одному.</summary>
        public static Vector3 SpawnPosition(ulong clientId)
        {
            float[] offsets = { 0f, 1.5f, -1.5f, 3f };
            return new Vector3(offsets[clientId % (ulong)offsets.Length], 0f, -4f);
        }

        /// <summary>
        /// Чи може гравець requester взяти деталь, яку зараз тримає holder.
        /// Вільну деталь (NoHolder) може взяти будь-хто; деталь у чужій руці — ні (без «крадіжок»);
        /// повторний запит того самого гравця — так.
        /// </summary>
        public static bool CanTakeOwnership(ulong holder, ulong requester)
        {
            return holder == NoHolder || holder == requester;
        }

        /// <summary>Чи може гравець відпустити деталь (тільки той, хто її тримає).</summary>
        public static bool CanRelease(ulong holder, ulong requester)
        {
            return holder == requester;
        }

        // ---------- Дані під'єднання (ConnectionData) ----------
        // Клієнт надсилає серверу рядок "кімната|ім'я" у UTF-8. Сервер перевіряє кімнату і запам'ятовує ім'я.

        public static byte[] EncodePayload(string room, string playerName)
        {
            return Encoding.UTF8.GetBytes((room ?? "") + "|" + (playerName ?? ""));
        }

        public static void DecodePayload(byte[] payload, out string room, out string playerName)
        {
            room = "";
            playerName = "";
            if (payload == null || payload.Length == 0)
                return;

            string text = Encoding.UTF8.GetString(payload);
            int split = text.IndexOf('|');
            if (split < 0)
            {
                room = text;
                return;
            }
            room = text.Substring(0, split);
            playerName = text.Substring(split + 1);
        }

        /// <summary>
        /// Рішення сервера про під'єднання: назва кімнати має збігатися (без урахування регістру й пробілів),
        /// і в кімнаті має бути вільне місце. reason — пояснення відмови (порожнє, якщо дозволено).
        /// </summary>
        public static bool ApproveConnection(string hostRoom, string requestedRoom, int connectedPlayers, out string reason)
        {
            if (!string.Equals((hostRoom ?? "").Trim(), (requestedRoom ?? "").Trim(), System.StringComparison.OrdinalIgnoreCase))
            {
                reason = "Невірна кімната: '" + requestedRoom + "', на сервері — '" + hostRoom + "'";
                return false;
            }
            if (connectedPlayers >= MaxPlayers)
            {
                reason = "Кімната заповнена (" + MaxPlayers + " гравці)";
                return false;
            }
            reason = "";
            return true;
        }

        /// <summary>Коротке ім'я, що вміщується у FixedString32Bytes (32 байти UTF-8 разом із довжиною).</summary>
        public static string ClampName(string name, int maxBytes = 29)
        {
            if (string.IsNullOrEmpty(name))
                return "";
            string result = name.Trim();
            while (Encoding.UTF8.GetByteCount(result) > maxBytes)
                result = result.Substring(0, result.Length - 1);
            return result;
        }
    }
}
