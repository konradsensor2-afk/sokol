'use strict';
// SOKÓŁ CCTVG 1.6 – dodatki do panelu dowodzenia: rozkazy, współpraca ze służbami, pogoda, raport całej akcji i alarm SOS po zamknięciu akcji.
// Osobny plik, bo główny panel jest zbudowany i nie ma tu jego źródeł. Teksty od ludzi trafiają na stronę tylko przez textContent.
(function () {
  var K; try { K = sessionStorage.getItem('sokol-k') || new URLSearchParams(location.hash.slice(1)).get('k'); } catch (e) { K = ''; }
  if (!K) return; // panel w trybie pokazowym, bez serwera
  var D = { orders: [], answers: [], parts: [], sos: [], formations: [], audit: [], op: null, plan: null }, kursor = 0, opId = null, okno = null, strona = null, ostrzezono = 0;

  function el(tag, cls, text) { var e = document.createElement(tag); if (cls) e.className = cls; if (text !== undefined) e.textContent = text; return e; }
  function add(p) { for (var i = 1; i < arguments.length; i++) if (arguments[i]) p.appendChild(arguments[i]); return p; }
  function btn(text, fn, cls) { var b = el('button', 'sd-b ' + (cls || ''), text); b.type = 'button'; b.onclick = fn; return b; }
  function hm(t) { return new Date(t).toLocaleTimeString('pl-PL', { hour: '2-digit', minute: '2-digit' }); }
  function pole(nazwa, i) { var l = el('label', 'sd-f'); add(l, el('span', '', nazwa), i); return l; }
  function wpis(max, podp) { var i = el('input'); i.maxLength = max; i.placeholder = podp || ''; return i; }
  function lista(opcje) { var s = el('select'); opcje.forEach(function (o) { var x = el('option', '', o[1]); x.value = o[0]; s.appendChild(x); }); return s; }
  async function api(path, body) {
    var r; try { r = await fetch('/api/admin' + path, { method: body ? 'POST' : 'GET', headers: { 'X-Sokol-Admin': K, 'Content-Type': 'application/json' }, body: body ? JSON.stringify(body) : undefined }); } catch (e) { throw new Error('Brak połączenia z serwerem.'); }
    if (!r.ok) { var j = await r.json().catch(function () { return {}; }); throw new Error(j.error || 'Serwer odrzucił polecenie (' + r.status + ').'); }
    return r;
  }
  var toastT; function powiedz(t, zle) { var e = document.getElementById('sd-toast') || document.body.appendChild(el('div')); e.id = 'sd-toast'; e.setAttribute('role', 'status'); e.className = zle ? 'zle' : ''; e.textContent = t; e.hidden = false; clearTimeout(toastT); toastT = setTimeout(function () { e.hidden = true; }, zle ? 7000 : 3500); }
  /** Wysyła formularz: przycisk jest zablokowany do odpowiedzi, a wpisany tekst zostaje, gdy się nie uda. */
  async function wyslij(b, path, body, ok) { b.disabled = true; try { await api(path, body); powiedz(ok); await odswiez(); return true; } catch (e) { powiedz(e.message, true); return false; } finally { b.disabled = false; } }
  function kto(pid) { var p = D.parts.filter(function (x) { return x.id === pid; })[0]; return p ? p.call : '?'; }
  function komu(to) { if (to === 'all') return 'wszyscy'; if (to.indexOf('f:') === 0) { var f = D.formations.filter(function (x) { return 'f:' + x.id === to; })[0]; return f ? f.name : to; } return kto(to); }
  function adresaci(o) { return D.parts.filter(function (p) { return p.status === 'aktywny' && p.role !== 'obserwator' && (o.to === 'all' || o.to === 'f:' + p.formation || o.to === p.id); }); }
  function trwa() { return D.op && D.op.status !== 'zakończona'; }

  // ---------- okna ----------
  function otworz(tytul, rysuj, szer) {
    zamknij(); var tlo = el('div', 'sd-tlo'), o = el('section', 'sd-okno' + (szer ? ' ' + szer : '')), h = el('header'), x = btn('×', zamknij, 'x'); x.setAttribute('aria-label', 'Zamknij');
    o.setAttribute('role', 'dialog'); o.setAttribute('aria-modal', 'true'); o.setAttribute('aria-label', tytul); add(h, el('h2', '', tytul), x); var c = el('div', 'sd-c'); add(o, h, c); add(tlo, o);
    tlo.onmousedown = function (e) { if (e.target === tlo) zamknij(); }; document.body.appendChild(tlo); okno = tlo; okno.wroc = document.activeElement; strona = rysuj(c) || null; var f = c.querySelector('textarea,input,select,button'); if (f) f.focus();
  }
  function zamknij() { if (!okno) return; var w = okno.wroc; okno.remove(); okno = null; strona = null; if (w && w.focus) w.focus(); }
  addEventListener('keydown', function (e) { if (e.key === 'Escape' && okno) { e.stopPropagation(); zamknij(); } }, true);

  function oRozkazach(c) {
    var t = el('textarea'); t.maxLength = 500; t.rows = 3; t.placeholder = 'Co mają zrobić? Na przykład: Przeszukajcie brzeg do mostu.';
    var g = [['all', 'Wszyscy']].concat(D.formations.map(function (f) { return ['f:' + f.id, f.name]; }), D.parts.filter(function (p) { return p.status === 'aktywny' && p.role !== 'obserwator'; }).map(function (p) { return [p.id, p.call + ', ' + p.first + ' ' + p.last]; }));
    var do_ = lista(g), sek = ((D.plan || {}).sectors || []).filter(function (s) { return (s.ring || []).length > 2; }), strefy = ((D.plan || {}).zones || []).filter(function (s) { return (s.ring || []).length > 2; });
    var ob = lista([['', 'Bez obszaru']].concat(sek.map(function (s, i) { return ['s' + i, 'Sektor ' + String(s.name || s.id).replace(/^sektor\s+/i, '')]; }), strefy.map(function (s, i) { return ['z' + i, 'Strefa ' + (s.name || s.id)]; })));
    var pil = el('input'); pil.type = 'checkbox'; var pl = el('label', 'sd-p'); add(pl, pil, el('span', '', 'Pilny'));
    var b = btn('Wydaj rozkaz', async function () {
      if (!t.value.trim()) { t.focus(); return powiedz('Wpisz treść rozkazu.', true); }
      var a = ob.value ? (ob.value[0] === 's' ? sek : strefy)[+ob.value.slice(1)] : null;
      if (await wyslij(b, '/rozkaz', { text: t.value.trim(), to: do_.value, prio: pil.checked, ring: a ? a.ring.map(function (p) { return { lat: p.lat, lon: p.lon }; }) : null }, 'Rozkaz wydany.')) { t.value = ''; pil.checked = false; ob.value = ''; }
    }, 'go');
    var form = el('div', 'sd-form'); add(form, pole('Treść', t), add(el('div', 'sd-r'), pole('Dla kogo', do_), pole('Obszar na mapie telefonu', ob)), add(el('div', 'sd-r k'), pl, b));
    var l = el('div', 'sd-l'); add(c, trwa() ? form : el('p', 'sd-n', 'Nie ma otwartej akcji. Rozkazy można wydawać w czasie akcji.'), el('h3', '', 'Wydane rozkazy'), l);
    var znak = ''; return function () {
      var z = JSON.stringify([D.orders, D.answers, D.parts.length]); if (z === znak) return; znak = z; l.textContent = '';
      if (!D.orders.length) l.appendChild(el('p', 'sd-n', 'Nie wydano jeszcze rozkazów.'));
      D.orders.forEach(function (o) {
        var k = el('article', 'sd-k' + (o.cancelled ? ' off' : o.prio ? ' pilny' : '')), odp = {}; D.answers.forEach(function (a) { if (a.order === o.id) odp[a.pid] = a; });
        add(k, el('small', '', hm(o.t) + ' · ' + komu(o.to) + (o.prio ? ' · PILNY' : '') + (o.ring ? ' · z obszarem' : '') + (o.cancelled ? ' · ODWOŁANY ' + hm(o.cancelT) : '')), el('p', '', o.text));
        var w = el('div', 'sd-o'); adresaci(o).forEach(function (p) { var a = odp[p.id]; w.appendChild(el('span', a ? a.state : '', p.call + ': ' + (a ? ({ przyjety: 'przyjął', wykonany: 'wykonał', odmowa: 'nie może' })[a.state] + ' ' + hm(a.t) + (a.note ? ' (' + a.note + ')' : '') : 'czeka'))); }); k.appendChild(w);
        if (!o.cancelled && trwa()) { var od = btn('Odwołaj', function () { if (od.dataset.p) return wyslij(od, '/rozkaz/' + o.id + '/odwolaj', {}, 'Rozkaz odwołany.'); od.dataset.p = 1; od.textContent = 'Na pewno odwołać?'; od.classList.add('red'); }); k.appendChild(od); }
        l.appendChild(k);
      });
    };
  }
  function dziennik(kto_, pusto) {
    var l = el('div', 'sd-l'), znak = ''; l.odswiez = function () { var a = D.audit.filter(function (x) { return x.who === kto_; }).sort(function (x, y) { return y.t - x.t; }), z = JSON.stringify(a); if (z === znak) return; znak = z; l.textContent = ''; if (!a.length) l.appendChild(el('p', 'sd-n', pusto)); a.forEach(function (x) { add(l, add(el('article', 'sd-k'), el('small', '', hm(x.t)), el('p', '', x.text))); }); }; return l;
  }
  function oSluzbach(c) {
    var s = lista(['Policja', 'PSP', 'OSP', 'Pogotowie (112)', 'GOPR', 'TOPR', 'WOPR', 'Wojsko', 'Straż Graniczna', 'Straż Leśna', 'Centrum zarządzania kryzysowego', 'Inna służba'].map(function (x) { return [x, x]; }));
    var cz = lista(['Powiadomiono', 'Na miejscu', 'Przejęła dowodzenie', 'Przekazano sektor', 'Przekazano poszkodowanego', 'Zadysponowano śmigłowiec', 'Odwołano', 'Inne'].map(function (x) { return [x, x]; })), o = wpis(100, 'Na przykład: dyżurny, st. asp. Nowak'), u = wpis(300, 'Ustalenia, numer zgłoszenia');
    var b = btn('Zapisz', async function () { if (await wyslij(b, '/sluzby', { sluzba: s.value, czynnosc: cz.value, osoba: o.value.trim(), uwagi: u.value.trim() }, 'Zapisano w dzienniku.')) { u.value = ''; } }, 'go');
    if (trwa()) add(c, add(el('div', 'sd-form'), add(el('div', 'sd-r'), pole('Służba', s), pole('Co się stało', cz)), pole('Z kim rozmawiano', o), pole('Uwagi', u), add(el('div', 'sd-r k'), el('span', 'sd-n', 'Wpis trafi do dziennika i raportu z godziną.'), b)));
    var l = dziennik('SŁUŻBY', 'Nie ma jeszcze wpisów o kontakcie ze służbami.'); add(c, el('h3', '', 'Kontakt ze służbami'), l); return l.odswiez;
  }
  function oPogodzie(c) {
    function licz(min, max) { var i = el('input'); i.type = 'number'; i.min = min; i.max = max; i.step = 'any'; return i; }
    var t = licz(-50, 60), w = licz(0, 300), v = licz(0, 50000), o = lista(['bez opadów', 'mżawka', 'deszcz', 'ulewa', 'burza', 'śnieg', 'śnieżyca', 'grad', 'mgła', 'marznący deszcz'].map(function (x) { return [x, x]; })), u = wpis(300, 'Na przykład: ślisko, rzeka wezbrana');
    function n(i) { return i.value === '' ? null : +i.value; }
    var b = btn('Zapisz', async function () { if ([t, w, v].some(function (i) { return !i.checkValidity(); })) return powiedz('Sprawdź liczby: temperatura od −50 do 60, wiatr do 300, widoczność do 50000.', true); if (await wyslij(b, '/warunki', { temp: n(t), wiatr: n(w), opady: o.value, widocznosc: n(v), uwagi: u.value.trim() }, 'Zapisano warunki.')) u.value = ''; }, 'go');
    if (trwa()) add(c, add(el('div', 'sd-form'), add(el('div', 'sd-r'), pole('Temperatura (°C)', t), pole('Wiatr (km/h)', w), pole('Widoczność (m)', v)), pole('Opady', o), pole('Uwagi', u), add(el('div', 'sd-r k'), el('span', 'sd-n', 'Zapisuj przy każdej zmianie pogody.'), b)));
    var l = dziennik('WARUNKI', 'Nie zapisano jeszcze warunków.'); add(c, el('h3', '', 'Warunki w terenie'), l); return l.odswiez;
  }
  var RAD = null;
  async function pobierzRadio() { try { RAD = await (await api('/radio')).json(); } catch (e) { /* starszy serwer albo brak połączenia */ } }
  function miejsce(x) { return x.lat != null && x.lon != null ? x.lat.toFixed(5) + ', ' + x.lon.toFixed(5) : ''; }
  function wiek(x) { return x.pozT ? ' (pozycja z ' + hm(x.pozT) + ')' : ''; }
  function naMape(x) { var b = btn('Pokaż na mapie', function () { wyslij(b, '/report', { type: x.sos ? 'medyczna' : 'inne', note: 'Radio, ' + x.od + ': ' + x.tekst + wiek(x), lat: x.lat, lon: x.lon }, 'Dodano zgłoszenie na mapie.'); }); return b; }
  function oRadiu(c) {
    var st = el('p', 'sd-n'), sp = lista([['', 'Wyłączone'], ['usb', 'Kabel USB'], ['wifi', 'Wi-Fi']]), port = lista([]), adr = wpis(200, '192.168.1.60'), roz = el('input'); roz.type = 'checkbox'; var rozL = el('label', 'sd-p'); add(rozL, roz, el('span', '', 'Wysyłaj przez radio rozkazy dla wszystkich i dla grup'));
    var pPort = pole('Port', port), pAdr = pole('Adres radia', adr), zap = btn('Zapisz', async function () { if (await wyslij(zap, '/radio/ustaw', { sposob: sp.value, adres: sp.value === 'usb' ? port.value : sp.value === 'wifi' ? adr.value.trim() : '', rozkazy: roz.checked }, 'Zapisano.')) { znak = ''; det.open = !sp.value; } }, 'go');
    var kod = el('div', 'sd-qr'), pk = btn('Kod QR dla zespołu', async function () { if (kod.firstChild) { kod.textContent = ''; return; } try { var j = await (await api('/radio/kod', {})).json(), i = el('img'); i.alt = 'Kod QR kanału SOKOL'; i.src = 'data:image/svg+xml,' + encodeURIComponent(j.svg); add(kod, i, el('p', 'sd-n', 'W telefonie zainstaluj aplikację MeshCore, połącz ją z radiem i zeskanuj ten kod. Kto go ma, czyta wiadomości zespołu.')); } catch (e) { powiedz(e.message, true); } });
    var nk = btn('Zmień klucz', function () { if (nk.dataset.p) { delete nk.dataset.p; nk.textContent = 'Zmień klucz'; nk.classList.remove('red'); kod.textContent = ''; return wyslij(nk, '/radio/nowy-klucz', {}, 'Klucz zmieni się za chwilę. Pokaż zespołowi nowy kod QR.'); } nk.dataset.p = 1; nk.textContent = 'Wszyscy zeskanują kod od nowa. Zmienić?'; nk.classList.add('red'); });
    function widac() { pPort.hidden = sp.value !== 'usb'; pAdr.hidden = sp.value !== 'wifi'; rozL.hidden = !sp.value; } sp.onchange = widac;
    var det = el('details', 'sd-det'); add(det, el('summary', '', 'Ustawienia radia'), add(el('div', 'sd-form'), add(el('div', 'sd-r'), pole('Połączenie', sp), pPort, pAdr), rozL, add(el('div', 'sd-r k'), add(el('div', 'sd-r'), pk, nk), zap), kod));
    var t = wpis(500, 'Wiadomość do wszystkich z radiem'), b = btn('Wyślij', async function () { if (!t.value.trim()) return t.focus(); if (await wyslij(b, '/radio/wyslij', { text: t.value.trim() }, 'Dodano do wysłania.')) t.value = ''; }, 'go'); t.onkeydown = function (e) { if (e.key === 'Enter') b.click(); };
    var pisz = add(el('div', 'sd-r k'), pole('Napisz przez radio', t), b), lu = el('div', 'sd-o'), l = el('div', 'sd-l'); add(c, st, det, pisz, el('h3', '', 'Kto się odezwał'), lu, el('h3', '', 'Wiadomości'), l);
    var pierwszy = true, znak = ''; return function () {
      var r = RAD; if (!r) { st.textContent = 'Ładuję…'; return; } var z = JSON.stringify(r); if (z === znak) return; znak = z;
      if (pierwszy || document.activeElement !== port) { var wy = pierwszy ? r.adres : port.value, p = r.porty.slice(); if (r.sposob === 'usb' && p.indexOf(r.adres) < 0) p.push(r.adres); port.textContent = ''; (p.length ? p : ['']).forEach(function (x) { var o = el('option', '', x || 'Podłącz radio kablem'); o.value = x; port.appendChild(o); }); if (p.indexOf(wy) >= 0) port.value = wy; }
      if (pierwszy) { pierwszy = false; sp.value = r.sposob; adr.value = r.sposob === 'wifi' ? r.adres : ''; roz.checked = r.rozkazy; det.open = !r.sposob; widac(); }
      st.className = 'sd-n' + (r.sposob && !r.polaczone || !r.pasmo ? ' zle' : ''); st.textContent = !r.sposob ? 'Radio MeshCore przenosi krótkie wiadomości i SOS bez internetu i bez zasięgu telefonów. Podłącz je do tego komputera.' : !r.polaczone ? (r.blad || 'Łączę z radiem…') : 'Połączone: ' + (r.nazwa || 'radio') + ', ' + r.freq.toFixed(3) + ' MHz, SF' + r.sf + (r.bateria ? ', bateria ' + (r.bateria / 1000).toFixed(1).replace('.', ',') + ' V' : '') + (r.pasmo ? '' : '. To nie jest pasmo dozwolone w Polsce. Ustaw w aplikacji MeshCore region europejski.');
      pisz.hidden = !r.sposob; pk.disabled = !r.kanal; nk.disabled = !r.polaczone;
      lu.textContent = ''; if (!r.ludzie.length) lu.appendChild(el('span', '', 'Jeszcze nikt')); r.ludzie.forEach(function (x) { lu.appendChild(el('span', '', x.nazwa + ', ' + hm(x.ostatnio) + (miejsce(x) ? ', ' + miejsce(x) + (x.pozt ? ' z ' + hm(x.pozt) : '') : ''))); });
      l.textContent = ''; if (!r.wiadomosci.length) l.appendChild(el('p', 'sd-n', 'Nie ma jeszcze wiadomości.'));
      r.wiadomosci.slice().reverse().forEach(function (x) { var k = add(el('article', 'sd-k' + (x.sos ? ' pilny' : '')), el('small', '', hm(x.t) + ' · ' + x.od + (x.moja ? ' · ' + ({ czeka: 'czeka na radio', wyslano: 'nadano', przepadlo: 'NIE WYSŁANO, radio było niedostępne' })[x.stan] : '') + (x.sos ? ' · SOS' + (x.potw ? ', potwierdzone ' + hm(x.potw) : ', NIEPOTWIERDZONE') : '')), el('p', '', x.tekst)); if (miejsce(x)) { k.appendChild(el('p', 'sd-n', miejsce(x) + wiek(x))); if (trwa()) k.appendChild(naMape(x)); } l.appendChild(k); });
    };
  }
  function oRaporcie(c) {
    var wyb = lista([['', D.op ? 'Bieżąca akcja: ' + D.op.code : 'Bieżąca akcja']]), pod = el('div', 'sd-podglad'), ramka = null, adres = '';
    api('/archiwum').then(function (r) { return r.json(); }).then(function (a) { a.forEach(function (x) { var o = el('option', '', x.code + ', ' + new Date(x.start).toLocaleDateString('pl-PL')); o.value = x.name; wyb.appendChild(o); }); if (!D.op && a.length) { wyb.value = a[0].name; pokaz(); } }, function (e) { powiedz(e.message, true); });
    function q() { return wyb.value ? '?a=' + encodeURIComponent(wyb.value) : ''; }
    async function pokaz() {
      dr.disabled = true; pod.textContent = ''; pod.appendChild(el('p', 'sd-n', 'Liczę raport z całej akcji…'));
      try { var r = await api('/raport' + q()), b = await r.blob(); if (adres) URL.revokeObjectURL(adres); adres = URL.createObjectURL(b); ramka = el('iframe'); ramka.title = 'Podgląd raportu'; ramka.setAttribute('sandbox', 'allow-same-origin allow-modals'); ramka.src = adres; pod.textContent = ''; pod.appendChild(ramka); dr.disabled = false; }
      catch (e) { pod.textContent = ''; pod.appendChild(el('p', 'sd-n', e.message)); }
    }
    var dr = btn('Drukuj lub PDF', function () { if (ramka) { ramka.contentWindow.focus(); ramka.contentWindow.print(); } }); dr.disabled = true;
    var zip = btn('Pobierz paczkę ZIP', async function () {
      zip.disabled = true; zip.textContent = 'Pakuję…';
      try { var r = await api('/raport.zip' + q()), n = /filename\*=UTF-8''([^;]+)/.exec(r.headers.get('content-disposition') || ''), a = el('a'); a.href = URL.createObjectURL(await r.blob()); a.download = n ? decodeURIComponent(n[1]).replace(/ł/g, 'l').replace(/Ł/g, 'L').normalize('NFD').replace(/[^\w.-]/g, '') : 'raport.zip'; document.body.appendChild(a); a.click(); a.remove(); setTimeout(function () { URL.revokeObjectURL(a.href); }, 60000); powiedz('Paczka zapisana w pobranych.'); }
      catch (e) { powiedz(e.message, true); } finally { zip.disabled = false; zip.textContent = 'Pobierz paczkę ZIP'; }
    }, 'go');
    wyb.onchange = pokaz; add(c, add(el('div', 'sd-r k'), pole('Akcja', wyb), dr, zip), el('p', 'sd-n', 'Paczka ma raport, zdjęcia, filmy, ślady GPX i tabele do Excela. Zawiera dane osobowe, więc przekazuj ją tylko uprawnionym.'), pod); if (D.op) pokaz();
  }

  // ---------- strażnik ratowników ----------
  var ST = null, NAZWY = { cisza: 'brak kontaktu', bezruch: 'nie rusza się', zmiana: 'czas na zmianę' };
  async function pobierzStraz() { try { ST = await (await api('/straz')).json(); } catch (e) { /* brak połączenia pokazuje panel */ } }
  function ile(ms) { var m = Math.max(0, Math.floor(ms / 60000)); return m < 1 ? 'przed chwilą' : m < 120 ? m + ' min' : Math.floor(m / 60) + ' h ' + ('0' + m % 60).slice(-2) + ' min'; }
  function pokazMiejsce(la, lo) { var x = window.sokolMapa; if (x) x.m.setView([la, lo], Math.max(16, x.m.getZoom())); }
  function sprawdzone(x) { var b = btn('Sprawdzone', function () { wyslij(b, '/straz/' + x.id + '/ok', { rodzaj: x.alarm }, 'Zapisano. Jeśli nic się nie zmieni, ostrzeżenie wróci.'); }, 'go'); return b; }
  function odpocz(x) { var b = btn(x.odpoczywa ? 'Wraca do akcji' : 'Na odpoczynek', function () { wyslij(b, '/straz/' + x.id + '/' + (x.odpoczywa ? 'powrot' : 'odpoczynek'), {}, 'Zapisano.'); }); return b; }
  function oStrazy(c) {
    var wl = el('input'); wl.type = 'checkbox'; var wlL = add(el('label', 'sd-p'), wl, el('span', '', 'Pilnuj ratowników'));
    function licz(min, max) { var i = el('input'); i.type = 'number'; i.min = min; i.max = max; return i; }
    var ci = licz(1, 240), be = licz(1, 240), zm = licz(1, 24), b = btn('Zapisz', function () { wyslij(b, '/straz/ustaw', { wl: wl.checked, cisza: +ci.value, bezruch: +be.value, zmiana: +zm.value }, 'Zapisano.'); }, 'go');
    var det = add(el('details', 'sd-det'), el('summary', '', 'Kiedy ostrzegać'), add(el('div', 'sd-form'), wlL, add(el('div', 'sd-r'), pole('Brak kontaktu (min)', ci), pole('Bez ruchu (min)', be), pole('Zmiana po (godz.)', zm)), add(el('div', 'sd-r k'), el('span'), b))), l = el('div', 'sd-l'), pierwszy = true, znak = '';
    add(c, el('p', 'sd-n', 'Program ostrzega, gdy ktoś zamilknie, długo się nie rusza albo za długo jest w terenie. Nie zastępuje przycisku SOS: brak ostrzeżenia nie znaczy, że wszystko jest w porządku.'), det, el('h3', '', 'Ludzie w terenie'), l);
    return function () {
      if (!ST) { l.textContent = 'Ładuję…'; return; }
      if (pierwszy) { pierwszy = false; wl.checked = ST.wl; ci.value = ST.cisza; be.value = ST.bezruch; zm.value = ST.zmiana; }
      var z = JSON.stringify(ST.ludzie) + Math.floor(ST.teraz / 30000); if (z === znak) return; znak = z; l.textContent = '';
      if (!ST.ludzie.length) l.appendChild(el('p', 'sd-n', trwa() ? 'Nikt jeszcze nie dołączył.' : 'Nie ma otwartej akcji.'));
      ST.ludzie.slice().sort(function (a, b) { return (b.alarm ? 1 : 0) - (a.alarm ? 1 : 0); }).forEach(function (x) {
        var k = add(el('article', 'sd-k' + (x.alarm ? ' pilny' : x.odpoczywa ? ' off' : '')), el('small', '', x.odpoczywa ? 'odpoczywa od ' + hm(x.odpoczywa) : 'w terenie ' + ile(ST.teraz - x.wTerenie) + ' · kontakt ' + (x.kontakt ? hm(x.kontakt) : 'żaden') + (x.stoi && ST.teraz - x.stoi > 120000 ? ' · w miejscu od ' + hm(x.stoi) : '')), el('p', '', x.alarm ? x.opis : x.nazwa));
        k.appendChild(add(el('div', 'sd-r'), x.alarm ? sprawdzone(x) : null, x.lat != null ? btn('Pokaż na mapie', function () { zamknij(); pokazMiejsce(x.lat, x.lon); }) : null, odpocz(x))); l.appendChild(k);
      });
    };
  }
  var stroz = el('div', 'sd-stroz'); stroz.hidden = true; stroz.setAttribute('role', 'alert'); var strozZnak = '', strozDzw = 0;
  function rysujStroza() {
    var a = ST && trwa() ? ST.ludzie.filter(function (x) { return x.alarm; }) : [], w = { cisza: 0, bezruch: 0, zmiana: 1 }; a.sort(function (p, q) { return w[p.alarm] - w[q.alarm] || p.od - q.od; }); stroz.hidden = !a.length;
    if (a.some(function (x) { return x.alarm !== 'zmiana'; }) && Date.now() - strozDzw > 60000) { strozDzw = Date.now(); dzwiek(); }
    var z = JSON.stringify(a.map(function (x) { return [x.id, x.opis]; })); if (z === strozZnak) return; strozZnak = z; stroz.textContent = '';
    a.slice(0, 3).forEach(function (x) { stroz.appendChild(add(el('div'), el('span', '', x.opis), x.lat != null ? btn('Pokaż', function () { pokazMiejsce(x.lat, x.lon); }) : null, sprawdzone(x))); });
    if (a.length > 3) stroz.appendChild(el('div', '', 'I jeszcze ' + (a.length - 3) + '. Wszyscy są w oknie „Ludzie”.'));
  }

  // ---------- kręgi poszukiwań i mapa na dysku ----------
  var WAR = [['orto', 'Ortofotomapa'], ['topo', 'Topograficzna'], ['relief', 'Rzeźba terenu']];
  function srodek() { var x = window.sokolMapa; if (!x) return null; var s = x.m.getCenter(); return { lat: s.lat, lon: s.lng }; }
  function oSzukaniu(c) {
    var k = ST && ST.krag, g = k ? { lat: k.lat, lon: k.lon } : srodek(), gdzie = el('p', 'sd-n');
    function pisz() { gdzie.textContent = g ? 'Miejsce: ' + miejsce(g) : 'Otwórz najpierw mapę.'; } pisz();
    var tu = btn('Weź środek mapy', function () { g = srodek() || g; pisz(); }), t = el('input'); t.type = 'datetime-local'; var d = new Date((k ? k.t : Date.now()) - new Date().getTimezoneOffset() * 60000); t.value = d.toISOString().slice(0, 16);
    var te = lista([['1', 'Bardzo wolno, 1 km/h'], ['2', 'Wolno, 2 km/h'], ['4', 'Zwykły marsz, 4 km/h'], ['6', 'Szybko, 6 km/h'], ['0', 'Bez kręgu marszu']]); te.value = k ? String(k.tempo) : '2';
    var pr = [25, 50, 75, 95].map(function (x, i) { var e = el('input'); e.type = 'number'; e.min = 20; e.placeholder = 'm'; if (k && k.promienie[i]) e.value = k.promienie[i]; return e; });
    var b = btn('Narysuj', async function () { if (!g) return powiedz('Otwórz najpierw mapę.', true); var v = pr.map(function (e) { return +e.value || 0; }).filter(Boolean); if (await wyslij(b, '/kregi', { lat: g.lat, lon: g.lon, t: new Date(t.value).getTime() || 0, tempo: +te.value, promienie: v }, 'Kręgi są na mapie.')) { await pobierzStraz(); rysujMape(); zamknij(); pokazMiejsce(g.lat, g.lon); window.sokolMapa && window.sokolMapa.m.setZoom(13); } }, 'go');
    var u = btn('Usuń kręgi', async function () { if (await wyslij(u, '/kregi', { usun: true }, 'Usunięto.')) { await pobierzStraz(); rysujMape(); zamknij(); } });
    if (!trwa()) { c.appendChild(el('p', 'sd-n', 'Kręgi można rysować w czasie akcji.')); return; }
    add(c, el('p', 'sd-n', 'Przesuń mapę tak, żeby jej środek był tam, gdzie osobę ostatnio widziano.'), add(el('div', 'sd-form'), add(el('div', 'sd-r k'), gdzie, tu), add(el('div', 'sd-r'), pole('Kiedy ostatnio widziana', t), pole('Jak szybko może iść', te)),
      el('p', 'sd-n', 'Czerwony krąg to najdalsze miejsce, do którego można było dojść w linii prostej. Rośnie z czasem. Osoba mogła też gdzieś podjechać.'),
      el('h3', '', 'Promienie z podręcznika (niekonieczne)'), el('p', 'sd-n', 'W jakiej odległości znajduje się 25, 50, 75 i 95 na 100 podobnych osób. Program nie podaje tych liczb sam: weź je z materiałów swojej grupy.'),
      add(el('div', 'sd-r'), pole('25%', pr[0]), pole('50%', pr[1]), pole('75%', pr[2]), pole('95%', pr[3])), add(el('div', 'sd-r k'), k ? u : el('span'), b)));
  }
  function oMapie(c) {
    var w = lista(WAR), km = lista([['2', '2 km, najdokładniej'], ['5', '5 km'], ['10', '10 km, mniej dokładnie']]), st = el('p', 'sd-n'), pas = el('progress'); km.value = '5';
    var b = btn('Pobierz', async function () { var s = srodek(); if (!s) return powiedz('Otwórz najpierw mapę.', true); if (await wyslij(b, '/mapa/pobierz', { w: w.value, lat: s.lat, lon: s.lon, km: +km.value }, 'Pobieram mapę.')) await pobierzStraz(); }, 'go'), x = btn('Przerwij', function () { wyslij(x, '/mapa/stop', {}, 'Przerwano.'); });
    var us = btn('Usuń zapisane mapy', function () { if (us.dataset.p) { delete us.dataset.p; us.textContent = 'Usuń zapisane mapy'; us.classList.remove('red'); return wyslij(us, '/mapa/usun', {}, 'Usunięto.'); } us.dataset.p = 1; us.textContent = 'Na pewno usunąć?'; us.classList.add('red'); });
    add(c, el('p', 'sd-n', 'Zrób to przed wyjazdem, gdy masz internet. Pobrany teren będzie widać w sztabie także bez sieci. Program zapisuje też każdy kawałek mapy, który oglądasz.'), add(el('div', 'sd-r'), pole('Podkład', w), pole('Odległość od środka mapy', km)), st, pas, add(el('div', 'sd-r k'), us, add(el('div', 'sd-r'), x, b)));
    return function () { var m = ST && ST.mapa; if (!m) return; b.disabled = m.trwa; x.hidden = !m.trwa; us.disabled = m.trwa; pas.hidden = !m.razem; pas.max = m.razem || 1; pas.value = m.gotowe; st.className = 'sd-n' + (!m.trwa && m.bledy ? ' zle' : ''); st.textContent = !m.razem ? '' : m.trwa ? 'Pobrano ' + m.gotowe + ' z ' + m.razem + '.' : m.gotowe >= m.razem ? 'Gotowe. Cały teren jest na dysku.' : 'Pobrano ' + m.gotowe + ' z ' + m.razem + '. Brakuje reszty: sprawdź internet i kliknij „Pobierz” jeszcze raz.'; };
  }
  /** Podkłady Geoportalu idą przez serwer sztabu, który zapisuje je na dysku. Bez sieci pokazujemy zapisane albo powiększone z mniejszej skali. */
  async function kafel(w, z, x, y, dysk) { var r = await fetch('/api/admin/kafel?w=' + w + '&z=' + z + '&x=' + x + '&y=' + y + (dysk ? '&tylko=true' : ''), { headers: { 'X-Sokol-Admin': K } }); return r.ok ? r.blob() : null; }
  function wlaczKafle() {
    var S = window.sokolMapa; if (!S || S.L.sokolKafle) return; S.L.sokolKafle = 1; var W = S.L.TileLayer.WMS.prototype, stare = W.createTile;
    W.createTile = function (c, done) {
      var u = this._url || '', w = /ORTO\/WMS/.test(u) ? 'orto' : /guest\/TOPO/.test(u) ? 'topo' : /ShadedRelief/.test(u) ? 'relief' : ''; if (!w || !/geoportal/.test(u)) return stare.call(this, c, done);
      var i = document.createElement('img'), z = this._getZoomForUrl() - 1, x = c.x, y = c.y; i.alt = ''; i.setAttribute('role', 'presentation');
      function daj(b) { var a = URL.createObjectURL(b); i.onload = function () { URL.revokeObjectURL(a); done(null, i); }; i.onerror = function () { URL.revokeObjectURL(a); done(new Error('obraz'), i); }; i.src = a; }
      (async function () {
        try {
          var b = await kafel(w, z, x, y); if (b) return daj(b);
          for (var n = 1; n <= 4 && z - n >= 3; n++) { b = await kafel(w, z - n, x >> n, y >> n, true); if (!b) continue; var m = await createImageBitmap(b), s = 512 >> n, k = document.createElement('canvas'), r = (1 << n) - 1; k.width = k.height = 512; k.getContext('2d').drawImage(m, (x & r) * s, (y & r) * s, s, s, 0, 0, 512, 512); return k.toBlob(daj, 'image/jpeg', .85); }
        } catch (e) { /* serwer nie odpowiada */ }
        done(new Error('brak mapy'), i);
      })(); return i;
    };
    S.m.eachLayer(function (l) { if (l instanceof S.L.TileLayer.WMS) l.redraw(); });
  }
  var wars = null, warsM = null, warsZnak = '';
  function rysujMape() {
    var S = window.sokolMapa; if (!S) return; wlaczKafle(); var L = S.L, k = ST && trwa() ? ST.krag : null, teraz = Date.now(), ra = trwa() && RAD ? RAD.ludzie.filter(function (x) { return x.lat != null && x.lon != null; }) : [], al = ST && trwa() ? ST.ludzie.filter(function (x) { return x.alarm && x.alarm !== 'zmiana' && x.lat != null; }) : [];
    var z = JSON.stringify([k, k && Math.floor(teraz / 60000), ra, al.map(function (x) { return [x.id, x.lat, x.lon, x.alarm]; })]); if (warsM === S.m && z === warsZnak) return; warsZnak = z; if (wars && warsM) wars.remove(); warsM = S.m; wars = L.layerGroup().addTo(S.m);
    function opis(t, cls) { var e = el('span', '', t); return L.divIcon({ className: 'sd-m ' + cls, iconSize: [0, 0], html: e }); }
    if (k) {
      var o = [k.lat, k.lon], godz = (teraz - k.t) / 3600000, zas = k.tempo * godz * 1000;
      k.promienie.forEach(function (p, i) { L.circle(o, { radius: p, color: '#FFC04A', weight: 2, fillColor: '#FFC04A', fillOpacity: .05, interactive: false }).addTo(wars); L.marker([k.lat + p / 111320, k.lon], { icon: opis(k.promienie.length === 4 ? [25, 50, 75, 95][i] + '%' : p + ' m', 'z'), interactive: false }).addTo(wars); });
      if (zas > 0) { L.circle(o, { radius: zas, color: '#d9483f', weight: 2, dashArray: '8 6', fill: false, interactive: false }).addTo(wars); L.marker([k.lat - zas / 111320, k.lon], { icon: opis('Zasięg marszu ' + (zas / 1000).toFixed(1).replace('.', ',') + ' km', 'c'), interactive: false }).addTo(wars); }
      L.circleMarker(o, { radius: 6, color: '#14190f', weight: 2, fillColor: '#FFC04A', fillOpacity: 1, interactive: false }).addTo(wars);
    }
    ra.forEach(function (x) { var st = x.pozt && teraz - x.pozt > 1800000; L.circleMarker([x.lat, x.lon], { radius: 7, color: '#14190f', weight: 2, fillColor: st ? '#9aa08c' : '#6fd3ff', fillOpacity: 1, interactive: false }).addTo(wars); L.marker([x.lat, x.lon], { icon: opis('Radio: ' + x.nazwa + (x.pozt ? ', ' + hm(x.pozt) : ''), 'r'), interactive: false }).addTo(wars); });
    al.forEach(function (x) { L.circleMarker([x.lat, x.lon], { radius: 17, color: '#d9483f', weight: 4, fill: false, interactive: false }).addTo(wars); });
  }
  window.sokolNaMape = function () { wlaczKafle(); warsZnak = ''; };

  // ---------- pasek przycisków ----------
  var TYT = { Raport: 'Raport z akcji', 'Służby': 'Współpraca ze służbami', Radio: 'Radio bez internetu (MeshCore)', Ludzie: 'Strażnik ratowników', Szukaj: 'Gdzie szukać', 'Zapisz mapę': 'Mapa bez internetu' };
  var OKNA = [['Rozkazy', oRozkazach], ['Ludzie', oStrazy], ['Szukaj', oSzukaniu], ['Zapisz mapę', oMapie], ['Służby', oSluzbach], ['Pogoda', oPogodzie], ['Radio', oRadiu], ['Raport', oRaporcie, 'duze']], pasek = el('nav', 'sd-pasek'), licznik = el('b', 'sd-licz'); pasek.setAttribute('aria-label', 'Narzędzia akcji');
  OKNA.forEach(function (o, i) { var b = btn(o[0], function () { otworz(TYT[o[0]] || o[0], o[1], o[2]); if (strona) strona(); }); if (!i) b.appendChild(licznik); pasek.appendChild(b); });
  // tylko w programie na Windows: przeglądarka nie ma czego aktualizować
  if (window.chrome && chrome.webview) pasek.appendChild(btn('Aktualizacje', function () { chrome.webview.postMessage('aktualizacja'); }));
  function ustaw() {
    var m = document.querySelector('.map'), r = m && m.getBoundingClientRect(); pasek.hidden = !r || r.width < 300 || r.height < 160; if (pasek.hidden) return;
    var sz = m.querySelector('.sz'), zg = [].filter.call(document.querySelectorAll('.pto,.map .mt,.map .mz'), function (e) { return e.offsetWidth; }), lewa = r.left + 10, prawa = r.right - 10, top = r.top + 10, s = sz && sz.offsetWidth ? sz.getBoundingClientRect() : null;
    zg.forEach(function (e) { var q = e.getBoundingClientRect(); if (q.top < (s ? s.bottom : r.top + 60) + 50 && q.left > r.left + r.width / 2) prawa = Math.min(prawa, q.left - 10); });
    if (s) { top = s.top; if (prawa - s.right - 10 >= pasek.offsetWidth) lewa = s.right + 10; else { top = s.bottom + 8; lewa = s.left; } }
    pasek.style.left = Math.max(lewa, lewa + (prawa - lewa - pasek.offsetWidth) / 2) + 'px'; pasek.style.top = top + 'px'; pasek.style.maxWidth = Math.max(200, prawa - lewa) + 'px';
    var pp = pasek.getBoundingClientRect(); spozn.style.left = r.left + r.width / 2 + 'px'; spozn.style.bottom = 'auto'; stroz.style.left = spozn.style.left; stroz.style.top = Math.max(pp.bottom + 10, r.top + 60) + 'px'; stroz.style.maxWidth = Math.min(620, r.width - 130) + 'px'; spozn.style.top = Math.max(pp.bottom + 10, r.top + 60) + (stroz.hidden ? 0 : stroz.offsetHeight + 8) + 'px'; spozn.style.maxWidth = Math.min(620, r.width - 130) + 'px';
  }

  // ---------- SOS po zamknięciu akcji i telefony, które nie oddały danych ----------
  var baner = el('div', 'sd-sos'); baner.hidden = true; baner.setAttribute('role', 'alert'); var banT = el('span'), banB = btn('Potwierdź SOS', async function () { var a = baner.sos; if (a) await wyslij(banB, (a.od !== undefined ? '/radio' : '') + '/sos/' + a.id + '/ack', {}, 'SOS potwierdzony.'); }); add(baner, banT, banB);
  var spozn = el('div', 'sd-spozn'); spozn.hidden = true;
  function dzwiek() { try { var A = new AudioContext(), t = A.currentTime; [0, .35, .7].forEach(function (d) { var o = A.createOscillator(), g = A.createGain(); o.frequency.value = 880; g.gain.value = .25; o.connect(g); g.connect(A.destination); o.start(t + d); o.stop(t + d + .22); }); setTimeout(function () { A.close(); }, 2000); } catch (e) { /* bez dźwięku */ } }
  function alarmy(serwer) {
    var ra = RAD && RAD.wiadomosci.filter(function (x) { return x.sos && !x.potw; })[0], a = ra ? ra : D.op && !trwa() ? D.sos.filter(function (x) { return !x.ackT; })[0] : null; baner.hidden = !a; baner.sos = a;
    if (ra) { banT.textContent = 'SOS PRZEZ RADIO: ' + ra.od + ', ' + hm(ra.t) + ': ' + ra.tekst + (miejsce(ra) ? '. Miejsce: ' + miejsce(ra) + wiek(ra) : '. Bez pozycji') + '.'; if (Date.now() - ostrzezono > 10000) { ostrzezono = Date.now(); dzwiek(); } }
    else if (a) { banT.textContent = 'SOS po zakończeniu akcji: ' + kto(a.pid) + ', ' + hm(a.t) + (a.lat ? ', ' + a.lat.toFixed(5) + ' ' + a.lon.toFixed(5) : ', bez pozycji') + '. Człowiek może nadal potrzebować pomocy.'; if (Date.now() - ostrzezono > 10000) { ostrzezono = Date.now(); dzwiek(); } }
    var l = (serwer && serwer.late) || [], malo = serwer && serwer.diskFree >= 0 && serwer.diskFree < 1e9; spozn.hidden = !l.length && !malo;
    spozn.textContent = malo ? 'Kończy się miejsce na dysku komputera sztabu. Zwolnij co najmniej 1 GB, bo zdjęcia i ślady mogą się nie zapisać.' : 'Te telefony nie oddały jeszcze danych: ' + l.join(', ') + '. Nie wyłączaj serwera.';
  }
  async function odswiez() {
    await Promise.all([pobierzRadio(), pobierzStraz()]);
    try {
      var s = await (await api('/state?since=' + kursor)).json(); if (s.op && s.op.id !== opId) { opId = s.op.id; kursor = 0; } kursor = s.cursor || 0;
      D.op = s.op; D.plan = s.op && s.op.plan; D.orders = s.orders || []; D.answers = s.answers || []; D.parts = s.participants || []; D.sos = s.sos || []; D.formations = s.formations || []; D.audit = s.teren || [];
      var cz = trwa() ? D.orders.filter(function (o) { return !o.cancelled && adresaci(o).some(function (p) { return !D.answers.some(function (a) { return a.order === o.id && a.pid === p.id; }); }); }).length : 0; licznik.textContent = cz || ''; licznik.hidden = !cz; licznik.title = 'Rozkazy, na które ktoś jeszcze nie odpowiedział';
      alarmy(s.server); rysujStroza(); rysujMape(); if (strona) strona();
    } catch (e) { /* o braku serwera mówi panel */ }
  }
  var css = el('style'); css.textContent = '.sd-pasek{position:fixed;z-index:900;display:flex;gap:6px;flex-wrap:wrap}.sd-pasek[hidden],.sd-sos[hidden],.sd-spozn[hidden],.sd-stroz[hidden],#sd-toast[hidden],.sd-licz[hidden]{display:none}'
    + '.sd-b{display:inline-flex;align-items:center;justify-content:center;gap:7px;min-height:38px;padding:5px 13px;border:1px solid #11160f;border-radius:4px;cursor:pointer;background:linear-gradient(#48563d,#313d2a);color:#f3f4ea;box-shadow:inset 0 1px #ffffff38,inset 0 -2px #00000052,0 1px 2px #0006;font:700 15px/1.1 Barlow Semi Condensed,Arial Narrow,Arial,sans-serif}.sd-b:hover{filter:brightness(1.15)}.sd-b:focus-visible,.sd-okno :focus-visible{outline:2px solid #FFC04A;outline-offset:1px}.sd-b:disabled{opacity:.5;cursor:default}.sd-b.go{background:linear-gradient(#FFC24A,#DB8C18);color:#14190f}.sd-b.red{background:linear-gradient(#d9483f,#a82a23)}.sd-b.x{min-width:38px;font-size:22px;padding:0}'
    + '.sd-licz{background:#FFC04A;color:#14190f;border-radius:9px;padding:1px 6px;font-size:13px}.sd-tlo{position:fixed;inset:0;z-index:9000;background:#0a0d08b8;display:flex;align-items:center;justify-content:center;padding:18px}'
    + '.sd-okno{width:min(620px,100%);max-height:100%;display:flex;flex-direction:column;background:var(--pn,#1E261D);color:var(--ink,#EEF0E4);border:1px solid var(--k,#626D48);border-radius:6px;box-shadow:0 18px 50px #000a;font:500 15px/1.4 Barlow Semi Condensed,Arial Narrow,Arial,sans-serif}.sd-okno.duze{width:min(1120px,100%);height:100%}.sd-okno header{display:flex;align-items:center;justify-content:space-between;gap:10px;padding:8px 8px 8px 16px;border-bottom:1px solid var(--ln,#46523A)}.sd-okno h2{margin:0;font-size:19px}.sd-okno h3{margin:18px 0 8px;font-size:16px;color:var(--s,#D5B77A)}'
    + '.sd-c{padding:14px 16px 16px;overflow:auto;flex:1;display:flex;flex-direction:column}.sd-form{display:flex;flex-direction:column;gap:10px}.sd-form>.sd-f{flex:0 0 auto}.sd-r{display:flex;gap:10px;flex-wrap:wrap}.sd-r.k{align-items:flex-end;justify-content:space-between}.sd-f{display:flex;flex-direction:column;gap:3px;flex:1 1 150px;min-width:0}.sd-f span{font-size:14px;color:var(--mut,#B0B79F)}.sd-f input,.sd-f select,.sd-f textarea{width:100%;box-sizing:border-box;min-height:40px;padding:7px 10px;background:var(--in,#121711);color:inherit;border:1px solid var(--ln,#46523A);border-radius:4px;font:inherit}.sd-f textarea{resize:vertical}.sd-p{display:flex;align-items:center;gap:8px;min-height:38px;cursor:pointer}.sd-p input{width:20px;height:20px;accent-color:#FFB834}'
    + '.sd-n{color:var(--mut,#B0B79F);margin:4px 0}.sd-l{display:flex;flex-direction:column;gap:8px}.sd-k{background:var(--in,#121711);border:1px solid var(--ln,#46523A);border-left:5px solid var(--k,#626D48);border-radius:4px;padding:9px 12px}.sd-k.pilny{border-left-color:#FFB834}.sd-k.off{opacity:.65}.sd-k small{color:var(--mut,#B0B79F);font-size:13px}.sd-k p{margin:2px 0 6px;font-size:16px;overflow-wrap:anywhere;white-space:pre-wrap}.sd-o{display:flex;flex-wrap:wrap;gap:5px;margin-bottom:6px}.sd-o:empty{display:none}.sd-o span{border:1px solid var(--ln,#46523A);border-radius:3px;padding:1px 7px;font-size:14px;color:var(--mut,#B0B79F)}.sd-o .przyjety{color:#FFC04A;border-color:#8d6a24}.sd-o .wykonany{color:#8fdc86;border-color:#417a3b}.sd-o .odmowa{color:#ff9b92;border-color:#93453f}'
    + '.sd-c [hidden]{display:none}.sd-n.zle{color:#ffb3ab}.sd-det{border:1px solid var(--ln,#46523A);border-radius:4px;padding:8px 12px;margin:6px 0 12px}.sd-det summary{cursor:pointer;min-height:28px}.sd-det .sd-form{margin-top:10px}.sd-qr img{display:block;width:min(280px,100%);border-radius:4px}'
    + '.sd-podglad{flex:1;min-height:320px;margin-top:8px;display:flex;flex-direction:column}.sd-podglad iframe{flex:1;border:0;background:#fff;border-radius:4px;width:100%}#sd-toast{position:fixed;z-index:9100;left:50%;bottom:26px;transform:translateX(-50%);max-width:min(560px,92vw);background:#EEF0E4;color:#14190f;border-radius:5px;padding:11px 18px;font:700 16px/1.35 Barlow Semi Condensed,Arial Narrow,Arial,sans-serif;box-shadow:0 6px 24px #000a}#sd-toast.zle{background:#ffd9d5;color:#5e130d}'
    + '.sd-sos{position:fixed;z-index:8900;left:0;right:0;top:0;display:flex;gap:16px;align-items:center;justify-content:center;flex-wrap:wrap;padding:12px 18px;background:#b3261e;color:#fff;font:700 18px/1.3 Barlow Semi Condensed,Arial Narrow,Arial,sans-serif}.sd-spozn{position:fixed;z-index:890;left:50%;transform:translateX(-50%);bottom:10px;background:#FFC04A;color:#14190f;border-radius:4px;padding:8px 16px;max-width:min(620px,90vw);font:700 15px/1.3 Barlow Semi Condensed,Arial Narrow,Arial,sans-serif}.sd-stroz{position:fixed;z-index:891;transform:translateX(-50%);display:flex;flex-direction:column;gap:6px;background:#FFC04A;color:#14190f;border-radius:4px;padding:8px 12px;box-shadow:0 4px 16px #0008;font:700 16px/1.3 Barlow Semi Condensed,Arial Narrow,Arial,sans-serif}.sd-stroz div{display:flex;gap:8px;align-items:center}.sd-stroz span{flex:1}.sd-stroz .sd-b{min-height:32px}.sd-stroz .sd-b.go{background:#14190f;color:#fff}.sd-okno progress{width:100%;height:14px;accent-color:#FFB834}.sd-m span{position:absolute;white-space:nowrap;transform:translate(-50%,-50%);padding:1px 6px;border-radius:3px;background:#14190fd9;color:#fff;font:700 13px/1.3 Barlow Semi Condensed,Arial,sans-serif}.sd-m.r span{transform:translate(12px,-50%);color:#6fd3ff}.sd-m.z span{color:#FFC04A}.sd-m.c span{color:#ffb3ab}@media print{.sd-stroz,.sd-pasek,.sd-tlo,.sd-sos,.sd-spozn{display:none!important}}';
  function start() { document.head.appendChild(css); document.body.append(pasek, baner, stroz, spozn); odswiez(); ustaw(); setInterval(odswiez, 3000); setInterval(ustaw, 700); addEventListener('resize', ustaw); }
  if (document.body) start(); else addEventListener('DOMContentLoaded', start);
})();
