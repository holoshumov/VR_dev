using System;
using System.Collections.Generic;

namespace Lab5
{
    // Моделі даних REST API. Атрибут [Serializable] і ПУБЛІЧНІ ПОЛЯ (не властивості) — вимога JsonUtility:
    // він заповнює поля за збігом імен із ключами JSON. Невідомі ключі ігноруються, відсутні — лишаються типовими.

    /// <summary>Елемент списку GET /api/machines.</summary>
    [Serializable]
    public class MachineInfo
    {
        public string id;
        public string name;
        public string type;
        public string location;
    }

    /// <summary>
    /// Відповідь GET /api/machines. Сервер загортає масив в об'єкт {"machines": [...]},
    /// бо JsonUtility не вміє розбирати JSON, що починається з '['.
    /// </summary>
    [Serializable]
    public class MachineListResponse
    {
        public List<MachineInfo> machines = new List<MachineInfo>();
        public int count;
        public string serverTime;
    }

    /// <summary>Відповідь GET /api/machines/{id}/telemetry — показники датчиків.</summary>
    [Serializable]
    public class TelemetryData
    {
        public string machineId;
        public string name;
        public float temperature; // °C
        public int rpm;           // об/хв (у преса — ходів/хв)
        public float vibration;   // мм/с
        public string status;     // running | idle | warning
        public string timestamp;  // ISO 8601, UTC
    }

    /// <summary>Відповідь GET /api/health.</summary>
    [Serializable]
    public class HealthResponse
    {
        public string status;
        public int uptimeSeconds;
        public string time;
    }

    /// <summary>
    /// Тіло POST /api/reports — звіт про проходження інструктажу (візард з лаби 3).
    /// Формується з Lab3.WizardReport у <see cref="ReportBuilder"/>.
    /// </summary>
    [Serializable]
    public class ReportPayload
    {
        public string userId;
        public string startedAtUtc;
        public string sentAtUtc;
        public float durationSeconds;
        public int totalQuestions;
        public int correctAnswers;
        public int mistakes;
        public float score;      // частка правильних з першої спроби, 0..1
        public bool passed;      // допущено до роботи
        public List<string> stepLog = new List<string>();
        public string source;    // звідки звіт (сцена/застосунок)
        public string platform;  // Application.platform
    }

    /// <summary>Відповідь 201 Created на POST /api/reports.</summary>
    [Serializable]
    public class ReportCreatedResponse
    {
        public string id;
        public string receivedAt;
        public string message;
        public int totalReports;
    }

    /// <summary>Тіло помилки сервера: {"error": "..."}.</summary>
    [Serializable]
    public class ErrorResponse
    {
        public string error;
    }

    /// <summary>Курс валюти НБУ (публічне API bank.gov.ua, другий — необов'язковий — джерело даних).</summary>
    [Serializable]
    public class NbuRate
    {
        public int r030;
        public string txt;
        public float rate;
        public string cc;
        public string exchangedate;
    }

    /// <summary>Обгортка для масиву НБУ: JSON '[...]' перетворюється на '{"items":[...]}'.</summary>
    [Serializable]
    public class NbuRateList
    {
        public List<NbuRate> items = new List<NbuRate>();
    }
}
