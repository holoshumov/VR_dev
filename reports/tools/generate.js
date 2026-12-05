// Generates lab reports (.docx) from labN/NOTES.md, the task text from the methodology,
// screenshots (converted to JPEG by convert-images.ps1) and selected source files.
// Usage: powershell -File convert-images.ps1; node generate.js
const fs = require('fs');
const path = require('path');
const {
  Document, Packer, Paragraph, TextRun, HeadingLevel, AlignmentType, Table, TableRow, TableCell,
  WidthType, ShadingType, BorderStyle, ImageRun, PageBreak, Footer, PageNumber, LevelFormat,
} = require('docx');
const labs = require('./labs-content');

const ROOT = path.resolve(__dirname, '..', '..');
const OUT = path.resolve(__dirname, '..');
const CACHE = path.join(__dirname, '.cache');

const STUDENT = 'Голошумов Владислав';
const GROUP = 'ІМ-31';
const FONT = 'Times New Roman';
const MONO = 'Consolas';
const BODY = 26;            // half-points: 13 pt
const TEXT_W = 9354;        // DXA, A4 with 30 mm + 15 mm side margins
const IMG_W = 600;          // px at 96 dpi (~15.9 cm)

// ---------- inline markdown ----------
function inline(text, base = {}) {
  const runs = [];
  const re = /\*\*(.+?)\*\*|`([^`]+)`|(?<![\w*])\*([^*\s][^*]*?)\*(?![\w*])/g;
  let last = 0, m;
  while ((m = re.exec(text))) {
    if (m.index > last) runs.push(new TextRun({ text: text.slice(last, m.index), ...base }));
    if (m[1] !== undefined) runs.push(...inline(m[1], { ...base, bold: true }));
    else if (m[2] !== undefined) runs.push(new TextRun({ text: m[2], ...base, font: MONO, size: (base.size || BODY) - 4 }));
    else runs.push(new TextRun({ text: m[3], ...base, italics: true }));
    last = re.lastIndex;
  }
  if (last < text.length) runs.push(new TextRun({ text: text.slice(last), ...base }));
  return runs;
}
const plain = (s) => s.replace(/\*\*|`/g, '').trim();

const para = (text, opts = {}) => new Paragraph({ children: inline(text, opts.run || {}), ...opts.p });
const heading = (text, level) => new Paragraph({ heading: level, children: inline(text) });

function codeBlock(lines, size = 18) {
  return lines.map((l, i) => new Paragraph({
    spacing: { before: 0, after: 0, line: 240 },
    shading: { type: ShadingType.CLEAR, fill: 'F3F3F3' },
    children: [new TextRun({ text: l.replace(/\t/g, '    ') || ' ', font: MONO, size })],
  }));
}

function table(rows) {
  const n = Math.max(...rows.map((r) => r.length));
  rows = rows.map((r) => r.concat(Array(n - r.length).fill('')));
  const lens = Array(n).fill(4);
  rows.forEach((r) => r.forEach((c, i) => { lens[i] = Math.max(lens[i], Math.min(plain(c).length, 60)); }));
  const sum = lens.reduce((a, b) => a + b, 0);
  let widths = lens.map((l) => Math.max(1200, Math.round((TEXT_W * l) / sum)));
  const k = TEXT_W / widths.reduce((a, b) => a + b, 0);
  widths = widths.map((w) => Math.floor(w * k));
  widths[n - 1] += TEXT_W - widths.reduce((a, b) => a + b, 0);
  const border = { style: BorderStyle.SINGLE, size: 4, color: '808080' };
  const borders = { top: border, bottom: border, left: border, right: border };
  return new Table({
    width: { size: TEXT_W, type: WidthType.DXA },
    columnWidths: widths,
    rows: rows.map((r, ri) => new TableRow({
      tableHeader: ri === 0,
      children: r.map((c, ci) => new TableCell({
        width: { size: widths[ci], type: WidthType.DXA },
        borders,
        shading: ri === 0 ? { type: ShadingType.CLEAR, fill: 'E7E6E6' } : undefined,
        margins: { top: 40, bottom: 40, left: 80, right: 80 },
        children: [new Paragraph({
          spacing: { before: 0, after: 0, line: 240 },
          children: inline(c, { size: 22, bold: ri === 0 }),
        })],
      })),
    })),
  });
}

// Split a table row on | outside of `code` spans.
function splitRow(line) {
  const t = line.trim().replace(/^\|/, '').replace(/\|$/, '');
  const cells = [];
  let cur = '', code = false;
  for (let k = 0; k < t.length; k++) {
    const ch = t[k];
    if (ch === '`') code = !code;
    if (ch === '\\' && t[k + 1] === '|') { cur += '|'; k++; continue; }
    if (ch === '|' && !code) { cells.push(cur.trim()); cur = ''; continue; }
    cur += ch;
  }
  cells.push(cur.trim());
  return cells;
}

// ---------- markdown blocks ----------
function mdBlocks(lines, opts = {}) {
  const out = [];
  let i = 0;
  while (i < lines.length) {
    const line = lines[i];
    if (!line.trim()) { i++; continue; }
    if (line.startsWith('```')) {
      const buf = [];
      i++;
      while (i < lines.length && !lines[i].startsWith('```')) buf.push(lines[i++]);
      i++;
      out.push(...codeBlock(buf, 16), new Paragraph({ spacing: { after: 120 }, children: [] }));
      continue;
    }
    const h = line.match(/^(#{3,4})\s+(.*)/);
    if (h) { out.push(heading(h[2], h[1].length === 3 ? HeadingLevel.HEADING_3 : HeadingLevel.HEADING_4)); i++; continue; }
    if (line.trim().startsWith('|')) {
      const rows = [];
      while (i < lines.length && lines[i].trim().startsWith('|')) {
        const cells = splitRow(lines[i]);
        if (!cells.every((c) => /^:?-{3,}:?$/.test(c))) rows.push(cells);
        i++;
      }
      out.push(table(rows), new Paragraph({ spacing: { after: 120 }, children: [] }));
      continue;
    }
    const li = line.match(/^(\s*)([-*]|\d+\.)\s+(.*)/);
    if (li) {
      const level = Math.min(2, Math.floor(li[1].length / 2));
      const numbered = /\d/.test(li[2]);
      let text = li[3];
      i++;
      while (i < lines.length && lines[i].trim() && !/^\s*([-*]|\d+\.)\s+/.test(lines[i]) && /^\s+/.test(lines[i]) && !lines[i].trim().startsWith('```')) {
        text += ' ' + lines[i].trim(); i++;
      }
      if (numbered) {
        out.push(new Paragraph({
          indent: { left: 567 + level * 425, hanging: 340 },
          spacing: { after: 60 },
          children: [new TextRun({ text: li[2] + '\t' }), ...inline(text)],
          tabStops: [{ type: 'left', position: 567 + level * 425 }],
        }));
      } else {
        out.push(new Paragraph({ numbering: { reference: 'bullets', level }, spacing: { after: 60 }, children: inline(text) }));
      }
      continue;
    }
    let text = line.trim();
    i++;
    while (i < lines.length && lines[i].trim() && !/^(#|\||```|\s*([-*]|\d+\.)\s)/.test(lines[i])) text += ' ' + lines[i++].trim();
    out.push(new Paragraph({ indent: { firstLine: 567 }, alignment: AlignmentType.JUSTIFIED, children: inline(text) }));
  }
  return out;
}

function sections(md) {
  const res = [];
  let cur = null;
  for (const line of md.split(/\r?\n/)) {
    const m = line.match(/^##\s+(.*)/);
    if (m) { cur = { title: m[1], lines: [] }; res.push(cur); } else if (cur) cur.lines.push(line);
  }
  return res;
}

// Drop ### subsections whose titles say how to run things (that is for the student, not the report).
function dropSubsections(lines, re) {
  const out = [];
  let skip = false;
  for (const l of lines) {
    const h = l.match(/^###\s+(.*)/);
    if (h) skip = re.test(h[1]);
    if (!skip) out.push(l);
  }
  return out;
}

// ---------- images ----------
function jpegSize(buf) {
  let i = 2;
  while (i < buf.length) {
    if (buf[i] !== 0xff) { i++; continue; }
    const marker = buf[i + 1];
    const len = buf.readUInt16BE(i + 2);
    if (marker >= 0xc0 && marker <= 0xc3) return { h: buf.readUInt16BE(i + 5), w: buf.readUInt16BE(i + 7) };
    i += 2 + len;
  }
  throw new Error('bad jpeg');
}

function screenshotItems(lab, sec) {
  const files = fs.readdirSync(path.join(ROOT, `lab${lab}`, 'screenshots')).filter((f) => f.endsWith('.png')).sort();
  const items = [];
  for (const line of sec.lines) {
    if (/Що (ще )?(варто )?зняти|Що студенту|Що зняти/i.test(line)) break;
    const tokens = [...line.matchAll(/(\d\d_[\w-]+\.png)/g)].map((m) => m[1]);
    if (!tokens.length) continue;
    let names = tokens;
    if (tokens.length === 2 && line.includes('…')) {
      const a = files.indexOf(tokens[0]), b = files.indexOf(tokens[1]);
      names = files.slice(a, b + 1);
    }
    let caption;
    if (line.trim().startsWith('|')) caption = line.trim().replace(/^\||\|$/g, '').split('|').slice(1).join('|');
    else caption = line.split(/\s—\s/).slice(1).join(' — ');
    caption = plain(caption).replace(/\.$/, '');
    caption = caption.charAt(0).toUpperCase() + caption.slice(1);
    names.forEach((n) => items.push({ file: n, caption }));
  }
  const seen = new Set(items.map((x) => x.file));
  files.filter((f) => !seen.has(f)).forEach((f) => items.push({ file: f, caption: f.replace(/^\d\d_|\.png$/g, '').replace(/_/g, ' ') }));
  return items;
}

function figure(lab, item, n) {
  const jpg = path.join(CACHE, `lab${lab}`, item.file.replace(/\.png$/, '.jpg'));
  const data = fs.readFileSync(jpg);
  const { w, h } = jpegSize(data);
  return [
    new Paragraph({
      alignment: AlignmentType.CENTER, keepNext: true, spacing: { before: 120, after: 60 },
      children: [new ImageRun({ type: 'jpg', data, transformation: { width: IMG_W, height: Math.round((IMG_W * h) / w) } })],
    }),
    new Paragraph({
      alignment: AlignmentType.CENTER, spacing: { after: 200 },
      children: [new TextRun({ text: `Рисунок ${lab}.${n} — ${item.caption}`, size: 24 })],
    }),
  ];
}

// ---------- title page ----------
function titlePage(lab, info) {
  const c = (text, o = {}) => new Paragraph({ alignment: AlignmentType.CENTER, spacing: { after: 0, line: 276 }, children: [new TextRun({ text, ...o })] });
  const blank = (k = 1) => Array.from({ length: k }, () => c(''));
  return [
    c('МІНІСТЕРСТВО ОСВІТИ І НАУКИ УКРАЇНИ'),
    c('НАЦІОНАЛЬНИЙ ТЕХНІЧНИЙ УНІВЕРСИТЕТ УКРАЇНИ'),
    c('«КИЇВСЬКИЙ ПОЛІТЕХНІЧНИЙ ІНСТИТУТ імені ІГОРЯ СІКОРСЬКОГО»'),
    c(labs.FACULTY),
    c(labs.DEPARTMENT),
    ...blank(6),
    c('ЗВІТ', { bold: true, size: 32 }),
    c(`з лабораторної роботи № ${lab}`, { size: 28 }),
    c(`з дисципліни «${labs.DISCIPLINE}»`, { size: 28 }),
    ...blank(1),
    c(`Тема: «${info.topic}»`, { bold: true, size: 28 }),
    ...blank(7),
    new Paragraph({ indent: { left: 5100 }, spacing: { after: 0 }, children: [new TextRun({ text: 'Виконав:' })] }),
    new Paragraph({ indent: { left: 5100 }, spacing: { after: 0 }, children: [new TextRun({ text: `студент групи ${GROUP}` })] }),
    new Paragraph({ indent: { left: 5100 }, spacing: { after: 240 }, children: [new TextRun({ text: STUDENT })] }),
    new Paragraph({ indent: { left: 5100 }, spacing: { after: 0 }, children: [new TextRun({ text: 'Перевірив:' })] }),
    new Paragraph({ indent: { left: 5100 }, spacing: { after: 0 }, children: [new TextRun({ text: labs.TEACHER })] }),
    ...blank(6),
    c(`Київ — ${labs.YEAR}`),
    new Paragraph({ children: [new PageBreak()] }),
  ];
}

// Remove // and /* */ comments (C# and JS) outside string literals, then drop
// lines left empty by that and collapse repeated blank lines.
function stripComments(src) {
  let out = '', i = 0;
  const n = src.length;
  while (i < n) {
    const c = src[i], d = src[i + 1];
    if (c === '/' && d === '/') { while (i < n && src[i] !== '\n') i++; out += '\u0000'; continue; }
    if (c === '/' && d === '*') { i += 2; while (i < n && !(src[i] === '*' && src[i + 1] === '/')) i++; i += 2; out += '\u0000'; continue; }
    if (c === '@' && d === '"') { // C# verbatim string
      out += '@"'; i += 2;
      while (i < n) { if (src[i] === '"' && src[i + 1] === '"') { out += '""'; i += 2; continue; } if (src[i] === '"') break; out += src[i++]; }
      out += '"'; i++; continue;
    }
    if (c === '"' || c === "'" || c === '`') {
      out += c; i++;
      while (i < n && src[i] !== c && !(c !== '`' && src[i] === '\n')) { if (src[i] === '\\') out += src[i++]; out += src[i++]; }
      if (i < n) out += src[i++];
      continue;
    }
    out += c; i++;
  }
  const lines = [];
  for (let line of out.split(/\r?\n/)) {
    const hadComment = line.includes('\u0000');
    line = line.replace(/\u0000/g, '').replace(/\s+$/, '');
    if (hadComment && !line.trim()) continue;
    if (!line.trim() && (!lines.length || !lines[lines.length - 1].trim())) continue;
    lines.push(line);
  }
  // no blank line right after an opening brace or before a closing one
  return lines.filter((l, k) => !(l === '' && ((lines[k - 1] || '').trim().endsWith('{') || (lines[k + 1] || '').trim().startsWith('}'))));
}

// ---------- report ----------
const INCLUDE = /^(Середовище|Чому Netcode|Що зроблено|Сцена|Мережева архітектура|Mock-сервер|Ключові скрипти|Скрипти|Перевірка|Як запустити|Проблеми)/;

// Notes were written for the student; drop phrases that point at sections not in the report.
function clean(lines) {
  return lines.map((l) => l
    .replace(' ⚠ Перший запуск качає сам симулятор і потребує GUI, тому зробити його має студент (див. «Що не перевірено»)', ' Під час першого запуску симулятор завантажує свій рантайм.')
    .replaceAll(' (див. «Що не перевірено»)', '')
    .replace(/Інструкція для студента: /g, 'Ручний запуск: ')
    .replace(/ПК студента/g, 'ПК користувача'));
}

function build(lab) {
  const info = labs.LABS[lab];
  const md = fs.readFileSync(path.join(ROOT, `lab${lab}`, 'NOTES.md'), 'utf8');
  const secs = sections(md);
  const body = [];

  body.push(heading('Мета роботи', HeadingLevel.HEADING_1));
  const goal = secs.find((s) => s.title.startsWith('Мета'));
  body.push(...mdBlocks(goal.lines));

  body.push(heading('Завдання', HeadingLevel.HEADING_1));
  body.push(...mdBlocks(info.task.split('\n')));

  body.push(heading('Хід роботи', HeadingLevel.HEADING_1));
  body.push(para(`Наскрізна тема проєкту — симулятор цеху. Усі лабораторні виконано в одному Unity-проєкті під Git; ця робота — у гілці \`lab-${lab}\`, яку після готовності злито в \`main\`. Репозиторій: ${labs.REPO}.`, { p: { indent: { firstLine: 567 }, alignment: AlignmentType.JUSTIFIED } }));
  let n = 0;
  for (const s of secs) {
    if (!INCLUDE.test(s.title)) continue;
    n++;
    const title = s.title.replace(/\s*\(`[^)]*\)\s*$/, '').replace(/\s*\(за пунктами (завдання|методички)\)/, '');
    body.push(heading(`${n}. ${title}`, HeadingLevel.HEADING_2));
    body.push(...mdBlocks(clean(s.lines)));
  }

  body.push(heading('Результати роботи', HeadingLevel.HEADING_1));
  const shots = secs.find((s) => s.title.startsWith('Скріншоти'));
  screenshotItems(lab, shots).forEach((it, k) => body.push(...figure(lab, { ...it, caption: (info.captions || {})[it.file] || it.caption }, k + 1)));

  body.push(heading('Висновки', HeadingLevel.HEADING_1));
  body.push(...mdBlocks(info.conclusions.split('\n')));

  body.push(new Paragraph({ children: [new PageBreak()] }));
  body.push(heading('Додаток А. Лістинги програмного коду', HeadingLevel.HEADING_1));
  for (const rel of info.listings) {
    const src = fs.readFileSync(path.join(ROOT, rel), 'utf8').replace(/^﻿/, '').replace(/\s+$/, '');
    body.push(new Paragraph({ keepNext: true, spacing: { before: 200, after: 80 }, children: [new TextRun({ text: rel.replace(/^Project\//, ''), bold: true })] }));
    body.push(...codeBlock(stripComments(src), 17));
  }

  const doc = new Document({
    creator: STUDENT,
    title: `Звіт з лабораторної роботи № ${lab}`,
    styles: {
      default: { document: { run: { font: FONT, size: BODY }, paragraph: { spacing: { after: 100, line: 300 } } } },
      paragraphStyles: [
        { id: 'Heading1', name: 'Heading 1', basedOn: 'Normal', next: 'Normal', quickFormat: true,
          run: { font: FONT, size: 30, bold: true }, paragraph: { spacing: { before: 360, after: 160 }, keepNext: true, outlineLevel: 0 } },
        { id: 'Heading2', name: 'Heading 2', basedOn: 'Normal', next: 'Normal', quickFormat: true,
          run: { font: FONT, size: 28, bold: true }, paragraph: { spacing: { before: 280, after: 120 }, keepNext: true, outlineLevel: 1 } },
        { id: 'Heading3', name: 'Heading 3', basedOn: 'Normal', next: 'Normal', quickFormat: true,
          run: { font: FONT, size: 26, bold: true, italics: true }, paragraph: { spacing: { before: 200, after: 100 }, keepNext: true, outlineLevel: 2 } },
        { id: 'Heading4', name: 'Heading 4', basedOn: 'Normal', next: 'Normal', quickFormat: true,
          run: { font: FONT, size: 26, italics: true }, paragraph: { spacing: { before: 160, after: 80 }, keepNext: true, outlineLevel: 3 } },
      ],
    },
    numbering: {
      config: [{
        reference: 'bullets',
        levels: [0, 1, 2].map((level) => ({
          level, format: LevelFormat.BULLET, text: ['–', '•', '◦'][level], alignment: AlignmentType.LEFT,
          style: { paragraph: { indent: { left: 567 + level * 425, hanging: 284 } } },
        })),
      }],
    },
    sections: [{
      properties: {
        titlePage: true,
        page: { size: { width: 11906, height: 16838 }, margin: { top: 1134, bottom: 1134, left: 1701, right: 851 } },
      },
      footers: {
        default: new Footer({ children: [new Paragraph({ alignment: AlignmentType.CENTER, children: [new TextRun({ children: [PageNumber.CURRENT] })] })] }),
        first: new Footer({ children: [] }),
      },
      children: [...titlePage(lab, info), ...body],
    }],
  });
  return Packer.toBuffer(doc);
}

(async () => {
  const which = process.argv.slice(2).map(Number);
  for (const lab of which.length ? which : [1, 2, 3, 4, 5, 6]) {
    const file = path.join(OUT, `ЛР${lab}_${GROUP}_Голошумов.docx`);
    fs.writeFileSync(file, await build(lab));
    console.log('written', file);
  }
})();
