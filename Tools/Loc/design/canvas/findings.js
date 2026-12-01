// Layout findings across all languages: which fixed-width UI pieces overflow, and how much the
// wrapping boxes grow. Uses the real pixel-font metrics (Legit Pixel / Stamp, CJK at 12 px).
//   node findings.js            → prints a report and writes findings.json
'use strict';
const fs = require('fs');
const path = require('path');
const L = require('./lib');
const { LANGS, DATA, widthFontPx, SRC } = L;

const enOf = id => SRC.strings.find(e => e.id === id).en;
function textOf(lang, id) {
  const s = lang === 'en' ? enOf(id) : (DATA[lang] && DATA[lang].strings[id]);
  if (s == null) return null;
  // sample values for placeholders, "other" plural branch
  return L.format(lang, s, { n: 12, money: 1200, pct: 40, day: 2, time: '14:30', name: 'Samir', country: 'FR', item: 'FR.passport', city: 'Lyon', gender: 'male', got: 5, total: 12, order: 3, when: 'Today', when_lc: 'today', urgency: '', delta: '+3', dir: 'LEFT', color: 'WHITE', range: '60-70%', min: '60%', max: '70%' });
}
const ids = en => SRC.strings.filter(e => e.en === en).map(e => e.id);
const one = (en, ctx) => L.idOf(en, ctx || '');

// Single-line pieces: [label, ids, font, size(px), budget(px)]
const SINGLE = [
  ['Title menu buttons (Stamp 36, 400 px)', ['▶ PLAY DEMO', 'SETTINGS', 'ACHIEVEMENTS', 'CREDITS', 'WISHLIST ON STEAM', 'QUIT', '▶ NEW BUSINESS'].map(x => one(x)), 'stamp', 36, 400],
  ['Computer sidebar (Pixel 24, 164 px)', ['ORDERS', 'MESSAGES', 'OFFICIAL-ISH 98', 'CLIENTS', 'NEWS', 'SHOP'].map(x => one(x)), 'body', 24, 164],
  ['Editor field labels (Stamp 24, 300 px column)', ['SURNAME', 'GIVEN NAMES', 'SEX', 'DATE OF BIRTH', 'PLACE OF BIRTH', 'HEIGHT (CM)', 'EYE COLOUR', 'DATE OF ISSUE', 'DATE OF EXPIRY', 'DOCUMENT NO.'].map(x => one(x)), 'stamp', 24, 300],
  ['Settings labels (Stamp 24, 300 px)', ['VOLUME', 'MUSIC', 'FULLSCREEN', 'HINTS & TUTORIAL', 'HINTS', 'LANGUAGE'].map(x => one(x)), 'stamp', 24, 300],
  ['Pause menu (Stamp 36, 384 px)', ['RESUME', 'HANDBOOK', 'SETTINGS', 'ACHIEVEMENTS', 'RESTART DEMO', 'NEW GAME', 'QUIT', 'SAVE & QUIT'].map(x => one(x)), 'stamp', 36, 384],
  ['Camera SAY buttons (Stamp 24, ~300 px)', ['LOOK AT THE CAMERA', 'STOP SMILING', 'OPEN YOUR EYES', 'HOLD STILL', 'GLASSES OFF', 'HAT OFF', 'RELAX YOUR FACE'].map(x => one(x)), 'stamp', 24, 300],
  ['Camera side buttons (Stamp 24, ~300 px)', ['HANDBOOK (H)', 'STEP AWAY (ESC)', 'DONE - THANK YOU', 'SHUTTER', 'KEPT PHOTOS'].map(x => one(x)), 'stamp', 24, 300],
  ['Review and crop buttons (Stamp 24, natural width in an 880 px row; flag over 300 px)', ['RETAKE', 'CROP', 'KEEP', 'GUIDES: ON', 'GUIDES: OFF', 'RESET', 'BACK', 'DONE'].map(x => one(x)), 'stamp', 24, 300],
  ['Coach step titles (Stamp 24, ~180 px)', ['OPEN UP', 'THE DEAL', 'THE PHOTO', 'THE PAPERS', 'PRINT', 'HAND OVER', 'THE MAIL', 'THE SHOP'].map(x => one(x)), 'stamp', 24, 180],
  ['Coach header (Stamp 24, ~300 px)', ['NOTE FROM R.', 'THAT\'S THE JOB.'].map(x => one(x)), 'stamp', 24, 300],
];
// Wrapping boxes: [label, ids, font, size, width] → line counts vs English
const WRAP = [
  ['Coach note text (Pixel 24, 394 px)', SRC.strings.filter(e => e.id.startsWith('coach.')).map(e => e.id), 'body', 24, 394],
  ['Hint line (Pixel 24, 1032 px)', SRC.strings.filter(e => e.id.startsWith('shop.') && e.en.length > 60).map(e => e.id), 'body', 24, 1032],
  ['Toast (Pixel 24, 504 px)', SRC.strings.filter(e => /Toast/.test(e.context)).map(e => e.id), 'body', 24, 504],
  ['Speech bubble (Pixel 24, 568 px)', SRC.strings.filter(e => e.id.startsWith('line.')).map(e => e.id), 'body', 24, 568],
];

function lines(text, font, size, width) {
  const scale = size / 12, max = width / scale;
  const cjk = [...text].some(ch => L.isWide(ch.codePointAt(0)));
  const tokens = cjk ? tokenizeCJK(text) : text.split(/(\s+)/);
  let n = 1, cur = 0;
  for (const t of tokens) {
    if (/^\s+$/.test(t)) { cur += widthFontPx(font, ' '); continue; }
    const w = widthFontPx(font, t);
    if (cur + w > max && cur > 0) { n++; cur = w; } else cur += w;
  }
  return n;
}
function tokenizeCJK(s) {
  // Break between CJK characters; keep Latin words and closing punctuation together.
  const out = []; let buf = '';
  const noStart = /[、。，．！？」』）〉》】…ー々〜：；!?,.)]/;
  for (const ch of s) {
    if (L.isWide(ch.codePointAt(0))) {
      if (noStart.test(ch) && out.length) { out[out.length - 1] += ch; continue; }
      if (buf) { out.push(buf); buf = ''; }
      out.push(ch);
    } else if (ch === ' ') { if (buf) out.push(buf); buf = ''; out.push(' '); }
    else buf += ch;
  }
  if (buf) out.push(buf);
  return out;
}

const report = { single: [], wrap: [] };
for (const [label, list, font, size, budget] of SINGLE) {
  const rows = [];
  for (const l of LANGS) {
    if (!DATA[l.code]) continue;
    for (const id of list) {
      const t = textOf(l.code, id);
      if (t == null) continue;
      const w = Math.round(widthFontPx(font, t) * size / 12);
      if (w > budget) rows.push({ lang: l.code, id, text: t, width: w, over: w - budget });
    }
  }
  report.single.push({ label, overflow: rows });
}
for (const [label, list, font, size, width] of WRAP) {
  const per = {};
  for (const l of LANGS) {
    if (!DATA[l.code]) continue;
    let total = 0, worst = 0, worstId = null, cnt = 0;
    for (const id of list) {
      const t = textOf(l.code, id); if (t == null) continue;
      const n = lines(t, font, size, width); total += n; cnt++;
      if (n > worst) { worst = n; worstId = id; }
    }
    per[l.code] = { avgLines: cnt ? +(total / cnt).toFixed(2) : null, worst, worstId };
  }
  report.wrap.push({ label, per });
}

fs.writeFileSync(path.join(__dirname, 'findings.json'), JSON.stringify(report, null, 1));
for (const s of report.single) {
  console.log(`\n## ${s.label}: ${s.overflow.length ? s.overflow.length + ' overflow' : 'all fit'}`);
  for (const r of s.overflow.slice(0, 30)) console.log(`  ${r.lang.padEnd(7)} +${String(r.over).padStart(3)} px  ${r.text}`);
}
for (const w of report.wrap) {
  console.log(`\n## ${w.label}`);
  for (const [lang, v] of Object.entries(w.per)) console.log(`  ${lang.padEnd(7)} avg ${v.avgLines} lines, worst ${v.worst} (${v.worstId})`);
}
