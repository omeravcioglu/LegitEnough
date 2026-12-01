// node compact.js <outRoot> v1,v2,...  -> one line per variant x style
const fs = require('fs'), path = require('path');
const root = process.argv[2], variants = process.argv[3].split(',');
const readCsv = f => { const l = fs.readFileSync(f, 'utf8').trim().split(/\r?\n/); const h = l[0].split(','); return l.slice(1).map(x => { const c = x.split(','); const o = {}; h.forEach((k, i) => o[k] = c[i] === '' || isNaN(+c[i]) ? c[i] : +c[i]); return o; }); };
const med = a => { a = a.filter(x => x !== undefined && !isNaN(x)).sort((x, y) => x - y); return a.length ? (a.length % 2 ? a[(a.length - 1) / 2] : (a[a.length / 2 - 1] + a[a.length / 2]) / 2) : NaN; };
const r0 = x => isNaN(x) ? '-' : Math.round(x);
console.log('variant | style | rep d20/40/60/90 | heat d20/40/90 | cust/day d40-90 | done/day d40-90 | owned d40 | cash d40/d90 | succ% | q | pickup rep (+/-) | REP_PRO | REP_LEGEND | SECTIONS_ALL | FULL_KIT | LYING_LOW | YOUSSEF | nothing-to-buy day');
for (const v of variants) {
  const dir = path.join(root, v);
  const files = fs.readdirSync(dir);
  const days = files.filter(f => f.startsWith('days_')).flatMap(f => readCsv(path.join(dir, f)));
  const ach = files.filter(f => f.startsWith('ach_')).flatMap(f => readCsv(path.join(dir, f)));
  for (const st of ['all', 'mid', 'careful', 'lowkey']) {
    const ds = days.filter(d => d.style === st); if (!ds.length) continue;
    const seeds = [...new Set(ds.map(d => d.seed))];
    const at = (day, k) => med(ds.filter(d => d.day === day).map(d => d[k]));
    const late = (k) => med(seeds.map(s => { const w = ds.filter(d => d.seed === s && d.day > 40); return w.reduce((a, d) => a + d[k], 0) / w.length; }));
    const sum = k => ds.reduce((a, d) => a + (+d[k] || 0), 0);
    const a = id => { const g = ach.filter(x => x.style === st && x.achievement === id && x.day !== ''); return `${g.length}/${seeds.length}${g.length ? '@' + med(g.map(x => +x.day)) : ''}`; };
    const ntb = seeds.map(s => { const r = ds.find(d => d.seed === s && d.owned >= 10 && d.eq_tiersum >= 12); return r ? r.day : 999; });
    const qn = sum('q_n'), q = ds.reduce((x, d) => x + (d.q_n ? d.q_mean * d.q_n : 0), 0) / qn;
    console.log([v, st, `${r0(at(20, 'rep'))}/${r0(at(40, 'rep'))}/${r0(at(60, 'rep'))}/${r0(at(90, 'rep'))}`, `${r0(at(20, 'heat'))}/${r0(at(40, 'heat'))}/${r0(at(90, 'heat'))}`,
      late('customers').toFixed(1), late('completed').toFixed(1), at(40, 'owned'), `${r0(at(40, 'cash'))}/${r0(at(90, 'cash'))}`,
      (100 * sum('succ') / (sum('succ') + sum('fail') + sum('missing'))).toFixed(0), q.toFixed(0), `${r0(sum('rep_pay_ontime'))}/${r0(sum('rep_pay_late'))}`,
      a('REP_PRO'), a('REP_LEGEND'), a('SECTIONS_ALL'), a('FULL_KIT'), a('LYING_LOW'), a('YOUSSEF_MADE_IT'),
      `med ${med(ntb) === 999 ? 'never' : med(ntb)} (${ntb.filter(x => x < 999).length}/${seeds.length})`].join(' | '));
  }
}
