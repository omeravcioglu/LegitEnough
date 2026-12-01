// Validates a translation against source.json.
//
//   node Tools/Loc/check.js <lang>        e.g. node Tools/Loc/check.js de
//   node Tools/Loc/check.js all
//
// Checks: every id translated, no unknown ids, placeholders kept, ICU plural/select well formed,
// term forms complete, pixel-art strings within their width budget, and characters the game's
// fonts can draw. Exit code 1 on errors (warnings don't fail).
'use strict';
const fs = require('fs');
const path = require('path');
const { readCmap } = require('./fontcmap');

const ROOT = path.resolve(__dirname, '..', '..');
const SRC = JSON.parse(fs.readFileSync(path.join(__dirname, 'source.json'), 'utf8'));
const LANGS = SRC.languages.filter(l => l !== 'en');
const CJK = new Set(['ja', 'ko', 'zh-Hans']);

// ---------------------------------------------------------------- ICU-ish parsing
// Returns { vars:Set(base names), forms:[{base,form,mods}], errors:[] }.
function analyze(text) {
  const out = { vars: new Set(), uses: [], errors: [] };
  let i = 0;
  function parseMessage(depth, inPlural) {
    while (i < text.length) {
      const c = text[i];
      if (c === '}') { if (depth === 0) { out.errors.push(`unbalanced } at ${i}`); i++; continue; } return; }
      if (c === '{') { i++; parseArg(depth, inPlural); continue; }
      i++;
    }
    if (depth > 0) out.errors.push('unclosed {');
  }
  function parseArg(depth, inPlural) {
    const start = i;
    while (i < text.length && text[i] !== '}' && text[i] !== ',' && text[i] !== '{') i++;
    const head = text.slice(start, i).trim();
    if (text[i] === ',') {
      i++;
      const t0 = i; while (i < text.length && text[i] !== ',' && text[i] !== '}') i++;
      const type = text.slice(t0, i).trim();
      if (text[i] !== ',') { out.errors.push(`{${head}, ${type}} needs branches`); if (text[i] === '}') i++; return; }
      i++;
      if (!/^[a-z_][\w]*$/.test(head)) out.errors.push(`bad variable "${head}"`);
      out.vars.add(head);
      out.uses.push({ base: head, kind: type });
      if (type !== 'plural' && type !== 'select') out.errors.push(`unknown type "${type}"`);
      const keys = [];
      for (;;) {
        while (i < text.length && /\s/.test(text[i])) i++;
        if (text[i] === '}') { i++; break; }
        const k0 = i; while (i < text.length && !/[\s{}]/.test(text[i])) i++;
        const key = text.slice(k0, i);
        while (i < text.length && /\s/.test(text[i])) i++;
        if (text[i] !== '{') { out.errors.push(`branch "${key}" of {${head}} has no {...}`); return; }
        i++;
        keys.push(key);
        parseMessage(depth + 1, type === 'plural');
        if (text[i] === '}') i++; else { out.errors.push(`branch "${key}" not closed`); return; }
      }
      if (!keys.includes('other')) out.errors.push(`{${head}, ${type}} has no "other" branch`);
      if (type === 'plural') for (const k of keys) if (!['zero', 'one', 'two', 'few', 'many', 'other'].includes(k) && !/^=\d+$/.test(k)) out.errors.push(`plural key "${k}"`);
      return;
    }
    if (text[i] !== '}') { out.errors.push(`placeholder "{${head}" not closed`); return; }
    i++;
    const m = head.match(/^([a-z_][\w]*)(?:\.([a-z_]+))?((?:\|[a-z]+)*)$/);
    if (!m) { out.errors.push(`bad placeholder "{${head}}"`); return; }
    out.vars.add(m[1]);
    out.uses.push({ base: m[1], form: m[2] || null, mods: m[3] ? m[3].slice(1).split('|') : [] });
  }
  parseMessage(0, false);
  return out;
}

// ---------------------------------------------------------------- pixel font metrics (art strings)
function loadPixelTables() {
  const cs = fs.readFileSync(path.join(ROOT, 'Assets', 'LegitEnough', 'Scripts', 'Game', 'Pixel', 'PixelGlyphs.cs'), 'utf8');
  const tables = {};
  for (const name of ['Tiny', 'Body', 'Stamp']) {
    const m = cs.match(new RegExp(`public static readonly string\\[\\] ${name} =\\s*\\{([\\s\\S]*?)\\n\\s*\\};`));
    const lits = [...m[1].matchAll(/"((?:[^"\\]|\\.)*)"/g)].map(x => JSON.parse('"' + x[1] + '"'));
    const glyphs = {};
    for (let k = 0; k + 1 < lits.length; k += 2) {
      const rows = lits[k + 1].split('|');
      let minX = 1e9, maxX = -1, width = 0;
      rows.forEach(r => { width = Math.max(width, r.length); [...r].forEach((c, x) => { if (c === '#') { minX = Math.min(minX, x); maxX = Math.max(maxX, x); } }); });
      glyphs[lits[k]] = { width, ink: maxX < 0 ? 0 : maxX - minX + 1 };
    }
    tables[name.toLowerCase()] = glyphs;
  }
  const fonts = {
    tiny: { g: tables.tiny, upper: true, prop: false, space: 2 },
    body: { g: tables.body, upper: false, prop: true, space: 3 },
    stamp: { g: tables.stamp, upper: true, prop: true, space: 3 },
  };
  return fonts;
}
// Fixed-width UI pieces (single line, no wrapping), measured from the USS/C# layout: font, size in
// px, room for the label in stage px. Labels are found by their English text. The same widths drive
// the design canvas (Tools/Loc/design/canvas/findings.js).
const UI_BUDGETS = [
  { what: 'title menu button', font: 'stamp', size: 36, px: 400, en: ['▶ PLAY DEMO', 'SETTINGS', 'ACHIEVEMENTS', 'CREDITS', 'WISHLIST ON STEAM', 'QUIT', '▶ NEW BUSINESS', '▶ CONTINUE', 'NEW BUSINESS'] },
  { what: 'pause menu button', font: 'stamp', size: 36, px: 384, en: ['RESUME', 'HANDBOOK', 'RESTART DEMO', 'NEW GAME', 'SAVE & QUIT'] },
  { what: 'computer sidebar', font: 'body', size: 24, px: 164, en: ['ORDERS', 'MESSAGES', 'OFFICIAL-ISH 98', 'CLIENTS', 'NEWS', 'SHOP'] },
  { what: 'settings label', font: 'stamp', size: 24, px: 300, en: ['VOLUME', 'MUSIC', 'FULLSCREEN', 'HINTS & TUTORIAL', 'HINTS', 'LANGUAGE'] },
  { what: 'editor field label (300 px column)', font: 'stamp', size: 24, px: 300, en: ['SURNAME', 'GIVEN NAMES', 'SEX', 'DATE OF BIRTH', 'PLACE OF BIRTH', 'HEIGHT (CM)', 'EYE COLOUR', 'DATE OF ISSUE', 'DATE OF EXPIRY', 'DOCUMENT NO.'] },
  { what: 'coach note header', font: 'stamp', size: 24, px: 300, en: ['NOTE FROM R.', 'THAT\'S THE JOB.'] },
  { what: 'coach step title', font: 'stamp', size: 24, px: 180, en: ['OPEN UP', 'THE DEAL', 'THE PHOTO', 'THE PAPERS', 'PRINT', 'HAND OVER', 'THE MAIL', 'THE SHOP'] },
];
// UI text: CJK glyphs are 12 font px wide (Fusion Pixel 12 px), Latin from the Legit tables; result in font px (12 per em).
function measureUi(font, s) {
  let w = 0, n = 0;
  for (const ch of s) {
    if (isWide(ch.codePointAt(0))) { w += 12; n++; continue; }
    w += measure(font, ch) + 1; n++;
  }
  return n ? w - 1 : 0;
}

function measure(font, s) {
  let w = 0, n = 0;
  for (let ch of s) {
    const cp = ch.codePointAt(0);
    if (isWide(cp)) { w += 8 + 1; n++; continue; } // assumed 8 px CJK bitmap + 1 px gap
    if (font.upper) ch = ch.toLocaleUpperCase('en');
    let g = font.g[ch];
    if (!g) { const d = ch.normalize('NFD')[0]; g = font.g[font.upper ? d.toUpperCase() : d] || font.g[ch.toUpperCase()] || font.g['?']; }
    const gw = ch === ' ' ? font.space : (!font.prop || /[0-9]/.test(ch) || !g.ink ? g.width : g.ink);
    w += gw + 1; n++;
  }
  return n ? w - 1 : 0;
}
function isWide(cp) {
  return (cp >= 0x1100 && cp <= 0x11ff) || (cp >= 0x2e80 && cp <= 0x9fff) || (cp >= 0xac00 && cp <= 0xd7af) ||
    (cp >= 0xf900 && cp <= 0xfaff) || (cp >= 0xff00 && cp <= 0xffef) || (cp >= 0x3000 && cp <= 0x303f);
}

// Expand a template into sample text for measuring: plural -> other branch, select -> first, vars -> sample.
const SAMPLE = { n: '12', pct: '40', day: '2', time: '14:30', money: '$1,200' };
function sampleText(t) {
  // Recursive expansion with balanced braces: plural -> "other" branch, select -> first branch.
  let i = 0;
  function msg(stopAtClose) {
    let out = '';
    while (i < t.length) {
      const c = t[i];
      if (c === '}' && stopAtClose) return out;
      if (c === '{') { i++; out += arg(); continue; }
      out += c; i++;
    }
    return out;
  }
  function arg() {
    const start = i;
    while (i < t.length && !/[},{]/.test(t[i])) i++;
    const head = t.slice(start, i).trim();
    if (t[i] === ',') {
      i++; while (i < t.length && t[i] !== ',' && t[i] !== '}') i++;
      if (t[i] === ',') i++;
      const branches = [];
      for (;;) {
        while (i < t.length && /\s/.test(t[i])) i++;
        if (t[i] === '}' || i >= t.length) { i++; break; }
        const k0 = i; while (i < t.length && !/[\s{}]/.test(t[i])) i++;
        const key = t.slice(k0, i);
        while (i < t.length && /\s/.test(t[i])) i++;
        if (t[i] !== '{') break;
        i++;
        const body = msg(true);
        i++;
        branches.push([key, body]);
      }
      const pick = branches.find(b => b[0] === 'other') || branches[0];
      return pick ? pick[1].replace(/#/g, SAMPLE[head] || '12') : '';
    }
    i++;
    const base = head.split(/[.|]/)[0];
    return SAMPLE[base] || 'XXXX';
  }
  return msg(false);
}

// ---------------------------------------------------------------- fonts the game draws with
function fontCoverage() {
  const f = p => readCmap(path.join(ROOT, p));
  const fusionDir = 'Tools/Trailer/fonts/fusion-pixel/';
  return {
    pixel: f('Assets/LegitEnough/Resources/LegitEnough/Fonts/LegitPixel.ttf'),
    stamp: f('Assets/LegitEnough/Resources/LegitEnough/Fonts/LegitStamp.ttf'),
    ja: f(fusionDir + 'fusion-pixel-12px-proportional-ja.otf'),
    ko: f(fusionDir + 'fusion-pixel-12px-proportional-ko.otf'),
    'zh-Hans': f(fusionDir + 'fusion-pixel-12px-proportional-zh_hans.otf'),
  };
}

// ---------------------------------------------------------------- check one language
function check(lang, fonts, pixel) {
  const file = path.join(__dirname, 'lang', lang + '.json');
  const errors = [], warns = [];
  if (!fs.existsSync(file)) return { errors: [`missing ${file}`], warns, stats: {} };
  let T;
  try { T = JSON.parse(fs.readFileSync(file, 'utf8')); } catch (e) { return { errors: [`${lang}.json is not valid JSON: ${e.message}`], warns, stats: {} }; }
  const strings = T.strings || {}, terms = T.terms || {};
  const ids = new Set(SRC.strings.map(e => e.id));
  for (const k of Object.keys(strings)) if (!ids.has(k)) errors.push(`unknown id ${k}`);
  const chars = new Map();
  const note = (s, id) => { for (const ch of s) { const cp = ch.codePointAt(0); if (cp < 0x20 && ch !== '\n') continue; if (!chars.has(ch)) chars.set(ch, id); } };
  let done = 0;
  for (const e of SRC.strings) {
    const t = strings[e.id];
    if (t == null || (typeof t === 'string' && !t.trim() && e.en.trim())) { errors.push(`${e.id} untranslated`); continue; }
    if (typeof t !== 'string') { errors.push(`${e.id} is not a string`); continue; }
    done++;
    note(sampleText(t).replace(/XXXX/g, ''), e.id);
    const a = analyze(t), s = analyze(e.en);
    for (const x of a.errors) errors.push(`${e.id} ${x}: ${t}`);
    // A placeholder may be used if the English uses it or the source declares it in "vars" (e.g. {m} in date templates).
    for (const v of a.vars) if (!s.vars.has(v) && !(e.vars && Object.prototype.hasOwnProperty.call(e.vars, v))) errors.push(`${e.id} unknown placeholder {${v}}: ${t}`);
    for (const v of s.vars) {
      if (a.vars.has(v)) continue;
      const kinds = s.uses.filter(u => u.base === v).map(u => u.kind);
      if (kinds.includes('select')) continue; // gender selects may be dropped
      errors.push(`${e.id} lost placeholder {${v}}: ${t}`);
    }
    for (const u of a.uses) if (u.form && !['country', 'item', 'city'].includes(u.base)) warns.push(`${e.id} form ".${u.form}" on {${u.base}} (only terms have forms)`);
    for (const u of a.uses) for (const m of u.mods || []) if (!['upper', 'cap'].includes(m)) errors.push(`${e.id} unknown modifier |${m}`);
    if (/^\s/.test(e.en) !== /^\s/.test(t) && !CJK.has(lang)) warns.push(`${e.id} leading space differs: ${JSON.stringify(t)}`);
    if ((e.en.match(/\n/g) || []).length !== (t.match(/\n/g) || []).length) warns.push(`${e.id} line breaks differ`);
    if (e.max && e.max.px && pixel) {
      const font = pixel[e.max.font];
      const sample = sampleText(t);
      const w = measure(font, sample);
      const budget = Math.max(e.max.px, measure(font, sampleText(e.en)));
      if (w > budget) warns.push(`${e.id} art text ${w}px > ${budget}px (${e.max.font}): ${sample}`);
    }
  }
  // fixed-width UI labels
  if (pixel) {
    for (const b of UI_BUDGETS) {
      for (const en of b.en) {
        const e = SRC.strings.find(x => x.en === en && !x.ctx) || SRC.strings.find(x => x.en === en);
        if (!e || strings[e.id] == null) continue;
        const text = sampleText(strings[e.id]);
        const w = Math.round(measureUi(pixel[b.font], text) * b.size / 12);
        if (w > b.px) warns.push(`${e.id} ${b.what}: ${w}px > ${b.px}px at ${b.size}px: ${text}`);
      }
    }
  }
  // terms
  for (const term of SRC.terms) {
    const tt = terms[term.id];
    if (!tt) { errors.push(`term ${term.id} missing`); continue; }
    for (const f of Object.keys(term.forms)) {
      if (!tt[f] || !String(tt[f]).trim()) errors.push(`term ${term.id}.${f} missing`);
      else note(String(tt[f]), term.id + '.' + f);
    }
    if (tt.short && pixel) { const w = measure(pixel.tiny, String(tt.short)); if (w > 23) warns.push(`term ${term.id}.short ${w}px > 23px: ${tt.short}`); }
    if (tt.cal && pixel) { const w = measure(pixel.tiny, String(tt.cal)); if (w > 22) warns.push(`term ${term.id}.cal ${w}px > 22px: ${tt.cal}`); }
  }
  for (const k of Object.keys(terms)) if (!SRC.terms.find(t => t.id === k)) errors.push(`unknown term ${k}`);
  // meta
  const meta = T.meta || {};
  for (const k of ['money', 'group', 'decimal', 'percent']) if (meta[k] == null) errors.push(`meta.${k} missing`);
  // glyph coverage
  const missing = { pixel: [], stamp: [], cjk: [] };
  if (fonts) {
    for (const [ch, id] of chars) {
      const cp = ch.codePointAt(0);
      if (ch === '\n') continue;
      if (CJK.has(lang)) {
        if (!fonts.pixel.has(cp) && !fonts[lang].has(cp)) missing.cjk.push(`${ch} U+${cp.toString(16).toUpperCase().padStart(4, '0')} (${id})`);
      } else {
        if (!fonts.pixel.has(cp)) missing.pixel.push(`${ch} U+${cp.toString(16).toUpperCase().padStart(4, '0')} (${id})`);
        if (!fonts.stamp.has(cp) && !(ch.toLowerCase() !== ch && false)) missing.stamp.push(`${ch} U+${cp.toString(16).toUpperCase().padStart(4, '0')} (${id})`);
      }
    }
  }
  return { errors, warns, missing, stats: { done, total: SRC.strings.length, chars: chars.size } };
}

function main() {
  const arg = process.argv[2];
  if (!arg) { console.log('usage: node Tools/Loc/check.js <lang|all>'); process.exit(2); }
  const langs = arg === 'all' ? LANGS : [arg];
  let fonts = null, pixel = null;
  try { fonts = fontCoverage(); } catch (e) { console.log('(font coverage skipped: ' + e.message + ')'); }
  try { pixel = loadPixelTables(); } catch (e) { console.log('(pixel widths skipped: ' + e.message + ')'); }
  let bad = false;
  for (const l of langs) {
    const r = check(l, fonts, pixel);
    console.log(`\n=== ${l}: ${r.stats.done || 0}/${r.stats.total || SRC.strings.length} strings, ${r.errors.length} errors, ${r.warns.length} warnings`);
    for (const e of r.errors.slice(0, 60)) console.log('  ERROR ' + e);
    if (r.errors.length > 60) console.log(`  ... ${r.errors.length - 60} more errors`);
    for (const w of r.warns.slice(0, 40)) console.log('  warn  ' + w);
    if (r.warns.length > 40) console.log(`  ... ${r.warns.length - 40} more warnings`);
    if (r.missing) {
      if (r.missing.pixel.length) console.log('  glyphs missing in LegitPixel: ' + r.missing.pixel.join(', '));
      if (r.missing.stamp.length) console.log('  glyphs missing in LegitStamp: ' + r.missing.stamp.slice(0, 40).join(', ') + (r.missing.stamp.length > 40 ? ` ... (${r.missing.stamp.length})` : ''));
      if (r.missing.cjk.length) console.log('  glyphs missing in Fusion Pixel 12px: ' + r.missing.cjk.join(', '));
    }
    if (r.errors.length) bad = true;
  }
  process.exit(bad ? 1 : 0);
}

module.exports = { analyze, sampleText, measure, loadPixelTables, isWide };
if (require.main === module) main();
