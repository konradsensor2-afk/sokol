// Test panelu sztabu, klienta w przeglądarce i raportu na prawdziwym serwerze. Użycie: node testy/panel.test.js [katalog na zrzuty]
const T = require('./pokaz'), fs = require('fs'), path = require('path'), { chromium } = require('playwright'), { execFileSync } = require('child_process');
const kat = process.argv[2] || fs.mkdtempSync(path.join(require('os').tmpdir(), 'sokol-zrzuty-')); fs.mkdirSync(kat, { recursive: true });
let zle = 0; const spr = (w, t) => { console.log((w ? 'OK    ' : 'BŁĄD  ') + t); if (!w) zle++; };
(async () => {
  const S = await T.start(27300); let b;
  try {
    const pl = await T.akcja(S), [pol, psp, med] = S.ludzie; await S.admin('PUT', '/plan', { sectors: pl.sektory, zones: [], points: [] });
    b = await chromium.launch({ args: ['--ignore-certificate-errors'] }); const cx = await b.newContext({ viewport: { width: 1440, height: 860 }, deviceScaleFactor: 2, acceptDownloads: true, locale: 'pl-PL' }), p = await cx.newPage(), bledy = [];
    await cx.addInitScript(() => { if (window.chrome && !chrome.webview) chrome.webview = { postMessage: t => { window.doOkna = t; }, addEventListener() { } }; else window.chrome = Object.assign(window.chrome || {}, { webview: { postMessage: t => { window.doOkna = t; }, addEventListener() { } } }); }); // udajemy okno Windows
    p.on('pageerror', e => bledy.push(e.message)); await cx.route(/geoportal|openstreetmap|opentopo|arcgis/, r => r.abort());
    await p.goto(S.url + '/#k=' + S.klucz); await p.waitForSelector('.sd-pasek:not([hidden])'); await T.spij(1500);
    const nach = await p.evaluate(() => { const q = e => e.getBoundingClientRect(), a = q(document.querySelector('.sd-pasek')); return [...document.querySelectorAll('.sz,.pto,.map .mt button,.zg,.ct')].filter(e => { const r = q(e); return r.width && r.left < a.right && r.right > a.left && r.top < a.bottom && r.bottom > a.top; }).map(e => e.className); });
    spr(!nach.length, 'nowe przyciski niczego nie zasłaniają ' + nach); await p.screenshot({ path: kat + '/1-panel.png' });
    // rozkaz z obszarem
    await p.click('text=Rozkazy >> nth=0'); await p.fill('.sd-okno textarea', 'Przeszukajcie brzeg do mostu <img src=x onerror=window.zlamane=1>'); await p.selectOption('.sd-okno select >> nth=0', 'f:policja'); await p.selectOption('.sd-okno select >> nth=1', 's0'); await p.check('.sd-p input'); await p.click('.sd-b.go'); await p.waitForSelector('.sd-k');
    let s = await S.tel(pol.secret, 'session'); const r = s.orders[0]; spr(s.orders.length === 1 && r.prio && r.ring.length === 4, 'policja dostała pilny rozkaz z obszarem sektora'); spr((await S.tel(med.secret, 'session')).orders.length === 0, 'medyk nie dostał rozkazu dla policji');
    await S.tel(pol.secret, 'odpowiedz', { clientId: 'a1a1a1a1', order: r.id, state: 'przyjety', note: '' }); await p.waitForSelector('.sd-o .przyjety', { timeout: 6000 }); spr(true, 'panel pokazał przyjęcie rozkazu bez odświeżania'); await p.screenshot({ path: kat + '/2-rozkazy.png' }); await p.keyboard.press('Escape');
    await p.click('.sd-pasek >> text=Aktualizacje'); spr(await p.evaluate(() => window.doOkna) === 'aktualizacja', 'przycisk Aktualizacje woła okno programu');
    // służby i pogoda
    await p.click('.sd-pasek >> text=Służby'); await p.selectOption('.sd-okno select >> nth=1', 'Na miejscu'); await p.fill('.sd-okno input >> nth=0', 'dowódca zastępu'); await p.click('.sd-b.go'); await p.waitForSelector('.sd-k'); await p.screenshot({ path: kat + '/3-sluzby.png' }); await p.keyboard.press('Escape');
    await p.click('.sd-pasek >> text=Pogoda'); await p.fill('input[type=number] >> nth=0', '-7.5'); await p.fill('input[type=number] >> nth=1', '55'); await p.fill('input[type=number] >> nth=2', '80'); await p.selectOption('.sd-okno select', 'śnieżyca'); await p.click('.sd-b.go'); await p.waitForSelector('.sd-k'); await p.screenshot({ path: kat + '/4-pogoda.png' }); await p.keyboard.press('Escape');
    // zgłoszenia, zdjęcie, złośliwe treści
    const foto = await p.screenshot({ type: 'jpeg', quality: 40, clip: { x: 420, y: 160, width: 400, height: 300 } }), k = Date.now();
    await S.tel(psp.secret, 'report', { clientId: 'bbbbbbbb01', type: 'rzecz', note: '=HYPERLINK("http://zly";"kliknij") <script>window.zlamane=1</script>', t: k, now: k, lat: S.LA + .001, lon: S.LO + .001, photo: foto.toString('base64') });
    await S.tel(med.secret, 'report', { clientId: 'bbbbbbbb02', type: 'osoba', note: 'Znaleziona, przytomna, wychłodzona', t: k, now: k, lat: S.LA + .002, lon: S.LO + .003 });
    await S.tel(med.secret, 'sos', { clientId: 'cccccccc01', t: k - 90000, now: k, lat: S.LA + .002, lon: S.LO + .003, fixAge: 0 }); await S.admin('POST', '/message', { text: 'Karetka jedzie od strony leśniczówki', to: 'all', prio: true });
    // telefon w przeglądarce (iPhone, laptop służb)
    const z = await S.admin('POST', '/invite', { label: 'Służby', role: 'uczestnik', formation: 'psp', maxUses: 1 }), tok = new URL(z.joinUrl).hash.match(/t=([^&]+)/)[1], cx2 = await b.newContext({ viewport: { width: 390, height: 780 }, ignoreHTTPSErrors: true, permissions: ['geolocation'], geolocation: { latitude: S.LA + .003, longitude: S.LO + .002, accuracy: 7 }, locale: 'pl-PL', deviceScaleFactor: 2 }), w = await cx2.newPage(); w.on('pageerror', e => bledy.push('tel: ' + e.message)); await cx2.route(/geoportal|openstreetmap|opentopo/, r => r.abort());
    await w.goto('https://127.0.0.1:28300/w/#t=' + tok); await T.spij(1500); await w.evaluate(() => Sokol.call(JSON.stringify({ a: 'join', first: 'Iwona', last: 'Zając', formation: 'psp', func: 'dowódca zastępu', rank: '' }))); await T.spij(1500);
    let st = await S.admin('GET', '/state?since=0'); const iw = st.participants.find(x => x.first === 'Iwona'); spr(!!iw, 'wejście z przeglądarki bez aplikacji'); await S.admin('POST', '/participant/' + iw.id, { action: 'approve' });
    const r2 = await S.admin('POST', '/rozkaz', { text: 'Przygotujcie nosze', to: iw.id }); await w.evaluate(() => Sokol.call(JSON.stringify({ a: 'share', on: true }))); await w.waitForSelector('#mord:not([hidden]) .ord', { timeout: 10000 }); await T.spij(600); await w.screenshot({ path: kat + '/5-telefon-rozkaz.png' });
    await w.click('#ordlist >> text=Przyjąłem'); await T.spij(4000); st = await S.admin('GET', '/state?since=0'); spr(st.answers.some(a => a.order === r2.id && a.state === 'przyjety'), 'odpowiedź na rozkaz z przeglądarki dotarła'); spr(st.positions.some(x => x.pid === iw.id), 'pozycja z przeglądarki dotarła');
    await cx2.setOffline(true); await w.evaluate(() => Sokol.call(JSON.stringify({ a: 'sos' }))); await T.spij(1500);
    // koniec akcji, a przeglądarka bez zasięgu ma SOS w kolejce
    for (const a of st.sos.filter(a => !a.ackT)) await S.admin('POST', '/sos/' + a.id + '/ack', {}); await S.admin('POST', '/op/status', { status: 'zakończona' }); await cx2.setOffline(false); await p.waitForSelector('.sd-sos:not([hidden])', { timeout: 15000 }); await p.screenshot({ path: kat + '/6-sos-po-akcji.png' });
    spr(/SOS po zakończeniu akcji: PSP-0/.test(await p.textContent('.sd-sos')), 'SOS wysłany po zamknięciu akcji: czerwony pasek w sztabie'); await p.click('.sd-sos button'); await p.waitForSelector('.sd-sos', { state: 'hidden' }); spr(true, 'potwierdzenie SOS chowa pasek');
    // raport
    await p.click('.sd-pasek >> text=Raport'); const f = await (await p.waitForSelector('.sd-podglad iframe')).contentFrame(); await f.waitForSelector('h1'); await T.spij(400); await p.screenshot({ path: kat + '/7-raport.png' }); const tx = await f.textContent('body');
    for (const [n, x] of [['pogodę', '-7,5 °C, wiatr 55 km/h, śnieżyca, widoczność 80 m'], ['służby', 'Policja, Na miejscu, dowódca zastępu'], ['rozkaz', 'Przygotujcie nosze'], ['wiadomość', 'Karetka jedzie'], ['osobę', 'przytomna, wychłodzona'], ['spóźniony SOS', 'PO ZAKOŃCZENIU AKCJI']]) spr(tx.replace('−', '-').includes(x), 'raport zawiera ' + n);
    spr(/ok\. [1-9]\d?%/.test(tx), 'raport liczy przeszukaną część sektorów: ' + (tx.match(/ok\. \d+%/g) || [])); spr(!(await p.evaluate(() => window.zlamane)) && !(await f.evaluate(() => window.zlamane).catch(() => null)), 'złośliwa treść od ludzi nie wykonuje się w panelu ani w raporcie');
    const [d] = await Promise.all([p.waitForEvent('download'), p.click('text=Pobierz paczkę ZIP')]), plik = kat + '/' + d.suggestedFilename(); await d.saveAs(plik); const c = kat + '/paczka'; execFileSync('python3', ['-I', '-c', 'import sys,zipfile; z=zipfile.ZipFile(sys.argv[1]); assert z.testzip() is None; z.extractall(sys.argv[2])', plik, c]);
    execFileSync('sha256sum', ['-c', '--quiet', 'SUMY-SHA256.txt'], { cwd: c }); spr(true, 'paczka ' + d.suggestedFilename() + ': sumy kontrolne zgodne, plików ' + execFileSync('find', [c, '-type', 'f']).toString().trim().split('\n').length); const csv = fs.readFileSync(c + '/zgloszenia.csv', 'utf8'); spr(csv.includes(`"'=HYPERLINK`), 'tabela nie uruchomi cudzej formuły w Excelu'); execFileSync('python3', ['-I', '-c', 'import sys,xml.dom.minidom as m; d=m.parse(sys.argv[1]); assert len(d.getElementsByTagName("trkpt"))>=540', c + '/slady.gpx']); spr(true, 'GPX jest poprawny i ma pełne ślady');
    const all = execFileSync('grep', ['-rilE', pol.secret + '|secrethash|' + S.klucz, c, '-s'], { encoding: 'utf8', stdio: ['ignore', 'pipe', 'ignore'] , }).toString; spr(!all, 'x');
  } catch (e) { if (e.status === 1 && /grep/.test(e.message)) spr(true, 'w paczce nie ma kluczy ani haseł'); else { zle++; console.log('BŁĄD  ' + e.stack.slice(0, 900)); } }
  finally {
    try {
      const nb = await fetch(S.url + '/api/admin/raport'); spr(nb.status === 403, 'raport bez klucza dowódcy: odmowa'); const la = await fetch(S.url + '/api/admin/raport?a=..%2Fklucz-dowodcy.txt', { headers: { 'X-Sokol-Admin': S.klucz } }); spr(la.status === 404, 'nie da się wyciągnąć innego pliku przez adres raportu');
      for (let i = 0; i < 2; i++) await S.admin('POST', '/archive', {}).catch(e => console.log('      ' + e.message.slice(0, 160))); const a = await S.admin('GET', '/archiwum'); spr(a.length === 1 && (await S.admin('GET', '/raport?a=' + a[0].name)).includes('Przygotujcie nosze'), 'raport z archiwum działa po zamknięciu akcji');
    } catch (e) { zle++; console.log('BŁĄD  ' + e.message); }
    if (b) await b.close(); S.stop();
  }
  console.log((zle ? 'NIEZALICZONY' : 'ZALICZONY') + ' panel, błędów: ' + zle + ', zrzuty: ' + kat); process.exit(zle ? 1 : 0);
})();
