// Автотести mock-сервера (вбудований у Node.js test runner, без додаткових пакетів): npm test
const { test, before, after } = require('node:test');
const assert = require('node:assert');
const os = require('os');
const path = require('path');
const fs = require('fs');

process.env.REPORTS_FILE = path.join(os.tmpdir(), `lab5-reports-test-${process.pid}.json`);
const app = require('../server');
const telemetry = require('../telemetry');

let server;
let base;

before(async () => {
  server = app.listen(0);
  await new Promise((resolve) => server.once('listening', resolve));
  base = `http://127.0.0.1:${server.address().port}`;
});

after(() => {
  server.close();
  fs.rmSync(process.env.REPORTS_FILE, { force: true });
});

test('GET /api/health', async () => {
  const res = await fetch(base + '/api/health');
  assert.strictEqual(res.status, 200);
  assert.strictEqual((await res.json()).status, 'ok');
});

test('GET /api/machines повертає обгортку {machines: [...]}', async () => {
  const body = await (await fetch(base + '/api/machines')).json();
  assert.strictEqual(body.count, 3);
  assert.deepStrictEqual(body.machines.map((m) => m.id), ['lathe-01', 'mill-02', 'press-03']);
});

test('телеметрія має всі поля і змінюється з часом', () => {
  const m = telemetry.findMachine('lathe-01');
  const a = telemetry.readTelemetry(m, Date.UTC(2026, 11, 5, 10, 0, 5), () => 0.5);
  const b = telemetry.readTelemetry(m, Date.UTC(2026, 11, 5, 10, 0, 20), () => 0.5);
  for (const key of ['machineId', 'temperature', 'rpm', 'vibration', 'status', 'timestamp']) assert.ok(key in a, key);
  assert.notStrictEqual(a.temperature, b.temperature);
  assert.ok(['running', 'idle', 'warning'].includes(a.status));
});

test('GET телеметрії невідомого верстата → 404 з JSON', async () => {
  const res = await fetch(base + '/api/machines/nope/telemetry');
  assert.strictEqual(res.status, 404);
  assert.match((await res.json()).error, /nope/);
});

test('POST /api/reports: 201 + id, потім звіт є в GET /api/reports', async () => {
  const report = {
    userId: 'tester', startedAtUtc: '2026-12-05T10:00:00Z', durationSeconds: 12.5,
    totalQuestions: 4, correctAnswers: 3, mistakes: 1, stepLog: ['крок 1'],
  };
  const res = await fetch(base + '/api/reports', {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify(report),
  });
  assert.strictEqual(res.status, 201);
  const created = await res.json();
  assert.match(created.id, /^R-\d{4}$/);

  const list = await (await fetch(base + '/api/reports')).json();
  assert.ok(list.reports.some((r) => r.id === created.id && r.userId === 'tester'));
});

test('POST /api/reports з помилками → 400', async () => {
  const res = await fetch(base + '/api/reports', {
    method: 'POST', headers: { 'Content-Type': 'application/json' }, body: JSON.stringify({ userId: '' }),
  });
  assert.strictEqual(res.status, 400);
  assert.ok((await res.json()).details.length >= 5);
});

test('?fail=503 і ?delay=200', async () => {
  const t0 = Date.now();
  const res = await fetch(base + '/api/machines?fail=503&delay=200');
  assert.strictEqual(res.status, 503);
  assert.ok(Date.now() - t0 >= 190);
});
