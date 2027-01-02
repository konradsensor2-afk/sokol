// Prawdziwy serwer sztabu G-Force (kod z gforce/windows/usluga, uruchomiony na Linuksie). To nie jest test na Windows.
// Użycie: node testy/serwer-gforce.test.js nowy.dll [stary.dll]   – ze starym: dane zakłada 1.0.0, a nowy je przejmuje
const { spawn } = require('child_process'), fs = require('fs'), os = require('os'), path = require('path'), https = require('https'), http = require('http');
const [nowy, stary] = process.argv.slice(2), P = Number(process.env.PORT || 25190), PT = P + 1, kat = fs.mkdtempSync(path.join(os.tmpdir(), 'gfs-')); let zle = 0, S;
const spr = (w, t) => { console.log((w ? 'OK    ' : 'BŁĄD  ') + t); if (!w) zle++; }, spij = ms => new Promise(r => setTimeout(r, ms));
const zad = (m, u, d, h = {}) => new Promise((ok, zl) => { const b = d === undefined ? null : Buffer.isBuffer(d) ? d : Buffer.from(JSON.stringify(d)), q = (u.startsWith('https') ? https : http).request(u, { method: m, rejectUnauthorized: false, headers: { 'X-Sokol-GForce': '1', ...(b ? { 'Content-Type': 'application/json', 'Content-Length': b.length } : {}), ...h } }, o => { const c = []; o.on('data', x => c.push(x)); o.on('end', () => { const t = Buffer.concat(c); let j; try { j = JSON.parse(t); } catch { j = t; } ok({ kod: o.statusCode, j }); }); }); q.on('error', zl); q.end(b); });
const L = (m, p, d, tok) => zad(m, `http://127.0.0.1:${P}/api/${p}`, d, tok ? { Authorization: 'Bearer ' + tok } : {}), T = (m, p, d, k) => zad(m, `https://127.0.0.1:${PT}/t/${p}`, d, k ? { Authorization: 'Bearer ' + k } : {});
const start = async dll => { S = spawn('dotnet', [dll, '--konsola', '--dane', kat + '/dane', '--port', P]); S.log = ''; S.stdout.on('data', x => S.log += x); S.stderr.on('data', x => S.log += x); for (let i = 0; i < 80; i++) { try { const s = await L('GET', 'stan?pelny=1'); if (s.kod === 200) return s.j; } catch { } await spij(250); } throw Error('serwer nie wstał: ' + S.log); };
const stop = () => new Promise(r => { S.on('exit', r); S.kill('SIGTERM'); setTimeout(() => S.kill('SIGKILL'), 8000); });
const trwa = async () => (await L('GET', 'stan')).j.trwa, H = 'Las-Rzeka-77';
const loguj = async () => (await L('POST', 'logowanie', { login: 'dowodca', haslo: H, urzadzenie: 'komputer-testowy-0001', nazwa: 'PC', rodzaj: 'komputer' }));
(async () => { try {
  fs.mkdirSync(kat + '/dane/klucze', { recursive: true }); fs.writeFileSync(kat + '/dane/klucze/serwer.json', JSON.stringify({ Rola: 'glowny', Siec: true, Port: PT }));
  let s = await start(stary || nowy); console.log('      wersja startowa', s.wersja); spr(s.baza && s.prowadzi, 'serwer wstaje, baza gotowa');
  const a = await L('POST', 'pierwszy', { login: 'dowodca', nazwa: 'Sztab Testowy', imie: 'Ewa', nazwisko: 'Źrebak', stopien: '', haslo: H, haslo2: H }); spr(a.kod === 200, 'konto administratora ' + JSON.stringify(a.j));
  let g = await loguj(); spr(g.kod === 200, 'logowanie ' + (g.kod === 200 ? '' : JSON.stringify(g.j))); let tok = g.j.token;
  spr((await L('POST', 'logowanie', { login: 'dowodca', haslo: 'zle-haslo-123', urzadzenie: 'komputer-testowy-0001' })).kod === 401, 'złe hasło odrzucone');
  const j = await L('POST', 'jednostki', { nazwa: 'Patrol 1', znak: 'P1', etat: 4 }, tok); spr(j.kod === 200, 'formacja ' + (j.kod === 200 ? '' : JSON.stringify(j.j)));
  const o = await L('POST', 'operacja', { kryptonim: 'WICHURA', rodzaj: 'poszukiwanie osoby', miejsce: 'Las', lat: 50.57, lon: 22.05, promien: 3000, rozkaz: { zadanie: 'Przeszukać sektor A i znaleźć osobę', pierwotna: 'kanał 5' } }, tok); spr(o.kod === 200, 'plan operacji ' + (o.kod === 200 ? '' : JSON.stringify(o.j)));
  if (stary) { await stop(); s = await start(nowy); console.log('      nowa wersja', s.wersja); spr(s.baza && s.skonfigurowany, 'nowy serwer przejmuje dane starego'); g = await loguj(); spr(g.kod === 200, 'stare hasło działa po aktualizacji'); tok = g.j.token; }
  // Dwa oddzielne konta superadministratora; stary format kont pozostaje bez zmian.
  const createAdmin = async (login) => (await L('POST', 'konta', { imie: 'Test', nazwisko: login, login, haslo: H, rola: 'administrator' }, tok));
  const loginAdmin = async (login) => (await L('POST', 'logowanie', { login, haslo: H, urzadzenie: 'komputer-' + login, rodzaj: 'windows' }));
  const bAdmin = await createAdmin('admin-drugi'), cAdmin = await createAdmin('admin-trzeci');
  spr(bAdmin.kod === 200 && cAdmin.kod === 200, 'konta administratorów utworzone');
  const bId = bAdmin.j.id, cId = cAdmin.j.id;
  const bBefore = await loginAdmin('admin-drugi'), cLogin = await loginAdmin('admin-trzeci');
  spr((await L('POST', 'konta/' + cId + '/super', { wlacz: true, haslo: H }, bBefore.j.token)).kod === 403, 'zwykły administrator nie przydziela superuprawnienia');
  spr((await L('POST', 'konta/' + bId + '/super', { wlacz: true, haslo: 'bledne' }, tok)).kod === 403, 'nadanie wymaga prawidłowego hasła');
  spr((await L('POST', 'konta/' + bId + '/super', { wlacz: true, haslo: H }, tok)).kod === 200, 'nadanie drugiego superadministratora');
  spr((await L('GET', 'dane', undefined, bBefore.j.token)).kod === 401, 'stara sesja awansowanego konta wycofana');
  const bLogin = await loginAdmin('admin-drugi');
  const bDane = await L('GET', 'dane', undefined, bLogin.j.token);
  spr(bDane.kod === 200 && bDane.j.ja.super === 1, 'drugie konto loguje się jako superadministrator');
  spr((await L('POST', 'konta/' + cId + '/super', { wlacz: true, haslo: H }, tok)).kod === 409, 'trzeci superadministrator odrzucony');
  spr((await L('POST', 'konta/' + bId + '/reset', {}, cLogin.j.token)).kod === 403, 'zwykły administrator nie resetuje hasła superadministratora');
  spr((await L('POST', 'konta/' + bId, { rola: 'uczestnik' }, cLogin.j.token)).kod === 403, 'zwykły administrator nie zmienia roli superadministratora');
  spr((await L('POST', 'konta/' + bId + '/super', { wlacz: false, haslo: H }, tok)).kod === 200, 'można wycofać drugie uprawnienie');
  spr((await L('GET', 'dane', undefined, bLogin.j.token)).kod === 401, 'sesja po wycofaniu uprawnienia zakończona');
  spr((await L('POST', 'konta/' + bId + '/super', { wlacz: true, haslo: H }, tok)).kod === 200, 'można ponownie ustanowić drugiego superadministratora');
  const dane = async () => (await L('GET', 'dane', undefined, tok)).j; let d = await dane(); const plask = x => JSON.stringify(x);
  spr(/WICHURA/.test(plask(d)) && /Patrol 1/.test(plask(d)) && /Źrebak/.test(plask(d)), 'operacja, formacja i polskie litery są na miejscu'); spr(await trwa() === false, 'planowanie nie blokuje aktualizacji');
  const id = (plask(d).match(/"id":"([^"]+)"[^{}]*"nazwa":"Patrol 1"/) || [])[1]; await L('POST', `jednostki/${id}/polozenie`, { lat: 50.571, lon: 22.051 }, tok); for (const r of ['sd', 'zbiorka']) { const p = await L('POST', 'punkty', { rodzaj: r, nazwa: r, lat: 50.57, lon: 22.05 }, tok); if (p.kod !== 200) spr(false, 'punkt ' + plask(p.j)); }
  const z = await L('POST', 'zaproszenia', { nazwa: 'test', dni: 1 }, tok), k = z.kod === 200 && JSON.parse(Buffer.from(z.j.kod.slice(5), 'base64url')); spr(!!k?.k, 'kod zaproszenia dla telefonów ' + (k ? '' : plask(z.j)));
  const t = await T('POST', 'join', { code: k.k, call: 'SOKÓŁ-07', name: 'Jan Las', func: 'ratownik', login: 'jan.las', haslo: H, model: 'Test' }); spr(t.kod === 200, 'telefon dołącza po HTTPS ' + (t.kod === 200 ? '' : plask(t.j)));
  const st = await L('POST', 'operacja/start', {}, tok); spr(st.kod === 200, 'start operacji ' + (st.kod === 200 ? '' : plask(st.j))); spr(await trwa() === true, 'trwająca operacja blokuje aktualizację');
  const kon = (plask(await dane()).match(/"id":"([^"]+)"[^{}]*"login":"jan\.las"/) || [])[1]; const zg = await L('POST', `konta/${kon}/decyzja`, { decyzja: 'akceptuj', jednostka: id, rola: 'uczestnik', stanowisko: 'ratownik' }, tok), zt = await L('POST', `telefony/${t.j.id}`, { tak: true }, tok); console.log('      dopuszczenie: konto', zg.kod, zg.kod === 200 ? '' : plask(zg.j), 'telefon', zt.kod, zt.kod === 200 ? '' : plask(zt.j));
  const zdj = await T('GET', `sync?n=0&rv=0&act=`, undefined, t.j.id + '.' + t.j.key); spr(zdj.kod === 200 && zdj.j.st === 'ok', 'telefon widzi operację: ' + plask(zdj.j).slice(0, 160));
  const ev = await T('POST', 'ev', { act: zdj.j.act?.id, ev: [{ id: 'abcdef012345', type: 'alarm', to: 'HQ', t: Date.now(), p: { text: 'Złamana noga', la: 50.572, lo: 22.052 } }], pos: [] }, t.j.id + '.' + t.j.key); spr(ev.kod === 200 && !Object.values(ev.j.res || { x: 1 }).some(Boolean), 'SOS z telefonu przyjęty ' + plask(ev.j).slice(0, 160));
  const al = (await dane()); spr(/Złamana noga/.test(plask(al)), 'sztab widzi SOS'); spr(!('trwa' in ((await zad('GET', `https://127.0.0.1:${PT}/api/stan`)).j || {})) || (await zad('GET', `https://127.0.0.1:${PT}/api/stan`)).j.trwa === null, 'z sieci nie widać, czy trwa operacja');
  const ko = await L('POST', 'operacja/koniec', {}, tok); spr(ko.kod === 200, 'koniec operacji'); spr(await trwa() === false, 'po operacji wolno aktualizować');
  await stop(); spr(!/Unhandled|BŁĄD/.test(S.log + fs.readdirSync(kat + '/dane/dziennik').map(f => fs.readFileSync(kat + '/dane/dziennik/' + f, 'utf8')).join('')), 'brak błędów w dzienniku');
} catch (e) { zle++; console.log('BŁĄD  ' + e.stack.slice(0, 900) + (S ? S.log.slice(-900) : '')); } finally { S?.kill('SIGKILL'); }
console.log((zle ? 'NIEZALICZONY' : 'ZALICZONY') + ' serwer G-Force' + (stary ? ', aktualizacja ze starego' : '') + `, błędów: ${zle}, dane: ${kat}`); process.exit(zle ? 1 : 0); })();
