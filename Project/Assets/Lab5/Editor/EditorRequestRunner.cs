using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using UnityEngine;

namespace Lab5.EditorTools
{
    /// <summary>
    /// Виконати корутину (наприклад, TelemetryDashboard.RefreshRoutine) синхронно в редакторі без Play Mode —
    /// для скриптів скріншотів у batchmode. Вкладені IEnumerator виконуються по черзі, на AsyncOperation
    /// (UnityWebRequest.SendWebRequest) чекаємо, поки isDone. У грі так робити не можна — це блокує кадр.
    /// </summary>
    public static class EditorRequestRunner
    {
        public static void Run(IEnumerator routine, int timeoutMs = 30000)
        {
            var stack = new Stack<IEnumerator>();
            stack.Push(routine);
            var watch = Stopwatch.StartNew();

            while (stack.Count > 0)
            {
                CheckTimeout(watch, timeoutMs);
                IEnumerator top = stack.Peek();
                if (!top.MoveNext())
                {
                    stack.Pop();
                    continue;
                }

                switch (top.Current)
                {
                    case IEnumerator nested:
                        stack.Push(nested);
                        break;
                    case AsyncOperation operation:
                        while (!operation.isDone)
                        {
                            CheckTimeout(watch, timeoutMs);
                            Thread.Sleep(5);
                        }
                        break;
                    // null, WaitForSeconds тощо — просто наступний крок
                }
            }
        }

        private static void CheckTimeout(Stopwatch watch, int timeoutMs)
        {
            if (watch.ElapsedMilliseconds > timeoutMs)
                throw new TimeoutException("[Lab5] Корутина не завершилась за " + timeoutMs + " мс");
        }
    }
}
