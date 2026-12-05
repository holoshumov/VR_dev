using System.Globalization;

namespace Lab6
{
    /// <summary>Режим, у якому стартує копія гри.</summary>
    public enum NetworkMode
    {
        None,   // нічого не запускати автоматично — користувач натисне кнопку в лобі
        Host,   // сервер + гравець в одній програмі
        Client, // гравець, що під'єднується до хоста
        Server  // сервер без гравця (dedicated)
    }

    /// <summary>
    /// Аргументи командного рядка для збірки (.exe):
    ///   -host                      — стартувати як хост
    ///   -client [ip]               — під'єднатися до хоста (за замовчуванням 127.0.0.1)
    ///   -server                    — сервер без гравця
    ///   -port N                    — порт UDP (за замовчуванням 7777)
    ///   -room Назва                — назва кімнати (сесії)
    ///   -name Ім'я                 — ім'я гравця над аватаром
    ///   -autotest                  — автоматичний сценарій перевірки синхронізації
    ///   -duration N                — скільки секунд триває автотест
    /// Клас без UnityEngine — його легко перевірити юніт-тестами.
    /// </summary>
    public class Lab6LaunchArgs
    {
        public const string DefaultAddress = "127.0.0.1";
        public const ushort DefaultPort = 7777;
        public const string DefaultRoom = "Цех-1";
        public const float DefaultAutoTestSeconds = 30f;

        public NetworkMode Mode = NetworkMode.None;
        public string Address = DefaultAddress;
        public ushort Port = DefaultPort;
        public string Room = DefaultRoom;
        public string PlayerName = "";
        public bool AutoTest;
        public float AutoTestSeconds = DefaultAutoTestSeconds;

        public static Lab6LaunchArgs Parse(string[] args)
        {
            var result = new Lab6LaunchArgs();
            if (args == null)
                return result;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i].ToLowerInvariant();
                string next = i + 1 < args.Length ? args[i + 1] : null;
                bool nextIsValue = next != null && !next.StartsWith("-");

                switch (arg)
                {
                    case "-host":
                        result.Mode = NetworkMode.Host;
                        break;
                    case "-server":
                        result.Mode = NetworkMode.Server;
                        break;
                    case "-client":
                        result.Mode = NetworkMode.Client;
                        if (nextIsValue)
                        {
                            result.Address = next;
                            i++;
                        }
                        break;
                    case "-port":
                        if (nextIsValue && ushort.TryParse(next, out ushort port) && port > 0)
                            result.Port = port;
                        if (nextIsValue) i++;
                        break;
                    case "-room":
                        if (nextIsValue) { result.Room = next; i++; }
                        break;
                    case "-name":
                        if (nextIsValue) { result.PlayerName = next; i++; }
                        break;
                    case "-autotest":
                        result.AutoTest = true;
                        break;
                    case "-duration":
                        if (nextIsValue && float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) && seconds > 0f)
                            result.AutoTestSeconds = seconds;
                        if (nextIsValue) i++;
                        break;
                }
            }
            return result;
        }
    }
}
