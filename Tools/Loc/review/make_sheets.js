// Builds side-by-side review sheets for translation review.
//   node Tools/Loc/review/make_sheets.js [lang ...]      (default: every translated language)
// Writes Tools/Loc/review/sheets/<lang>.txt (whole table), <lang>.a.txt / <lang>.b.txt (halves).
// One line per string: [id] EN ⟶ translation ⟶ context · vars · notes · limits
'use strict';
const fs = require('fs');
const path = require('path');
const LOC = path.resolve(__dirname, '..');
const SRC = JSON.parse(fs.readFileSync(path.join(LOC, 'source.json'), 'utf8'));
const OUT = path.join(__dirname, 'sheets');
fs.mkdirSync(OUT, { recursive: true });

// --ids <file>: also write <lang>.delta.txt with only the ids listed in the file (one per line,
// or a JSON array), e.g. strings added after a language was already reviewed.
const argv = process.argv.slice(2);
const idsAt = argv.indexOf('--ids');
let ONLY = null;
if (idsAt >= 0) {
  const raw = fs.readFileSync(argv[idsAt + 1], 'utf8').trim();
  ONLY = new Set(raw.startsWith('[') ? JSON.parse(raw) : raw.split(/\s+/));
  argv.splice(idsAt, 2);
}
const langs = argv.length ? argv
  : fs.readdirSync(path.join(LOC, 'lang')).filter(f => f.endsWith('.json')).map(f => f.replace(/\.json$/, ''));

for (const lang of langs) {
  const T = JSON.parse(fs.readFileSync(path.join(LOC, 'lang', lang + '.json'), 'utf8'));
  const lines = [];
  let group = '';
  for (const e of SRC.strings) {
    const g = e.id.split('.')[0];
    if (g !== group) { group = g; lines.push(`\n## ${g} — ${e.context.split(' · ')[0]}`); }
    const bits = [];
    const ctx = e.context.split(' · ').slice(1).join(' · ');
    if (ctx) bits.push(ctx);
    if (e.ctx) bits.push(`[sense: ${e.ctx}]`);
    if (e.vars) bits.push('vars: ' + Object.entries(e.vars).map(([k, v]) => `{${k}} = ${v}`).join('; '));
    if (e.note) bits.push('NOTE: ' + e.note);
    if (e.max) bits.push(`LIMIT ${e.max.font} ${e.max.px}px`);
    const tr = T.strings[e.id];
    lines.push(`[${e.id}] EN: ${JSON.stringify(e.en)} ⟶ ${lang}: ${tr == null ? '(MISSING)' : JSON.stringify(tr)}${bits.length ? ' ⟶ ' + bits.join(' · ') : ''}`);
  }
  const termLines = ['\n## TERMS (forms: English ⟶ translation)'];
  for (const t of SRC.terms) termLines.push(`[${t.id}] EN: ${JSON.stringify(t.forms)} ⟶ ${lang}: ${JSON.stringify(T.terms[t.id] || null)}`);
  const head = [`# Review sheet: ${lang}`, `# meta: ${JSON.stringify(T.meta || {})}`, ''];
  fs.writeFileSync(path.join(OUT, `${lang}.txt`), head.concat(lines, termLines).join('\n') + '\n');
  // halves split at a group boundary near the middle
  const ids = SRC.strings.map(e => e.id);
  let mid = Math.floor(ids.length / 2);
  while (mid < ids.length - 1 && ids[mid].split('.')[0] === ids[mid - 1].split('.')[0]) mid++;
  const firstIds = new Set(ids.slice(0, mid));
  const a = [], b = [];
  let cur = a;
  for (const l of lines) {
    const m = l.match(/^\[([^\]]+)\]/);
    if (m) cur = firstIds.has(m[1]) ? a : b;
    else if (/^\n## /.test(l)) { const nextId = null; } // headers follow their first id below
    cur.push(l);
  }
  fs.writeFileSync(path.join(OUT, `${lang}.a.txt`), head.concat(a).join('\n') + '\n');
  fs.writeFileSync(path.join(OUT, `${lang}.b.txt`), head.concat(b, termLines).join('\n') + '\n');
  if (ONLY) {
    const d = lines.filter(l => { const m = l.match(/^\[([^\]]+)\]/); return m && ONLY.has(m[1]); });
    fs.writeFileSync(path.join(OUT, `${lang}.delta.txt`), head.concat(['# Only the strings added since the last review. The whole table is in ' + lang + '.txt for context.', ''], d).join('\n') + '\n');
    console.log(`${lang}: delta sheet with ${d.length} strings`);
  }
  console.log(`${lang}: ${lines.length} lines; halves split before ${ids[mid]}`);
}
