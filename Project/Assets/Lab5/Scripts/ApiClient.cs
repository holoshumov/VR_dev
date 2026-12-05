using System;
using System.Collections;
using System.Diagnostics;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;
using Debug = UnityEngine.Debug;

namespace Lab5
{
    /// <summary>
    /// Мережевий модуль лаби 5: HTTP GET/POST з JSON на основі UnityWebRequest.
    ///
    /// Методи — корутини (IEnumerator): MonoBehaviour запускає їх через StartCoroutine, а результат приходить
    /// у callback як <see cref="ApiResult{T}"/> (дані АБО тип помилки). Під час очікування відповіді
    /// кадри продовжують малюватись — у VR це критично (зависання = нудота).
    ///
    /// Приклад:
    ///   StartCoroutine(client.Get&lt;TelemetryData&gt;("api/machines/lathe-01/telemetry", r => { if (r.Success) Show(r.Data); }));
    /// </summary>
    public class ApiClient
    {
        /// <summary>Писати кожен запит у консоль Unity (видно в Console і в лозі batchmode).</summary>
        public static bool LogRequests = true;

        public string BaseUrl { get; }
        public int TimeoutSeconds { get; }
        /// <summary>Додатковий query до кожного запиту (напр. "delay=2000" або "fail=1") — для демонстрації станів.</summary>
        public string DebugQuery { get; }

        public ApiClient(string baseUrl, int timeoutSeconds = 5, string debugQuery = "")
        {
            BaseUrl = string.IsNullOrWhiteSpace(baseUrl) ? "http://localhost:3000" : baseUrl.Trim().TrimEnd('/');
            TimeoutSeconds = Mathf.Max(1, timeoutSeconds);
            DebugQuery = debugQuery == null ? "" : debugQuery.Trim().TrimStart('?', '&');
        }

        /// <summary>Повна адреса: базова + шлях (+ DebugQuery). Абсолютна адреса (http...) використовується як є.</summary>
        public string BuildUrl(string path)
        {
            string url = path.StartsWith("http://") || path.StartsWith("https://")
                ? path
                : BaseUrl + "/" + path.TrimStart('/');
            if (DebugQuery.Length > 0)
                url += (url.Contains("?") ? "&" : "?") + DebugQuery;
            return url;
        }

        /// <summary>
        /// GET-запит і розбір JSON-відповіді в T.
        /// preprocess — необов'язкове перетворення тексту перед розбором (напр. JsonParser.WrapArray для масиву).
        /// </summary>
        public IEnumerator Get<T>(string path, Action<ApiResult<T>> onDone, Func<string, string> preprocess = null)
        {
            string url = BuildUrl(path);
            using (UnityWebRequest request = UnityWebRequest.Get(url))
            {
                request.SetRequestHeader("Accept", "application/json");
                yield return Send(request, preprocess, onDone);
            }
        }

        /// <summary>POST: тіло серіалізується в JSON (JsonUtility.ToJson), відповідь розбирається в TResponse.</summary>
        public IEnumerator Post<TBody, TResponse>(string path, TBody body, Action<ApiResult<TResponse>> onDone)
        {
            string url = BuildUrl(path);
            string json = JsonUtility.ToJson(body);
            using (var request = new UnityWebRequest(url, UnityWebRequest.kHttpVerbPOST))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)); // тіло — байти UTF-8
                request.downloadHandler = new DownloadHandlerBuffer();                     // відповідь — у пам'ять
                request.SetRequestHeader("Content-Type", "application/json");
                request.SetRequestHeader("Accept", "application/json");
                yield return Send(request, null, onDone);
            }
        }

        private IEnumerator Send<T>(UnityWebRequest request, Func<string, string> preprocess, Action<ApiResult<T>> onDone)
        {
            request.timeout = TimeoutSeconds;
            var watch = Stopwatch.StartNew();

            // Корутина «засинає» тут, доки не прийде відповідь або не спрацює тайм-аут.
            yield return request.SendWebRequest();

            watch.Stop();
            ApiResult<T> result = ToResult<T>(request, watch.ElapsedMilliseconds, preprocess);
            if (LogRequests)
            {
                if (result.Success)
                    Debug.Log("[Lab5][HTTP] " + result);
                else
                    Debug.LogWarning("[Lab5][HTTP] " + result);
            }
            onDone?.Invoke(result);
        }

        /// <summary>Перетворити завершений UnityWebRequest на ApiResult (публічний — для тестів).</summary>
        public static ApiResult<T> ToResult<T>(UnityWebRequest request, long elapsedMs, Func<string, string> preprocess = null)
        {
            string text = request.downloadHandler != null ? request.downloadHandler.text : "";
            long code = request.responseCode;
            ApiResult<T> result;

            switch (request.result)
            {
                case UnityWebRequest.Result.Success:
                    string json = preprocess != null ? preprocess(text) : text;
                    result = JsonParser.TryParse(json, out T data, out string parseError)
                        ? ApiResult<T>.Ok(data, code, text, elapsedMs)
                        : ApiResult<T>.Fail(ApiErrorKind.ParseError, parseError, code, text, elapsedMs);
                    break;

                case UnityWebRequest.Result.ProtocolError: // сервер відповів 4xx/5xx
                    result = ApiResult<T>.Fail(ApiErrorKind.HttpError, JsonParser.ErrorFromBody(text, request.error), code, text, elapsedMs);
                    break;

                case UnityWebRequest.Result.ConnectionError: // відповіді немає: відмова з'єднання, тайм-аут, DNS
                    bool timeout = request.error != null && request.error.IndexOf("timeout", StringComparison.OrdinalIgnoreCase) >= 0;
                    result = ApiResult<T>.Fail(timeout ? ApiErrorKind.Timeout : ApiErrorKind.ConnectionError, request.error, code, text, elapsedMs);
                    break;

                default: // DataProcessingError або InProgress
                    result = ApiResult<T>.Fail(ApiErrorKind.ParseError, request.error, code, text, elapsedMs);
                    break;
            }
            return result.WithRequest(request.method, request.url);
        }
    }
}
