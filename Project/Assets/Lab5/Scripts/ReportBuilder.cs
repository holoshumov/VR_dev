using System;
using System.Collections.Generic;
using System.Globalization;
using Lab3;
using UnityEngine;

namespace Lab5
{
    /// <summary>
    /// Перетворює звіт візарда з лаби 3 (Lab3.WizardReport) на JSON-пакет для POST /api/reports.
    /// Чиста функція (без MonoBehaviour) — легко перевірити тестом.
    /// </summary>
    public static class ReportBuilder
    {
        public const string Source = "VR Workshop / Lab5_Telemetry";
        public const string AnonymousUser = "anonymous";

        public static ReportPayload FromWizard(WizardReport report, float passThreshold, DateTime sentAtUtc, string platform = null)
        {
            if (report == null)
                throw new ArgumentNullException(nameof(report));

            int total = Mathf.Max(0, report.totalQuestions);
            int correct = Mathf.Clamp(report.correctAnswers, 0, total);

            return new ReportPayload
            {
                userId = string.IsNullOrWhiteSpace(report.userId) ? AnonymousUser : report.userId.Trim(),
                startedAtUtc = string.IsNullOrEmpty(report.startedAtUtc) ? ToIso(sentAtUtc) : report.startedAtUtc,
                sentAtUtc = ToIso(sentAtUtc),
                durationSeconds = Mathf.Round(Mathf.Max(0f, report.durationSeconds) * 10f) / 10f, // 0.1 с
                totalQuestions = total,
                correctAnswers = correct,
                mistakes = Mathf.Max(0, report.mistakes),
                score = total > 0 ? Mathf.Round(100f * correct / total) / 100f : 0f,
                passed = WizardStateMachine.IsPassed(report, passThreshold),
                stepLog = report.stepLog != null ? new List<string>(report.stepLog) : new List<string>(),
                source = Source,
                platform = platform ?? Application.platform.ToString()
            };
        }

        /// <summary>Дата у форматі ISO 8601 UTC ("2026-12-05T10:00:00Z"), як у Lab3.</summary>
        public static string ToIso(DateTime utc) =>
            utc.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
    }
}
