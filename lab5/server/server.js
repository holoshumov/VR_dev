// Лаба 5. Mock REST API цеху для Unity (UnityWebRequest).
// Запуск: npm install (один раз), потім npm start → http://localhost:3000
//
// Ендпоїнти:
//   GET  /api/health                     — перевірка, що сервер живий
//   GET  /api/machines                   — список верстатів
//   GET  /api/machines/:id/telemetry     — поточні показники датчиків (змінюються з часом)
//   POST /api/reports                    — прийняти JSON-звіт інструктажу (201 + id)
//   GET  /api/reports                    — усі збережені звіти
// Параметри для демонстрації станів UI (до будь-якого запиту): ?delay=2000 (затримка, мс), ?fail=1 або ?fail=503 (помилка).
//
// Змінні середовища: PORT (типово 3000), REPORTS_FILE (типово data/reports.json).

const fs = require('fs');
const path = require('path');
const express = require('express');
const telemetry = require('./telemetry');

const PORT = Number(process.env.PORT) || 3000;
const REPORTS_FILE = process.env.REPORTS_FILE || path.join(__dirname, 'data', 'reports.json');
const MAX_DELAY_MS = 30000;
const startedAt = Date.now();

const app = express();

// ---------- Журнал запитів у консоль: час, метод, URL, код, тривалість ----------
app.use((req, res, next) => {
  const t0 = Date.now();
  res.on('finish', () => {
    const line = `${new Date().toISOString()}  ${req.method.padEnd(4)} ${req.originalUrl}  -> ${res.statusCode}  (${Date.now() - t0} ms)`;
    console.log(line);
  });
  next();
});

// Розбір JSON-тіла (Content-Type: application/json). Ліміт — щоб не прийняти випадково величезний файл.
app.use(express.json({ limit: '100kb' }));

// ---------- ?delay=мс і ?fail=код — штучна затримка / помилка для перевірки індикатора в Unity ----------
app.use((req, res, next) => {
  const delay = Math.min(Math.max(Number(req.query.delay) || 0, 0), MAX_DELAY_MS);
  const failParam = req.query.fail;

  const proceed = () => {
    if (failParam !== undefined && failParam !== '0') {
      let code = Number(failParam);
      if (!(code >= 400 && code <= 599)) code = 500; // ?fail=1 → 500
      return res.status(code).json({ error: `Штучна помилка сервера (fail=${failParam})`, status: code });
    }
    next();
  };

  if (delay > 0) setTimeout(proceed, delay);
  else proceed();
});

// ---------- Ендпоїнти ----------

app.get('/api/health', (req, res) => {
  res.json({
    status: 'ok',
    uptimeSeconds: Math.round((Date.now() - startedAt) / 1000),
    time: new Date().toISOString(),
  });
});

app.get('/api/machines', (req, res) => {
  // Масив загорнуто в об'єкт {machines: [...]}: JsonUtility у Unity не вміє розбирати JSON, що починається з [.
  res.json({
    machines: telemetry.MACHINES.map(telemetry.summary),
    count: telemetry.MACHINES.length,
    serverTime: new Date().toISOString(),
  });
});

app.get('/api/machines/:id/telemetry', (req, res) => {
  const machine = telemetry.findMachine(req.params.id);
  if (!machine) {
    return res.status(404).json({ error: `Верстат '${req.params.id}' не знайдено` });
  }
  res.json(telemetry.readTelemetry(machine));
});

app.get('/api/reports', (req, res) => {
  const reports = loadReports();
  res.json({ reports, count: reports.length });
});

app.post('/api/reports', (req, res) => {
  const errors = telemetry.validateReport(req.body);
  if (errors.length > 0) {
    return res.status(400).json({ error: 'Некоректний звіт: ' + errors.join('; '), details: errors });
  }

  const reports = loadReports();
  const id = 'R-' + String(nextNumber(reports)).padStart(4, '0');
  const receivedAt = new Date().toISOString();
  const stored = { id, receivedAt, ...req.body };
  reports.push(stored);
  saveReports(reports);

  console.log(`  звіт ${id}: ${req.body.userId}, правильно ${req.body.correctAnswers}/${req.body.totalQuestions}, помилок ${req.body.mistakes}`);
  res.status(201).location(`/api/reports/${id}`).json({
    id,
    receivedAt,
    message: `Звіт прийнято (${reports.length} у базі)`,
    totalReports: reports.length,
  });
});

// Невідомий маршрут → 404 у форматі JSON (а не HTML-сторінка Express).
app.use((req, res) => {
  res.status(404).json({ error: `Маршрут ${req.method} ${req.path} не існує` });
});

// Помилка розбору JSON або інша — теж JSON з кодом.
app.use((err, req, res, next) => {
  const status = err.status || err.statusCode || 500;
  const message = err.type === 'entity.parse.failed' ? 'Тіло запиту — некоректний JSON' : err.message;
  res.status(status).json({ error: message });
});

// ---------- Зберігання звітів у JSON-файлі ----------

function loadReports() {
  try {
    const parsed = JSON.parse(fs.readFileSync(REPORTS_FILE, 'utf8'));
    return Array.isArray(parsed) ? parsed : [];
  } catch {
    return []; // файлу ще немає або він порожній
  }
}

function saveReports(reports) {
  fs.mkdirSync(path.dirname(REPORTS_FILE), { recursive: true });
  fs.writeFileSync(REPORTS_FILE, JSON.stringify(reports, null, 2), 'utf8');
}

function nextNumber(reports) {
  let max = 0;
  for (const r of reports) {
    const n = Number(String(r.id || '').replace(/\D/g, ''));
    if (n > max) max = n;
  }
  return max + 1;
}

// ---------- Старт ----------

if (require.main === module) {
  app.listen(PORT, () => {
    console.log(`Mock API цеху слухає http://localhost:${PORT}  (звіти: ${REPORTS_FILE})`);
  });
}

module.exports = app;
