// Лаба 5. «Датчики» верстатів цеху: значення обчислюються з поточного часу (синусоїда + шум),
// тому кожен GET повертає нові числа — як справжня телеметрія.

const MACHINES = [
  {
    id: 'lathe-01',
    name: 'Токарний верстат ТВ-16',
    type: 'lathe',
    location: 'Ділянка механообробки',
    baseTemperature: 52, // °C
    baseRpm: 640, // об/хв
    baseVibration: 2.1, // мм/с
    periodSeconds: 60,
  },
  {
    id: 'mill-02',
    name: 'Фрезерний верстат ФВ-32',
    type: 'mill',
    location: 'Ділянка механообробки',
    baseTemperature: 61,
    baseRpm: 1450,
    baseVibration: 3.4,
    periodSeconds: 45,
  },
  {
    id: 'press-03',
    name: 'Гідравлічний прес П-100',
    type: 'press',
    location: 'Заготівельна ділянка',
    baseTemperature: 44,
    baseRpm: 0, // прес не обертається — показує 0 або хід повзуна
    baseVibration: 1.2,
    periodSeconds: 90,
  },
];

// Пороги статусу (ті самі, що описані в NOTES.md).
const WARNING_TEMPERATURE = 75; // °C
const WARNING_VIBRATION = 4.5; // мм/с

function round(value, digits) {
  const k = Math.pow(10, digits);
  return Math.round(value * k) / k;
}

function findMachine(id) {
  return MACHINES.find((m) => m.id === id) || null;
}

/** Короткий опис для списку GET /api/machines (без внутрішніх «базових» параметрів). */
function summary(machine) {
  return { id: machine.id, name: machine.name, type: machine.type, location: machine.location };
}

/**
 * Показники датчиків у момент nowMs. random — для тестів можна підставити детермінований генератор.
 * Цикл роботи: ~80 % періоду верстат працює (running), решту — простій (idle).
 * Якщо температура або вібрація перевищують поріг — статус warning.
 */
function readTelemetry(machine, nowMs = Date.now(), random = Math.random) {
  const t = nowMs / 1000;
  const phase = ((t % machine.periodSeconds) / machine.periodSeconds); // 0..1
  const wave = Math.sin(2 * Math.PI * phase);
  const running = phase < 0.8;

  let temperature = machine.baseTemperature + 18 * Math.max(0, wave) + (random() - 0.5) * 1.5;
  let rpm = running ? machine.baseRpm * (1 + 0.08 * wave) + (random() - 0.5) * 20 : 0;
  let vibration = running ? machine.baseVibration * (1 + 0.4 * wave) + (random() - 0.5) * 0.3 : 0.1 + random() * 0.1;
  if (!running) temperature -= 6; // у простої верстат охолоджується
  if (machine.baseRpm === 0) rpm = running ? Math.round(12 + 4 * wave) : 0; // прес: ходів за хвилину

  temperature = round(temperature, 1);
  rpm = Math.max(0, Math.round(rpm));
  vibration = round(Math.max(0, vibration), 2);

  let status = running ? 'running' : 'idle';
  if (temperature >= WARNING_TEMPERATURE || vibration >= WARNING_VIBRATION) status = 'warning';

  return {
    machineId: machine.id,
    name: machine.name,
    temperature,
    rpm,
    vibration,
    status,
    timestamp: new Date(nowMs).toISOString(),
  };
}

/**
 * Перевірка тіла POST /api/reports (звіт візарда з лаби 3). Повертає масив помилок (порожній — усе гаразд).
 * JsonUtility у Unity серіалізує всі поля, тому вимагаємо їх наявність і правильні типи.
 */
function validateReport(body) {
  const errors = [];
  if (body === null || typeof body !== 'object' || Array.isArray(body)) {
    return ['Тіло запиту має бути JSON-об\'єктом'];
  }
  const isInt = (v) => Number.isInteger(v) && v >= 0;

  if (typeof body.userId !== 'string' || body.userId.trim() === '') errors.push('userId: непорожній рядок');
  if (typeof body.durationSeconds !== 'number' || !(body.durationSeconds >= 0)) errors.push('durationSeconds: число >= 0');
  if (!isInt(body.totalQuestions)) errors.push('totalQuestions: ціле >= 0');
  if (!isInt(body.correctAnswers)) errors.push('correctAnswers: ціле >= 0');
  if (!isInt(body.mistakes)) errors.push('mistakes: ціле >= 0');
  if (isInt(body.totalQuestions) && isInt(body.correctAnswers) && body.correctAnswers > body.totalQuestions) {
    errors.push('correctAnswers не може перевищувати totalQuestions');
  }
  if (typeof body.startedAtUtc !== 'string' || Number.isNaN(Date.parse(body.startedAtUtc))) {
    errors.push('startedAtUtc: дата ISO 8601');
  }
  if (!Array.isArray(body.stepLog) || !body.stepLog.every((s) => typeof s === 'string')) {
    errors.push('stepLog: масив рядків');
  }
  return errors;
}

module.exports = {
  MACHINES,
  WARNING_TEMPERATURE,
  WARNING_VIBRATION,
  findMachine,
  summary,
  readTelemetry,
  validateReport,
};
