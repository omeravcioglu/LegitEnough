// Shared data + formatter for the localization design canvas generator.
'use strict';
const fs = require('fs');
const path = require('path');

const ROOT = path.resolve(__dirname, '..', '..', '..', '..');
const LOC = path.join(ROOT, 'Tools', 'Loc');
const SRC = JSON.parse(fs.readFileSync(path.join(LOC, 'source.json'), 'utf8'));

const ASSET = {
  pixel: '/_blob/bdae93029d064c69d48fac1b01ce19a7',
  stamp: '/_blob/36db1a26f1aea43de0ad254568467759',
  ja: '/_blob/8025560e55a3ddc4c488b2f4fff82bc7',
  ko: '/_blob/5b728f01f7b0c723e3bc6b265de4f06c',
  zh: '/_blob/0ad087cf135526c8caff9204e9dd67c6',
  logo: '/_blob/005c59923f90513da16cdb26b6d6685a',
};

const LANGS = [
  { code: 'en', autonym: 'English', english: 'English', steam: 'English', script: 'Latin', cjk: null, html: 'en' },
  { code: 'tr', autonym: 'Türkçe', english: 'Turkish', steam: 'Turkish', script: 'Latin', cjk: null, html: 'tr' },
  { code: 'de', autonym: 'Deutsch', english: 'German', steam: 'German', script: 'Latin', cjk: null, html: 'de' },
  { code: 'fr', autonym: 'Français', english: 'French', steam: 'French', script: 'Latin', cjk: null, html: 'fr' },
  { code: 'es', autonym: 'Español', english: 'Spanish', steam: 'Spanish - Spain and Spanish - Latin America', script: 'Latin', cjk: null, html: 'es' },
  { code: 'ja', autonym: '日本語', english: 'Japanese', steam: 'Japanese', script: 'Kana + Kanji', cjk: 'ja', html: 'ja' },
  { code: 'ko', autonym: '한국어', english: 'Korean', steam: 'Korean', script: 'Hangul', cjk: 'ko', html: 'ko' },
  { code: 'zh-Hans', autonym: '简体中文', english: 'Simplified Chinese', steam: 'Simplified Chinese', script: 'Hanzi (simplified)', cjk: 'zh', html: 'zh-Hans' },
];

function loadLang(code) {
  if (code === 'en') {
    const strings = {}; for (const e of SRC.strings) strings[e.id] = e.en;
    const terms = {}; for (const t of SRC.terms) terms[t.id] = t.forms;
    return { strings, terms, meta: { money: '${n}', group: ',', decimal: '.', percent: '{n}%', sentenceJoin: ' ' }, complete: true };
  }
  const f = path.join(LOC, 'lang', code + '.json');
  if (!fs.existsSync(f)) return null;
  try {
    const j = JSON.parse(fs.readFileSync(f, 'utf8'));
    const n = Object.keys(j.strings || {}).length;
    j.complete = n >= SRC.strings.length;
    return j;
  } catch (e) { return null; }
}
const DATA = {}; for (const l of LANGS) DATA[l.code] = loadLang(l.code);

const byEn = new Map();
for (const e of SRC.strings) {
  const k = (e.ctx || '') + '|' + e.en;
  if (!byEn.has(k)) byEn.set(k, e.id);
}
function idOf(en, ctx = '') {
  const id = byEn.get(ctx + '|' + en);
  if (!id) throw new Error('No source string: ' + (ctx ? ctx + '|' : '') + en);
  return id;
}

// ---------------------------------------------------------------- formatter (mirrors the planned runtime Loc)
function pluralCat(lang, n) {
  if (['ja', 'ko', 'zh-Hans'].includes(lang)) return 'other';
  if (lang === 'fr') return (n === 0 || n === 1) ? 'one' : 'other';
  return n === 1 ? 'one' : 'other';
}
function upper(lang, s) {
  if (lang === 'tr') s = s.replace(/i/g, 'İ').replace(/ı/g, 'I');
  return s.toUpperCase();
}
function cap(lang, s) { if (!s) return s; return upper(lang, s[0]) + s.slice(1); }
function groupNum(lang, n) {
  const meta = (DATA[lang] && DATA[lang].meta) || DATA.en.meta;
  const g = meta.group == null ? ',' : meta.group;
  const neg = n < 0; const s = String(Math.abs(n));
  let out = ''; for (let i = 0; i < s.length; i++) { if (i && (s.length - i) % 3 === 0) out += g; out += s[i]; }
  return (neg ? '-' : '') + out;
}
function money(lang, n) {
  const meta = (DATA[lang] && DATA[lang].meta) || DATA.en.meta;
  return (meta.money || '${n}').replace('{n}', groupNum(lang, n));
}
const TERMKIND = { country: 'country', item: 'item', city: 'city' };
const DEFAULT_FORM = { country: 'name', item: 'bare', city: 'name' };
const SRCTERMS = {}; for (const t of SRC.terms) SRCTERMS[t.id] = t.forms;

function termForm(lang, id, form) {
  const T = DATA[lang];
  const t = (T && T.terms && T.terms[id]) || SRCTERMS[id];
  if (!t) return '?' + id;
  return t[form] != null ? t[form] : (SRCTERMS[id] || {})[form];
}

function format(lang, template, vars = {}) {
  let i = 0; const t = template;
  function msg(stop) {
    let out = '';
    while (i < t.length) {
      const c = t[i];
      if (c === '}' && stop) return out;
      if (c === '{') { i++; out += arg(); continue; }
      out += c; i++;
    }
    return out;
  }
  function arg() {
    const s0 = i;
    while (i < t.length && !/[},{]/.test(t[i])) i++;
    const head = t.slice(s0, i).trim();
    if (t[i] === ',') {
      i++; const t0 = i; while (i < t.length && t[i] !== ',' && t[i] !== '}') i++;
      const type = t.slice(t0, i).trim(); if (t[i] === ',') i++;
      const branches = {};
      for (;;) {
        while (i < t.length && /\s/.test(t[i])) i++;
        if (t[i] === '}' || i >= t.length) { i++; break; }
        const k0 = i; while (i < t.length && !/[\s{}]/.test(t[i])) i++;
        const key = t.slice(k0, i);
        while (i < t.length && /\s/.test(t[i])) i++;
        if (t[i] !== '{') break; i++;
        branches[key] = msg(true); i++;
      }
      const v = vars[head];
      let pick;
      if (type === 'plural') pick = branches['=' + v] ?? branches[pluralCat(lang, Number(v))] ?? branches.other ?? '';
      else pick = branches[v] ?? branches.other ?? '';
      return type === 'plural' ? pick.replace(/#/g, groupNum(lang, Number(v))) : pick;
    }
    i++;
    const [base, ...mods] = head.split('|');
    const [name, form] = base.split('.');
    let v;
    if (TERMKIND[name] && vars[name] != null) v = termForm(lang, `${TERMKIND[name]}.${vars[name]}`, form || DEFAULT_FORM[name]);
    else if (name === 'money' && typeof vars.money === 'number') v = money(lang, vars.money);
    else v = vars[name];
    if (v == null) v = '{' + head + '}';
    v = String(v);
    for (const m of mods) v = m === 'upper' ? upper(lang, v) : m === 'cap' ? cap(lang, v) : v;
    return v;
  }
  let out = msg(false);
  if (lang === 'ko') out = josa(out);
  if (lang === 'fr') out = out.replace(/ ([;:!?»])/g, '\u202f$1').replace(/« /g, '«\u202f');
  return out;
}
// Korean particles: "(이)가" etc. resolved after a Hangul syllable, kept combined otherwise.
function josa(s) {
  const pairs = { '(이)가': ['이', '가'], '(을)를': ['을', '를'], '(은)는': ['은', '는'], '(과)와': ['과', '와'], '(으)로': ['으로', '로'], '(이)라': ['이라', '라'], '(이)나': ['이나', '나'] };
  return s.replace(/([\s\S])(\((?:이|을|은|과|으)\)(?:가|를|는|와|로|라|나))/g, (m, prev, p) => {
    const code = prev.charCodeAt(0);
    if (code < 0xac00 || code > 0xd7a3 || !pairs[p]) return m;
    const jong = (code - 0xac00) % 28;
    const has = p === '(으)로' ? (jong !== 0 && jong !== 8) : jong !== 0;
    return prev + (has ? pairs[p][0] : pairs[p][1]);
  });
}

// Translated text for an English source string (or null if that language isn't in yet).
function tr(lang, en, vars, ctx = '') {
  const id = idOf(en, ctx);
  const T = DATA[lang];
  if (!T) return null;
  const s = T.strings[id];
  if (s == null) return null;
  return format(lang, s, vars);
}

// ---------------------------------------------------------------- pixel-font metrics for fit checks
function loadTables() {
  const fontsJs = require(path.join(__dirname, '..', 'fontgen', 'fonts.js'));
  const lib = require(path.join(__dirname, '..', 'fontgen', 'lib.js'));
  return { BODY: fontsJs.BODY, STAMP: fontsJs.STAMP, TINY: lib.FR, bitmap: fontsJs.bitmap };
}
let TABLES = null;
function tables() { return TABLES || (TABLES = loadTables()); }
function isWide(cp) {
  return (cp >= 0x1100 && cp <= 0x11ff) || (cp >= 0x2e80 && cp <= 0x9fff) || (cp >= 0xac00 && cp <= 0xd7af) ||
    (cp >= 0xf900 && cp <= 0xfaff) || (cp >= 0xff00 && cp <= 0xffef) || (cp >= 0x3000 && cp <= 0x303f);
}
// Width in font pixels (12 per em) of a string set in Legit Pixel / Legit Stamp, CJK falling back to a 12 px font.
function widthFontPx(fontName, s) {
  const tb = tables();
  const table = fontName === 'stamp' ? tb.STAMP : tb.BODY;
  let w = 0;
  for (let ch of s) {
    const cp = ch.codePointAt(0);
    if (isWide(cp)) { w += 12; continue; }
    if (ch === ' ' || ch === '\u00a0') { w += 4; continue; }
    if (ch === '\u202f') { w += 3; continue; }
    if (fontName === 'stamp' && /[a-zà-ÿıœæ]/.test(ch)) ch = ch === 'ı' ? 'I' : ch === 'ß' ? 'ß' : ch.toUpperCase();
    let spec = table[ch];
    if (!spec) {
      const d = ch.normalize('NFD')[0];
      spec = table[d] || table[d.toUpperCase()];
    }
    if (!spec) { w += 6; continue; }
    const rows = spec.split('|');
    let minX = 99, maxX = -1, width = 0;
    rows.forEach(r => { width = Math.max(width, r.length); [...r].forEach((c, x) => { if (c === '#') { minX = Math.min(minX, x); maxX = Math.max(maxX, x); } }); });
    const fixed = /[0-9]/.test(ch) || maxX < 0;
    w += (fixed ? width : maxX - minX + 1) + 1;
  }
  return w;
}

function esc(s) { return String(s).replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;'); }

module.exports = { ROOT, LOC, SRC, ASSET, LANGS, DATA, idOf, tr, format, money, upper, termForm, widthFontPx, tables, esc, isWide };
