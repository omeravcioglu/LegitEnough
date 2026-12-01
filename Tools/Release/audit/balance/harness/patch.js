// usage: node patch.js file "old" "new"   (exact, must match once)
const fs=require('fs');const [,,f,o,n]=process.argv;
let s=fs.readFileSync(f,'utf8');const i=s.indexOf(o);
if(i<0||s.indexOf(o,i+1)>=0){console.error('PATCH FAIL (match count) in '+f+': '+o.slice(0,80));process.exit(1);}
fs.writeFileSync(f,s.replace(o,n));console.log('patched '+f.split(/[\/]/).pop());
