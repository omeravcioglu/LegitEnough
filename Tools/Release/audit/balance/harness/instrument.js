// node instrument.js <Standing.cs> : adds the harness's RepLog/HeatLog hooks to a COPY of the real Sim.
const fs = require('fs'); const f = process.argv[2];
let s = fs.readFileSync(f, 'utf8');
const rep = /public void AddReputation\(float delta\)\s*=>\s*([^;]+);/, heat = /public void AddHeat\(float delta\)\s*=>\s*([^;]+);/;
if (!rep.test(s) || !heat.test(s)) { console.error('INSTRUMENT FAIL: Standing.AddReputation/AddHeat changed shape'); process.exit(1); }
s = 'using System.Runtime.CompilerServices;\n' + s;
s = s.replace(rep, (m, body) => `/// <summary>HARNESS INSTRUMENTATION: who changed rep/heat.</summary>
        public static Action<string, float, float> RepLog, HeatLog;

        public void AddReputation(float delta, [CallerMemberName] string caller = "")
        {
            float before = Reputation;
            ${body.trim()};
            RepLog?.Invoke(caller, delta, Reputation - before);
        }`);
s = s.replace(heat, (m, body) => `public void AddHeat(float delta, [CallerMemberName] string caller = "")
        {
            float before = Heat;
            ${body.trim()};
            HeatLog?.Invoke(caller, delta, Heat - before);
        }`);
fs.writeFileSync(f, s); console.log('instrumented ' + f);
