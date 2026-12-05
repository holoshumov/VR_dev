using System;

namespace Lab5
{
    public enum NetworkState
    {
        Idle,     // запитів ще не було
        Loading,  // запит у дорозі
        Success,  // останній запит успішний
        Error     // останній запит з помилкою (можна повторити)
    }

    /// <summary>
    /// Скінченний автомат мережевого статусу (чистий C#, без Unity — тестується звичайними [Test]).
    ///
    ///   Idle / Success / Error --Begin--> Loading --Succeed--> Success
    ///                                             --Fail-----> Error --Begin (повтор)--> Loading ...
    ///
    /// Begin під час Loading відхиляється (повертає false) — так кнопка «Оновити» не запускає другий запит паралельно.
    /// Succeed/Fail поза Loading теж ігноруються (запізніла відповідь не зіпсує стан).
    /// </summary>
    public class NetworkStatus
    {
        public NetworkState State { get; private set; } = NetworkState.Idle;
        public ApiErrorKind ErrorKind { get; private set; } = ApiErrorKind.None;
        /// <summary>Що зараз робимо / чим закінчилось: текст для UI.</summary>
        public string Message { get; private set; } = "Очікування";
        /// <summary>Назва операції, напр. "GET /api/machines".</summary>
        public string Operation { get; private set; } = "";
        /// <summary>Номер спроби поточної операції (1 — перша, 2+ — повтор після помилки).</summary>
        public int Attempt { get; private set; }
        public int SuccessCount { get; private set; }
        public int ErrorCount { get; private set; }

        public bool IsLoading => State == NetworkState.Loading;
        public bool CanRetry => State == NetworkState.Error;

        /// <summary>Будь-яка зміна стану (на неї підписаний NetworkStatusView).</summary>
        public event Action<NetworkStatus> Changed;

        /// <summary>Почати запит. false — уже є запит у дорозі.</summary>
        public bool Begin(string operation)
        {
            if (State == NetworkState.Loading)
                return false;

            // Повтор тієї самої операції після помилки — рахуємо спроби.
            Attempt = State == NetworkState.Error && operation == Operation ? Attempt + 1 : 1;
            Operation = operation ?? "";
            State = NetworkState.Loading;
            ErrorKind = ApiErrorKind.None;
            Message = "Завантаження… " + Operation + (Attempt > 1 ? " (спроба " + Attempt + ")" : "");
            Changed?.Invoke(this);
            return true;
        }

        public bool Succeed(string message)
        {
            if (State != NetworkState.Loading)
                return false;
            State = NetworkState.Success;
            ErrorKind = ApiErrorKind.None;
            Message = message ?? "";
            SuccessCount++;
            Changed?.Invoke(this);
            return true;
        }

        public bool Fail(ApiErrorKind kind, string message)
        {
            if (State != NetworkState.Loading)
                return false;
            State = NetworkState.Error;
            ErrorKind = kind == ApiErrorKind.None ? ApiErrorKind.ConnectionError : kind;
            Message = message ?? "";
            ErrorCount++;
            Changed?.Invoke(this);
            return true;
        }

        /// <summary>Завершити запит за результатом ApiClient.</summary>
        public bool Complete<T>(ApiResult<T> result, string successMessage = null)
        {
            if (result.Success)
                return Succeed(successMessage ?? result.Describe());
            return Fail(result.ErrorKind, result.Describe());
        }

        public void Reset()
        {
            State = NetworkState.Idle;
            ErrorKind = ApiErrorKind.None;
            Message = "Очікування";
            Operation = "";
            Attempt = 0;
            Changed?.Invoke(this);
        }

        /// <summary>Заголовок стану для індикатора.</summary>
        public static string Title(NetworkState state, ApiErrorKind kind = ApiErrorKind.None)
        {
            switch (state)
            {
                case NetworkState.Loading: return "ЗАВАНТАЖЕННЯ";
                case NetworkState.Success: return "УСПІХ";
                case NetworkState.Error:
                    switch (kind)
                    {
                        case ApiErrorKind.Timeout: return "ТАЙМ-АУТ";
                        case ApiErrorKind.HttpError: return "ПОМИЛКА HTTP";
                        case ApiErrorKind.ParseError: return "ПОМИЛКА ДАНИХ";
                        default: return "НЕМАЄ З'ЄДНАННЯ";
                    }
                default: return "ОЧІКУВАННЯ";
            }
        }
    }
}
