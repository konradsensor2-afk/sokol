// Drugi składnik logowania, zaszyfrowane kopie i raport diagnostyczny. Prawdziwy serwer G-Force na Linuksie, nie na Windows.
// Użycie: node testy/bezpieczenstwo-gforce.test.js SokolGForce.Usluga.dll
const { spawn } = require('child_process'), fs = require('fs'), os = require('os'), path = require('path'), http = require('http'), cr = require('crypto');
const dll = process.argv[2], P = Number(process.env.PORT || 26190), kat = fs.mkdtempSync(path.join(os.tmpdir(), 'gfb-')), kop = kat + '/dane/kopie'; let zle = 0, S;
const spr = (w, t) => { console.log((w ? 'OK    ' : 'BŁĄD  ') + t); if (!w) zle++; }, spij = ms => new Promise(r => setTimeout(r, ms));
const L = (m, p, d, tok) => new Promise((ok, zl) => { const b = d === undefined ? null : Buffer.from(JSON.stringify(d)), q = http.request(`http://127.0.0.1:${P}/api/${p}`, { method: m, headers: { 'X-Sokol-GForce': '1', ...(b ? { 'Content-Type': 'application/json', 'Content-Length': b.length } : {}), ...(tok ? { Authorization: 'Bearer ' + tok } : {}) } }, o => { const c = []; o.on('data', x => c.push(x)); o.on('end', () => ok({ kod: o.statusCode, j: JSON.parse(Buffer.concat(c)) })); }); q.on('error', zl); q.end(b); });
const start = async () => { S = spawn(/\.exe$/i.test(dll) ? dll : 'dotnet', [...(/\.exe$/i.test(dll) ? [] : [dll]), '--konsola', '--dane', kat + '/dane', '--port', P]); S.log = ''; for (const s of [S.stdout, S.stderr]) s.on('data', x => S.log += x); for (let i = 0; i < 80; i++) { try { if ((await L('GET', 'stan')).kod === 200) return; } catch { } await spij(250); } throw Error('serwer nie wstał ' + S.log); };
const stop = () => new Promise(r => { S.on('exit', r); S.kill('SIGTERM'); });
const totp = (s, krok) => { let bity = ''; for (const c of s) bity += 'ABCDEFGHIJKLMNOPQRSTUVWXYZ234567'.indexOf(c).toString(2).padStart(5, '0'); const k = Buffer.from(bity.match(/.{8}/g).map(x => parseInt(x, 2))), m = Buffer.alloc(8); m.writeBigInt64BE(BigInt(krok)); const h = cr.createHmac('sha1', k).update(m).digest(), o = h[19] & 15; return String((h.readUInt32BE(o) & 0x7fffffff) % 1e6).padStart(6, '0'); };
const krok = () => Math.floor(Date.now() / 30000), H = 'Las-Rzeka-77', HK = 'Kopia-Dąb-2026';
const log = (login, haslo, kod2, u = 'komputer-testowy-0001') => L('POST', 'logowanie', { login, haslo, kod2, urzadzenie: u, nazwaurzadzenia: 'PC' });
(async () => { try {
  fs.mkdirSync(kat + '/dane/klucze', { recursive: true }); fs.writeFileSync(kat + '/dane/klucze/serwer.json', JSON.stringify({ Rola: 'glowny', Siec: false, Port: P + 1 })); await start();
  await L('POST', 'pierwszy', { login: 'zrebakowa', nazwa: 'Sztab Tajemniczy', imie: 'Ewelina', nazwisko: 'Źrebakowska', stopien: '', haslo: H, haslo2: H });
  let tok = (await log('zrebakowa', H)).j.token, inny = (await log('zrebakowa', H, undefined, 'komputer-testowy-0002')).j.token; spr(tok && inny, 'bez drugiego składnika loguje się jak dotąd');
  spr((await L('POST', 'dwa/start', { haslo: 'zle-haslo-1' }, tok)).kod === 403, 'włączenie wymaga hasła');
  const s = (await L('POST', 'dwa/start', { haslo: H }, tok)).j; spr(/^[A-Z2-7]{32}$/.test(s.sekret) && s.uri.startsWith('otpauth://totp/'), 'sekret i kod QR');
  spr((await log('zrebakowa', H, undefined, 'komputer-testowy-0003')).kod === 200, 'niedokończone włączanie nikogo nie blokuje');
  spr((await L('POST', 'dwa/wlacz', { kod: '000000' }, tok)).kod === 403, 'zły kod nie włącza');
  let k0 = krok() - 1; const w = await L('POST', 'dwa/wlacz', { kod: totp(s.sekret, k0) }, tok); spr(w.kod === 200 && w.j.zapasowe.length === 8, 'włączone, 8 kodów zapasowych');
  spr((await L('GET', 'dane', undefined, inny)).kod === 401 && (await L('GET', 'dane', undefined, tok)).kod === 200, 'inne komputery wylogowane, ten został');
  const bez = await log('zrebakowa', H); spr(bez.kod === 401 && bez.j.szczegoly?.stan === 'kod2', 'samo hasło już nie wystarcza'); spr((await log('zrebakowa', 'zle-haslo-1')).j.szczegoly === undefined, 'przy złym haśle nie zdradza, że jest drugi składnik');
  spr((await log('zrebakowa', H, totp(s.sekret, k0))).kod === 401, 'użytego kodu nie da się powtórzyć'); spr((await log('zrebakowa', H, totp(s.sekret, krok() - 5))).kod === 401, 'stary kod odrzucony');
  const dobry = totp(s.sekret, krok()), dwa = await Promise.all([log('zrebakowa', H, dobry), log('zrebakowa', H, dobry)]); spr(dwa.filter(x => x.kod === 200).length === 1, 'dwa logowania naraz tym samym kodem: przechodzi jedno');
  const z0 = w.j.zapasowe[0]; spr((await log('zrebakowa', H, z0.toLowerCase())).kod === 200 && (await log('zrebakowa', H, z0)).kod === 401, 'kod zapasowy działa dokładnie raz');
  tok = (await log('zrebakowa', H, w.j.zapasowe[1])).j.token; spr((await L('GET', 'dwa', undefined, tok)).j.zapasowych === 6, 'zostało 6 kodów zapasowych');
  // zaszyfrowana kopia
  spr((await L('POST', 'zapisy/eksport', { haslokopii: 'abc', haslokopii2: 'abc' }, tok)).kod === 400, 'słabe hasło kopii odrzucone');
  const e = await L('POST', 'zapisy/eksport', { haslokopii: HK, haslokopii2: HK }, tok); spr(e.kod === 200 && e.j.nazwa.endsWith('.sgk'), 'zaszyfrowana kopia ' + JSON.stringify(e.j)); const f = path.join(kop, e.j.nazwa), b = fs.readFileSync(f);
  spr(!b.includes('SQLite format') && !b.includes('Źrebakowska') && !b.includes(s.sekret), 'w pliku nie widać danych'); spr(!fs.readdirSync(kat + '/dane/baza').some(x => /eksport|odszyfr/.test(x)), 'nie zostaje jawny plik');
  await L('POST', 'jednostki', { nazwa: 'Dodana po kopii', znak: 'X', etat: 1 }, tok); await log('zrebakowa', H, w.j.zapasowe[2]);
  const wcz = (nazwa, haslokopii) => L('POST', 'zapisy/wczytaj', { nazwa, haslo: H, haslokopii }, tok);
  spr((await wcz(e.j.nazwa, 'Zle-Haslo-99')).kod === 403, 'złe hasło kopii: odmowa');
  const zep = (n, x) => fs.writeFileSync(path.join(kop, n), x); const c = Buffer.from(b); c[b.length >> 1] ^= 1; zep('zmieniona.sgk', c); zep('ucieta.sgk', b.subarray(0, b.length - 40)); zep('pusta.sgk', b.subarray(0, 29)); let odm = 0; for (const n of ['zmieniona.sgk', 'ucieta.sgk', 'pusta.sgk']) if ((await wcz(n, HK)).kod === 403) odm++; spr(odm === 3, 'zmieniony, ucięty i pusty plik: odmowa');
  spr(JSON.stringify((await L('GET', 'dane', undefined, tok)).j).includes('Dodana po kopii'), 'nieudane próby nie ruszyły danych');
  const ok = await wcz(e.j.nazwa, HK); spr(ok.kod === 200, 'kopia wczytana ' + (ok.kod === 200 ? '' : JSON.stringify(ok.j)));
  spr((await log('zrebakowa', H)).j.szczegoly?.stan === 'kod2', 'po wczytaniu drugi składnik dalej działa'); spr((await log('zrebakowa', H, w.j.zapasowe[2])).kod === 401, 'kod użyty po zrobieniu kopii nie ożył');
  tok = (await log('zrebakowa', H, w.j.zapasowe[3])).j.token; const po = (await L('GET', 'dane', undefined, tok)).j; spr(tok && Array.isArray(po.jednostki) && !po.jednostki.some(x => x.nazwa === 'Dodana po kopii'), 'formacje wróciły do stanu z kopii (historia zdarzeń celowo zostaje): ' + Object.keys(po).filter(k => JSON.stringify(po[k] ?? '').includes('Dodana po kopii')));
  // ratunek dla innej osoby
  const u = await L('POST', 'konta', { login: 'jan.las', imie: 'Jan', nazwisko: 'Las', rola: 'dowodca', haslo: H, haslo2: H }, tok); const id = (await L('GET', 'dane', undefined, tok)).j.konta?.find(x => x.login === 'jan.las')?.id || u.j.id; let jt = await log('jan.las', H); if (jt.kod !== 200) { await L('POST', `konta/${id}/haslo`, { haslo: H }, tok); jt = await log('jan.las', H); } const js = (await L('POST', 'dwa/start', { haslo: H }, jt.j.token)).j; await L('POST', 'dwa/wlacz', { kod: totp(js.sekret, krok()) }, jt.j.token);
  spr((await log('jan.las', H)).j.szczegoly?.stan === 'kod2', 'sztabowiec ma drugi składnik'); spr((await L('GET', 'diagnostyka', undefined, jt.j.token)).kod === 403, 'raport diagnostyczny tylko dla administratora'); spr((await L('POST', `konta/${id}/dwaoff`, {}, jt.j.token)).kod === 403, 'sztabowiec nie wyłączy go z listy kont'); spr((await L('POST', `konta/${id}/dwaoff`, {}, tok)).kod === 200 && (await log('jan.las', H)).kod === 200, 'administrator ratuje osobę bez telefonu');
  // raport diagnostyczny
  fs.appendFileSync(kat + '/dane/dziennik/usluga.log', '2026-12-26 07:00:00 BŁĄD POST /api/konta/abc123: InvalidOperationException: Ewelina Źrebakowska 50.5712, 22.0511 10.1.2.3 ewa@wp.pl\n   at GForce.Usluga.Konta.Zmien(Kto kto)\n2026-12-26 07:00:01 BŁĄD sieci: Tajemniczy 192.168.1.77\n');
  const d = (await L('GET', 'diagnostyka', undefined, tok)).j; console.log(d.tekst.replace(/^/gm, '      | ')); spr(/InvalidOperationException GForce\.Usluga\.Konta\.Zmien/.test(d.tekst) && /wolne: \d+ MB/.test(d.tekst), 'raport ma błędy, dysk i pamięć'); spr(!/welina|ebakow|zrebak|Tajemnicz|jan\.las|50\.57|10\.1\.2|192\.168|@|abc123|\/tmp/i.test(d.tekst.replace(/SOKÓŁ.*/, '')), 'raport nie zdradza nazwisk, loginów, adresów i pozycji');
  // wyłączenie i hamulec
  let n = 0; for (let i = 0; i < 7; i++) if ((await log('zrebakowa', H, '11111' + i)).kod === 429) n++; spr(n >= 1, 'zgadywanie kodu jest zatrzymywane po 5 próbach');
  await stop(); await start(); tok = (await log('zrebakowa', H, w.j.zapasowe[4])).j.token; spr(!!tok, 'po restarcie serwera działa'); spr((await L('POST', 'dwa/wylacz', { haslo: H, kod: '' }, tok)).kod === 401, 'wyłączenie wymaga kodu'); spr((await L('POST', 'dwa/wylacz', { haslo: H, kod: w.j.zapasowe[5] }, tok)).kod === 200 && (await log('zrebakowa', H)).kod === 200, 'wyłączone: znowu samo hasło');
  await stop();
} catch (e) { zle++; console.log('BŁĄD  ' + e.stack.slice(0, 900) + (S ? S.log.slice(-900) : '')); } finally { S?.kill('SIGKILL'); }
console.log((zle ? 'NIEZALICZONY' : 'ZALICZONY') + ` bezpieczeństwo G-Force, błędów: ${zle}`); process.exit(zle ? 1 : 0); })();
