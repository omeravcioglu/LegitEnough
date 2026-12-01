// node analyze.js <outRoot> <variant>[,<variant>...] [<chartDir>]
// Merges days_*.csv into one CSV per variant, prints summary tables, writes SVG small-multiples.
const fs = require('fs'), path = require('path');
const root = process.argv[2];
const variants = process.argv[3].split(',');
const outDir = process.argv[4] || root;
fs.mkdirSync(outDir, { recursive: true });

function readCsv(f) {
  const lines = fs.readFileSync(f, 'utf8').trim().split(/\r?\n/);
  const head = lines[0].split(',');
  return lines.slice(1).map(l => { const c = l.split(','); const o = {}; head.forEach((h, i) => o[h] = isNaN(+c[i]) || c[i] === '' ? c[i] : +c[i]); return o; });
}
const load = v => {
  const dir = path.join(root, v);
  const days = [], ach = [];
  for (const f of fs.readdirSync(dir)) {
    if (f.startsWith('days_')) days.push(...readCsv(path.join(dir, f)));
    if (f.startsWith('ach_')) ach.push(...readCsv(path.join(dir, f)));
  }
  // merged CSV
  const head = fs.readFileSync(path.join(dir, fs.readdirSync(dir).find(f => f.startsWith('days_'))), 'utf8').split(/\r?\n/)[0];
  const rows = fs.readdirSync(dir).filter(f => f.startsWith('days_')).sort()
    .flatMap(f => fs.readFileSync(path.join(dir, f), 'utf8').trim().split(/\r?\n/).slice(1));
  fs.writeFileSync(path.join(outDir, `campaign_days_${v}.csv`), head + '\n' + rows.join('\n') + '\n');
  return { days, ach };
};

const data = {};
for (const v of variants) data[v] = load(v);
const styles = ['all', 'mid', 'careful', 'lowkey'];
const med = a => { const s = [...a].sort((x, y) => x - y); return s.length ? (s.length % 2 ? s[(s.length - 1) / 2] : (s[s.length / 2 - 1] + s[s.length / 2]) / 2) : NaN; };
const mean = a => a.reduce((x, y) => x + y, 0) / a.length;
const r1 = x => Math.round(x * 10) / 10;

for (const v of variants) {
  const { days, ach } = data[v];
  console.log(`\n================ ${v}`);
  for (const st of styles) {
    const ds = days.filter(d => d.style === st);
    if (!ds.length) continue;
    const seeds = [...new Set(ds.map(d => d.seed))];
    console.log(`\n--- style ${st} (${seeds.length} seeds)`);
    console.log('day | cash med | rep med [min-max] | heat med [min-max] | owned med | tiersum med | rev/day(7d) med | cust/day(7d) | done/day(7d)');
    for (const day of [5, 10, 15, 20, 25, 30, 40, 50, 60, 75, 90]) {
      const at = ds.filter(d => d.day === day);
      if (!at.length) continue;
      const win = s => ds.filter(d => d.seed === s && d.day > day - 7 && d.day <= day);
      const rev7 = seeds.map(s => mean(win(s).map(d => d.revenue)));
      const cust7 = seeds.map(s => mean(win(s).map(d => d.customers)));
      const done7 = seeds.map(s => mean(win(s).map(d => d.completed)));
      const reps = at.map(d => d.rep), heats = at.map(d => d.heat);
      console.log(`${day} | ${med(at.map(d => d.cash))} | ${r1(med(reps))} [${r1(Math.min(...reps))}-${r1(Math.max(...reps))}] | ${r1(med(heats))} [${r1(Math.min(...heats))}-${r1(Math.max(...heats))}] | ${med(at.map(d => d.owned))} | ${med(at.map(d => d.eq_tiersum))} | ${Math.round(med(rev7))} | ${r1(med(cust7))} | ${r1(med(done7))}`);
    }
    // milestones per seed
    const ms = seeds.map(s => {
      const rs = ds.filter(d => d.seed === s);
      const first = f => { const r = rs.find(f); return r ? r.day : '-'; };
      return {
        seed: s, allCountries: first(d => d.owned >= 10), allTier3: first(d => d.eq_tiersum >= 12),
        nothingToBuy: first(d => d.owned >= 10 && d.eq_tiersum >= 12), rep500: first(d => d.rep >= 500), rep1000: first(d => d.rep >= 1000),
        heat60: first(d => d.heat >= 60), daysHeat60plus: rs.filter(d => d.heat >= 60).length, daysRepBelow20: rs.filter(d => d.rep < 20).length,
        finalCash: rs[rs.length - 1].cash, maxOwned: Math.max(...rs.map(d => d.owned)), finalTier: rs[rs.length - 1].eq_tiersum,
        lastSpendDay: (rs.filter(d => d.spend_equipment + d.spend_handbook > 0).pop() || {}).day || '-',
      };
    });
    console.table(ms);
    const sum = k => ds.reduce((a, d) => a + (+d[k] || 0), 0);
    console.log(`totals: paid_pickup ${sum('paid_pickup')} late ${sum('paid_pickup_late')} bound_in_time ${sum('paid_pickup_bound_in_time')} | paid_shop ${sum('paid_shop')} late ${sum('paid_shop_late')} | walkouts ${sum('walkouts')} forced_close ${sum('forced_close')} declined ${sum('declined')} redos ${sum('redos')} trust ${sum('trust_me')}`);
    console.log(`rep sources: pay_ontime ${r1(sum('rep_pay_ontime'))} pay_late ${r1(sum('rep_pay_late'))} outcome+ ${r1(sum('rep_outcome_pos'))} outcome- ${r1(sum('rep_outcome_neg'))} angry ${r1(sum('rep_angry'))} choose ${r1(sum('rep_choose'))} persuade ${r1(sum('rep_persuade'))}`);
    console.log(`heat sources: jobs ${r1(sum('heat_jobs'))} decay ${r1(sum('heat_decay'))} outcome ${r1(sum('heat_outcome'))} | outcomes succ ${sum('succ')} fail ${sum('fail')} missing ${sum('missing')} unknown ${sum('unknown')} -> success rate ${r1(100 * sum('succ') / (sum('succ') + sum('fail') + sum('missing')))}%`);
    const qs = ds.filter(d => d.q_n > 0); const qn = sum('q_n');
    console.log(`quality: mean ${r1(qs.reduce((a, d) => a + d.q_mean * d.q_n, 0) / qn)} over ${qn} deliveries, below midpoint 62: ${r1(100 * sum('q_below62') / qn)}%`);
    console.log(`spend: rent ${sum('spend_rent')} payoffs ${sum('spend_other')} (heat ${r1(sum('heat_payoff'))}) equipment ${sum('spend_equipment')} handbook ${sum('spend_handbook')} supplies ${sum('spend_supplies')} revenue ${sum('revenue')}`);
    // achievements
    const a = ach.filter(x => x.style === st);
    const ids = [...new Set(a.map(x => x.achievement))];
    const line = ids.map(id => { const got = a.filter(x => x.achievement === id && x.day !== ''); return `${id}:${got.length}/${seeds.length}${got.length ? '@d' + med(got.map(x => +x.day)) : ''}`; });
    console.log('achievements (runs fired / median day): ' + line.join('  '));
  }
}

// ---------------------------------------------------------------- SVG small multiples
const W = 1500, H = 960, cols = 3, rows = 2, padL = 64, padT = 70, cellW = W / cols, cellH = (H - padT - 6) / rows;
function chart(file, title, groups, panels) {
  // groups: [{label, color, rows}] rows = day rows of many seeds
  let s = `<svg xmlns="http://www.w3.org/2000/svg" width="${W}" height="${H}" viewBox="0 0 ${W} ${H}" font-family="Segoe UI, Arial, sans-serif">`;
  s += `<rect width="${W}" height="${H}" fill="#fcfcfb"/>`;
  s += `<text x="24" y="32" font-size="20" font-weight="600" fill="#0b0b0b">${title}</text>`;
  let lx = 24;
  groups.forEach(g => { s += `<rect x="${lx}" y="44" width="18" height="4" rx="2" fill="${g.color}"/><text x="${lx + 24}" y="51" font-size="13" fill="#52514e">${g.label}</text>`; lx += 30 + g.label.length * 7.2; });
  s += `<text x="${lx + 10}" y="51" font-size="12" fill="#8a8984">thin = one seed, thick = median across seeds</text>`;
  panels.forEach((p, i) => {
    const cx = (i % cols) * cellW, cy = padT + Math.floor(i / cols) * cellH;
    const x0 = cx + padL, x1 = cx + cellW - 24, y0 = cy + 30, y1 = cy + cellH - 44;
    const maxDay = Math.max(...groups.flatMap(g => g.rows.map(r => r.day)));
    let ymax = p.max ?? Math.max(...groups.flatMap(g => g.rows.map(r => p.get(r, g.rows))));
    if (!(ymax > 0)) ymax = 1;
    const nice = (m) => { const e = Math.pow(10, Math.floor(Math.log10(m))); const f = m / e; return (f <= 1 ? 1 : f <= 2 ? 2 : f <= 5 ? 5 : 10) * e; };
    ymax = p.max ?? nice(ymax);
    const X = d => x0 + (d - 1) / (maxDay - 1) * (x1 - x0), Y = v => y1 - Math.min(v, ymax) / ymax * (y1 - y0);
    s += `<text x="${x0}" y="${cy + 18}" font-size="15" font-weight="600" fill="#0b0b0b">${p.title}</text>`;
    for (let k = 0; k <= 4; k++) {
      const v = ymax * k / 4, y = Y(v);
      s += `<line x1="${x0}" x2="${x1}" y1="${y}" y2="${y}" stroke="#e6e5e0" stroke-width="1"/>`;
      s += `<text x="${x0 - 6}" y="${y + 4}" font-size="11" fill="#6f6e69" text-anchor="end">${v >= 10000 ? (v / 1000) + 'k' : Math.round(v * 100) / 100}</text>`;
    }
    (p.refs || []).forEach(rf => { s += `<line x1="${x0}" x2="${x1}" y1="${Y(rf.v)}" y2="${Y(rf.v)}" stroke="#8a8984" stroke-dasharray="4 4" stroke-width="1"/><text x="${x1}" y="${Y(rf.v) - 4}" font-size="10.5" fill="#6f6e69" text-anchor="end">${rf.label}</text>`; });
    for (let d = 0; d <= maxDay; d += 10) { if (d < 1) continue; s += `<text x="${X(d)}" y="${y1 + 16}" font-size="11" fill="#6f6e69" text-anchor="middle">${d}</text>`; }
    s += `<text x="${(x0 + x1) / 2}" y="${y1 + 32}" font-size="11" fill="#6f6e69" text-anchor="middle">day</text>`;
    s += `<line x1="${x0}" x2="${x1}" y1="${y1}" y2="${y1}" stroke="#a3a29d" stroke-width="1"/>`;
    groups.forEach(g => {
      const seeds = [...new Set(g.rows.map(r => r.seed))];
      const series = seeds.map(sd => g.rows.filter(r => r.seed === sd).sort((a, b) => a.day - b.day));
      series.forEach(rs => { s += `<polyline fill="none" stroke="${g.color}" stroke-opacity="0.28" stroke-width="1" points="${rs.map(r => `${X(r.day).toFixed(1)},${Y(p.get(r, rs)).toFixed(1)}`).join(' ')}"/>`; });
      const pts = [];
      for (let d = 1; d <= maxDay; d++) { const vals = series.map(rs => rs.find(r => r.day === d)).filter(Boolean).map(r => p.get(r, series.find(x => x.includes(r)))); if (vals.length) pts.push(`${X(d).toFixed(1)},${Y(med(vals)).toFixed(1)}`); }
      s += `<polyline fill="none" stroke="${g.color}" stroke-width="2.5" stroke-linejoin="round" points="${pts.join(' ')}"/>`;
    });
  });
  s += '</svg>';
  fs.writeFileSync(file, s);
}
const roll = (k, n = 7) => (r, rs) => { const w = rs.filter(x => x.day > r.day - n && x.day <= r.day); return w.reduce((a, x) => a + x[k], 0) / w.length; };
const BLUE = '#2a78d6', ORANGE = '#eb6834', AQUA = '#1baf7a';
const panelsMain = [
  { title: 'Cash on hand ($)', get: r => r.cash, refs: [{ v: 10000, label: 'CASH_10K' }] },
  { title: 'Reputation (0-1000)', get: r => r.rep, max: 1000, refs: [{ v: 100, label: 'Word spreading' }, { v: 500, label: 'Professional' }] },
  { title: 'Heat (0-100)', get: r => r.heat, max: 100, refs: [{ v: 60, label: 'HIGH RISK' }, { v: 20, label: 'LOW PROFILE' }] },
  { title: 'Handbook sections owned (of 10)', get: r => r.owned, max: 10 },
  { title: 'Equipment tier sum (4 = starter, 12 = all tier 3)', get: r => r.eq_tiersum, max: 12 },
  { title: 'Revenue per day ($, 7-day mean)', get: roll('revenue') },
];
for (const v of variants) {
  const d = data[v].days;
  chart(path.join(outDir, `chart_${v}_overview.svg`), `LEGIT ENOUGH full mode, 90-day bot campaigns (${v})`,
    [{ label: 'careful / heat-aware bot', color: BLUE, rows: d.filter(r => r.style === 'careful') },
     { label: 'mid-skill bot', color: AQUA, rows: d.filter(r => r.style === 'mid') },
     { label: 'accept-all bot', color: ORANGE, rows: d.filter(r => r.style === 'all') }], panelsMain);
}
if (variants.length >= 2) {
  const [a, b] = variants;
  for (const st of styles) {
    if (!data[a].days.some(r => r.style === st) || !data[b].days.some(r => r.style === st)) continue;
    chart(path.join(outDir, `chart_compare_${a}_vs_${b}_${st}.svg`), `${({ all: 'Accept-all', mid: 'Mid-skill', careful: 'Careful / heat-aware', lowkey: 'Lie-low (heat cycling)' })[st]} bot: ${a} vs ${b}`,
      [{ label: a, color: BLUE, rows: data[a].days.filter(r => r.style === st) },
       { label: b, color: AQUA, rows: data[b].days.filter(r => r.style === st) }],
      [panelsMain[1], panelsMain[2], panelsMain[3], panelsMain[0], { title: 'Customers per day (7-day mean)', get: roll('customers') }, { title: 'Jobs completed per day (7-day mean)', get: roll('completed') }]);
  }
}
