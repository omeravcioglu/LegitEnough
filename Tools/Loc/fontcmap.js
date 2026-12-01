// Minimal TrueType/OpenType cmap reader: returns the Set of code points a font maps.
// Supports cmap subtable formats 4 and 12, which is all our fonts use.
'use strict';
const fs = require('fs');

function readCmap(file) {
  const b = fs.readFileSync(file);
  const numTables = b.readUInt16BE(4);
  let cmapOff = -1;
  for (let i = 0; i < numTables; i++) {
    const rec = 12 + i * 16;
    if (b.toString('latin1', rec, rec + 4) === 'cmap') cmapOff = b.readUInt32BE(rec + 8);
  }
  if (cmapOff < 0) throw new Error('no cmap in ' + file);
  const n = b.readUInt16BE(cmapOff + 2);
  const cps = new Set();
  const subs = [];
  for (let i = 0; i < n; i++) {
    const r = cmapOff + 4 + i * 8;
    subs.push({ platform: b.readUInt16BE(r), encoding: b.readUInt16BE(r + 2), off: cmapOff + b.readUInt32BE(r + 4) });
  }
  // Prefer format 12 (full Unicode), else format 4.
  subs.sort((x, y) => b.readUInt16BE(y.off) - b.readUInt16BE(x.off));
  for (const s of subs) {
    const fmt = b.readUInt16BE(s.off);
    if (fmt === 12) {
      const groups = b.readUInt32BE(s.off + 12);
      for (let g = 0; g < groups; g++) {
        const o = s.off + 16 + g * 12;
        const start = b.readUInt32BE(o), end = b.readUInt32BE(o + 4), gid = b.readUInt32BE(o + 8);
        for (let c = start; c <= end; c++) if (gid + (c - start) !== 0) cps.add(c);
      }
      return cps;
    }
    if (fmt === 4) {
      const segX2 = b.readUInt16BE(s.off + 6);
      const ends = s.off + 14, starts = ends + segX2 + 2, deltas = starts + segX2, ranges = deltas + segX2;
      for (let k = 0; k < segX2 / 2; k++) {
        const end = b.readUInt16BE(ends + k * 2), start = b.readUInt16BE(starts + k * 2);
        const delta = b.readInt16BE(deltas + k * 2), ro = b.readUInt16BE(ranges + k * 2);
        for (let c = start; c <= end && c !== 0xffff; c++) {
          let gid;
          if (ro === 0) gid = (c + delta) & 0xffff;
          else { const ga = ranges + k * 2 + ro + (c - start) * 2; gid = b.readUInt16BE(ga); if (gid) gid = (gid + delta) & 0xffff; }
          if (gid) cps.add(c);
        }
      }
      return cps;
    }
  }
  throw new Error('no format 4/12 cmap in ' + file);
}

module.exports = { readCmap };
if (require.main === module) {
  const s = readCmap(process.argv[2]);
  console.log(process.argv[2], s.size, 'code points');
}
