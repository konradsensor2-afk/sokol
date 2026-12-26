// Wspólne dla testów przeglądarkowych: uruchamia serwer i zakłada przykładową akcję ze służbami.
const { spawn } = require('child_process'), fs = require('fs'), path = require('path'), crypto = require('crypto'), os = require('os');
const K = path.join(__dirname, '..');
exports.spij = ms => new Promise(r => setTimeout(r, ms));
exports.start = async function (port) {
  const dane = fs.mkdtempSync(path.join(os.tmpdir(), 'sokol-panel-')), url = 'http://127.0.0.1:' + port;
  const p = spawn('dotnet', [process.env.SERWER ? process.env.SERWER + '/Sokol.Server.dll' : K + '/wynik/testy/serwer/Sokol.Server.dll', '--data', dane, '--http', port, '--tls', port + 1000, '--host', '127.0.0.1', '--web', K + '/cctvg/windows/web', '--apk', dane + '/sokol.apk'], { stdio: 'ignore' });
  for (let i = 0; i < 100; i++) { try { await fetch(url + '/centrum'); break; } catch { await exports.spij(100); } }
  const klucz = fs.readFileSync(dane + '/klucz-dowodcy.txt', 'utf8').trim();
  const admin = async (m, a, b) => { const r = await fetch(url + '/api/admin' + a, { method: m, headers: { 'X-Sokol-Admin': klucz, 'Content-Type': 'application/json' }, body: b ? JSON.stringify(b) : undefined }); const t = await r.text(); if (!r.ok) throw Error(a + ' ' + r.status + ' ' + t); try { return JSON.parse(t); } catch { return t; } };
  const tel = async (s, a, b) => { const r = await fetch(url + '/api/' + a, { method: b ? 'POST' : 'GET', headers: { ...(s ? { Authorization: 'Bearer ' + s } : {}), 'Content-Type': 'application/json' }, body: b ? JSON.stringify(b) : undefined }); const j = await r.json().catch(() => ({})); return { kod: r.status, ...j }; };
  return { url, klucz, dane, admin, tel, stop: () => p.kill('SIGKILL') };
};
exports.akcja = async function (S, temu = 100000) {
  const LA = 50.572, LO = 22.054, kw = (a, b, d) => [[0, 0], [d, 0], [d, d * 1.5], [0, d * 1.5]].map(q => ({ lat: LA + a + q[0], lon: LO + b + q[1] }));
  await S.admin('POST', '/op', { code: 'BIAŁY JAR 12/26', goal: 'Poszukiwanie zaginionego seniora, las przy rzece', lat: LA, lon: LO });
  await S.admin('POST', '/op/status', { status: 'aktywna' });
  const osoby = [['Anna', 'Nowak', 'policja'], ['Piotr', 'Lis', 'psp'], ['Ewa', 'Wilk', 'medyk'], ['Jan', 'Bór', 'k9'], ['Ola', 'Sowa', 'gpr'], ['Adam', 'Ruda', 'wojsko']], ludzie = [];
  for (const [first, last, formation] of osoby) {
    const z = await S.admin('POST', '/invite', { label: first, role: 'uczestnik', formation, maxUses: 1 }), token = new URL(z.joinUrl).hash.match(/t=([^&]+)/)[1], secret = crypto.randomBytes(32).toString('hex');
    const j = await S.tel(null, 'join', { token, secret, deviceId: crypto.randomBytes(12).toString('hex'), first, last, formation, func: 'poszukiwacz', rank: '' }); if (j.kod !== 200) throw Error(JSON.stringify(j));
    await S.admin('POST', '/participant/' + j.participantId, { action: 'approve' }); ludzie.push({ first, id: j.participantId, secret, formation, seq: 0, call: (await S.tel(secret, 'session')).call });
  }
  S.ludzie = ludzie; S.LA = LA; S.LO = LO;
  const t0 = Date.now() - temu;
  for (const [i, l] of ludzie.entries()) { const points = []; for (let k = 0; k < 90; k++) points.push({ seq: ++l.seq, t: t0 + k * 1000, lat: LA + .001 * (i % 3) * 2 + .0003 * (Math.floor(k / 15)), lon: LO + (i > 2 ? .007 : 0) + (Math.floor(k / 15) % 2 ? 14 - k % 15 : k % 15) * .00038, acc: 6, spd: 1.3 }); await S.tel(l.secret, 'positions', { points, now: Date.now() }); }
  return { sektory: [{ id: 's1', name: 'Sektor A', status: 'w trakcie', assignees: [ludzie[0].call, ludzie[1].call], ring: kw(0, 0, .0045) }, { id: 's2', name: 'Sektor B', status: 'nowy', assignees: [ludzie[3].call], ring: kw(0, .007, .0045) }] };
};
