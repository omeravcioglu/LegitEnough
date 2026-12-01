// node peek.js <outRoot> <variant> <style> <col> <day,day,...> : per-seed values
const fs=require('fs'),path=require('path');const [,,root,v,st,col,days]=process.argv;
const dir=path.join(root,v);const rows=[];
for(const f of fs.readdirSync(dir).filter(f=>f.startsWith('days_'))){const l=fs.readFileSync(path.join(dir,f),'utf8').trim().split(/\r?\n/);const h=l[0].split(',');for(const x of l.slice(1)){const c=x.split(',');const o={};h.forEach((k,i)=>o[k]=c[i]);rows.push(o);}}
const seeds=[...new Set(rows.map(r=>r.seed))];
console.log(`${v} ${st} ${col}`);
for(const d of days.split(','))console.log(`  d${d}: `+seeds.map(s=>{const r=rows.find(r=>r.seed===s&&r.style===st&&+r.day===+d);return r?Math.round(+r[col]):'-'}).join(' '));
