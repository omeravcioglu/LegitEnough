// node ach_summary.js <outRoot> v1,v2,... : runs fired / median day per achievement, per style
const fs = require('fs'), path = require('path');
const [, , root, vs] = process.argv;
const med = a => { a = [...a].sort((x, y) => x - y); return a.length % 2 ? a[(a.length - 1) / 2] : (a[a.length / 2 - 1] + a[a.length / 2]) / 2; };
const styles = ['all', 'mid', 'careful', 'lowkey'];
for (const v of vs.split(',')) {
  const dir = path.join(root, v), rows = [];
  for (const f of fs.readdirSync(dir).filter(f => f.startsWith('ach_'))) {
    const l = fs.readFileSync(path.join(dir, f), 'utf8').trim().split(/\r?\n/).slice(1);
    for (const x of l) { const [variant, style, seed, id, day] = x.split(','); rows.push({ style, seed, id, day }); }
  }
  console.log(`== ${v}  (${styles.join(' | ')})`);
  for (const id of [...new Set(rows.map(r => r.id))]) {
    const cells = styles.map(st => { const g = rows.filter(r => r.style === st && r.id === id); const got = g.filter(r => r.day !== '').map(r => +r.day);
      return `${got.length}/${g.length}${got.length ? '@' + med(got) : ''}`.padEnd(10); });
    console.log(id.padEnd(24) + cells.join(''));
  }
}
