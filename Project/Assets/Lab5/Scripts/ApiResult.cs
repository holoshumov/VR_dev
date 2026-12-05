using System;
using UnityEngine;

namespace Lab5
{
    /// <summary>Тип помилки запиту — від нього залежить текст і колір індикатора в UI.</summary>
    public enum ApiErrorKind
    {
        None,             // успіх
        ConnectionError,  // сервер недоступний: connection refused, немає мережі, DNS
        Timeout,          // сервер не відповів за UnityWebRequest.timeout секунд
        HttpError,        // сервер відповів кодом 4xx/5xx
        ParseError        // відповідь 2xx, але JSON не розібрався
    }

    /// <summary>
    /// Результат HTTP-запиту з типізованими даними або описом помилки.
    /// Замість винятків — звичайний об'єкт: його зручно передати в callback корутини і перевірити в тестах.
    /// </summary>
    public class ApiResult<T>
    {
        public bool Success => ErrorKind == ApiErrorKind.None;
        public T Data { get; private set; }
        public ApiErrorKind ErrorKind { get; private set; }
        /// <summary>HTTP-код відповіді (0 — відповіді не було взагалі).</summary>
        public long StatusCode { get; private set; }
        /// <summary>Повідомлення про помилку (від UnityWebRequest або поле "error" з JSON сервера).</summary>
        public string ErrorMessage { get; private set; } = "";
        /// <summary>Сирий текст відповіді (для журналу і налагодження).</summary>
        public string RawText { get; private set; } = "";
        public string Method { get; private set; } = "GET";
        public string Url { get; private set; } = "";
        /// <summary>Тривалість запиту, мс.</summary>
        public long ElapsedMs { get; private set; }

        public static ApiResult<T> Ok(T data, long statusCode, string raw = "", long elapsedMs = 0) =>
            new ApiResult<T> { Data = data, StatusCode = statusCode, RawText = raw ?? "", ElapsedMs = elapsedMs };

        public static ApiResult<T> Fail(ApiErrorKind kind, string message, long statusCode = 0, string raw = "", long elapsedMs = 0) =>
            new ApiResult<T> { ErrorKind = kind, ErrorMessage = message ?? "", StatusCode = statusCode, RawText = raw ?? "", ElapsedMs = elapsedMs };

        public ApiResult<T> WithRequest(string method, string url)
        {
            Method = method;
            Url = url;
            return this;
        }

        /// <summary>Короткий опис для UI українською: «200 OK, 35 мс» або «Сервер недоступний (...)».</summary>
        public string Describe()
        {
            if (Success)
                return StatusCode + " OK, " + ElapsedMs + " мс";
            return DescribeError(ErrorKind, StatusCode, ErrorMessage);
        }

        public static string DescribeError(ApiErrorKind kind, long statusCode, string message)
        {
            switch (kind)
            {
                case ApiErrorKind.ConnectionError: return "Сервер недоступний (" + message + ")";
                case ApiErrorKind.Timeout: return "Тайм-аут: сервер не відповів";
                case ApiErrorKind.HttpError: return "HTTP " + statusCode + ": " + message;
                case ApiErrorKind.ParseError: return "Некоректний JSON: " + message;
                default: return message;
            }
        }

        public override string ToString() => Method + " " + Url + " → " + Describe();
    }

    /// <summary>Розбір JSON у моделі (JsonUtility) з перетворенням винятків у ApiResult.</summary>
    public static class JsonParser
    {
        /// <summary>Розібрати JSON-об'єкт у T. Порожній текст або масив на верхньому рівні → ParseError.</summary>
        public static bool TryParse<T>(string json, out T value, out string error)
        {
            value = default;
            error = "";
            if (string.IsNullOrWhiteSpace(json))
            {
                error = "порожня відповідь";
                return false;
            }
            if (json.TrimStart().StartsWith("["))
            {
                error = "масив на верхньому рівні не підтримується JsonUtility";
                return false;
            }
            try
            {
                value = JsonUtility.FromJson<T>(json);
                if (value == null)
                {
                    error = "JsonUtility повернув null";
                    return false;
                }
                return true;
            }
            catch (ArgumentException e)
            {
                error = e.Message;
                return false;
            }
        }

        /// <summary>Повідомлення з тіла помилки {"error": "..."}; якщо його немає — запасний текст.</summary>
        public static string ErrorFromBody(string body, string fallback)
        {
            if (TryParse(body, out ErrorResponse response, out _) && !string.IsNullOrEmpty(response.error))
                return response.error;
            return fallback;
        }

        /// <summary>Загорнути JSON-масив в об'єкт {"items": [...]} — стандартний обхід обмеження JsonUtility.</summary>
        public static string WrapArray(string jsonArray) => "{\"items\":" + jsonArray + "}";
    }
}
