// Applies reviewed fixes to the language files, one string at a time, refusing any fix that would
// break placeholders or ICU syntax (same rules as check.js).
//   node Tools/Loc/review/apply.js <fixes.json>
// fixes.json: { "<lang>": { "<string id>": "new text", "<term id>": { "<form>": "text", ... } }, ... }
// Every applied fix is also written to work/<lang>/part-99-review.json so a later merge keeps it.
'use strict';
const fs = require('fs');
const path = require('path');
const LOC = path.resolve(__dirname, '..');
const { analyze } = require(path.join(LOC, 'check.js'));
const SRC = JSON.parse(fs.readFileSync(path.join(LOC, 'source.json'), 'utf8'));
const byId = new Map(SRC.strings.map(e => [e.id, e]));
const termIds = new Map(SRC.terms.map(t => [t.id, t]));

const fixes = JSON.parse(fs.readFileSync(process.argv[2], 'utf8'));
const report = {};
for (const [lang, set] of Object.entries(fixes)) {
  const file = path.join(LOC, 'lang', lang + '.json');
  const T = JSON.parse(fs.readFileSync(file, 'utf8'));
  const applied = { strings: {}, terms: {} }, refused = [];
  for (const [id, val] of Object.entries(set)) {
    if (termIds.has(id)) {
      const forms = typeof val === 'string' ? JSON.parse(val) : val;
      const known = Object.keys(termIds.get(id).forms);
      const bad = Object.keys(forms).filter(f => !known.includes(f) || typeof forms[f] !== 'string' || !forms[f].trim());
      if (bad.length) { refused.push(`${id}: bad forms ${bad.join(',')}`); continue; }
      T.terms[id] = { ...(T.terms[id] || {}), ...forms };
      applied.terms[id] = T.terms[id];
      continue;
    }
    const e = byId.get(id);
    if (!e) { refused.push(`${id}: unknown id`); continue; }
    if (typeof val !== 'string' || (!val.trim() && e.en.trim())) { refused.push(`${id}: empty`); continue; }
    const a = analyze(val), s = analyze(e.en);
    const problems = [...a.errors];
    for (const v of a.vars) if (!s.vars.has(v) && !(e.vars && v in e.vars)) problems.push(`unknown {${v}}`);
    for (const v of s.vars) if (!a.vars.has(v) && !s.uses.some(u => u.base === v && u.kind === 'select')) problems.push(`lost {${v}}`);
    if ((e.en.match(/\n/g) || []).length !== (val.match(/\n/g) || []).length) problems.push('line breaks differ');
    if (problems.length) { refused.push(`${id}: ${problems.join('; ')} :: ${val}`); continue; }
    T.strings[id] = val;
    applied.strings[id] = val;
  }
  fs.writeFileSync(file, JSON.stringify(T, null, 1) + '\n');
  const partDir = path.join(LOC, 'work', lang);
  fs.mkdirSync(partDir, { recursive: true });
  const partFile = path.join(partDir, 'part-99-review.json');
  const prev = fs.existsSync(partFile) ? JSON.parse(fs.readFileSync(partFile, 'utf8')) : { strings: {}, terms: {} };
  Object.assign(prev.strings, applied.strings); Object.assign(prev.terms, applied.terms);
  fs.writeFileSync(partFile, JSON.stringify(prev, null, 1) + '\n');
  report[lang] = { applied: Object.keys(applied.strings).length + Object.keys(applied.terms).length, refused };
  console.log(`${lang}: applied ${report[lang].applied}, refused ${refused.length}`);
  for (const r of refused) console.log('  refused ' + r);
}
