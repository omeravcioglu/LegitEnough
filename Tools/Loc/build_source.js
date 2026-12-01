// One-off migration step: turns the game's inline C# strings into Tools/Loc/source.json,
// the table every translation is keyed on.
//
//   node Tools/Loc/build_source.js            (from the project root)
//
// It lexes Assets/LegitEnough/Scripts, keeps player-facing literals, applies the rewrites in
// overrides.js (named placeholders, sentences rebuilt from fragments, plurals, gender) and appends
// the extra strings and terms from extras.js. IDs already in source.json are kept, so re-running
// it never reshuffles keys that translations point at.
'use strict';
const fs = require('fs');
const path = require('path');
const { lexFile } = require('./lex');
const { OVERRIDES } = require('./overrides');
const { EXTRAS, TERMS } = require('./extras');

const ROOT = path.resolve(__dirname, '..', '..');
const SCRIPTS = path.join(ROOT, 'Assets', 'LegitEnough', 'Scripts');
const PROBLEMS = [];
const OUT = process.env.LOC_OUT || path.join(__dirname, 'source.json');
const PREV = path.join(__dirname, 'source.json');

// ---------------------------------------------------------------- file groups (id prefixes)
const GROUPS = [
  ['Sim/Content/Lines.cs', 'line', 'Customer speech bubble'],
  ['Sim/Content/MessageTemplates.cs', 'mail', 'E-mail in the computer\'s MESSAGES app'],
  ['Sim/Content/DemoCast.cs', 'demo', 'Scripted demo Day 2 (clients Elif, Kenji, Viktor, Anja; R.\'s message)'],
  ['Sim/Content/StoryCast.cs', 'story', 'Story arc: Samir (Day 1 tutorial customer) and his brother Youssef'],
  ['Sim/Content/Countries.cs', 'country', 'Handbook: R.\'s scribbled note for a country'],
  ['Sim/Content/Handbook.cs', 'hb', 'Country handbook (binder) page'],
  ['Sim/Content/Labels.cs', 'label', 'Value label (shown in the editor, handbook, camera)'],
  ['Sim/Content/Equipment.cs', 'equip', 'Equipment in the computer\'s SHOP app'],
  ['Sim/Business/News.cs', 'news', 'Newspaper in the computer\'s NEWS app'],
  ['Sim/Business/Standing.cs', 'standing', 'Reputation tier / heat level name'],
  ['Sim/Achievements/AchievementCatalog.cs', 'ach', 'Achievement'],
  ['Sim/Core/Time.cs', 'time', 'Date / time words'],
  ['Sim/Customers/CustomerGenerator.cs', 'sheet', 'Client sheet (form the customer fills in by hand)'],
  ['Sim/GameSession', 'sim', 'Game message'],
  ['Sim/Photo/', 'photo', 'Customer speech bubble during the photo'],
  ['Game/Tutorial/TutorialCoach.cs', 'coach', 'R.\'s sticky note (tutorial coach, terse and dry)'],
  ['Game/Computer/ComputerView.cs', 'pc', 'Computer screen (OFFICIAL-ISH OS)'],
  ['Game/Photo/ReviewView.cs', 'review', 'Photo review / CROP screen'],
  ['Game/Photo/CameraView.cs', 'camera', 'Camera screen'],
  ['Game/Day/DayViews.cs', 'day', 'Day start / day report / pause'],
  ['Game/Day/DemoEndView.cs', 'end', 'Demo end screen'],
  ['Game/Day/TitleView.cs', 'title', 'Title menu'],
  ['Game/Day/SettingsView.cs', 'settings', 'Settings screen'],
  ['Game/Paper/HandbookView.cs', 'hbv', 'Country handbook (binder) screen'],
  ['Game/Paper/Papers.cs', 'paper', 'Client sheet / printer tray / confirm dialog'],
  ['Game/Paper/PassportView.cs', 'passport', 'Bound passport booklet view'],
  ['Game/Paper/DataPageView.cs', 'datapage', 'Passport data page'],
  ['Game/Shop/ShopView.cs', 'shop', 'Shop floor (hint line, tooltips, dialogs)'],
  ['Game/Boot/GameRoot.cs', 'root', 'Toast notification'],
  ['Game/Achievements/', 'achui', 'Achievements screen / toast'],
  ['Game/Save/', 'save', 'Saving and loading (title screen, pause menu)'],
  ['Sim/Save/', 'save', 'Saving and loading (title screen, pause menu)'],
  ['Game/Pixel/', 'art', 'Text painted into the pixel art'],
];
function groupOf(file) {
  for (const [prefix, id, ctx] of GROUPS) if (file.startsWith(prefix)) return { id, ctx };
  return null;
}

// ---------------------------------------------------------------- what is never text
function skipReason(t) {
  const s = t.text, b = t.before;
  if (/PixelGlyphs\.cs$/.test(t.file)) return 'glyphs';
  if (/^(Platform|Game\/Day\/DevLineupView|Game\/Boot\/StoreLinks|Game\/Boot\/GameLog|Game\/Boot\/GamePlatform)/.test(t.file)) return 'not shown';
  if (!s.trim()) return 'blank';
  if (/^#[0-9a-fA-F]{3,8}$/.test(s)) return 'color';
  if (/^[.#*+=~@%&|oOxXwWkKbBrRgGyYsSdDlLhHcCpP0-9:,-]+$/.test(s) && /[.#]/.test(s) && !/\s/.test(s) && s.length >= 3 && !/[a-z]{4,}/.test(s)) return 'pixel rows';
  if (/(AchievementArt|DemoArt)\.cs$/.test(t.file) && !/\s/.test(s) && s.length >= 7 && /^[A-Za-z.#]+$/.test(s) && /\./.test(s)) return 'pixel rows';
  if (/(AchievementArt|DemoArt)\.cs$/.test(t.file) && /^[A-Za-z.#]{7,}$/.test(s) && /^[XxRDhbdo.#]+$/.test(s)) return 'pixel rows';
  if (s.split(/\s+/).filter(Boolean).every(w => /^(le|unity)-[\w-]+$/.test(w))) return 'uss';
  if (/^[\w.\-]+\/[\w.\-\/]+$/.test(s)) return 'path';
  if (/^[0#,.:yMdHhms\-\/ ]+$/.test(s) && /[0#yMdHhms]/.test(s) && s.length <= 12) return 'format';
  if (/^[dMyHhmsft ,.:\/-]+$/.test(s) && /(dddd|MMMM|MMM|yyyy|HH|mm)/.test(s)) return 'format';
  if (/^[A-Z][A-Za-z0-9]*(\.[A-Z][A-Za-z0-9]*)+$/.test(s)) return 'dotted id';
  if (/(Debug\.Log|throw new|Assert|PlayerPrefs|Resources\.Load|GetType|nameof|Shader\.Find|AddComponent|\.Q<|\.Q\(|Query|\[Tooltip)/.test(b)) return 'code';
  if (/(\.name\s*=|name\s*:|ClassName|EnableInClassList|AddToClassList|RemoveFromClassList|ToggleInClassList|Toggle\()/.test(b.slice(-40))) return 'element name';
  if (/override string ToString|ToString\(\) =>/.test(b)) return 'debug ToString';
  if (/^[a-z][a-z0-9_.:\-]*$/.test(s) && s.length < 40) return 'id';
  if (/^[A-Z][A-Z0-9_]*_[A-Z0-9_]+$/.test(s)) return 'id';
  if (/^le\./.test(s)) return 'prefs';
  if (/^[^A-Za-z]*$/.test(s)) return 'symbols';
  if (/NamePools\.cs$/.test(t.file)) return 'names (terms cover the cities)';
  if (/AchievementArt\.cs$/.test(t.file)) return 'badge pixel rows and glyph keys';
  if (/TitleView\.cs$/.test(t.file) && /software|MIT License|MERCHANTABILITY|COPYRIGHT HOLDERS/i.test(s)) return 'third-party license (stays English)';
  // Save code is mostly serialization keys and developer diagnostics: only strings kept by an
  // override (the messages players see) come through.
  if (/^(Sim|Game)\/Save\//.test(t.file)) return 'save internals (whitelisted in overrides.js)';
  if (/^[a-z]+[A-Z][A-Za-z0-9]*$/.test(s)) return 'camelCase id';
  return null;
}

// ---------------------------------------------------------------- context per call site
function callContext(t, group) {
  const b = t.before;
  // Most specific first: a confirm dialog opened from a button's lambda is not a button label.
  if (/ConfirmView\(\s*_?[gG]ame,\s*$/.test(b)) return 'Confirm dialog title';
  if (/ConfirmView\(\s*_?[gG]ame,\s*"[^"]*",\s*$/.test(b)) return 'Confirm dialog text';
  if (/(^|[^A-Za-z])Headline\s*=\s*$/.test(b)) return 'Newspaper headline (caps)';
  if (/(^|[^A-Za-z])Body\s*=\s*$/.test(b)) return 'Newspaper article text (one short line under the headline)';
  if (/Ui\.Btn\(|LockedButton\(|_?\w*Btn\s*=\s*Ui\.Btn\(/.test(b.slice(-60))) return 'Button';
  if (/Toasts\??\.Show\(/.test(b)) return 'Toast notification (one line at the top of the screen)';
  if (/tooltip\s*=/.test(b)) return 'Hover tooltip';
  if (/Section\(/.test(b)) return 'Section heading';
  if (/Line\((card|page),\s*$/.test(b)) return 'Report row label';
  if (/\.Note\(/.test(b)) return 'Handbook note (handwritten)';
  if (/\bSay\(/.test(b)) return 'Speech bubble';
  if (/new SlipLine\(\s*$/.test(b)) return 'Client sheet field label (handwritten form)';
  if (/(\bb|plate|stamp)\.(Text|TextCentered)\(|Tape\(|Stamp\(|Frame\(/.test(b)) return 'Painted in pixel art';
  return null;
}

// ---------------------------------------------------------------- build
function walk(dir, out = []) {
  for (const f of fs.readdirSync(dir)) {
    const p = path.join(dir, f);
    if (fs.statSync(p).isDirectory()) walk(p, out);
    else if (f.endsWith('.cs')) out.push(p);
  }
  return out;
}

function main() {
  const prev = fs.existsSync(PREV) ? JSON.parse(fs.readFileSync(PREV, 'utf8')) : { strings: [] };
  const prevIdByKey = new Map(prev.strings.map(e => [keyOf(e), e.id]));
  const usedIds = new Set(prev.strings.map(e => e.id));

  const literals = [];
  for (const p of walk(SCRIPTS)) {
    const src = fs.readFileSync(p, 'utf8');
    const file = path.relative(SCRIPTS, p).split(path.sep).join('/');
    for (const t of lexFile(src)) {
      const ls = src.lastIndexOf('\n', t.pos - 1) + 1;
      t.before = src.slice(Math.max(ls, t.pos - 140), t.pos).replace(/\s+/g, ' ').trim();
      t.file = file;
      literals.push(t);
    }
  }

  const ovIndex = new Map();
  for (const o of OVERRIDES) {
    const k = o.f + '\u0000' + o.t;
    if (!ovIndex.has(k)) ovIndex.set(k, []);
    ovIndex.get(k).push(o);
  }
  const usedOv = new Set();

  const entries = new Map(); // key -> entry
  const dropped = [];
  for (const t of literals) {
    const g = groupOf(t.file);
    const cands = [...ovIndex.entries()].filter(([k]) => {
      const [f, tx] = k.split('\u0000');
      return t.file.endsWith(f) && tx === t.text;
    });
    let ov = null;
    if (cands.length) {
      const list = cands[0][1];
      ov = list.find(o => o.line === t.line) || list.find(o => o.line == null) || null;
      if (ov) usedOv.add(ov);
    }
    if (ov && ov.drop) { dropped.push({ where: t.file + ':' + t.line, text: t.text, why: ov.drop }); continue; }
    if (!ov) {
      const r = skipReason(t);
      if (r) continue;
      if (!g) {
        // A new folder or file (e.g. wave-2 content) must get a GROUPS entry, never be skipped silently.
        const msg = `No group for ${t.file}:${t.line} (add it to GROUPS): ${JSON.stringify(t.text)}`;
        if (process.env.LOC_LENIENT) { PROBLEMS.push(msg); continue; }
        throw new Error(msg);
      }
      if (t.holes.length) {
        // Every interpolated string must be rewritten explicitly with named placeholders.
        const msg = `No override for interpolated string ${t.file}:${t.line}: ${JSON.stringify(t.text)} ⟨${t.holes.join(' | ')}⟩`;
        if (process.env.LOC_LENIENT) { PROBLEMS.push(msg); continue; }
        throw new Error(msg);
      }
      if (/^\s|\s$/.test(t.text) && t.text.trim().length) {
        const msg = `Fragment with edge spaces needs an override ${t.file}:${t.line}: ${JSON.stringify(t.text)}`;
        if (process.env.LOC_LENIENT) { PROBLEMS.push(msg); continue; }
        throw new Error(msg);
      }
    }
    if (!g) throw new Error('No group for ' + t.file);
    const en = ov && ov.en != null ? ov.en : t.text;
    const e = {
      en,
      ctxKey: ov && ov.ctx || '',
      group: g.id,
      context: [g.ctx, (ov && ov.context) || callContext(t, g)].filter(Boolean).join(' · '),
      where: [t.file + ':' + t.line],
    };
    if (ov && ov.vars) e.vars = ov.vars;
    if (ov && ov.note) e.note = ov.note;
    if (ov && ov.max) e.max = ov.max;
    if (ov && ov.tags) e.tags = ov.tags;
    addEntry(entries, e);
  }

  if (PROBLEMS.length) { console.log('NEEDS OVERRIDES:'); for (const p of PROBLEMS) console.log('  ' + p); if (process.env.LOC_LENIENT === 'list') process.exit(3); }
  // The game code keeps moving (other sessions edit it), so an override whose literal is gone is a
  // warning, not an error: its string simply left the game. Rewrites (`en`) that stop matching are
  // listed so a changed sentence gets a new override instead of silently losing its template.
  const stale = OVERRIDES.filter(o => !usedOv.has(o));
  if (stale.length) {
    console.log(`STALE OVERRIDES (literal no longer in the code): ${stale.length}`);
    for (const o of stale) console.log(`  ${o.drop ? 'drop' : 'rewrite'} ${o.f} ${JSON.stringify(o.t)}${o.line ? ' @' + o.line : ''}`);
  }

  for (const x of EXTRAS) {
    const e = { en: x.en, ctxKey: x.ctx || '', group: x.group, context: x.context, where: x.where ? [].concat(x.where) : [] };
    for (const k of ['vars', 'note', 'max', 'tags']) if (x[k]) e[k] = x[k];
    addEntry(entries, e);
  }

  // Assign ids: keep previous ones, number new ones per group.
  const counters = {};
  for (const id of usedIds) {
    const m = id.match(/^([a-z]+)\.(\d+)$/);
    if (m) counters[m[1]] = Math.max(counters[m[1]] || 0, +m[2]);
  }
  const list = [...entries.values()];
  for (const e of list) {
    const prevId = prevIdByKey.get(keyOf(e));
    if (prevId) { e.id = prevId; continue; }
    counters[e.group] = (counters[e.group] || 0) + 1;
    e.id = `${e.group}.${String(counters[e.group]).padStart(3, '0')}`;
  }

  const terms = TERMS.map(t => ({ ...t }));
  const out = {
    about: 'Source strings for LEGIT ENOUGH. Keyed by id; "en" is the English text the game shows. ' +
      'Placeholders use {name}; ICU plural/select: {n, plural, one {...} other {...}}; modifiers {x|upper} {x|cap}. ' +
      'Terms (countries, cities, documents...) are separate entries under "terms"; strings refer to their forms as {country.adj} etc. ' +
      'Generated by Tools/Loc/build_source.js; edit overrides.js / extras.js, not this file.',
    languages: ['en', 'tr', 'ko', 'ja', 'zh-Hans', 'es', 'fr', 'de'],
    strings: list.map(e => {
      const o = { id: e.id, en: e.en };
      if (e.ctxKey) o.ctx = e.ctxKey;
      o.context = e.context;
      for (const k of ['vars', 'note', 'max', 'tags']) if (e[k]) o[k] = e[k];
      o.where = e.where;
      return o;
    }),
    terms,
  };
  fs.writeFileSync(OUT, JSON.stringify(out, null, 1) + '\n');
  if (!process.env.LOC_OUT) fs.writeFileSync(path.join(__dirname, 'dropped.txt'), dropped.map(d => `${d.where}\t${d.why}\t${JSON.stringify(d.text)}`).join('\n') + '\n');

  const words = list.reduce((a, e) => a + (e.en.match(/[A-Za-z']+/g) || []).length, 0);
  const termWords = terms.reduce((a, t) => a + (t.en.match(/[A-Za-z']+/g) || []).length, 0);
  console.log(`strings: ${list.length} (${words} words), terms: ${terms.length} (${termWords} words), dropped literals: ${dropped.length}`);
  const byGroup = {};
  for (const e of list) byGroup[e.group] = (byGroup[e.group] || 0) + 1;
  console.log(Object.entries(byGroup).map(([g, n]) => `${g}:${n}`).join('  '));
}

function keyOf(e) { return (e.ctx || e.ctxKey || '') + '|' + e.en; }
function addEntry(map, e) {
  const k = keyOf(e);
  const old = map.get(k);
  if (old) {
    old.where.push(...e.where);
    if (e.note && !old.note) old.note = e.note;
    if (e.vars && !old.vars) old.vars = e.vars;
    if (e.max && !old.max) old.max = e.max;
    if (e.context && !old.context.includes(e.context.split(' · ').slice(-1)[0])) old.context += ' | also: ' + e.context;
    return;
  }
  map.set(k, e);
}

main();
