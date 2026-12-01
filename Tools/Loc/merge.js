// Merges translation parts into one language file.
//   node Tools/Loc/merge.js <lang>
// Reads Tools/Loc/work/<lang>/*.json in name order. Each part may hold "meta", "strings" and/or
// "terms"; later parts win on duplicate keys. Writes Tools/Loc/lang/<lang>.json with strings in
// source order, then runs no checks (use check.js).
'use strict';
const fs = require('fs');
const path = require('path');
const lang = process.argv[2];
if (!lang) { console.log('usage: node Tools/Loc/merge.js <lang>'); process.exit(2); }
const SRC = JSON.parse(fs.readFileSync(path.join(__dirname, 'source.json'), 'utf8'));
const dir = path.join(__dirname, 'work', lang);
const parts = fs.readdirSync(dir).filter(f => f.endsWith('.json')).sort();
const meta = {}, strings = {}, terms = {};
for (const p of parts) {
  let j;
  try { j = JSON.parse(fs.readFileSync(path.join(dir, p), 'utf8')); }
  catch (e) { console.error(`${p}: invalid JSON: ${e.message}`); process.exit(1); }
  Object.assign(meta, j.meta || {});
  Object.assign(strings, j.strings || {});
  for (const [k, v] of Object.entries(j.terms || {})) terms[k] = { ...(terms[k] || {}), ...v };
}
// Ids no longer in source.json (strings that left the game) are pruned, with a note.
const ordered = {};
for (const e of SRC.strings) if (strings[e.id] != null) ordered[e.id] = strings[e.id];
const pruned = Object.keys(strings).filter(k => !(k in ordered));
const orderedTerms = {};
for (const t of SRC.terms) if (terms[t.id]) orderedTerms[t.id] = terms[t.id];
const prunedTerms = Object.keys(terms).filter(k => !(k in orderedTerms));
if (pruned.length || prunedTerms.length) console.log(`pruned (no longer in source.json): ${[...pruned, ...prunedTerms].join(', ')}`);
fs.mkdirSync(path.join(__dirname, 'lang'), { recursive: true });
const out = { language: lang, meta, strings: ordered, terms: orderedTerms };
fs.writeFileSync(path.join(__dirname, 'lang', lang + '.json'), JSON.stringify(out, null, 1) + '\n');
console.log(`${lang}: ${Object.keys(ordered).length}/${SRC.strings.length} strings, ${Object.keys(orderedTerms).length}/${SRC.terms.length} terms from ${parts.length} parts`);
