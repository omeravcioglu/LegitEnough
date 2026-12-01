// Generates the localization design canvas: project/canvas.json + one .dc.html per artboard.
//   node build.js [board ...]     (no args = all)
'use strict';
const fs = require('fs');
const path = require('path');
const L = require('./lib');
const { LANGS, DATA, ASSET, esc, tr, format, widthFontPx, money } = L;
const fontsJs = require('../fontgen/fonts.js');
const NG = require('../fontgen/newglyphs.js');
const TINY = require('../fontgen/lib.js').FR;

const OUT = path.join(__dirname, 'root', 'project');
fs.mkdirSync(OUT, { recursive: true });

// ---------------------------------------------------------------- page scaffolding
const C = {
  bg: '#0b0907', panel: '#1b1612', panel2: '#241d17', hi: '#4a3e30', lo: '#0e0b09', text: '#e9e0c8', muted: '#b3a990',
  accent: '#e0a83a', red: '#c0392b', good: '#7fae5a', bad: '#e0645e', paper: '#e6dcc4', ink: '#2a241c', inkSoft: '#5a5146',
  sticky: '#e2cd48', osFace: '#cbc4ad', osInk: '#221d16', osTitle: '#4b3f6e',
};
const SANS = "Inter, 'Segoe UI', system-ui, sans-serif";
const FONT_CSS = `@font-face{font-family:LegitPixel;src:url(${ASSET.pixel}) format('truetype')}
@font-face{font-family:LegitStamp;src:url(${ASSET.stamp}) format('truetype')}
@font-face{font-family:FusionJA;src:url(${ASSET.ja}) format('opentype')}
@font-face{font-family:FusionKO;src:url(${ASSET.ko}) format('opentype')}
@font-face{font-family:FusionZH;src:url(${ASSET.zh}) format('opentype')}
body{margin:0}
a{color:${C.accent}}a:hover{color:#ffd890}
.px{font-family:LegitPixel,FusionZH}
.px-ja{font-family:LegitPixel,FusionJA}.px-ko{font-family:LegitPixel,FusionKO}.px-zh{font-family:LegitPixel,FusionZH}
.st{font-family:LegitStamp,FusionZH}
.st-ja{font-family:LegitStamp,FusionJA}.st-ko{font-family:LegitStamp,FusionKO}.st-zh{font-family:LegitStamp,FusionZH}`;

function page(title, w, h, body, opts = {}) {
  return `<!doctype html>
<html lang="en">
<head>
<meta charset="utf-8">
<title>${esc(title)}</title>
<script src="./support.js"></script>
</head>
<body>
<x-dc>
<helmet>
<link rel="stylesheet" href="https://fonts.googleapis.com/css2?family=Inter:wght@400;600;700;800&amp;display=swap">
<style>
${FONT_CSS}
</style>
</helmet>
<div style="width: ${w}px; ${opts.fluidH ? 'min-height' : 'height'}: ${h}px; box-sizing: border-box; background: ${C.bg}; color: ${C.text}; font-family: ${SANS}; padding: 56px 64px; display: flex; flex-direction: column; gap: 28px; overflow: hidden">
${body}
</div>
</x-dc>
<script type="text/x-dc" data-dc-script data-props='{"$preview":{"width":${w},"height":${h}}}'>
class Component extends DCLogic {
  renderVals() { return {}; }
}
</script>
</body>
</html>
`;
}

// Font class + lang attribute for game text in a language.
function fcls(lang, kind) {
  const l = LANGS.find(x => x.code === lang);
  if (!l.cjk) return kind === 'stamp' ? 'st' : 'px';
  return (kind === 'stamp' ? 'st-' : 'px-') + l.cjk;
}
function game(lang, kind, text, style = '') {
  const l = LANGS.find(x => x.code === lang);
  return `<span class="${fcls(lang, kind)}" lang="${l.html}" style="${style}">${esc(text)}</span>`;
}
function pending(lang) { return `<span style="font-family: ${SANS}; font-size: 14px; color: ${C.muted}; font-style: italic">${esc(LANGS.find(x => x.code === lang).english)} translation in progress</span>`; }
function h1(t, sub) { return `<div style="display: flex; flex-direction: column; gap: 10px"><h1 style="margin: 0; font-size: 44px; font-weight: 800; letter-spacing: -0.5px; color: ${C.text}">${esc(t)}</h1>${sub ? `<p style="margin: 0; font-size: 18px; line-height: 1.5; color: ${C.muted}; max-width: 1100px">${sub}</p>` : ''}</div>`; }
function h2(t) { return `<h2 style="margin: 8px 0 0 0; font-size: 22px; font-weight: 700; color: ${C.accent}; letter-spacing: 0.5px; text-transform: uppercase">${esc(t)}</h2>`; }
function langTag(l) { return `<div style="display: flex; align-items: baseline; gap: 10px"><span class="${fcls(l.code, 'stamp')}" lang="${l.html}" style="font-size: 24px; color: ${C.text}">${esc(l.autonym)}</span><span style="font-size: 13px; color: ${C.muted}; font-weight: 600">${esc(l.code)}</span></div>`; }
function flag(text, kind = 'bad') {
  const col = kind === 'bad' ? C.bad : kind === 'warn' ? C.accent : C.good;
  return `<span style="display: inline-block; font-family: ${SANS}; font-size: 12px; font-weight: 700; color: ${C.bg}; background: ${col}; padding: 2px 6px; border-radius: 3px">${esc(text)}</span>`;
}

// ---------------------------------------------------------------- pixel drawing (SVG)
class Pix {
  constructor(w, h) { this.w = w; this.h = h; this.items = []; this.texts = []; }
  rect(x, y, w, h, c) { this.items.push([x, y, w, h, c]); return this; }
  cells(cells, ox, oy, c) { for (const [x, y] of cells) this.items.push([ox + x, oy + y, 1, 1, c]); }
  svg(scale, label) {
    const byColor = new Map();
    for (const [x, y, w, h, c] of this.items) { if (!byColor.has(c)) byColor.set(c, []); byColor.get(c).push(`M${x} ${y}h${w}v${h}h${-w}z`); }
    const paths = [...byColor.entries()].map(([c, d]) => `<path fill="${c}" d="${d.join('')}"/>`).join('');
    const texts = this.texts.map(t => `<text x="${t.x}" y="${t.y}" font-family="${t.family}" font-size="${t.size}" fill="${t.color}"${t.anchor ? ` text-anchor="${t.anchor}"` : ''}>${esc(t.s)}</text>`).join('');
    return `<svg width="${this.w * scale}" height="${this.h * scale}" viewBox="0 0 ${this.w} ${this.h}" shape-rendering="crispEdges" role="img" aria-label="${esc(label || 'pixel art')}" style="display: block">${paths}${texts}</svg>`;
  }
}
function rowsCells(spec, oy = 0) { const cells = []; spec.split('|').forEach((r, y) => [...r].forEach((ch, x) => { if (ch === '#') cells.push([x, y + oy]); })); return cells; }
function glyphCells(font, ch) {
  // Returns {cells, w} for one character in tiny / body / stamp, with accent marks.
  if (font === 'tiny') {
    let base = ch.toUpperCase();
    if (ch === 'ı') base = 'I';
    if (TINY[base]) { const c = rowsCells(TINY[base]); return { cells: c, w: 3 }; }
    const nfd = base.normalize('NFD');
    if (TINY[nfd[0]]) {
      const cells = rowsCells(TINY[nfd[0]]);
      for (const m of nfd.slice(1)) { const mk = NG.TINY_MARKS[m]; if (mk) cells.push(...rowsCells(mk.rows, mk.top)); }
      return { cells, w: 3 };
    }
    return { cells: rowsCells(TINY['?']), w: 3 };
  }
  if (font === 'body') {
    const spec = fontsJs.BODY[ch];
    let g = spec ? fontsJs.bitmap(spec) : fontsJs.compose(ch);
    if (!g) g = fontsJs.bitmap(fontsJs.BODY['?']);
    return trim(g, /[0-9]/.test(ch));
  }
  const up = ch === 'ı' ? 'I' : (ch === 'ß' ? 'ß' : ch.toUpperCase());
  const spec = fontsJs.STAMP[up];
  let g = spec ? fontsJs.bitmap(spec) : fontsJs.stampCompose(up);
  if (!g) g = fontsJs.bitmap(fontsJs.STAMP['?']);
  return trim(g, /[0-9]/.test(ch));
}
function trim(g, fixed) {
  if (fixed || !g.cells.length) return { cells: g.cells, w: g.w };
  const xs = g.cells.map(c => c[0]); const x0 = Math.min(...xs), x1 = Math.max(...xs);
  return { cells: g.cells.map(([x, y]) => [x - x0, y]), w: x1 - x0 + 1 };
}
const SPACE = { tiny: 2, body: 3, stamp: 3 };
function textWidth(font, s) { let w = 0, n = 0; for (const ch of s) { w += (ch === ' ' ? SPACE[font] : glyphCells(font, ch).w) + 1; n++; } return n ? w - 1 : 0; }
function drawText(p, font, s, x, y, color) { let cx = x; for (const ch of s) { if (ch === ' ') { cx += SPACE[font] + 1; continue; } const g = glyphCells(font, ch); p.cells(g.cells, cx, y, color); cx += g.w + 1; } return cx - x - 1; }
const hasWide = s => [...s].some(ch => L.isWide(ch.codePointAt(0)));
// Draw text centred at cx; CJK text becomes an SVG <text> in the 12 px pixel font (one art pixel per font pixel).
function drawCentered(p, font, s, cx, y, color, lang) {
  if (hasWide(s)) {
    const fam = { ja: 'FusionJA', ko: 'FusionKO', 'zh-Hans': 'FusionZH' }[lang] || 'FusionZH';
    p.texts.push({ x: cx, y: y + 10, family: fam, size: 12, color, s, anchor: 'middle' });
    return cjkWidth(s);
  }
  const w = textWidth(font, s); drawText(p, font, s, Math.round(cx - w / 2), y, color); return w;
}
const cjkWidth = s => [...s].reduce((a, ch) => a + (L.isWide(ch.codePointAt(0)) ? 12 : 6), 0);

// ---------------------------------------------------------------- shared translated samples
const T = (lang, en, vars, ctx) => (lang === 'en' ? format('en', L.SRC.strings.find(e => e.id === L.idOf(en, ctx)).en, vars || {}) : tr(lang, en, vars || {}, ctx));

// ================================================================ boards
const BOARDS = {};

// ---------------------------------------------------------------- Main: overview
BOARDS.Main = () => {
  const W = 1760, H = 1220;
  const chips = LANGS.map(l => {
    const ready = DATA[l.code] && DATA[l.code].complete;
    return `<div style="flex: 1 1 0; min-width: 0; background: ${C.panel}; border: 4px solid; border-color: ${C.hi} ${C.lo} ${C.lo} ${C.hi}; padding: 18px 16px; display: flex; flex-direction: column; gap: 8px">
<span class="${fcls(l.code, 'stamp')}" lang="${l.html}" style="font-size: 36px; color: ${C.text}; line-height: 1">${esc(l.autonym)}</span>
<span style="font-size: 13px; color: ${C.muted}">${esc(l.code)} · ${esc(l.script)}</span>
<span style="font-size: 13px; color: ${C.muted}">Steam: ${esc(l.steam)}</span>
<span style="font-size: 13px; color: ${l.cjk ? C.accent : C.muted}">${l.cjk ? 'Fusion Pixel 12 px (' + l.cjk + ')' : 'Legit Pixel + Legit Stamp'}</span>
<span style="margin-top: 4px">${l.code === 'en' ? flag('SOURCE', 'good') : ready ? flag('TRANSLATED', 'good') : flag('IN PROGRESS', 'warn')}</span>
</div>`;
  }).join('\n');
  const card = (n, title, body) => `<div style="background: ${C.panel}; border-top: 4px solid ${C.accent}; padding: 22px 24px; display: flex; flex-direction: column; gap: 10px"><div style="display: flex; gap: 12px; align-items: baseline"><span style="font-size: 14px; font-weight: 800; color: ${C.accent}">${n}</span><h3 style="margin: 0; font-size: 20px; font-weight: 700; color: ${C.text}">${esc(title)}</h3></div><p style="margin: 0; font-size: 15px; line-height: 1.55; color: ${C.muted}">${body}</p></div>`;
  const exp = expansionStats();
  const boards = [['Fonts and type', 'Type'], ['New glyphs', 'Glyphs'], ['Language picker', 'Picker'], ['Title menu', 'TitleMenu'], ['Notes, hints, dialogue', 'Notes'], ['Computer', 'Computer'], ['Pause, settings, demo end', 'Menus'], ['Day cards', 'Cards'], ['Camera and crop', 'Photo'], ['Handbook', 'Handbook'], ['Documents', 'Documents'], ['Pixel-art props', 'Props'], ['Formats and typography', 'Rules']];
  const body = `
${h1('LEGIT ENOUGH in 8 languages', 'Design pass for localization: how every screen, font and painted sign works in English, Turkish, German, French, Spanish, Japanese, Korean and Simplified Chinese. All game text on these boards is the real translation, set in the game\'s own pixel fonts at their real sizes.')}
<div style="display: flex; gap: 14px">${chips}</div>
${h2('Decisions')}
<div style="display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 20px">
${card('01', 'The UI speaks your language, the documents don\'t', 'Menus, notes, dialogue, news and hints are translated. The passport itself keeps travel-document conventions: names and birthplaces in Latin letters, sex as M/F, months as JAN/FEB, each country\'s own header. Field labels go bilingual, local / ENGLISH, like a real data page. Typing stays Latin, so nobody needs an IME.')}
${card('02', 'Two pixel fonts, one CJK family', 'Legit Pixel and Legit Stamp gain the glyphs French, Spanish and German still lack (« » „ ¿ ¡ Œ Æ, stamp accents). Chinese, Japanese and Korean use Fusion Pixel 12 px (SIL OFL), one file per language so Han characters take each region\'s shapes. Same 12 px em, so it stays crisp at 24 / 36 / 48.')}
${card('03', 'Text grows, so boxes must', exp)}
${card('04', 'Sentences, not fragments', '1,388 strings and 83 terms. No sentence is glued from pieces any more: placeholders are named, plurals and gender use ICU, countries, cities and documents are terms with grammatical forms, Korean particles are picked per word, Turkish caps keep their dotted İ.')}
${card('05', 'Boots in your language', 'First launch picks the Steam client language, then the system language, then English. Settings gets a LANGUAGE row that switches live, each name written in its own language.')}
${card('06', 'Painted signs get translated too', 'Door sign, posters, sticky notes and screens are pixel art. Latin languages reuse the 3×5 / 5×7 bitmap fonts with new accent marks. CJK needs an 8 px bitmap CJK font in the room art; each prop is listed on the Props board.')}
</div>
${h2('Boards')}
<div style="display: flex; flex-wrap: wrap; gap: 12px">${boards.map(([t, f]) => `<a href="${f}.dc.html" style="font-size: 16px; font-weight: 600; text-decoration: none; padding: 10px 16px; border: 2px solid ${C.hi}; color: ${C.text}">${esc(t)} →</a>`).join('')}</div>`;
  return page('Localization overview', W, H, body);
};

function expansionStats() {
  // Average rendered width of all UI strings in each language vs English (Legit Pixel metrics, CJK 12 px).
  const enW = sumWidth('en');
  const parts = [];
  for (const l of LANGS) {
    if (l.code === 'en') continue;
    const d = DATA[l.code];
    if (!d || !d.complete) { parts.push(`${l.english}: pending`); continue; }
    const w = sumWidth(l.code);
    const pct = Math.round((w / enW - 1) * 100);
    parts.push(`${l.english} ${pct >= 0 ? '+' : ''}${pct}%`);
  }
  return `Measured over the whole table in the game's fonts, against English: ${esc(parts.join(' · '))}. Fixed-width buttons, the title menu, the computer sidebar and the 3×5 signs are where it bites; each board flags what overflows.`;
}
function sumWidth(lang) {
  let w = 0;
  for (const e of L.SRC.strings) {
    if (e.tags && e.tags.includes('art')) continue;
    const s = lang === 'en' ? e.en : (DATA[lang].strings[e.id] || e.en);
    w += widthFontPx('body', s.replace(/\{[^{}]*\}/g, 'XXXX'));
  }
  return w;
}

// ---------------------------------------------------------------- Glyphs: new letters for the Latin fonts
BOARDS.Glyphs = () => {
  const W = 1760, H = 1280;
  const cell = (font, ch, label, isNew = true) => {
    const g = glyphCells(font, ch);
    const tall = font === 'stamp' ? 12 : font === 'tiny' ? 9 : 11;
    const top = font === 'stamp' ? 3 : font === 'tiny' ? 3 : 2;
    const p = new Pix(Math.max(g.w, 3) + 2, tall);
    p.rect(0, 0, p.w, p.h, '#15110d');
    p.cells(g.cells, 1, top, isNew ? C.accent : C.text);
    return `<div style="display: flex; flex-direction: column; align-items: center; gap: 6px; width: 72px">${p.svg(font === 'tiny' ? 6 : 5, 'glyph ' + ch)}<span style="font-size: 12px; color: ${C.muted}">${esc(label || ch)}</span></div>`;
  };
  const bodyNew = ['Æ', 'æ', 'Œ', 'œ', '«', '»', '‹', '›', '„', '‚', '¿', '¡'];
  const stampAcc = ['À', 'Á', 'Â', 'È', 'É', 'Ê', 'Í', 'Î', 'Ñ', 'Ó', 'Ô', 'Ú', 'Û', 'ß', 'Æ', 'Œ', '«', '»', '„', '“', '”', '’', '¿', '¡'];
  const tinyAcc = ['İ', 'Ş', 'Ç', 'Ğ', 'Ö', 'Ü', 'Ä', 'É', 'È', 'Ê', 'Ñ', 'Á'];
  const sample = (font, s, scale, label) => {
    const w = textWidth(font, s) + 4, h = font === 'stamp' ? 14 : font === 'tiny' ? 10 : 12;
    const p = new Pix(w, h); p.rect(0, 0, w, h, '#15110d');
    drawText(p, font, s, 2, font === 'stamp' ? 4 : font === 'tiny' ? 3 : 2, C.text);
    return `<div style="display: flex; flex-direction: column; gap: 6px">${p.svg(scale, s)}<span style="font-size: 12px; color: ${C.muted}">${esc(label)}</span></div>`;
  };
  const body = `
${h1('New glyphs for the Latin fonts', 'Drawn in the existing style and already built into preview fonts (every Latin board on this canvas uses them). Amber = new. Legit Pixel already composes Latin-1 / Latin Extended-A accents; what is missing is punctuation and ligatures. Legit Stamp only had the Turkish marks, so French and Spanish capitals were missing.')}
${h2('Legit Pixel (body, 5×7) · 12 new')}
<div style="display: flex; flex-wrap: wrap; gap: 14px">${bodyNew.map(ch => cell('body', ch)).join('')}${cell('body', ' ', 'NNBSP', true)}</div>
<div style="display: flex; flex-wrap: wrap; gap: 32px; align-items: flex-end">${sample('body', '« Vous êtes prêt ? »', 4, 'French spacing uses the narrow no-break space')}${sample('body', '„Zollkontrolle“', 4, 'German quotes')}${sample('body', '¿Cuánto? ¡Hoy!', 4, 'Spanish inverted marks')}${sample('body', 'Œuvre · Ægis', 4, 'ligatures')}</div>
${h2('Legit Stamp (headings and buttons) · accents for French and Spanish, ẞ, quotes')}
<div style="display: flex; flex-wrap: wrap; gap: 14px">${stampAcc.map(ch => cell('stamp', ch)).join('')}</div>
<div style="display: flex; flex-wrap: wrap; gap: 32px; align-items: flex-end">${sample('stamp', 'RÉPUBLIQUE FRANÇAISE', 3, 'document header with its accents back')}${sample('stamp', 'AÑADIR · ÉTÉ · STRAẞE', 3, 'stamp accents')}${sample('stamp', 'İADE YOK', 3, 'Turkish İ (already supported)')}</div>
${h2('3×5 prop font · proposed accent marks')}
<p style="margin: 0; font-size: 15px; line-height: 1.5; color: ${C.muted}; max-width: 1200px">The tiny font on signs and labels strips accents today, which turns Turkish İ into I. Proposed: one-row marks two pixels above the cap (circumflex, breve and tilde take two rows), cedilla under the baseline. A prop that shows accented capitals needs 2–3 px of headroom; the Props board marks which ones.</p>
<div style="display: flex; flex-wrap: wrap; gap: 14px">${tinyAcc.map(ch => cell('tiny', ch)).join('')}</div>
<div style="display: flex; flex-wrap: wrap; gap: 32px; align-items: flex-end">${sample('tiny', 'İADE YOK', 6, 'NO REFUNDS (tr)')}${sample('tiny', 'GEÖFFNET', 6, 'OPEN (de)')}${sample('tiny', 'ÉTUDE', 6, 'acute (fr)')}${sample('tiny', 'ESPAÑA', 6, 'tilde (es)')}</div>`;
  return page('New glyphs for the Latin fonts', W, H, body);
};

// ---------------------------------------------------------------- Type: specimen per language
BOARDS.Type = () => {
  const W = 1760;
  const rows = LANGS.map(l => {
    const d = DATA[l.code];
    const head = T(l.code, 'THANKS FOR PLAYING');
    const btn = T(l.code, 'WISHLIST ON STEAM');
    const note = T(l.code, 'Day one. One customer today. I\'ll talk you through him. START THE DAY.');
    const line = T(l.code, 'Please. You\'re my last option.');
    const offer = T(l.code, 'I can pay {money}.{urgency}', { money: 450, urgency: '' });
    const tag = l.code === 'en' ? 'LEGIT ENOUGH' : T(l.code, 'LEGIT ENOUGH', {}, 'tagline');
    if (!d || head == null) return `<div style="display: grid; grid-template-columns: 220px 1fr; gap: 24px; padding: 22px 0; border-top: 2px solid ${C.panel2}">${langTag(l)}${pending(l.code)}</div>`;
    const lh = l.cjk ? 30 : 26;
    return `<div style="display: grid; grid-template-columns: 220px 1fr 1fr; gap: 28px; padding: 22px 0; border-top: 2px solid ${C.panel2}; align-items: start">
${langTag(l)}
<div style="display: flex; flex-direction: column; gap: 14px">
${game(l.code, 'stamp', head, `font-size: 48px; line-height: ${l.cjk ? 56 : 52}px; color: ${C.text}`)}
${game(l.code, 'stamp', btn, `font-size: 36px; line-height: 40px; color: ${C.accent}`)}
${game(l.code, 'px', tag, `font-size: 24px; line-height: ${lh}px; color: ${C.muted}`)}
</div>
<div style="display: flex; flex-direction: column; gap: 12px">
${game(l.code, 'px', note, `font-size: 24px; line-height: ${lh}px; color: ${C.text}; max-width: 640px`)}
${game(l.code, 'px', line + ' ' + offer, `font-size: 24px; line-height: ${lh}px; color: ${C.muted}; max-width: 640px`)}
</div>
</div>`;
  }).join('\n');
  const body = `
${h1('Fonts and type', 'Headings and buttons use Legit Stamp (48 / 36 px), everything else Legit Pixel at 24 px: 2× and 4× of a 12 px grid. Chinese, Japanese and Korean fall back to Fusion Pixel 12 px on the same grid. It has no bold, so CJK headings rely on size, not weight. CJK body text needs a taller line (30 px instead of 26 px) because its glyphs fill the whole em.')}
<div style="display: flex; flex-direction: column">${rows}</div>`;
  return page('Fonts and type', W, 1800, body);
};

// ---------------------------------------------------------------- Title menu (demo)
BOARDS.TitleMenu = () => {
  const W = 2440;
  const items = ['▶ PLAY DEMO', 'SETTINGS', 'ACHIEVEMENTS', 'CREDITS', 'WISHLIST ON STEAM', 'QUIT'];
  const panel = l => {
    const d = DATA[l.code];
    const labels = items.map(en => T(l.code, en));
    if (!d || labels.some(x => x == null)) return `<div style="width: 520px; height: 760px; display: flex; flex-direction: column; gap: 10px">${langTag(l)}<div style="flex: 1; border: 2px dashed ${C.hi}; display: flex; align-items: center; justify-content: center">${pending(l.code)}</div></div>`;
    const note = T(l.code, 'About 15 minutes. No saves in the demo.');
    const tag = l.code === 'en' ? null : T(l.code, 'LEGIT ENOUGH', {}, 'tagline');
    const demo = T(l.code, 'DEMO');
    const budget = 400;
    const btns = labels.map((s, i) => {
      const w = widthFontPx('stamp', s) * 3;
      const over = w - budget;
      const wish = items[i] === 'WISHLIST ON STEAM';
      return `<div style="position: relative; display: flex; align-items: center; padding: 6px 12px 6px 44px; ${over > 0 ? `outline: 3px solid ${C.bad}; outline-offset: -3px;` : ''}">
${game(l.code, 'stamp', s, `font-size: 36px; line-height: 40px; white-space: nowrap; color: ${wish ? C.accent : C.text}`)}
${over > 0 ? `<span style="position: absolute; right: -6px; top: -12px">${flag('+' + over + ' px')}</span>` : ''}
</div>`;
    }).join('');
    return `<div style="width: 520px; display: flex; flex-direction: column; gap: 12px">
${langTag(l)}
<div style="width: 520px; box-sizing: border-box; background: rgba(11, 9, 7, 0.86); border: 4px solid; border-color: ${C.hi} ${C.lo} ${C.lo} ${C.hi}; padding: 20px 28px 26px 28px; display: flex; flex-direction: column">
<div style="align-self: center; display: flex; flex-direction: column; align-items: center; gap: 6px; margin-bottom: 8px">
<img src="${ASSET.logo}" alt="LEGIT ENOUGH logo" style="width: 350px; height: 210px; image-rendering: pixelated">
<span style="margin-top: -18px; align-self: flex-end; border: 3px solid ${C.red}; padding: 0 8px; transform: rotate(-4deg)">${game(l.code, 'stamp', demo, `font-size: 24px; line-height: 30px; color: ${C.red}`)}</span>
${tag ? game(l.code, 'px', tag, `font-size: 24px; line-height: ${l.cjk ? 30 : 26}px; color: ${C.muted}`) : ''}
</div>
<div style="display: flex; flex-direction: column; margin: 4px 0 8px 0">${btns}</div>
${game(l.code, 'px', note, `font-size: 24px; line-height: ${l.cjk ? 30 : 26}px; color: ${C.muted}; margin-bottom: 10px`)}
<div style="border-top: 3px solid #3a3229; padding-top: 10px; display: flex; justify-content: space-between">${game('en', 'px', 'McHunter Studio', `font-size: 24px; color: ${C.muted}`)}${game('en', 'px', 'v0.9.2 · DEMO', `font-size: 24px; color: ${C.muted}`)}</div>
</div>
</div>`;
  };
  const body = `
${h1('Title menu', 'The demo menu at 1:1 stage pixels: a 520 px panel, buttons in Legit Stamp 36 px with 400 px for the label. Red outline = the label is wider than the button. The logo stays in English; other languages get the title\'s meaning as a tagline under it, as the trailers did.')}
<div style="display: flex; flex-wrap: wrap; gap: 48px 40px">${LANGS.map(panel).join('\n')}</div>`;
  return page('Title menu in 8 languages', W, 2000, body, { fluidH: true });
};

// ---------------------------------------------------------------- Notes, hints, dialogue
BOARDS.Notes = () => {
  const W = 2440;
  const block = l => {
    const d = DATA[l.code];
    const from = T(l.code, 'NOTE FROM R.');
    if (!d || from == null) return `<div style="display: flex; flex-direction: column; gap: 10px; width: 1100px">${langTag(l)}${pending(l.code)}</div>`;
    const lh = l.cjk ? 30 : 26;
    const note = T(l.code, 'Photo first. LET\'S TAKE YOUR PHOTO: he goes to the stool.');
    const aside = T(l.code, 'Not happy with it later? Click the photo corner: he sits again.');
    const skip = T(l.code, 'SKIP TUTORIAL');
    const hint = T(l.code, 'Careful: your {country} handbook is OUTDATED. Click the COMPUTER, then SHOP: the update is {money}. The NEWS says what changed.', { country: 'FR', money: 80 });
    const toast = T(l.code, 'Booklet bound. Check it, then drag it to the customer.');
    const greet = T(l.code, 'Is this... the place? A man at the cafe said you could help.');
    const req = T(l.code, 'I need to get {country.to}. {item.obj|cap}.', { country: 'US', item: 'US.passport' });
    const you = T(l.code, 'YOU:');
    const replies = [T(l.code, 'Deal. {money}.', { money: 450 }), T(l.code, 'Make it {money}.', { money: 600 }), T(l.code, 'I don\'t do {country}. Not yet.', { country: 'JP' }), T(l.code, 'Can\'t help you.')];
    return `<div style="display: flex; flex-direction: column; gap: 14px; width: 1100px">
${langTag(l)}
<div style="display: flex; gap: 28px; align-items: flex-start">
<div style="position: relative; width: 440px; flex-shrink: 0; box-sizing: border-box; background: ${C.sticky}; padding: 18px 20px 14px 20px; border-right: 6px solid #9a8a2a; border-bottom: 6px solid #9a8a2a">
<div style="position: absolute; top: -14px; left: 170px; width: 100px; height: 28px; background: rgba(232, 222, 176, 0.82)"></div>
<div style="display: flex; justify-content: space-between; border-bottom: 3px solid rgba(42, 36, 32, 0.25); padding-bottom: 4px; margin-bottom: 8px">${game(l.code, 'stamp', from, 'font-size: 24px; color: #2a2420')}${game('en', 'px', '3/9', 'font-size: 24px; color: #6a5a20')}</div>
${game(l.code, 'px', note, `display: block; font-size: 24px; line-height: ${lh}px; color: #2a2420`)}
<div style="border-top: 2px solid rgba(42, 36, 32, 0.2); padding-top: 4px; margin-top: 6px">${game(l.code, 'px', aside, `font-size: 24px; line-height: ${lh}px; color: #5a4a20`)}</div>
<div style="display: flex; justify-content: space-between; align-items: center; margin-top: 10px">${game(l.code, 'stamp', '- R.', 'font-size: 24px; color: #2a2420')}<span style="border: 3px solid #8a7a2a; padding: 2px 10px 4px 10px">${game(l.code, 'stamp', skip, 'font-size: 24px; color: #3a3018; white-space: nowrap')}</span></div>
</div>
<div style="display: flex; flex-direction: column; gap: 16px; min-width: 0">
<div style="background: #f4ecd8; border: 4px solid #1a1410; padding: 10px 16px 12px 16px; max-width: 600px">${game('en', 'stamp', 'SAMIR', `display: block; font-size: 24px; color: ${C.red}`)}${game(l.code, 'px', greet + ' ' + req, `font-size: 24px; line-height: ${lh}px; color: ${C.ink}`)}</div>
<div style="background: rgba(27, 22, 18, 0.94); border: 4px solid; border-color: ${C.hi} ${C.lo} ${C.lo} ${C.hi}; padding: 12px; display: flex; flex-direction: column; gap: 6px; max-width: 600px">${game(l.code, 'stamp', you, `font-size: 24px; color: ${C.muted}`)}${replies.map(r => `<div style="background: ${C.paper}; border: 3px solid; border-color: #f4ecd8 #8a7e64 #8a7e64 #f4ecd8; padding: 10px 16px 12px 16px">${game(l.code, 'px', r, `font-size: 24px; line-height: ${lh}px; color: ${C.ink}`)}</div>`).join('')}</div>
</div>
</div>
<div style="max-width: 1060px; box-sizing: border-box; background: #e2cd48; border-right: 4px solid #a8942a; border-bottom: 4px solid #a8942a; padding: 6px 14px 8px 14px">${game(l.code, 'px', hint, `font-size: 24px; line-height: ${lh}px; color: #2a2418`)}</div>
<div style="width: 560px; box-sizing: border-box; background: rgba(27, 22, 18, 0.95); border: 4px solid; border-color: ${C.hi} ${C.lo} ${C.lo} ${C.hi}; border-left: 12px solid ${C.accent}; padding: 8px 16px 10px 16px">${game(l.code, 'px', toast, `font-size: 24px; line-height: ${lh}px; color: ${C.text}`)}</div>
</div>`;
  };
  const body = `
${h1('Notes, hints and dialogue', 'R.\'s sticky note (440 px), a speech bubble, the reply buttons, the hint line (max 1060 px) and a toast (560 px), at 1:1 stage pixels. These all wrap, so the risk is height, not width: watch the sticky note grow in German and French, and the hint line run to a second row.')}
<div style="display: flex; flex-wrap: wrap; gap: 56px 64px">${LANGS.map(block).join('\n')}</div>`;
  return page('Notes, hints and dialogue in 8 languages', W, 3000, body, { fluidH: true });
};

// ---------------------------------------------------------------- Computer
BOARDS.Computer = () => {
  const W = 2440;
  const nav = ['ORDERS', 'MESSAGES', 'OFFICIAL-ISH 98', 'CLIENTS', 'NEWS', 'SHOP'];
  const sections = ['1. TEMPLATE', '2. FORMAT', '3. DATA', '4. PHOTO'];
  const btns = ['IMPORT NAMES', 'FORMAT DATES', 'GENERATE'];
  const fields = [['SURNAME', ''], ['GIVEN NAMES', ''], ['DATE OF BIRTH', ''], ['PLACE OF BIRTH', ''], ['HEIGHT (CM)', ''], ['EYE COLOUR', '']];
  const block = l => {
    const d = DATA[l.code];
    const navT = nav.map(n => T(l.code, n));
    if (!d || navT.some(x => x == null)) return `<div style="display: flex; flex-direction: column; gap: 10px; width: 1120px">${langTag(l)}${pending(l.code)}</div>`;
    const lh = l.cjk ? 30 : 26;
    const navBudget = 196 - 8 - 12 - 12;
    const navHtml = navT.map((s, i) => {
      const w = widthFontPx('body', s) * 2, over = w - navBudget;
      return `<div style="position: relative; display: flex; justify-content: center; padding: 6px 4px; margin: 2px 6px; ${i === 2 ? `background: ${C.osTitle};` : ''} ${over > 0 ? `outline: 3px solid ${C.bad}; outline-offset: -3px;` : ''}">${game(l.code, 'px', s, `font-size: 24px; line-height: ${lh}px; color: #f1ead6; white-space: nowrap`)}${over > 0 ? `<span style="position: absolute; right: -8px; top: -10px">${flag('+' + over + ' px')}</span>` : ''}</div>`;
    }).join('');
    const label = s => {
      const w = widthFontPx('stamp', s) * 2;
      return `<div style="display: flex; align-items: center; gap: 6px; padding: 4px 0">${game(l.code, 'stamp', s, `width: 300px; flex-shrink: 0; font-size: 24px; color: #5a5446; white-space: nowrap; ${w > 300 ? `outline: 3px solid ${C.bad};` : ''}`)}<div style="flex: 1; height: 34px; background: #efe8d2; border: 3px solid; border-color: #4e4839 #efe8d2 #efe8d2 #4e4839"></div></div>`;
    };
    const fieldT = fields.map(([en]) => T(l.code, en));
    const btn = s => `<span style="display: inline-block; padding: 6px 14px 8px 14px; margin: 4px; background: ${C.osFace}; border: 3px solid; border-color: #efe8d2 #4e4839 #4e4839 #efe8d2">${game(l.code, 'stamp', s, `font-size: 24px; color: ${C.osInk}; white-space: nowrap`)}</span>`;
    const print = T(l.code, 'PRINT  ({money})', { money: 15 });
    return `<div style="display: flex; flex-direction: column; gap: 12px; width: 1120px">
${langTag(l)}
<div style="display: flex; background: #20354a; border: 4px solid #3a3a40; height: 620px">
<div style="width: 196px; flex-shrink: 0; box-sizing: border-box; padding: 10px 4px; display: flex; flex-direction: column">${navHtml}</div>
<div style="flex: 1; min-width: 0; margin: 10px 12px 12px 4px; padding: 14px 20px; background: ${C.osFace}; border: 4px solid; border-color: #efe8d2 #4e4839 #4e4839 #efe8d2; display: flex; flex-direction: column; gap: 6px; overflow: hidden">
${game(l.code, 'stamp', T(l.code, 'OFFICIAL-ISH 98  -  document editor'), `font-size: 36px; line-height: 40px; color: ${C.osInk}; margin-bottom: 6px`)}
<div style="display: flex; gap: 18px">${sections.map(s => game(l.code, 'stamp', T(l.code, s), `font-size: 24px; color: ${C.osTitle}; white-space: nowrap`)).join('')}</div>
${fieldT.map(label).join('')}
<div style="display: flex; flex-wrap: wrap">${btns.map(b => btn(T(l.code, b))).join('')}${btn(print)}</div>
${game(l.code, 'px', T(l.code, 'Dates: use the template\'s format. Today is on the calendar (and up in the corner).'), `font-size: 24px; line-height: ${lh}px; color: #5a5446`)}
</div>
</div>
</div>`;
  };
  const body = `
${h1('Computer (OFFICIAL-ISH OS)', 'The sidebar is 196 px wide and its labels do not wrap: anything over 164 px is flagged red. Field labels are drawn in a 300 px column so the longest label of every language is visible; in game the column stays about 190 px and widens only for French, Spanish and Turkish (a blanket 300 px would squeeze the DOCUMENT NO. row). Red would mean a label passes 300 px. OFFICIAL-ISH stays in English everywhere: it is the in-world software brand.')}
<div style="display: flex; flex-wrap: wrap; gap: 48px 64px">${LANGS.map(block).join('\n')}</div>`;
  return page('Computer in 8 languages', W, 3000, body, { fluidH: true });
};

// ---------------------------------------------------------------- Documents: data page + client sheet
BOARDS.Documents = () => {
  const W = 2440;
  const fieldIds = [['SURNAME', 'HADDAD'], ['GIVEN NAMES', 'SAMIR'], ['SEX', 'M'], ['DATE OF BIRTH', '23.11.1970'], ['PLACE OF BIRTH', 'TUNIS'], ['HEIGHT (CM)', '174'], ['DATE OF ISSUE', '06.10.2008'], ['DATE OF EXPIRY', '06.10.2018'], ['DOCUMENT NO.', 'FR-0817-336']];
  const block = l => {
    const d = DATA[l.code];
    const first = T(l.code, 'SURNAME');
    if (!d || first == null) return `<div style="display: flex; flex-direction: column; gap: 10px; width: 1120px">${langTag(l)}${pending(l.code)}</div>`;
    const lh = l.cjk ? 30 : 26;
    const rows = fieldIds.map(([en, v]) => {
      const loc = T(l.code, en);
      const lab = l.code === 'en' ? en : (L.upper(l.code, loc) + ' / ' + en);
      return `<div style="display: flex; flex-direction: column; gap: 0">${game(l.code, 'px', lab, `font-size: 12px; line-height: 14px; color: ${C.inkSoft}`)}${game('en', 'stamp', v, `font-size: 24px; line-height: 26px; color: ${C.ink}`)}</div>`;
    }).join('');
    const sheetLabels = ['Name', 'Born', 'Place of birth', 'Sex', 'Height'].map(x => T(l.code, x));
    const born = format(l.code, (DATA[l.code].strings[L.idOf('{d} {month} {yyyy}', 'date')] || '{d} {month} {yyyy}'), { d: 23, month: L.termForm(l.code, 'month.11', 'name'), yyyy: 1970, m: 11 });
    const values = ['Samir Haddad', born, 'Tunis', T(l.code, 'Male', {}), format(l.code, DATA[l.code].strings[L.idOf('{n} cm')] || '{n} cm', { n: 174 })];
    const colon = format(l.code, DATA[l.code].strings[L.idOf('Name')] ? '{x}' : '{x}', { x: '' });
    return `<div style="display: flex; flex-direction: column; gap: 12px; width: 1120px">
${langTag(l)}
<div style="display: flex; gap: 28px; align-items: flex-start">
<div style="width: 560px; height: 380px; box-sizing: border-box; background: #d9e3d4; border: 4px solid #8fa38a; padding: 16px 18px; display: grid; grid-template-columns: 150px 1fr; gap: 14px">
<div style="display: flex; flex-direction: column; gap: 8px">${game('en', 'stamp', 'RÉPUBLIQUE FRANÇAISE', 'font-size: 12px; color: #23407a')}<div style="width: 140px; height: 180px; background: #c9c3b4; border: 2px solid #8a8472"></div></div>
<div style="display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 8px 14px; align-content: start">${rows}</div>
</div>
<div style="width: 440px; box-sizing: border-box; background: ${C.paper}; border: 3px solid; border-color: #f4ecd8 #8a7e64 #8a7e64 #f4ecd8; padding: 18px 22px; display: flex; flex-direction: column; gap: 8px">
${game(l.code, 'stamp', T(l.code, 'CLIENT SHEET'), `font-size: 24px; color: ${C.ink}`)}
${game(l.code, 'px', T(l.code, '(no ID. no questions.)'), `font-size: 24px; line-height: ${lh}px; color: ${C.inkSoft}`)}
${sheetLabels.map((lab, i) => `<div style="display: flex; flex-direction: column">${game(l.code, 'px', lab + (l.code === 'fr' ? ' :' : (l.cjk === 'ja' || l.cjk === 'zh') ? '：' : ':'), `font-size: 24px; line-height: ${lh}px; color: ${C.inkSoft}`)}${game(l.code, 'px', values[i], `font-size: 24px; line-height: ${lh}px; color: ${C.pen || '#23407a'}`)}</div>`).join('')}
</div>
</div>
</div>`;
  };
  const body = `
${h1('Documents', 'Left: the printed data page. It is the forged object, so it keeps travel-document conventions: names, birthplaces and codes in Latin capitals, the issuing country\'s own header, dates in that country\'s format. The labels go bilingual, local over English, like a real passport (12 px under the 24 px value). Right: the client sheet. The customer writes it by hand, so it is in the player\'s language, birth date in a local style, which keeps the reformatting puzzle intact.')}
<div style="display: flex; flex-wrap: wrap; gap: 48px 64px">${LANGS.map(block).join('\n')}</div>`;
  return page('Documents in 8 languages', W, 2400, body, { fluidH: true });
};

// ---------------------------------------------------------------- Props: painted text
BOARDS.Props = () => {
  const W = 2440;
  const S = 3;
  const props = [
    { key: 'door', title: 'Door sign', w: 40, h: 16, draw: (p, l) => { p.rect(0, 0, 40, 16, '#5a3a22'); p.rect(2, 2, 36, 12, '#e6dcc4'); return drawCentered(p, 'body', T(l, 'OPEN', {}, 'sign'), 20, 4, '#3a6a2a', l); }, budget: 34 },
    { key: 'door2', title: 'Door sign, closed', w: 40, h: 16, draw: (p, l) => { p.rect(0, 0, 40, 16, '#5a3a22'); p.rect(2, 2, 36, 12, '#e6dcc4'); return drawCentered(p, 'body', T(l, 'CLOSED', {}, 'sign'), 20, 4, '#a8342b', l); }, budget: 34 },
    { key: 'refund', title: 'Counter sign', w: 48, h: 11, draw: (p, l) => { p.rect(0, 0, 48, 11, '#d8ccb0'); return drawCentered(p, 'tiny', T(l, 'NO REFUNDS'), 24, 3, '#2a211b', l); }, budget: 44 },
    { key: 'poster', title: 'Poster joke', w: 44, h: 54, draw: (p, l) => {
      p.rect(0, 0, 44, 54, '#efe6cf'); p.rect(2, 2, 40, 50, '#f6efe0');
      let w = drawCentered(p, 'body', T(l, 'SMILE!'), 22, 4, '#2a2420', l);
      p.rect(15, 14, 14, 14, '#e0b080'); p.rect(18, 19, 2, 2, '#2a2420'); p.rect(24, 19, 2, 2, '#2a2420'); p.rect(18, 24, 8, 1, '#2a2420');
      [T(l, 'JUST NOT'), T(l, 'IN YOUR'), T(l, 'PASSPORT', {}, 'poster')].forEach((s, i) => { w = Math.max(w, drawCentered(p, 'tiny', s, 22, 32 + i * 7, '#2a2420', l)); });
      return w; }, budget: 40 },
    { key: 'sticky', title: 'Printer sticky notes', w: 56, h: 26, draw: (p, l) => {
      p.rect(0, 0, 26, 26, '#e2cd48'); p.rect(28, 2, 26, 22, '#f0a0b0');
      let w = 0;
      [T(l, 'HIT IT'), T(l, 'IF IT'), T(l, 'STOPS')].forEach((s, i) => { w = Math.max(w, drawCentered(p, 'tiny', s, 13, 3 + i * 7, '#2a2418', l)); });
      [T(l, 'BUT'), T(l, 'SOFTLY')].forEach((s, i) => { w = Math.max(w, drawCentered(p, 'tiny', s, 41, 6 + i * 7, '#3a1a22', l)); });
      return w; }, budget: 24 },
    { key: 'binder', title: 'Binder spine', w: 40, h: 26, draw: (p, l) => { p.rect(0, 0, 40, 26, '#a8b4a0'); p.rect(2, 2, 36, 10, '#e6dcc4'); const a = drawCentered(p, 'tiny', T(l, 'HANDBOOK', {}, 'binder'), 20, 4, '#2a241c', l); const b = drawCentered(p, 'tiny', T(l, 'RULES'), 20, 16, '#2a241c', l); return Math.max(a, b); }, budget: 36 },
    { key: 'calendar', title: 'Wall calendar', w: 36, h: 40, draw: (p, l) => {
      p.rect(0, 0, 36, 40, '#f6efe0'); p.rect(0, 0, 36, 10, '#a8342b');
      const a = drawCentered(p, 'tiny', L.termForm(l, 'month.10', 'cal'), 18, 3, '#f6efe0', l);
      drawCentered(p, 'stamp', '6', 18, 14, '#2a241c', 'en');
      const b = drawCentered(p, 'tiny', L.termForm(l, 'weekday.1', 'cal'), 18, 31, '#5a5146', l);
      return Math.max(a, b); }, budget: 30 },
    { key: 'lcd', title: 'Printer LCD', w: 52, h: 11, draw: (p, l) => { p.rect(0, 0, 52, 11, '#1c2a1c'); return drawCentered(p, 'tiny', T(l, 'JAM! CLICK'), 26, 3, '#ffb0a0', l); }, budget: 48 },
    { key: 'monitor', title: 'Monitor', w: 52, h: 24, draw: (p, l) => {
      p.rect(0, 0, 52, 24, '#20354a'); p.rect(0, 0, 52, 8, '#4b3f6e');
      drawCentered(p, 'tiny', 'OFFICIAL-ISH 98', 26, 2, '#ece6d2', 'en');
      return drawCentered(p, 'tiny', T(l, '{n, plural, one {# NEW MESSAGE} other {# NEW MESSAGES}}', { n: 2 }), 26, 12, '#f0b23a', l); }, budget: 48 },
    { key: 'trays', title: 'Desk tray labels', w: 76, h: 9, draw: (p, l) => { p.rect(0, 0, 36, 9, '#d8c890'); p.rect(40, 0, 36, 9, '#d8c890'); const a = drawCentered(p, 'tiny', T(l, 'SHEETS'), 18, 2, '#3a3020', l); const b = drawCentered(p, 'tiny', T(l, 'BOOKLETS'), 58, 2, '#3a3020', l); return Math.max(a, b); }, budget: 34 },
    { key: 'cash', title: 'Cash box', w: 28, h: 11, draw: (p, l) => { p.rect(0, 0, 28, 11, '#5a6470'); return drawCentered(p, 'tiny', T(l, 'CASH'), 14, 3, '#c8d0d8', l); }, budget: 24 },
    { key: 'stamp', title: 'FULL GAME stamp', w: 48, h: 11, draw: (p, l) => { p.rect(0, 0, 48, 11, '#a8342b'); p.rect(1, 1, 46, 9, '#f4ecd8'); return drawCentered(p, 'tiny', T(l, 'FULL GAME', {}, 'stamp'), 24, 3, '#a8342b', l); }, budget: 44 },
  ];
  const head = `<div style="display: grid; grid-template-columns: 200px repeat(8, minmax(0, 1fr)); gap: 12px; align-items: end"><span></span>${LANGS.map(l => langTag(l)).join('')}</div>`;
  const rows = props.map(pr => {
    const cells = LANGS.map(l => {
      const d = DATA[l.code];
      if (!d) return `<div>${pending(l.code)}</div>`;
      try {
        const p = new Pix(pr.w, pr.h);
        const w = pr.draw(p, l.code);
        const cjk = !!l.cjk;
        const over = w > pr.budget;
        return `<div style="display: flex; flex-direction: column; gap: 6px; align-items: flex-start">${p.svg(S, pr.title)}${over ? flag(cjk ? 'needs 8 px CJK' : '+' + (w - pr.budget) + ' px', cjk ? 'warn' : 'bad') : ''}</div>`;
      } catch (e) { return `<div>${pending(l.code)}</div>`; }
    }).join('');
    return `<div style="display: grid; grid-template-columns: 200px repeat(8, minmax(0, 1fr)); gap: 12px; align-items: start; padding: 14px 0; border-top: 2px solid ${C.panel2}"><span style="font-size: 15px; font-weight: 600; color: ${C.text}">${esc(pr.title)}</span>${cells}</div>`;
  }).join('\n');
  const body = `
${h1('Pixel-art props', 'Words painted into the shop at 3× (one art pixel = 3 px here, 4 px in game). Latin languages use the 3×5 and 5×7 bitmap fonts with the proposed accent marks. CJK cells use the 12 px pixel font at one art pixel per font pixel: amber means the prop needs the 8 px CJK bitmap font (or a wider prop). Red means a Latin translation is wider than the prop.')}
${head}
${rows}`;
  return page('Pixel-art props in 8 languages', W, 2300, body, { fluidH: true });
};

// ---------------------------------------------------------------- Language picker
BOARDS.Picker = () => {
  const W = 1760, H = 1180;
  const settingsRow = l => {
    const d = DATA[l.code];
    const lab = T(l.code, 'LANGUAGE');
    if (!d || lab == null) return `<div style="display: flex; gap: 16px; align-items: center">${pending(l.code)}</div>`;
    return `<div style="display: flex; align-items: center; gap: 0; padding: 6px 0">${game(l.code, 'stamp', lab, `width: 300px; font-size: 24px; color: ${C.text}`)}<span style="display: inline-block; padding: 4px 12px 6px 12px; background: #2e251d; border: 4px solid; border-color: #5a4a3a #120e0b #120e0b #5a4a3a">${game('en', 'stamp', '◀', `font-size: 24px; color: ${C.text}`)}</span>${game(l.code, 'px', l.autonym, `width: 220px; text-align: center; font-size: 24px; color: ${C.accent}`)}<span style="display: inline-block; padding: 4px 12px 6px 12px; background: #2e251d; border: 4px solid; border-color: #5a4a3a #120e0b #120e0b #5a4a3a">${game('en', 'stamp', '▶', `font-size: 24px; color: ${C.text}`)}</span></div>`;
  };
  const grid = LANGS.map((l, i) => `<div style="display: flex; align-items: center; justify-content: center; height: 72px; border: 4px solid; ${i === 0 ? `border-color: ${C.accent}; background: #4a3a22;` : `border-color: #5a4a3a #120e0b #120e0b #5a4a3a; background: #2e251d;`}"><span class="${fcls(l.code, 'stamp')}" lang="${l.html}" style="font-size: 36px; color: ${C.text}">${esc(l.autonym)}</span></div>`).join('');
  const step = (n, t, b) => `<div style="display: flex; gap: 14px"><span style="font-size: 26px; font-weight: 800; color: ${C.accent}; width: 32px">${n}</span><div style="display: flex; flex-direction: column; gap: 4px"><span style="font-size: 17px; font-weight: 700; color: ${C.text}">${esc(t)}</span><span style="font-size: 15px; line-height: 1.5; color: ${C.muted}">${b}</span></div></div>`;
  const body = `
${h1('Language picker', 'No question on first launch when we can guess well; one row in Settings to change it any time.')}
<div style="display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 48px">
<div style="display: flex; flex-direction: column; gap: 22px">
${h2('How the language is chosen')}
${step('1', 'Saved choice', 'If the player picked a language before (PlayerPrefs <code>le.lang</code>), use it.')}
${step('2', 'Steam client language', 'SteamApps.GetCurrentGameLanguage(): turkish, german, french, spanish / latam, japanese, koreana, schinese map to our 7. The demo and builds without Steam skip this.')}
${step('3', 'System language', 'Application.systemLanguage, then the OS UI culture (zh-CN / zh-SG / zh-Hans to Simplified Chinese; zh-TW / zh-HK fall to English until Traditional exists).')}
${step('4', 'English', 'Everything else.')}
${h2('First boot, only if the guess was English on a non-English system')}
<div style="background: rgba(11, 9, 7, 0.9); border: 4px solid; border-color: ${C.hi} ${C.lo} ${C.lo} ${C.hi}; padding: 24px; display: grid; grid-template-columns: repeat(2, minmax(0, 1fr)); gap: 10px">${grid}</div>
<p style="margin: 0; font-size: 15px; line-height: 1.5; color: ${C.muted}">One screen after the studio splash: eight buttons, each name in its own language and font, arrows and Enter work. It is skipped whenever steps 1–3 found a supported language.</p>
</div>
<div style="display: flex; flex-direction: column; gap: 14px">
${h2('Settings row in every language')}
<p style="margin: 0; font-size: 15px; line-height: 1.5; color: ${C.muted}">Same row pattern as VOLUME / MUSIC: label column 300 px, ◀ value ▶. The value is always the autonym, so a player who lands in the wrong language can still find theirs. Switching rebuilds the open screens at once; the shop keeps running.</p>
${LANGS.map(settingsRow).join('')}
</div>
</div>`;
  return page('Language picker', W, H, body);
};

// ---------------------------------------------------------------- Rules: formats and typography
BOARDS.Rules = () => {
  const W = 1760;
  const rows = LANGS.map(l => {
    const d = DATA[l.code];
    const meta = (d && d.meta) || {};
    const ex = (en, vars, ctx) => { const s = T(l.code, en, vars, ctx); return s == null ? '…' : s; };
    const date = d ? format(l.code, (l.code === 'en' ? '{weekday}, {d} {month} {yyyy}' : (d.strings[L.idOf('{weekday}, {d} {month} {yyyy}', 'date-long')] || '')), { weekday: L.termForm(l.code, 'weekday.1', 'name'), d: 6, m: 10, month: L.termForm(l.code, 'month.10', 'name'), yyyy: 2008 }) : '…';
    const cells = [
      d ? money(l.code, 1200) : '…',
      d ? (meta.percent || '{n}%').replace('{n}', '40') : '…',
      date,
      ex('{n, plural, one {# unread message} other {# unread messages}} on the computer', { n: 3 }),
      ex('Why does this say {country|upper}?', { country: 'TR' }),
    ];
    return `<div style="display: grid; grid-template-columns: 200px 140px 110px 1.4fr 1.6fr 1.3fr; gap: 18px; padding: 16px 0; border-top: 2px solid ${C.panel2}; align-items: baseline">${langTag(l)}${cells.map(c => game(l.code, 'px', c, `font-size: 24px; line-height: ${l.cjk ? 30 : 26}px; color: ${C.text}`)).join('')}</div>`;
  }).join('');
  const rule = (t, b) => `<div style="background: ${C.panel}; padding: 18px 20px; display: flex; flex-direction: column; gap: 8px"><span style="font-size: 16px; font-weight: 700; color: ${C.text}">${esc(t)}</span><span style="font-size: 14px; line-height: 1.55; color: ${C.muted}">${b}</span></div>`;
  const body = `
${h1('Formats and typography', 'What the formatter does per language, shown on real strings: money, percent, the long date on the day report, a plural, and a country name forced to capitals.')}
<div style="display: grid; grid-template-columns: 200px 140px 110px 1.4fr 1.6fr 1.3fr; gap: 18px; font-size: 13px; font-weight: 700; color: ${C.muted}; text-transform: uppercase"><span>Language</span><span>Money</span><span>Percent</span><span>Long date</span><span>Plural</span><span>|upper</span></div>
${rows}
${h2('Rules the code enforces')}
<div style="display: grid; grid-template-columns: repeat(3, minmax(0, 1fr)); gap: 18px">
${rule('Turkish casing', 'Upper-casing maps i→İ and ı→I. Never ToUpperInvariant on display text. Lower-casing the reverse. Sorting and comparisons of typed document data stay invariant.')}
${rule('German ß', 'Capitals turn ß into SS (the stamp font also has ẞ for strings written in caps). Compound words make labels long: buttons are written short on purpose.')}
${rule('French spacing', 'A space before ; : ! ? » and after « becomes a narrow no-break space (U+202F), so punctuation never starts a line.')}
${rule('CJK line breaking', 'No spaces: lines break between characters, but never before 、。！？」）… or after 「（. Sentences join without a space. Body line height 30 px instead of 26 px.')}
${rule('Korean particles', 'Translations write {country}(이)가. After a Hangul word the formatter picks 이 or 가 (also 을/를, 은/는, 과/와, 으로/로). After Latin names it keeps the combined form, so names take 씨.')}
${rule('Plurals and gender', 'ICU plural per language: English, German, Spanish, Turkish one/other; French counts 0 as singular; Japanese, Korean and Chinese have no plural. Gender selects only where the language needs them.')}
</div>`;
  return page('Formats and typography', W, 1900, body, { fluidH: true });
};

// ---------------------------------------------------------------- shared bits for the card boards
const lhOf = l => (LANGS.find(x => x.code === l).cjk ? 30 : 26);
function overBadge(w, budget) { return w > budget ? `<span style="position: absolute; right: -8px; top: -12px">${flag('+' + (w - budget) + ' px')}</span>` : ''; }
function bigBtn(lang, text, budget, primary) {
  const w = Math.round(widthFontPx('stamp', text) * 3);
  return `<div style="position: relative; margin: 6px 40px; padding: 12px 30px 14px 30px; text-align: center; background: ${primary ? '#b8782a' : '#2e251d'}; border: 4px solid; border-color: ${primary ? '#f0b858 #5a3810 #5a3810 #f0b858' : '#5a4a3a #120e0b #120e0b #5a4a3a'}; ${w > budget ? `outline: 3px solid ${C.bad};` : ''}">${game(lang, 'stamp', text, `font-size: 36px; line-height: 40px; color: ${primary ? '#1c1206' : C.text}; white-space: nowrap`)}${overBadge(w, budget)}</div>`;
}
function smallBtn(lang, text, opts = {}) {
  const font = opts.font || 'stamp';
  const w = Math.round(widthFontPx(font, text) * 2);
  const budget = opts.budget || 9999;
  const bg = opts.say ? '#263329' : opts.ghost ? 'transparent' : opts.os ? C.osFace : '#2e251d';
  const bc = opts.say ? '#4f6455 #0e1610 #0e1610 #4f6455' : opts.os ? '#efe8d2 #4e4839 #4e4839 #efe8d2' : '#5a4a3a #120e0b #120e0b #5a4a3a';
  const col = opts.os ? C.osInk : C.text;
  return `<span style="position: relative; display: inline-block; margin: 4px; padding: ${opts.say ? '6px 12px 8px 12px' : '8px 18px 10px 18px'}; background: ${bg}; border: ${opts.ghost ? 3 : 4}px solid; border-color: ${opts.ghost ? '#5a4a3a' : bc}; ${w > budget ? `outline: 3px solid ${C.bad};` : ''}">${game(lang, font, text, `font-size: 24px; line-height: ${lhOf(lang)}px; color: ${col}; white-space: nowrap`)}${overBadge(w, budget)}</span>`;
}
const langGrid = (blocks, gap = '48px 64px') => `<div style="display: flex; flex-wrap: wrap; gap: ${gap}">${blocks}</div>`;
const notReady = l => !DATA[l.code] || !DATA[l.code].complete;
const waitBlock = (l, w) => `<div style="display: flex; flex-direction: column; gap: 10px; width: ${w}px">${langTag(l)}${pending(l.code)}</div>`;

// ---------------------------------------------------------------- Day cards: day start + day report
BOARDS.Cards = () => {
  const W = 2440;
  const block = l => {
    if (notReady(l)) return waitBlock(l, 1100);
    const lc = l.code, lh = lhOf(lc);
    const longDate = format(lc, lc === 'en' ? '{weekday}, {d} {month} {yyyy}' : DATA[lc].strings[L.idOf('{weekday}, {d} {month} {yyyy}', 'date-long')], { weekday: L.termForm(lc, 'weekday.2', 'name'), d: 7, m: 10, month: L.termForm(lc, 'month.10', 'name'), yyyy: 2008 });
    const row = (label, value, cls) => `<div style="display: flex; justify-content: space-between; gap: 24px; padding: 4px 0; border-bottom: 2px solid #c9bda2">${game(lc, 'px', label, `font-size: 24px; line-height: ${lh}px; color: ${cls === 'minor' ? C.inkSoft : C.ink}`)}${game(lc, 'stamp', value, `font-size: 24px; line-height: ${lh}px; white-space: nowrap; color: ${cls === 'good' ? '#2f7a35' : cls === 'bad' ? '#a8342b' : cls === 'minor' ? C.inkSoft : C.ink}`)}</div>`;
    const m = n => money(lc, n);
    return `<div style="display: flex; flex-direction: column; gap: 14px; width: 1100px">
${langTag(l)}
<div style="display: flex; gap: 24px; align-items: flex-start">
<div style="width: 520px; flex-shrink: 0; box-sizing: border-box; background: rgb(6, 5, 4); padding: 28px; display: flex; flex-direction: column; align-items: center; gap: 10px">
${game(lc, 'stamp', T(lc, 'DAY {day}', { day: 2 }), `font-size: 96px; line-height: 100px; color: ${C.text}`)}
${game(lc, 'px', T(lc, 'LAST DAY OF THE DEMO'), `font-size: 24px; line-height: ${lh}px; color: ${C.accent}`)}
${game(lc, 'px', T(lc, '{n, plural, one {# unread message} other {# unread messages}} on the computer', { n: 1 }), `font-size: 24px; line-height: ${lh}px; color: ${C.text}`)}
${game(lc, 'px', T(lc, '{n, plural, one {# order} other {# orders}} due today', { n: 2 }) + ' ' + T(lc, '({n, plural, one {# pickup} other {# pickups}})', { n: 1 }), `font-size: 24px; line-height: ${lh}px; color: ${C.text}; text-align: center`)}
${game(lc, 'px', T(lc, 'A note on the counter says: "Busier today. Read your mail and the news before you flip the sign. - R."'), `font-size: 24px; line-height: ${lh}px; color: ${C.muted}; text-align: center`)}
${smallBtn(lc, T(lc, 'START THE DAY'), { budget: 440 })}
</div>
<div style="width: 556px; flex-shrink: 0; box-sizing: border-box; background: ${C.paper}; padding: 28px 32px; border-right: 8px solid #1a1410; border-bottom: 8px solid #1a1410; display: flex; flex-direction: column">
${game(lc, 'stamp', T(lc, 'DAY {day}  -  {date}', { day: 2, date: longDate }), `font-size: 24px; line-height: ${lh}px; color: ${C.ink}; margin-bottom: 14px`)}
${row(T(lc, 'Revenue'), m(1300), 'good')}
${row(T(lc, 'Expenses'), m(-410), 'bad')}
${row(T(lc, 'Rent'), m(-120), 'minor')}
${row(T(lc, 'Electricity & water'), m(-30), 'minor')}
${row(T(lc, 'Paper, ink, booklets'), m(-60), 'minor')}
${row(T(lc, 'Handbook', {}, 'ledger'), m(-200), 'minor')}
${row(T(lc, 'Profit'), m(890), 'good')}
${row(T(lc, 'Customers'), '4')}
${row(T(lc, 'Jobs accepted'), '3')}
${row(T(lc, 'Jobs completed'), '2')}
${row(T(lc, 'Orders remaining'), '1')}
${row(T(lc, 'Reputation'), '24 ↑')}
${row(T(lc, 'Heat'), '12 -')}
${row(T(lc, 'Cash'), m(1340))}
${game(lc, 'px', T(lc, 'You\'re in debt. The landlord has started knocking.'), `font-size: 24px; line-height: ${lh}px; color: #a8342b; margin-top: 12px`)}
</div>
</div>
</div>`;
  };
  const body = `
${h1('Day cards', 'Left: the day-start card (1000 px wide in game, shown here at its column width). Right: the day report, a paper ledger with labels in Legit Pixel and amounts in Legit Stamp. Amounts use each language\'s money format; long labels such as German "Strom & Wasser" or French "Électricité et eau" must still leave room for the figure.')}
${langGrid(LANGS.map(block).join('\n'))}`;
  return page('Day cards in 8 languages', W, 3300, body, { fluidH: true });
};

// ---------------------------------------------------------------- Menus: pause + settings + demo end
BOARDS.Menus = () => {
  const W = 1760;
  const block = l => {
    if (notReady(l)) return waitBlock(l, 1560);
    const lc = l.code, lh = lhOf(lc);
    const setRow = (label, value) => {
      const w = Math.round(widthFontPx('stamp', label) * 2);
      return `<div style="position: relative; display: flex; align-items: center; min-height: 48px">${game(lc, 'stamp', label, `width: 300px; flex-shrink: 0; font-size: 24px; line-height: ${lh}px; color: ${C.text}; ${w > 300 ? `outline: 3px solid ${C.bad};` : ''}`)}${w > 300 ? `<span style="position: absolute; left: 260px; top: -10px">${flag('+' + (w - 300) + ' px')}</span>` : ''}${value}</div>`;
    };
    const onOff = (on) => smallBtn(lc, T(lc, on ? 'ON' : 'OFF'));
    const pips = `<span style="display: inline-flex; gap: 4px">${Array.from({ length: 10 }, (_, i) => `<span style="width: 18px; height: 24px; background: ${i < 7 ? C.accent : '#3a3229'}"></span>`).join('')}</span>`;
    return `<div style="display: flex; flex-direction: column; gap: 14px; width: 1560px">
${langTag(l)}
<div style="display: flex; gap: 24px; align-items: flex-start">
<div style="width: 600px; flex-shrink: 0; box-sizing: border-box; background: ${C.panel}; border: 4px solid; border-color: ${C.hi} ${C.lo} ${C.lo} ${C.hi}; padding: 30px 0; display: flex; flex-direction: column">
${game(lc, 'stamp', T(lc, 'PAUSED'), `font-size: 48px; line-height: 52px; text-align: center; color: ${C.text}; margin-bottom: 8px`)}
${bigBtn(lc, T(lc, 'RESUME'), 384, true)}
${bigBtn(lc, T(lc, 'HANDBOOK'), 384)}
${bigBtn(lc, T(lc, 'SETTINGS'), 384)}
${bigBtn(lc, T(lc, 'ACHIEVEMENTS'), 384)}
${bigBtn(lc, T(lc, 'RESTART DEMO'), 384)}
${bigBtn(lc, T(lc, 'SAVE & QUIT'), 384)}
${bigBtn(lc, T(lc, 'QUIT'), 384)}
${game(lc, 'px', T(lc, 'F1 hints on/off   ·   H handbook'), `font-size: 24px; line-height: ${lh}px; text-align: center; color: ${C.muted}; margin-top: 8px`)}
</div>
<div style="width: 900px; flex-shrink: 0; box-sizing: border-box; background: ${C.panel}; border: 4px solid; border-color: ${C.hi} ${C.lo} ${C.lo} ${C.hi}; padding: 30px; display: flex; flex-direction: column; gap: 6px">
${game(lc, 'stamp', T(lc, 'SETTINGS'), `font-size: 48px; line-height: 52px; text-align: center; color: ${C.text}; margin-bottom: 8px`)}
${setRow(T(lc, 'VOLUME'), pips)}
${setRow(T(lc, 'MUSIC'), pips)}
${setRow(T(lc, 'FULLSCREEN'), onOff(true))}
${setRow(T(lc, 'HINTS & TUTORIAL'), onOff(true))}
${setRow(T(lc, 'LANGUAGE'), game(lc, 'px', '◀  ' + l.autonym + '  ▶', `font-size: 24px; color: ${C.accent}`))}
${game(lc, 'px', T(lc, 'R.\'s notes on both days and the hint line at the bottom of the shop. F1 switches them in play.'), `font-size: 24px; line-height: ${lh}px; color: ${C.muted}`)}
${game(lc, 'px', T(lc, '▲ ▼ pick   ·   ◀ ▶ adjust   ·   ESC back'), `font-size: 24px; line-height: ${lh}px; color: ${C.muted}; text-align: center; margin-top: 6px`)}
</div>
</div>
<div style="box-sizing: border-box; background: rgba(6, 5, 4, 0.88); border: 4px solid #3a3229; padding: 22px 28px; display: flex; flex-direction: column; gap: 8px">
${game(lc, 'stamp', T(lc, 'THANKS FOR PLAYING'), `font-size: 48px; line-height: 52px; color: ${C.text}`)}
${game(lc, 'px', T(lc, 'That\'s the demo: two days behind the counter. In the full game the shop stays open, the borders keep changing and word of your work keeps spreading.'), `font-size: 24px; line-height: ${lh}px; color: ${C.muted}`)}
<div style="display: flex; flex-wrap: wrap">${smallBtn(lc, T(lc, 'WISHLIST ON STEAM'))}${smallBtn(lc, T(lc, 'PLAY AGAIN'))}${smallBtn(lc, T(lc, 'QUIT'))}</div>
</div>
</div>`;
  };
  const body = `
${h1('Pause, settings, demo end', 'At true size: the 600 px pause card holds 452 px buttons with 30 px padding, so a 36 px Legit Stamp label has 384 px (red = too wide). The 900 px settings card gives labels a 300 px column. The settings help text and the demo-end paragraph wrap freely.')}
${langGrid(LANGS.map(block).join('\n'))}`;
  return page('Pause, settings and demo end in 8 languages', W, 7600, body, { fluidH: true });
};

// ---------------------------------------------------------------- Photo: camera panel + crop panel
BOARDS.Photo = () => {
  const W = 2440;
  const block = l => {
    if (notReady(l)) return waitBlock(l, 1120);
    const lc = l.code, lh = lhOf(lc);
    const sec = t => game(lc, 'stamp', t, `display: block; font-size: 24px; line-height: ${lh}px; color: ${C.muted}; margin-top: 14px; margin-bottom: 2px`);
    const sw = (t, bg) => `<span style="display: inline-block; min-width: 150px; text-align: center; margin: 4px; padding: 8px 18px 10px 18px; background: ${bg}; border: 4px solid; border-color: rgba(255,255,255,0.45) rgba(0,0,0,0.5) rgba(0,0,0,0.5) rgba(255,255,255,0.45)">${game(lc, 'stamp', t, 'font-size: 24px; color: #1a1612; white-space: nowrap')}</span>`;
    const check = (t, ok) => `<div style="display: flex; gap: 10px; align-items: baseline">${game('en', 'stamp', ok ? '✓' : '×', `font-size: 24px; color: ${ok ? C.good : C.bad}`)}${game(lc, 'px', t, `font-size: 24px; line-height: ${lh}px; color: ${C.text}`)}</div>`;
    return `<div style="display: flex; flex-direction: column; gap: 14px; width: 1120px">
${langTag(l)}
<div style="box-sizing: border-box; background: rgb(14, 12, 11); border: 4px solid #2a2219; padding: 10px 20px 16px 20px">
${game(lc, 'stamp', T(lc, 'CAMERA  -  {camera}', { camera: 'Snapmatic 2.1MP' }), `display: block; font-size: 24px; line-height: ${lh}px; color: ${C.text}`)}
${game(lc, 'px', T(lc, '{name}  -  {item.bare}', { name: 'Samir Haddad', item: 'FR.passport' }), `display: block; font-size: 24px; line-height: ${lh}px; color: ${C.muted}`)}
${sec(T(lc, 'BACKDROP'))}
<div style="display: flex; flex-wrap: wrap">${sw(T(lc, 'WHITE', {}, 'backdrop'), '#f4f1ea')}${sw(T(lc, 'LIGHT GRAY', {}, 'backdrop'), '#c8c8c4')}${sw(T(lc, 'BLUE', {}, 'backdrop'), '#7aa0d8')}${sw(T(lc, 'RED', {}, 'backdrop'), '#d86a5a')}</div>
${sec(T(lc, 'FRAMING'))}
<div style="display: flex; flex-wrap: wrap">${smallBtn(lc, T(lc, 'ZOOM -'))}${smallBtn(lc, T(lc, 'ZOOM +'))}${smallBtn(lc, T(lc, 'RESET'))}</div>
${game(lc, 'px', T(lc, 'Drag the HEAD to turn it  ·  drag the SHOULDERS to slide them  ·  drag the BACKGROUND to move the camera  ·  scroll to zoom  ·  click glasses/hat to take them off'), `display: block; font-size: 24px; line-height: ${lh}px; color: ${C.muted}; margin: 4px 6px`)}
${sec(T(lc, 'SAY'))}
<div style="display: flex; flex-wrap: wrap">${['LOOK AT THE CAMERA', 'STOP SMILING', 'OPEN YOUR EYES', 'HOLD STILL', 'GLASSES OFF', 'HAT OFF'].map(s => smallBtn(lc, T(lc, s), { font: 'px', say: true })).join('')}</div>
<div style="display: flex; flex-wrap: wrap; align-items: center; margin-top: 10px">${smallBtn(lc, T(lc, 'SHUTTER'), { budget: 300 })}${game(lc, 'px', T(lc, '(SPACE)'), `font-size: 24px; color: ${C.muted}`)}<span style="flex: 1"></span>${smallBtn(lc, T(lc, 'HANDBOOK (H)'), { ghost: true })}${smallBtn(lc, T(lc, 'STEP AWAY (ESC)'), { ghost: true })}${smallBtn(lc, T(lc, 'DONE - THANK YOU'))}</div>
${game(lc, 'px', T(lc, 'They\'re getting restless.'), `display: block; font-size: 24px; line-height: ${lh}px; color: ${C.accent}; margin-top: 6px`)}
</div>
<div style="box-sizing: border-box; background: rgb(14, 12, 11); border: 4px solid #2a2219; padding: 14px 20px">
${game(lc, 'stamp', T(lc, 'CROP'), `display: block; font-size: 48px; line-height: 52px; color: ${C.text}`)}
${game(lc, 'px', T(lc, 'Top of the head on the dashed line. Nose on the centre line. Then size it: the chin goes in the red band.'), `display: block; font-size: 24px; line-height: ${lh}px; color: ${C.text}`)}
<div style="display: flex; gap: 12px; margin: 10px 0">${['TOP OF HEAD', 'NOSE'].map(s => `<span style="border: 2px dashed ${C.accent}; padding: 2px 8px">${game(lc, 'stamp', T(lc, s), `font-size: 24px; color: ${C.accent}`)}</span>`).join('')}<span style="background: rgba(192,57,43,0.35); padding: 2px 8px">${game(lc, 'stamp', T(lc, 'CHIN {min}-{max}', { min: format(lc, (DATA[lc].meta && DATA[lc].meta.percent) || '{n}%', { n: 60 }), max: format(lc, (DATA[lc].meta && DATA[lc].meta.percent) || '{n}%', { n: 70 }) }), 'font-size: 24px; color: #ffd0c8')}</span></div>
${game(lc, 'stamp', T(lc, 'RESULT'), `display: block; font-size: 24px; color: ${C.muted}; margin-top: 4px`)}
${check(T(lc, 'TOP OF HEAD: on the line'), true)}
${check(T(lc, 'NOT CENTRED: slide the frame left'), false)}
${check(T(lc, 'Head {pct}% ({who} {range})', { pct: 58, who: L.upper(lc, L.termForm(lc, 'country.FR', 'name')), range: '60-70%' }) + T(lc, ': too small'), false)}
<div style="display: flex; flex-wrap: wrap; margin-top: 10px">${smallBtn(lc, T(lc, 'GUIDES: ON'))}${smallBtn(lc, T(lc, 'RESET'))}<span style="flex: 1"></span>${smallBtn(lc, T(lc, 'BACK'), { ghost: true })}${smallBtn(lc, T(lc, 'DONE'))}</div>
</div>
</div>`;
  };
  const body = `
${h1('Camera and crop', 'The camera panel (960 px) and the crop screen\'s side panel (880 px). SAY buttons wrap, so longer languages add a row and push SHUTTER down the fixed-height panel; the crop checklist lines are full sentences and must stay one line each where possible.')}
${langGrid(LANGS.map(block).join('\n'))}`;
  return page('Camera and crop in 8 languages', W, 4400, body, { fluidH: true });
};

// ---------------------------------------------------------------- Handbook: tabs + a country page
BOARDS.Handbook = () => {
  const W = 2440;
  const block = l => {
    if (notReady(l)) return waitBlock(l, 1120);
    const lc = l.code, lh = lhOf(lc);
    const cname = id => L.upper(lc, L.termForm(lc, 'country.' + id, 'name'));
    // In game: flag (3x pixel art) then a column with the name and, under it, the state; names wider
    // than the column (~262 px) wrap to a second line, as UNITED ARAB EMIRATES already does in English.
    const tab = (label, state, active) => {
      const w = Math.round(widthFontPx('stamp', label) * 2);
      const wraps = w > 262;
      return `<div style="position: relative; display: flex; gap: 8px; align-items: flex-start; padding: 7px 12px 9px 10px; margin-bottom: 4px; background: ${active ? C.paper : '#c9bda2'}; border-left: 6px solid ${active ? C.red : '#8a7e64'}; ${active ? 'transform: translateX(-8px);' : ''}"><span style="width: 36px; height: 24px; flex-shrink: 0; background: #6f7d8c; margin-top: 2px"></span><div style="display: flex; flex-direction: column; min-width: 0; width: 262px">${game(lc, 'stamp', label, `font-size: 24px; line-height: ${lh}px; color: ${C.ink}`)}${state ? game(lc, 'px', state, `font-size: 24px; line-height: ${lh}px; color: ${C.red}; margin-top: 2px`) : ''}</div>${wraps ? `<span style="position: absolute; right: -8px; top: -10px">${flag('2 lines', 'warn')}</span>` : ''}</div>`;
    };
    const hrow = (k, v) => `<div style="display: grid; grid-template-columns: 260px 1fr; gap: 16px; padding: 4px 0; border-bottom: 2px solid #c9bda2">${game(lc, 'stamp', k, `font-size: 24px; line-height: ${lh}px; color: ${C.inkSoft}`)}${game(lc, 'px', v, `font-size: 24px; line-height: ${lh}px; color: ${C.ink}`)}</div>`;
    const pct = n => format(lc, (DATA[lc].meta && DATA[lc].meta.percent) || '{n}%', { n });
    return `<div style="display: flex; flex-direction: column; gap: 14px; width: 1120px">
${langTag(l)}
<div style="display: flex; gap: 20px; align-items: flex-start">
<div style="flex: 1; min-width: 0; box-sizing: border-box; background: ${C.paper}; padding: 24px 30px; border-right: 8px solid #1a1410; border-bottom: 8px solid #1a1410">
${game(lc, 'stamp', T(lc, '{country|upper} - PHOTO', { country: 'FR' }), `display: block; font-size: 36px; line-height: 40px; color: ${C.ink}; margin-bottom: 12px`)}
${hrow(T(lc, 'BACKGROUND'), T(lc, 'LIGHT GRAY', {}, 'backdrop'))}
${hrow(T(lc, 'EXPRESSION'), T(lc, 'NEUTRAL, MOUTH CLOSED'))}
${hrow(T(lc, 'EYES'), T(lc, 'OPEN, LOOKING INTO THE CAMERA'))}
${hrow(T(lc, 'HEAD'), T(lc, 'FACING FORWARD, LEVEL'))}
${hrow(T(lc, 'GLASSES'), T(lc, 'NOT ALLOWED'))}
${hrow(T(lc, 'HEADWEAR'), T(lc, 'NOT ALLOWED'))}
${hrow(T(lc, 'HEAD SIZE'), pct(60) + ' - ' + pct(70))}
${hrow('', T(lc, '(top of hair or hat to chin, measured on the crop ruler)'))}
${hrow(T(lc, 'PHOTO SIZE'), T(lc, '35 x 45, head centred'))}
${game(lc, 'px', '– ' + T(lc, 'Gray. Not white. GRAY.'), `display: block; font-size: 24px; line-height: ${lh}px; color: ${C.pen || '#23407a'}; margin-top: 12px`)}
</div>
<div style="width: 340px; flex-shrink: 0">
${tab(T(lc, 'BASICS'), '', false)}
${tab(cname('FR'), T(lc, 'OUTDATED'), true)}
${tab(cname('TR'), T(lc, 'BUY {money}', { money: 250 }), false)}
${tab(cname('DE'), T(lc, 'NEEDS {n} REP', { n: 15 }), false)}
${tab(cname('IT'), T(lc, 'LOCKED'), false)}
${tab(cname('US'), T(lc, 'LOCKED'), false)}
${tab(cname('UK'), '', false)}
${tab(cname('KR'), '', false)}
${tab(cname('AE'), '', false)}
${tab(T(lc, 'VISAS'), '', false)}
</div>
</div>
</div>`;
  };
  const body = `
${h1('Handbook', 'A country page and the tab column (340 px). Each tab is a flag, the country name in capitals, and under it a state (OUTDATED, BUY $250, NEEDS 15 REP, LOCKED). Names wider than about 262 px wrap to a second line, which English UNITED ARAB EMIRATES already does; amber marks the tabs that wrap. German chose GROSSBRITANNIEN and VAE to keep tabs short.')}
${langGrid(LANGS.map(block).join('\n'))}`;
  return page('Handbook in 8 languages', W, 3200, body, { fluidH: true });
};

// ================================================================ canvas.json
const LAYOUT = [
  ['Main', 'Overview', 1760, 1220],
  ['Type', 'Fonts and type', 1760, 1800],
  ['Glyphs', 'New glyphs', 1760, 1280],
  ['Picker', 'Language picker', 1760, 1180],
  ['TitleMenu', 'Title menu', 2440, 2000],
  ['Notes', 'Notes, hints, dialogue', 2440, 3800],
  ['Computer', 'Computer', 2440, 3300],
  ['Menus', 'Pause, settings, demo end', 1760, 7600],
  ['Cards', 'Day cards', 2440, 3300],
  ['Photo', 'Camera and crop', 2440, 4400],
  ['Handbook', 'Handbook', 2440, 3200],
  ['Documents', 'Documents', 2440, 2500],
  ['Props', 'Pixel-art props', 2440, 2300],
  ['Rules', 'Formats and typography', 1760, 1900],
];
function canvasJson() {
  // Row 1: overview boards; rows 2-3: screens; row 4: documents, art and rules.
  const rows = [['Main', 'Type', 'Glyphs', 'Picker'], ['TitleMenu', 'Notes', 'Computer', 'Menus'], ['Cards', 'Photo', 'Handbook'], ['Documents', 'Props', 'Rules']];
  const boards = {}; let y = 0;
  for (const r of rows) {
    let x = 0, rowH = 0;
    for (const k of r) {
      const [, title, w, h] = LAYOUT.find(e => e[0] === k);
      boards[k + '.dc.html'] = { x, y, w, h, title };
      x += w + 80; rowH = Math.max(rowH, h);
    }
    y += rowH + 120 + 260;
  }
  const notes = {
    t1: { x: 0, y: -300, text: 'LEGIT ENOUGH · localization design', kind: 'title1', maxW: 7400 },
    t2: { x: 0, y: boards['TitleMenu.dc.html'].y - 300, text: 'Screens in 8 languages', kind: 'title1', maxW: 7400 },
    t3: { x: 0, y: boards['Documents.dc.html'].y - 300, text: 'Documents, painted props, formats', kind: 'title1', maxW: 7400 },
  };
  return {
    v: 3,
    createdOnFiles: { v: 1, at: new Date().toISOString().replace(/\.\d+Z$/, 'Z') },
    title: 'Legit Enough: localization design (8 languages)',
    launch: { view: 'canvas' },
    pages: [],
    boards,
    order: LAYOUT.map(e => e[0] + '.dc.html'),
    notes,
    designSystems: [],
  };
}

// ================================================================ main
const want = process.argv.slice(2);
const keys = want.length ? want : Object.keys(BOARDS);
for (const k of keys) {
  if (k === 'canvas') continue;
  const html = BOARDS[k]();
  fs.writeFileSync(path.join(OUT, k + '.dc.html'), html);
  console.log('wrote', k, (html.length / 1024).toFixed(1) + ' KB');
}
if (!want.length || want.includes('canvas')) {
  fs.writeFileSync(path.join(OUT, 'canvas.json'), JSON.stringify(canvasJson(), null, 1));
  console.log('wrote canvas.json');
}
