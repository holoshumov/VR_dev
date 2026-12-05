#if UNITY_EDITOR || UNITY_STANDALONE
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;

namespace Lab5
{
    /// <summary>
    /// Запуск mock-сервера (lab5/server/server.js) як дочірнього процесу Node.js.
    /// Потрібен автотестам і скрипту скріншотів, щоб не запускати сервер руками. У грі не використовується —
    /// там сервер запускає людина: cd lab5/server; npm start.
    /// </summary>
    public sealed class LocalMockServer : IDisposable
    {
        public int Port { get; }
        public string BaseUrl => "http://127.0.0.1:" + Port;
        public string ReportsFile { get; }

        private readonly Process process;
        private readonly StringBuilder output = new StringBuilder();

        /// <summary>Тека сервера в репозиторії: VR_dev/lab5/server.</summary>
        public static string DefaultServerDir => Path.GetFullPath(Path.Combine(Application.dataPath, "../../lab5/server"));

        /// <summary>Чи виконано npm install (є server.js і node_modules/express).</summary>
        public static bool IsInstalled(string serverDir = null)
        {
            string dir = serverDir ?? DefaultServerDir;
            return File.Exists(Path.Combine(dir, "server.js")) && Directory.Exists(Path.Combine(dir, "node_modules", "express"));
        }

        /// <summary>Шлях до node.exe з PATH або стандартної теки встановлення; null — Node.js не знайдено.</summary>
        public static string FindNode()
        {
            string exe = Application.platform == RuntimePlatform.WindowsEditor || Application.platform == RuntimePlatform.WindowsPlayer
                ? "node.exe" : "node";
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string dir in path.Split(Path.PathSeparator))
            {
                try
                {
                    string candidate = Path.Combine(dir.Trim('"'), exe);
                    if (File.Exists(candidate))
                        return candidate;
                }
                catch (ArgumentException)
                {
                    // некоректний запис у PATH — пропускаємо
                }
            }
            string programFiles = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs", exe);
            return File.Exists(programFiles) ? programFiles : null;
        }

        /// <summary>Чи слухає хтось TCP-порт на 127.0.0.1.</summary>
        public static bool IsPortOpen(int port, int timeoutMs = 200)
        {
            try
            {
                using (var tcp = new TcpClient())
                {
                    IAsyncResult ar = tcp.BeginConnect("127.0.0.1", port, null, null);
                    bool ok = ar.AsyncWaitHandle.WaitOne(timeoutMs) && tcp.Connected;
                    if (ok)
                        tcp.EndConnect(ar);
                    return ok;
                }
            }
            catch (SocketException)
            {
                return false;
            }
        }

        private LocalMockServer(Process process, int port, string reportsFile)
        {
            this.process = process;
            Port = port;
            ReportsFile = reportsFile;
        }

        /// <summary>
        /// Запустити node server.js з PORT=port і REPORTS_FILE=reportsFile (null — типовий data/reports.json).
        /// Кидає InvalidOperationException, якщо Node.js або npm install відсутні.
        /// </summary>
        public static LocalMockServer Start(int port, string reportsFile = null, string serverDir = null)
        {
            string dir = serverDir ?? DefaultServerDir;
            string node = FindNode();
            if (node == null)
                throw new InvalidOperationException("Node.js не знайдено в PATH");
            if (!IsInstalled(dir))
                throw new InvalidOperationException("Сервер не встановлено: виконайте npm install у " + dir);

            var info = new ProcessStartInfo(node, "server.js")
            {
                WorkingDirectory = dir,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            info.EnvironmentVariables["PORT"] = port.ToString();
            if (!string.IsNullOrEmpty(reportsFile))
                info.EnvironmentVariables["REPORTS_FILE"] = reportsFile;

            var proc = new Process { StartInfo = info, EnableRaisingEvents = true };
            var server = new LocalMockServer(proc, port, reportsFile);
            proc.OutputDataReceived += (_, e) => server.Append(e.Data);
            proc.ErrorDataReceived += (_, e) => server.Append(e.Data);
            proc.Start();
            proc.BeginOutputReadLine();
            proc.BeginErrorReadLine();
            return server;
        }

        private void Append(string line)
        {
            if (line == null)
                return;
            lock (output)
                output.AppendLine(line);
        }

        /// <summary>Консольний вивід сервера (журнал запитів).</summary>
        public string Output
        {
            get
            {
                lock (output)
                    return output.ToString();
            }
        }

        public bool HasExited => process.HasExited;

        /// <summary>Чекати (блокуюче), поки сервер почне слухати порт.</summary>
        public bool WaitUntilListening(int timeoutMs = 10000)
        {
            var watch = Stopwatch.StartNew();
            while (watch.ElapsedMilliseconds < timeoutMs)
            {
                if (process.HasExited)
                    return false;
                if (IsPortOpen(Port))
                    return true;
                Thread.Sleep(100);
            }
            return false;
        }

        public void Dispose()
        {
            try
            {
                if (!process.HasExited)
                {
                    process.Kill();
                    process.WaitForExit(3000);
                }
            }
            catch (InvalidOperationException)
            {
                // процес уже завершився
            }
            process.Dispose();
        }
    }
}
#endif
