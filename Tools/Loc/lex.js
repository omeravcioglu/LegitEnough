// Minimal C# lexer: extracts string literals (plain, verbatim, interpolated) with holes and context.
const fs = require('fs'), path = require('path');
const BS = String.fromCharCode(92); // backslash

function unescape1(d) {
  switch (d) {
    case 'n': return '\n';
    case 't': return '\t';
    case '"': return '"';
    case "'": return "'";
    case '0': return '\0';
    default: return d === BS ? BS : d;
  }
}

function lexFile(src) {
  const out = []; let i = 0; const n = src.length;
  const lineStarts = [0]; for (let k = 0; k < n; k++) if (src[k] === '\n') lineStarts.push(k + 1);
  function lineOf(pos) { let lo = 0, hi = lineStarts.length - 1; while (lo < hi) { const m = (lo + hi + 1) >> 1; if (lineStarts[m] <= pos) lo = m; else hi = m - 1; } return lo + 1; }
  function readPlain(start) {
    let j = start + 1, s = '';
    while (j < n && src[j] !== '"') {
      if (src[j] === BS) {
        const c = src[j + 1];
        if (c === 'u') { s += String.fromCharCode(parseInt(src.substr(j + 2, 4), 16)); j += 6; }
        else { s += unescape1(c); j += 2; }
      } else { s += src[j]; j++; }
    }
    return { s, end: j + 1 };
  }
  function readVerbatim(start) {
    let j = start + 1, s = '';
    while (j < n) { if (src[j] === '"') { if (src[j + 1] === '"') { s += '"'; j += 2; continue; } break; } s += src[j]; j++; }
    return { s, end: j + 1 };
  }
  function readInterp(start, verbatim) {
    let j = start + 1, s = '', holes = [];
    while (j < n) {
      const c = src[j];
      if (c === '"') { if (verbatim && src[j + 1] === '"') { s += '"'; j += 2; continue; } break; }
      if (!verbatim && c === BS) {
        const d = src[j + 1];
        if (d === 'u') { s += String.fromCharCode(parseInt(src.substr(j + 2, 4), 16)); j += 6; }
        else { s += unescape1(d); j += 2; }
        continue;
      }
      if (c === '{') {
        if (src[j + 1] === '{') { s += '{'; j += 2; continue; }
        let k = j + 1, depth = 0, expr = '';
        while (k < n) {
          const e = src[k];
          if (e === '"') { let q = k + 1; while (q < n && src[q] !== '"') { if (src[q] === BS) q++; q++; } expr += src.slice(k, q + 1); k = q + 1; continue; }
          if (e === "'") { let q = k + 1; if (src[q] === BS) q += 2; else q++; while (q < n && src[q] !== "'") q++; expr += src.slice(k, q + 1); k = q + 1; continue; }
          if (e === '(' || e === '[' || e === '{') depth++;
          else if (e === ')' || e === ']') depth--;
          else if (e === '}') { if (depth === 0) break; depth--; }
          expr += e; k++;
        }
        holes.push(expr.trim()); s += '{' + (holes.length - 1) + '}'; j = k + 1; continue;
      }
      if (c === '}' && src[j + 1] === '}') { s += '}'; j += 2; continue; }
      s += c; j++;
    }
    return { s, holes, end: j + 1 };
  }
  while (i < n) {
    const c = src[i];
    if (c === '/' && src[i + 1] === '/') { while (i < n && src[i] !== '\n') i++; continue; }
    if (c === '/' && src[i + 1] === '*') { i = src.indexOf('*/', i + 2); i = i < 0 ? n : i + 2; continue; }
    if (c === "'") { let j = i + 1; if (src[j] === BS) j += 2; else j++; while (j < n && src[j] !== "'") j++; i = j + 1; continue; }
    let kind = null; const start = i;
    if (c === '"') kind = 'plain';
    else if ((c === '$' && src[i + 1] === '@' && src[i + 2] === '"') || (c === '@' && src[i + 1] === '$' && src[i + 2] === '"')) { kind = 'interpV'; i += 2; }
    else if (c === '$' && src[i + 1] === '"') { kind = 'interp'; i += 1; }
    else if (c === '@' && src[i + 1] === '"') { kind = 'verbatim'; i += 1; }
    if (!kind) { i++; continue; }
    let r;
    if (kind === 'plain') r = readPlain(i); else if (kind === 'verbatim') r = readVerbatim(i); else r = readInterp(i, kind === 'interpV');
    out.push({ kind: kind.startsWith('interp') ? 'interp' : kind, text: r.s, holes: r.holes || [], pos: start, end: r.end, line: lineOf(start) });
    i = r.end;
  }
  return out;
}
module.exports = { lexFile };

if (require.main === module) {
  const root = process.argv[2], outFile = process.argv[3];
  const all = [];
  (function walk(d) {
    for (const f of fs.readdirSync(d)) {
      const p = path.join(d, f);
      if (fs.statSync(p).isDirectory()) walk(p);
      else if (f.endsWith('.cs')) {
        const src = fs.readFileSync(p, 'utf8'); const lines = src.split('\n');
        for (const t of lexFile(src)) {
          const ls = src.lastIndexOf('\n', t.pos - 1) + 1;
          t.before = src.slice(Math.max(ls, t.pos - 140), t.pos).replace(/\s+/g, ' ').trim();
          t.after = src.slice(t.end, Math.min(src.length, t.end + 70)).split('\n')[0];
          t.file = path.relative(root, p).split(path.sep).join('/');
          let m = '';
          for (let k = t.line - 1; k >= 0; k--) {
            const L = lines[k];
            if (/^\s*(if|for|foreach|while|switch|return|new|else|case|using|catch|var|throw)\b/.test(L)) continue;
            const mm = L.match(/^\s*(?:(?:public|private|protected|internal|static|override|readonly|sealed|virtual|async|unsafe|extern|new)\s+)*[\w<>\[\],.?]+(?:<[^>]*>)?\s+(\w+)\s*[\(=]/);
            if (mm) { m = mm[1]; break; }
          }
          t.member = m; delete t.pos; delete t.end; all.push(t);
        }
      }
    }
  })(root);
  fs.writeFileSync(outFile, JSON.stringify(all, null, 1));
  console.log('literals:', all.length);
}
