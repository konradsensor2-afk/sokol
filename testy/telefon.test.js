// Telefon CCTVG: prawdziwa aplikacja (Robolectric) + jej ekrany (Chromium) + prawdziwy serwer. Użycie: node testy/telefon.test.js [folder na zrzuty] [28|36]
const { chromium } = require('playwright'), fs = require('fs'), os = require('os'), path = require('path'), { telefon, czekaj, spij, uklad } = require('./telefon.js'), P = require('./pokaz.js');
const sdk = Number(process.argv[3] || 36), kat = process.argv[2] || fs.mkdtempSync(path.join(os.tmpdir(), 'tel-')), port = Number(process.env.PORT || 28600) + (sdk === 28 ? 10 : 0); let zle = 0;
const spr = (w, t) => { console.log((w ? 'OK    ' : 'BŁĄD  ') + t); if (!w) zle++; return w; };
(async () => {
  let S, b, T; const LA = 50.572, LO = 22.054;
  try {
    [S, b] = await Promise.all([P.start(port + 1), chromium.launch({ args: ['--use-fake-ui-for-media-stream', '--use-fake-device-for-media-stream', '--autoplay-policy=no-user-gesture-required'] })]);
    await S.admin('POST', '/op', { code: 'BURZA 7', goal: 'Test', lat: LA, lon: LO }); await S.admin('POST', '/op/status', { status: 'aktywna' });
    T = await telefon(b, 'cctvg', port, sdk); T.s.setDefaultTimeout(12000); const s = T.s, st = async () => JSON.parse(await T.most('state')).s, zr = n => s.screenshot({ path: `${kat}/tel${sdk}-${n}.png` }), lista = async k => (await S.admin('GET', '/state'))[k] || [];
    const kl = q => s.click(q, { timeout: 8000 }), klik = async (q, ms) => { const r = await (await s.waitForSelector(q, { state: 'visible', timeout: 8000 })).boundingBox(); await s.mouse.move(r.x + r.width / 2, r.y + r.height / 2); await s.mouse.down(); await spij(ms); await s.mouse.up(); };
    const uk = async n => { const z = await uklad(s); spr(!z.length, 'ekran ' + n + ' mieści się w telefonie ' + z.join(', ')); };
    await s.waitForSelector('#start:not([hidden])'); await uk('startowy');
    // dołączenie z linku QR
    const z = await S.admin('POST', '/invite', { label: 'Jan', role: 'uczestnik', formation: 'psp', maxUses: 1 }), siec = await T.ster({ co: 'siec', port: port + 1001 });
    await T.ster({ co: 'link', uri: z.appLink.replace('%3A' + (port + 1001), '%3A' + siec) }); await s.waitForSelector('#form:not([hidden])', { timeout: 15000 }); await s.fill('#first', 'Jan'); await s.fill('#last', 'Bąk-Żółć'); await uk('formularza'); await zr('1-formularz'); await kl('#jbtn');
    await s.waitForSelector('#wait:not([hidden])', { timeout: 15000 }); const ja = (await lista('participants'))[0]; await S.admin('POST', '/participant/' + ja.id, { action: 'approve' }); await s.waitForSelector('#main:not([hidden])', { timeout: 15000 }); spr(true, 'wejście z linku QR, zgoda dowódcy, ekran akcji'); await uk('akcji');
    // odmowa GPS, potem zgoda
    await T.ster({ co: 'pytaj', p: 'android.permission.ACCESS_FINE_LOCATION', on: false }); await kl('#share'); await spij(1500); spr(/lokalizacj/i.test(await s.textContent('#toast')) && !(await st()).sharing, 'odmowa GPS: telefon mówi, co zrobić');
    // SOS bez zgody na GPS i bez zasięgu, telefon do kieszeni
    await T.ster({ co: 'siecust', brak: true }); await klik('#sos', 1700); await czekaj(5, async () => (await st()).sent.some(x => x.kind === 'sos')); spr((await st()).sent.some(x => x.kind === 'sos' && x.state === 'czeka'), 'SOS bez zasięgu czeka w telefonie'); await s.waitForSelector('#sosbar.nie'); spr(/112/.test(await s.textContent('#sosbar')), 'ekran stale mówi, że SOS nie dotarł, i podaje 112'); await uk('SOS'); await zr('2-sos-czeka');
    await T.ster({ co: 'schowaj' }); await spij(700); let u = await T.stan(); const praca = u.zadania.filter(q => !q.okres), czuwa = u.uslugi.some(q => q.includes('+pasek'));
    spr(praca.length > 0 || czuwa, 'schowany telefon nie zapomni o SOS: ' + (czuwa ? 'działa usługa' : praca.length ? 'czeka zadanie systemu na sieć' : 'NIC nie pilnuje, SOS czeka na otwarcie aplikacji'));
    if (praca.length) { await T.ster({ co: 'zadania', id: praca[0].id }); spr(await czekaj(1, async () => (await T.stan()).prace.length === 1), 'zadanie zapasowe wystartowało'); } 
    await T.ster({ co: 'siecust', brak: false }); spr(await czekaj(8, async () => (await lista('sos')).length === 1), 'SOS dotarł do sztabu przy schowanej aplikacji, po powrocie sieci'); await czekaj(6, async () => (await T.stan()).powiadomienia.some(q => /SOS dotarł do sztabu/.test(q))); u = await T.stan(); spr(u.powiadomienia.some(q => /SOS dotarł do sztabu/.test(q)), 'pasek mówi, że SOS dotarł i czeka na dowódcę');
    if (!(await lista('sos')).length) { await T.ster({ co: 'pokaz' }); await czekaj(10, async () => (await lista('sos')).length === 1); await T.ster({ co: 'schowaj' }); }
    await S.admin('POST', '/sos/' + (await lista('sos'))[0].id + '/ack', {}); spr(await czekaj(12, async () => (await T.stan()).powiadomienia.some(q => /potwierdził Twój SOS/.test(q))), 'potwierdzenie SOS wróciło jako powiadomienie'); spr(await czekaj(5, async () => !(await T.stan()).uslugi.length), 'po potwierdzeniu usługa SOS sama się wyłącza'); await T.ster({ co: 'pokaz' }); spr(await czekaj(5, () => s.isVisible('#sosbar.ok')), 'ekran pokazuje potwierdzenie SOS'); await zr('2-sos-ok');
    // GPS włączony, burza: opóźnienia, zerwania, gubione odpowiedzi
    await T.ster({ co: 'zgoda', p: 'android.permission.ACCESS_FINE_LOCATION', on: true }); await T.ster({ co: 'siecust', opoznienie: 40, rozrzut: 160, odmowa: .2, zerwanie: .02, zgub: .15 }); if (!(await st()).sharing) await kl('#share'); await czekaj(5, async () => (await st()).sharing);
    u = await T.stan(); spr(u.uslugi.some(q => q === 'TrackService+pasek'), 'śledzenie działa jako usługa ze stałym powiadomieniem'); for (let i = 0; i < 25; i++) { await T.ster({ co: 'gps', lat: LA + i * 1e-4, lon: LO, acc: 8, skok: i * 3100 }); await spij(120); }
    const slad = async () => Object.values((await S.admin('GET', '/state')).positions || {}).flat().filter(q => q.pid === ja.id || q.p === ja.id || true).length; spr(await czekaj(30, async () => (await st()).queuedPoints === 0 && (await st()).sentPoints >= 25), 'burza: 25 pozycji wysłanych, w telefonie zostało ' + (await st()).queuedPoints + ', w sztabie ' + await slad());
    // rozkaz
    await S.admin('POST', '/rozkaz', { text: 'Sprawdź brzeg <b>rzeki</b>', to: ja.id, prio: true, ring: [{ lat: LA + .01, lon: LO }, { lat: LA + .012, lon: LO }, { lat: LA + .012, lon: LO + .003 }] }); await s.waitForSelector('#mord:not([hidden]) .ord', { timeout: 25000 }); await uk('rozkazu'); await zr('3-rozkaz'); spr((await s.textContent('#ordlist')).includes('<b>rzeki</b>') && /Kieruj się/.test(await s.textContent('#ordlist')), 'pilny rozkaz sam wyskakuje, z kierunkiem i bez wykonywania HTML');
    await s.click('#ordlist >> text=Przyjąłem'); const odpow = async x => czekaj(20, async () => JSON.stringify((await S.admin('GET', '/state')).answers || {}).includes(x)); spr(await odpow('przyjety'), 'przyjęcie rozkazu dotarło mimo burzy'); await s.click('#ordlist >> text=Wykonane'); spr(await odpow('wykonany'), 'wykonanie rozkazu dotarło'); await T.ster({ co: 'wstecz' }); spr(await czekaj(4, () => s.isHidden('#mord')), 'przycisk Wstecz zamyka okno');
    // zgłoszenie ze zdjęciem z aparatu
    const jpg = await s.evaluate(() => { const c = document.createElement('canvas'); c.width = 2400; c.height = 1600; const g = c.getContext('2d'); for (let i = 0; i < 400; i++) { g.fillStyle = `hsl(${i * 7},70%,50%)`; g.fillRect(i * 6, (i * 37) % 1500, 90, 90); } return c.toDataURL('image/jpeg', .9).split(',')[1]; }); await T.ster({ co: 'aparat', d: jpg });
    await kl('#rep'); await s.click('#types >> text=Znaleziona rzecz'); await s.fill('#note', 'Czapka "zielona" & <i>mokra</i>'); await kl('#snap'); await s.waitForSelector('#prev:not([hidden])', { timeout: 15000 }); await uk('zgłoszenia'); await zr('4-zgloszenie'); await kl('#send');
    spr(await czekaj(30, async () => (await lista('reports')).some(r => /Czapka/.test(JSON.stringify(r)) && r.photo)), 'zgłoszenie ze zdjęciem z aparatu dotarło w burzy');
    // film z kamery telefonu
    await T.ster({ co: 'siecust', opoznienie: 20, rozrzut: 40, odmowa: .05, zerwanie: .002, zgub: 0 }); await kl('#qfilm'); await s.waitForFunction(() => !document.getElementById('frec').disabled, null, { timeout: 10000 }); await kl('#frec'); await spij(3000); await kl('#frec'); await s.waitForSelector('#fprev:not([hidden])', { timeout: 10000 }); await kl('#send'); spr(await czekaj(30, async () => (await lista('reports')).some(r => r.film || r.video)), 'film nagrany na ekranie dotarł do sztabu');
    // czat i powiadomienia w tle
    await kl('#chatb'); await s.fill('#mtext', 'Zażółć gęślą jaźń'); await kl('#msend'); spr(await czekaj(15, async () => (await lista('messages')).some(m => /jaźń/.test(m.text))), 'wiadomość z telefonu dotarła'); await uk('czatu'); await zr('5-czat'); await kl('#cclose');
    await T.ster({ co: 'schowaj' }); await S.admin('POST', '/message', { to: 'all', text: 'Wracamy do bazy', prio: true }); spr(await czekaj(20, async () => (await T.stan()).powiadomienia.some(q => /Wracamy/.test(q))) || sdk >= 33 && !(await T.stan()).zdarzenia.includes('zgoda POST_NOTIFICATIONS'), 'schowana aplikacja pokazuje powiadomienie o wiadomości'); await T.ster({ co: 'pokaz' });
    // wyłączony GPS w telefonie i koniec udostępniania z paska
    await kl('#share'); spr(await czekaj(6, async () => !(await T.stan()).uslugi.length), 'zatrzymanie pozycji wyłącza usługę'); await uk('akcji po wszystkim'); await zr('6-akcja');
    // koniec akcji
    await S.admin('POST', '/op/status', { status: 'zakończona' }); await spij(5000); await zr('7-koniec'); await uk('po akcji');
    // mały telefon i duże litery
    for (const [w, h] of [[320, 568], [412, 915]]) { await s.setViewportSize({ width: w, height: h }); await spij(300); await uk(w + '×' + h); }
    spr(!T.bledy.length, 'brak błędów na ekranie ' + T.bledy.slice(0, 3).join(' | ')); const wyj = T.log.join('').match(/\\S*Exception.*/g) || []; spr(!wyj.filter(x => !/AconfigStorage|ERROR_PACKAGE_NOT_FOUND|stream is closed|know what to do with dataSource/.test(x)).length, 'brak wyjątków w aplikacji ' + wyj.filter(x => !/AconfigStorage|ERROR_PACKAGE_NOT_FOUND|stream is closed|know what to do with dataSource/.test(x)).slice(0, 3).join(' | '));
  } catch (e) { zle++; console.log('BŁĄD  ' + e.stack.slice(0, 1200)); if (T) { await T.s.screenshot({ path: kat + '/blad' + sdk + '.png' }).catch(() => 0); console.log(JSON.stringify(await T.stan().catch(() => 0)).slice(0, 700)); } }
  finally { if (T) await T.stop(); if (b) await b.close(); if (S) S.stop(); }
  console.log((zle ? 'NIEZALICZONY' : 'ZALICZONY') + ` telefon CCTVG Android ${sdk === 28 ? 9 : 16}, błędów: ${zle}, zrzuty: ${kat}`); process.exit(zle ? 1 : 0);
})();
