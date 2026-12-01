// Writes Tools/Loc/work/source_compact.txt: the source table in a compact, readable form for
// translators (one entry per line), with speaker/trait context pulled from the C# where useful.
//   node Tools/Loc/export_for_translation.js
//   node Tools/Loc/export_for_translation.js --missing <lang>   (only what lang/<lang>.json lacks → work/<lang>/missing.txt)
'use strict';
const fs = require('fs');
const path = require('path');
const ROOT = path.resolve(__dirname, '..', '..');
const SCRIPTS = path.join(ROOT, 'Assets', 'LegitEnough', 'Scripts');
const SRC = JSON.parse(fs.readFileSync(path.join(__dirname, 'source.json'), 'utf8'));

const fileCache = {};
function lineOf(where) {
  const m = where.match(/^(.*\.cs):(\d+)$/);
  if (!m) return null;
  const f = path.join(SCRIPTS, m[1]);
  if (!fs.existsSync(f)) return null;
  fileCache[f] = fileCache[f] || fs.readFileSync(f, 'utf8').split('\n');
  return { lines: fileCache[f], n: +m[2] - 1 };
}
function speakerHint(e) {
  const w = e.where && e.where[0];
  if (!w) return '';
  const L = lineOf(w);
  if (!L) return '';
  const line = L.lines[L.n] || '';
  const bits = [];
  const label = line.match(/\b(Trait|Motivation|OutcomeKind|Issue|Expression|FramingTop|FramingSide|FramingSize|RepTier|HeatLevel|Backdrop|CoverColor)\.(\w+)\s*(=>|:)/);
  let method = '';
  for (let k = L.n; k >= 0 && k > L.n - 60; k--) {
    const mm = L.lines[k].match(/(?:public|private|internal)\s+(?:static\s+)?(?:string|Step|void|bool)\s+(\w+)\s*\(/);
    if (mm) { method = mm[1]; break; }
  }
  if (/Lines\.cs|MessageTemplates\.cs|PhotoSubject\.cs/.test(w) && method) bits.push(method);
  if (label) bits.push(`${label[1]}=${label[2]}`);
  if (/p\.Has\(Trait\.(\w+)\)/.test(line)) bits.push('trait ' + line.match(/p\.Has\(Trait\.(\w+)\)/)[1] + ' (first option) / others');
  return bits.join(' · ');
}

const mi = process.argv.indexOf('--missing');
const MISSING_LANG = mi > 0 ? process.argv[mi + 1] : null;
let HAVE = null;
if (MISSING_LANG) {
  const f = path.join(__dirname, 'lang', MISSING_LANG + '.json');
  HAVE = fs.existsSync(f) ? JSON.parse(fs.readFileSync(f, 'utf8')) : { strings: {}, terms: {} };
}
const isMissing = id => !HAVE || HAVE.strings[id] == null;
const termMissing = id => !HAVE || !HAVE.terms || !HAVE.terms[id];
const out = [];
out.push('# LEGIT ENOUGH — source strings for translation');
out.push('# Format: id ⟶ English text (JSON-escaped) ⟶ context · speaker · placeholders · notes · limits');
out.push('# Placeholders in {braces}; ICU: {n, plural, one {...} other {...}} and {gender, select, male {...} other {...}}.');
out.push('# Terms (countries, documents, cities, months, weekdays) are listed at the end with their forms.');
out.push('');
let group = '';
for (const e of SRC.strings) {
  if (!isMissing(e.id)) continue;
  if (e.id.split('.')[0] !== group) {
    group = e.id.split('.')[0];
    out.push('');
    out.push(`## ${group} — ${e.context.split(' · ')[0]}`);
  }
  const bits = [];
  const ctx = e.context.split(' · ').slice(1).join(' · ');
  if (ctx) bits.push(ctx);
  const sp = speakerHint(e);
  if (sp) bits.push(sp);
  if (e.ctx) bits.push(`[sense: ${e.ctx}]`);
  if (e.vars) bits.push('vars: ' + Object.entries(e.vars).map(([k, v]) => `{${k}} = ${v}`).join('; '));
  if (e.note) bits.push('NOTE: ' + e.note);
  if (e.max) bits.push(`LIMIT: ${e.max.font} pixel font, about the English width (${e.max.px}px)`);
  out.push(`${e.id} ⟶ ${JSON.stringify(e.en)}${bits.length ? ' ⟶ ' + bits.join(' · ') : ''}`);
}
out.push('');
out.push('## TERMS — translate every form (copy the same word where your language has no difference)');
let kind = '';
for (const t of SRC.terms) {
  if (!termMissing(t.id)) continue;
  if (t.kind !== kind) {
    kind = t.kind;
    out.push('');
    out.push(`### ${kind}: forms = ` + Object.entries(t.formsHelp).map(([k, v]) => `${k}: ${v}`).join(' | '));
  }
  out.push(`${t.id} ⟶ ${JSON.stringify(t.forms)}`);
}
// A --missing export never touches the full sheet translators read.
const outFile = MISSING_LANG
  ? path.join(__dirname, 'work', MISSING_LANG, 'missing.txt')
  : path.join(__dirname, 'work', 'source_compact.txt');
fs.mkdirSync(path.dirname(outFile), { recursive: true });
fs.writeFileSync(outFile, out.join('\n') + '\n');
console.log('wrote', path.relative(ROOT, outFile), out.length, 'lines');
