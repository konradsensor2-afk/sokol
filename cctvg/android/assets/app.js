'use strict';
// SOKÓŁ CCTVG – ekrany aplikacji. Cała logika danych jest w Javie (Engine); tu tylko wygląd i przyciski.
var TYPES = { slad: 'Ślad', rzecz: 'Znaleziona rzecz', osoba: 'Osoba znaleziona', medyczna: 'Potrzebna pomoc medyczna', zagrozenie: 'Zagrożenie', material: 'Zdjęcie lub film', inne: 'Inne' };
var URGENT = ['osoba', 'medyczna'];
// lista stopni dostępna, zanim telefon połączy się z centrum
var RANKS = ['bez stopnia', 'szeregowy', 'starszy szeregowy', 'kapral', 'starszy kapral', 'plutonowy', 'sierżant', 'starszy sierżant', 'młodszy chorąży', 'chorąży', 'starszy chorąży', 'starszy chorąży sztabowy', 'podporucznik', 'porucznik', 'kapitan', 'major', 'podpułkownik', 'pułkownik', 'generał brygady', 'generał dywizji', 'generał broni', 'generał'];
var FUNCS = ['ochotnik', 'poszukiwacz', 'dowódca sekcji', 'zastępca dowódcy', 'koordynator GPS', 'operator drona', 'przewodnik K9', 'ratownik medyczny', 'łącznościowiec', 'obserwator służb'];
var $ = function (id) { return document.getElementById(id); };
var st = null, last = {}, formation = '', rtype = '', view = '', chan = 'dm', seen = {}, toastN = -1, hadServer = null, mySector = '';
var map, marker, circle, line, follow = true, layer, planLayer;

function call(o) { Sokol.call(JSON.stringify(o)); }
function el(tag, cls, text) { var e = document.createElement(tag); if (cls) e.className = cls; if (text !== undefined) e.textContent = text; return e; }
function hm(t) { return new Date(t).toLocaleTimeString('pl-PL', { hour: '2-digit', minute: '2-digit' }); }
// ---------- dźwięki ----------
var ac = null, mute = false; try { mute = localStorage.getItem('cisza') === '1'; } catch (e) { /* bez pamięci */ }
var TONES = { wiadomosc: [[660, 0, .12], [880, .14, .18]], pilne: [[988, 0, .16], [740, .2, .16], [988, .4, .16], [740, .6, .16], [988, .8, .3]], ok: [[523, 0, .12], [659, .13, .12], [784, .26, .25]] };
function beep(k) {
  window.beeped = k; if (mute) return;
  try {
    ac = ac || new (window.AudioContext || window.webkitAudioContext)(); if (ac.state !== 'running') ac.resume();
    TONES[k].forEach(function (t) { var o = ac.createOscillator(), g = ac.createGain(), a = ac.currentTime + .03 + t[1]; o.type = k === 'pilne' ? 'square' : 'sine'; o.frequency.value = t[0]; g.gain.setValueAtTime(0, a); g.gain.linearRampToValueAtTime(k === 'pilne' ? .35 : .5, a + .01); g.gain.exponentialRampToValueAtTime(.001, a + t[2]); o.connect(g); g.connect(ac.destination); o.start(a); o.stop(a + t[2] + .02); });
  } catch (e) { /* brak dźwięku nie może zatrzymać ekranu */ }
}
// przeglądarka pozwala na dźwięk dopiero po pierwszym dotknięciu
document.addEventListener('pointerdown', function () { try { ac = ac || new (window.AudioContext || window.webkitAudioContext)(); if (ac.state !== 'running') ac.resume(); } catch (e) { /* */ } });
var tt;
function toast(t) { if (!t) return; $('toast').textContent = t; $('toast').hidden = false; clearTimeout(tt); tt = setTimeout(function () { $('toast').hidden = true; }, 4500); }
function changed(k, v) { var s = JSON.stringify(v); if (last[k] === s) return false; last[k] = s; return true; }
function rankList(ranks, f) { if (!ranks) return RANKS; return ranks[f === 'policja' ? 'policyjne' : f === 'psp' ? 'pozarnicze' : 'wojskowe'] || ranks.wojskowe || ['bez stopnia']; }
function fill(sel, items, def) {
  var v = sel.value || def; sel.textContent = '';
  items.forEach(function (x) { var o = el('option', '', x); o.value = x; sel.appendChild(o); });
  if (items.indexOf(v) >= 0) sel.value = v;
}
function ll(p) { return [p.lat, p.lon]; }
function dist(a, b) {
  var r = Math.PI / 180, x = (b.lon - a.lon) * r * Math.cos((a.lat + b.lat) * r / 2), y = (b.lat - a.lat) * r, d = Math.sqrt(x * x + y * y) * 6371000;
  return d < 1000 ? Math.round(d) + ' m' : (d / 1000).toFixed(1).replace('.', ',') + ' km';
}
function confirmBox(title, text, ok, fn) { $('cft').textContent = title; $('cfp').textContent = text; $('cfok').textContent = ok; $('cfok').onclick = function () { closeModals(); fn(); }; $('mconf').hidden = false; }

// ---------- mapa ----------
function geo(path, fmt) { return L.tileLayer.wms('https://mapy.geoportal.gov.pl/wss/service/' + path, { layers: 'Raster', format: fmt, version: '1.1.1', maxZoom: 20, tileSize: 512, keepBuffer: 2, updateWhenZooming: false, attribution: '© GUGiK' }); }
var BASES = {
  orto: function () { return geo('PZGIK/ORTO/WMS/StandardResolution', 'image/jpeg'); },
  topo: function () { return geo('img/guest/TOPO/MapServer/WMSServer', 'image/png'); },
  osm: function () { return L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', { maxZoom: 19, attribution: '© autorzy OpenStreetMap' }); }
};
function initMap() {
  if (map) return;
  map = L.map('map', { preferCanvas: true, zoomControl: false }).setView([50.58, 22.05], 14);
  setBase('orto'); planLayer = L.layerGroup().addTo(map);
  map.on('dragstart', function () { follow = false; });
  setTimeout(function () { map.invalidateSize(); }, 100);
}
function setBase(id) { if (layer) map.removeLayer(layer); layer = BASES[id](); layer.addTo(map); }
function label(text) { return el('span', '', text); } // element zamiast napisu: nazwy nigdy nie są traktowane jak HTML
function drawMap(s) {
  var f = s.fix, color = (s.formation && s.formation.color) || '#b48cff';
  if (changed('track', [s.track.length, s.track[s.track.length - 1], color])) {
    if (line) map.removeLayer(line);
    line = s.track.length > 1 ? L.polyline(s.track, { color: color, weight: 4 }).addTo(map) : null;
  }
  if (!f || !changed('fix', f)) return;
  var p = [f.lat, f.lon];
  if (!marker) {
    circle = L.circle(p, { radius: f.acc, color: '#2f7bff', weight: 1, fillOpacity: .15, interactive: false }).addTo(map);
    marker = L.marker(p, { icon: L.divIcon({ className: 'pos', html: '<i></i>', iconSize: [22, 22] }), interactive: false }).addTo(map);
    map.setView(p, 17);
  } else { marker.setLatLng(p); circle.setLatLng(p).setRadius(f.acc); if (follow) map.panTo(p, { animate: true, duration: .8 }); }
}
// punkty, sektory, strefy i miejsce zaginięcia wyznaczone przez dowódcę
function popup(title, lines, pos) {
  return function () {
    var d = el('div', 'pp'); d.appendChild(el('b', '', title));
    lines.forEach(function (x) { if (x) d.appendChild(el('p', '', x)); });
    if (st && st.fix && pos) d.appendChild(el('small', '', 'Odległość od Ciebie: ' + dist(st.fix, pos)));
    return d;
  };
}
function drawPlan(s) {
  if (!changed('plan', [s.plan, s.call])) return;
  planLayer.clearLayers(); mySector = '';
  var p = s.plan || {}, first = null;
  (p.zones || []).forEach(function (z) {
    if (!z.ring || z.ring.length < 3) return;
    L.polygon(z.ring.map(ll), { color: '#E3A63C', weight: 2, dashArray: '6 5', fillOpacity: .1 }).bindTooltip(label(z.name || 'Strefa'), { sticky: true, className: 'tt' }).addTo(planLayer);
  });
  (p.sectors || []).forEach(function (x) {
    if (!x.ring || x.ring.length < 3) return;
    var me = (x.assignees || []).indexOf(s.call) >= 0;
    if (me) { mySector = x.name; first = first || x.ring[0]; }
    L.polygon(x.ring.map(ll), { color: me ? '#ffd54a' : '#c8d39a', weight: me ? 3 : 1.5, fillOpacity: me ? .14 : .03 })
      .bindTooltip(label((me ? 'Twój sektor: ' : '') + x.name), { permanent: me, direction: 'center', className: 'tt' }).addTo(planLayer);
  });
  (p.points || []).forEach(function (q) {
    if (!q.pos) return;
    if (q.protect && q.radius) L.circle(ll(q.pos), { radius: q.radius, color: '#D5B77A', weight: 1, fillOpacity: .05, interactive: false }).addTo(planLayer);
    L.marker(ll(q.pos), { icon: L.divIcon({ className: 'pt', html: '<i></i>', iconSize: [18, 18] }) })
      .bindTooltip(label(q.name), { permanent: true, direction: 'right', offset: [10, 0], className: 'tt' })
      .bindPopup(popup(q.name, [q.notes], q.pos)).addTo(planLayer);
  });
  var ps = p.person;
  if (ps && ps.pos) {
    L.marker(ll(ps.pos), { icon: L.divIcon({ className: 'ps', html: '<i>!</i>', iconSize: [24, 24] }) })
      .bindTooltip(label('Ostatnio widziana'), { permanent: true, direction: 'top', offset: [0, -12], className: 'tt red' })
      .bindPopup(popup('Osoba zaginiona' + (ps.name ? ': ' + ps.name : ''), [ps.age ? 'Wiek: ' + ps.age : '', ps.look ? 'Wygląd: ' + ps.look : '', ps.lastSeen ? 'Ostatnio widziana: ' + ps.lastSeen : '', ps.notes], ps.pos)).addTo(planLayer);
  }
  if (!s.fix && first && changed('planView', first)) map.setView(ll(first), 15);
}

// ---------- rozkazy ----------
var ordLayer, ordLine, ordKnown = null, ordShown = {}, ordIn = {}, refuse = '', STATE = { przyjety: 'Przyjęty', wykonany: 'Wykonany', odmowa: 'Zgłoszono: nie mogę' };
function openOrd(o) { return !o.cancelled && o.state !== 'wykonany' && o.state !== 'odmowa'; }
/** Droga do obszaru: metry do granicy (0 w środku) i kierunek do jego środka. */
function wayTo(ring, p) {
  var r = Math.PI / 180 * 6371000, k = Math.cos(p.lat * Math.PI / 180), q = ring.map(function (a) { return [(a.lon - p.lon) * r * k, (a.lat - p.lat) * r]; }), d = Infinity, inn = false, cx = 0, cy = 0;
  q.forEach(function (a, i) {
    var b = q[(i + 1) % q.length], vx = b[0] - a[0], vy = b[1] - a[1], l = vx * vx + vy * vy, t = l ? Math.max(0, Math.min(1, -(a[0] * vx + a[1] * vy) / l)) : 0;
    d = Math.min(d, Math.hypot(a[0] + t * vx, a[1] + t * vy)); cx += a[0] / q.length; cy += a[1] / q.length;
    if ((a[1] > 0) !== (b[1] > 0) && 0 < vx * -a[1] / vy + a[0]) inn = !inn;
  });
  return { d: inn ? 0 : d, dir: ['północ', 'północny wschód', 'wschód', 'południowy wschód', 'południe', 'południowy zachód', 'zachód', 'północny zachód'][(Math.round(Math.atan2(cx, cy) / (Math.PI / 4)) + 8) % 8] };
}
function wayText(o) {
  if (!o.ring) return '';
  var f = st.fix; if (!f || Date.now() - f.t > 300000) return 'Obszar jest zaznaczony na mapie. Włącz udostępnianie pozycji, a pokażę kierunek.';
  var w = wayTo(o.ring, f); return w.d === 0 ? 'Jesteś w wyznaczonym obszarze.' : 'Kieruj się: ' + w.dir + ', ' + (w.d < 1000 ? Math.max(10, Math.round(w.d / 10) * 10) + ' m' : (w.d / 1000).toFixed(1).replace('.', ',') + ' km') + ' do obszaru';
}
function answer(o, state, note) { refuse = ''; call({ a: 'answer', order: o.id, state: state, note: note || '' }); toast(state === 'przyjety' ? 'Rozkaz przyjęty.' : state === 'wykonany' ? 'Zgłoszono wykonanie.' : 'Dowódca dostanie odpowiedź.'); setTimeout(tick, 150); }
function showArea(o) {
  closeModals(); $('chat').hidden = true; follow = false; var b = L.latLngBounds(o.ring.map(ll)); if (st.fix) b.extend(ll(st.fix)); map.fitBounds(b, { padding: [40, 60], maxZoom: 17 });
}
function drawOrders(list) {
  if (!ordLayer) ordLayer = L.layerGroup().addTo(map);
  if (changed('ordmap', list.map(function (o) { return [o.id, o.state]; }))) {
    ordLayer.clearLayers(); ordLine = null;
    list.forEach(function (o) {
      if (!o.ring) return;
      L.polygon(o.ring.map(ll), { color: '#12170A', weight: 7, fill: false, interactive: false }).addTo(ordLayer);
      L.polygon(o.ring.map(ll), { color: '#FFB834', weight: 4, dashArray: '14 9', fillOpacity: .2 }).bindTooltip(label('Kieruj się tutaj'), { permanent: true, direction: 'center', className: 'tt ord-t' }).on('click', function () { $('mord').hidden = false; tick(); }).addTo(ordLayer);
    });
  }
  // linia od mojej pozycji do najnowszego obszaru, dopóki jestem poza nim
  var a = list.filter(function (o) { return o.ring; })[0], f = st.fix;
  if (!changed('ordway', [a && a.id, f && f.lat, f && f.lon])) return;
  if (ordLine) { ordLayer.removeLayer(ordLine); ordLine = null; }
  if (!a || !f || wayTo(a.ring, f).d === 0) return;
  var m = a.ring.reduce(function (s, p) { return [s[0] + p.lat / a.ring.length, s[1] + p.lon / a.ring.length]; }, [0, 0]);
  ordLine = L.polyline([ll(f), m], { color: '#FFB834', weight: 3, dashArray: '4 9', interactive: false }).addTo(ordLayer);
}
function orderCard(o, extra) {
  var act = openOrd(o), d = el('div', 'ord' + (act && !o.state ? ' new' : '') + (act ? '' : ' fin'));
  d.appendChild(el('small', o.prio ? 'urg' : '', hm(o.t) + (o.prio ? ' · PILNY' : '') + (o.forMe ? ' · tylko do Ciebie' : '') + (o.cancelled ? ' · ODWOŁANY' : o.state ? ' · ' + STATE[o.state] : ''))); d.appendChild(el('p', '', o.text));
  if (!act || extra) return d;
  var w = el('div', 'way'); w.dataset.o = o.id; d.appendChild(w);
  function btn(cls, t, fn) { var b = el('button', cls, t); b.type = 'button'; b.onclick = fn; return b; }
  if (o.ring) d.appendChild(btn('', 'Pokaż obszar na mapie', function () { showArea(o); }));
  if (refuse === o.id) {
    var i = el('input'); i.maxLength = 200; i.placeholder = 'Dlaczego? (możesz zostawić puste)'; i.setAttribute('aria-label', 'Powód'); i.style.marginTop = '8px'; d.appendChild(i);
    var r2 = el('div', 'row'); r2.appendChild(btn('', 'Wróć', function () { refuse = ''; tick(); })); r2.appendChild(btn('gold', 'Wyślij: nie mogę', function () { answer(o, 'odmowa', i.value); })); d.appendChild(r2);
  } else {
    var r = el('div', 'row'); r.appendChild(btn('', 'Nie mogę', function () { refuse = o.id; tick(); }));
    r.appendChild(btn('go', o.state ? 'Wykonane' : 'Przyjąłem', function () { answer(o, o.state ? 'wykonany' : 'przyjety'); })); d.appendChild(r);
  }
  return d;
}
function orders(s) {
  var all = s.orders || [], list = s.observer ? [] : all.filter(openOrd), fresh = list.filter(function (o) { return !o.state; });
  drawOrders(list);
  // dźwięk raz na rozkaz; odwołanie też słychać, jeśli rozkaz był czynny
  var now = {}; all.forEach(function (o) { now[o.id] = openOrd(o); });
  if (fresh.some(function (o) { return !ordKnown || !(o.id in ordKnown); })) { beep('pilne'); if (navigator.vibrate) navigator.vibrate([400, 150, 400, 150, 400]); }
  if (ordKnown) all.forEach(function (o) { if (o.cancelled && ordKnown[o.id]) { beep('wiadomosc'); toast('Dowódca odwołał rozkaz: ' + o.text); } });
  ordKnown = now;
  // nowy rozkaz sam wyskakuje, ale nie przerywa SOS, nagrywania, skanera ani pisanego zgłoszenia
  var free = $('mfilm').hidden && $('mscan').hidden && $('mcodes').hidden && !$('sos').classList.contains('hold') && !document.querySelector('.modal:not([hidden])');
  if (free && fresh.some(function (o) { return !ordShown[o.id]; })) $('mord').hidden = false;
  if (!$('mord').hidden) {
    fresh.forEach(function (o) { ordShown[o.id] = 1; });
    if (changed('ordlist', [all.map(function (o) { return [o.id, o.state, o.cancelled]; }), refuse])) {
      var box = $('ordlist'), old = all.filter(function (o) { return !openOrd(o); }).slice(0, 5); box.textContent = '';
      list.forEach(function (o) { box.appendChild(orderCard(o)); });
      if (!list.length) box.appendChild(el('p', 'mut', 'Nie masz teraz rozkazu do wykonania.'));
      if (old.length) box.appendChild(el('h3', '', 'Wcześniejsze')); old.forEach(function (o) { box.appendChild(orderCard(o, true)); });
    }
    $('ordlist').querySelectorAll('.way').forEach(function (w) { var o = list.filter(function (x) { return x.id === w.dataset.o; })[0], t = o ? wayText(o) : ''; if (w.textContent !== t) w.textContent = t; w.classList.toggle('in', t.indexOf('Jesteś') === 0); });
  }
  list.forEach(function (o) {
    if (o.state !== 'przyjety' || !o.ring || ordIn[o.id] || !s.fix || Date.now() - s.fix.t > 60000 || wayTo(o.ring, s.fix).d > 0) return;
    ordIn[o.id] = 1; beep('ok'); if (navigator.vibrate) navigator.vibrate(300); toast('Jesteś w wyznaczonym obszarze.');
  });
  var top = fresh[0] || list[0], bar = $('ordbar'); bar.hidden = !top; if (!top) return;
  bar.className = top.state ? '' : 'new'; bar.firstChild.textContent = (top.state ? 'Rozkaz' : 'NOWY ROZKAZ') + (list.length > 1 ? ' 1/' + list.length : '');
  var wt = top.ring && s.fix ? wayText(top).replace('Kieruj się: ', '').replace(' do obszaru', '') + ' · ' : ''; bar.lastChild.textContent = wt + top.text;
}
$('ordbar').onclick = function () { $('mord').hidden = false; last.ordlist = null; tick(); };

// ---------- czat ----------
var CH = ['dm', 'all', 'f', 'sent'];
function chName(c) { return c === 'dm' ? 'Dowódca' : c === 'all' ? 'Wszyscy' : c === 'f' ? ((st.formation && st.formation.name) || 'Formacja') : 'Wysłane'; }
function colorOf(fm) { if (!fm) return '#D5B77A'; var f = (st.formations || []).filter(function (x) { return x.id === fm; })[0]; return f ? f.color : '#b48cff'; }
function seenKey() { return 'sokol-seen-' + st.opCode + '-' + st.call; }
function loadSeen() { if (changed('seenKey', seenKey())) { try { seen = JSON.parse(localStorage.getItem(seenKey()) || '{}'); } catch (e) { seen = {}; } } }
function saveSeen() { try { localStorage.setItem(seenKey(), JSON.stringify(seen)); } catch (e) { /* bez pamięci przeglądarki liczniki zaczną od zera */ } }
function chanList(c) {
  var out = st.messages.filter(function (m) { return m.ch === c; });
  var echoed = {};
  st.messages.forEach(function (m) { if (m.mine) echoed[String(m.id).split('-').pop()] = 1; });
  var to = c === 'dm' ? 'dowodca' : c;
  st.sent.forEach(function (x) { if (x.kind === 'message' && x.to === to && !echoed[x.clientId]) out.push({ pending: true, mine: true, text: x.text, t: x.t, state: x.state }); });
  return out;
}
function unread(c) { var s = seen[c] || 0; return st.messages.filter(function (m) { return m.ch === c && !m.mine && m.n > s; }).length; }
function renderChat() {
  loadSeen();
  var total = 0;
  CH.forEach(function (c) { if (c !== 'sent') total += unread(c); });
  $('badge').hidden = total <= 0; $('badge').textContent = String(total);
  if ($('chat').hidden) return;
  var list = chan === 'sent' ? null : chanList(chan);
  if (list) { var mx = 0; list.forEach(function (m) { if (m.n > mx) mx = m.n; }); if (mx > (seen[chan] || 0)) { seen[chan] = mx; saveSeen(); } }
  if (changed('tabs', [chan, CH.map(unread), chName('f')])) {
    var tabs = $('tabs'); tabs.textContent = '';
    CH.forEach(function (c) {
      var b = el('button', c === chan ? 'on' : '', chName(c)); b.title = chName(c); b.textContent = chName(c).replace(/\s*\(.*\)$/, ''); b.type = 'button'; b.setAttribute('role', 'tab'); b.setAttribute('aria-selected', String(c === chan));
      var n = c === 'sent' ? 0 : unread(c); if (n) b.appendChild(el('b', '', String(n)));
      b.onclick = function () { chan = c; renderChat(); };
      tabs.appendChild(b);
    });
  }
  var ro = chan === 'sent' || (chan === 'all' && !st.chatAll);
  $('cnote').textContent = chan === 'sent' ? 'Twoje zgłoszenia, SOS i wiadomości oraz ich stan.' : chan === 'all' && !st.chatAll ? 'Dowódca wyłączył pisanie do wszystkich. Możesz czytać i pisać do dowódcy.' : chan === 'f' ? 'Widzą to osoby z Twojej formacji i dowódca.' : chan === 'all' ? 'Widzą to wszyscy w akcji.' : 'Rozmowa tylko z dowódcą.';
  $('mtext').disabled = $('msend').disabled = ro;
  if (!changed('msgs', [chan, list, chan === 'sent' ? st.sent : 0])) return;
  var box = $('msgs'), bottom = box.scrollHeight - box.scrollTop - box.clientHeight < 40; box.textContent = '';
  if (chan === 'sent') {
    if (!st.sent.length) box.appendChild(el('p', 'mut', 'Nic jeszcze nie wysłano.'));
    st.sent.slice().reverse().forEach(function (m) { var d = el('div', 'm', m.label); d.appendChild(el('small', '', hm(m.t) + ' · ' + (m.state === 'czeka' ? 'czeka na wysłanie' : m.state))); box.appendChild(d); });
    return;
  }
  if (!list.length) box.appendChild(el('p', 'mut', 'Brak wiadomości.'));
  list.forEach(function (m) {
    var d = el('div', 'm' + (m.mine ? ' mine' : '') + (m.prio ? ' prio' : '') + (m.pending ? ' pend' : ''));
    d.style.setProperty('--c', m.mine ? colorOf(st.formation && st.formation.id) : colorOf(m.fm));
    if (!m.mine) d.appendChild(el('div', 'who', m.from === 'DOWÓDCA' ? 'Dowódca' : m.from));
    d.appendChild(document.createTextNode(m.text));
    d.appendChild(el('small', '', hm(m.t) + (m.pending ? ' · ' + (m.state === 'czeka' ? 'czeka na wysłanie' : m.state) : '') + (m.prio ? ' · PILNE' : '')));
    box.appendChild(d);
  });
  if (bottom || changed('chanScroll', chan)) box.scrollTop = box.scrollHeight;
}
function incoming() {
  var news = st.messages.filter(function (m) { return !m.mine; }), top = news.length ? news[news.length - 1] : null;
  if (toastN < 0) { toastN = top ? top.n : 0; return; }
  if (top && top.n > toastN) {
    toastN = top.n; beep(top.prio ? 'pilne' : 'wiadomosc');
    if ($('chat').hidden || chan !== top.ch) { toast((top.from === 'DOWÓDCA' ? 'Dowódca' : top.from) + ': ' + top.text); if (navigator.vibrate) navigator.vibrate(top.prio ? [300, 120, 300] : 200); }
  }
}

// ---------- ekrany ----------
var SCREENS = ['closed', 'start', 'login', 'register', 'reset', 'home', 'form', 'wait', 'main'];
function show(id) { SCREENS.forEach(function (x) { $(x).hidden = x !== id; }); }
function closeModals() { var open = false; document.querySelectorAll('.modal').forEach(function (m) { if (!m.hidden) open = true; m.hidden = true; }); return open; }
function chips(list, fixed) {
  if (!changed('forms', [list, fixed, formation])) return;
  var box = $('forms'); box.textContent = '';
  if (fixed) formation = fixed;
  else if (!list.some(function (x) { return x.id === formation; })) formation = 'ochotnik';
  list.forEach(function (x) {
    if (fixed && x.id !== fixed) return;
    var b = el('button', x.id === formation ? 'on' : '', x.name);
    b.type = 'button'; b.setAttribute('role', 'radio'); b.setAttribute('aria-checked', String(x.id === formation));
    b.style.setProperty('--c', x.color);
    b.onclick = function () { formation = x.id; chips(list, fixed); fill($('rank'), rankList(st.invite.ranks, formation), 'bez stopnia'); };
    box.appendChild(b);
  });
}
function header(s) {
  var acc = s.account, t = '', sub = '';
  if (s.joined) { t = s.call; sub = s.opCode + (!s.online ? ' · BRAK ŁĄCZNOŚCI' : s.backup ? ' · serwer zapasowy' : ' · połączono'); }
  else if (acc) { t = acc.number; sub = !s.online ? 'BRAK ŁĄCZNOŚCI' : s.backup ? 'serwer zapasowy' : 'połączono'; }
  else if (s.invite) t = s.invite.code;
  $('hcall').textContent = t; $('hnet').textContent = sub; $('hnet').className = (s.joined || acc) && !s.online ? 'bad' : '';
}
// konto zapisane w telefonie, czeka na centrum
function renderLocal(l) {
  $('prank').textContent = l.rank && l.rank !== 'bez stopnia' ? l.rank : 'Członek Sokoła';
  $('pname').textContent = l.first + ' ' + l.last;
  $('numbox').hidden = true; $('opbox').hidden = true; $('macts').hidden = true; $('lacts').hidden = false;
  $('pstat').textContent = l.error ? 'Centrum nie przyjęło konta: ' + l.error : 'Konto zapisane w telefonie. Czeka na połączenie z centrum.';
  $('pstat').className = l.error ? 'bad' : 'warn';
}
// wybór centrum: znalezione w Wi-Fi (z kodem do porównania) albo z kodu QR
function centre(s, id, busy) {
  var box = $('cbox'), scr = $(id), after = id === 'home' ? $('prof').nextSibling : scr.firstChild;
  if (box.parentNode !== scr) scr.insertBefore(box, after);
  box.hidden = false;
  $('cinfo').textContent = s.server ? 'Centrum: ' + (s.centre || 'z kodu QR') + (s.local ? (s.local.error ? '' : '. Łączę się… Jeśli to trwa długo, sprawdź, czy program na komputerze jest włączony.') : '')
    : s.searching ? 'Szukam centrum w tej samej sieci Wi‑Fi…'
    : s.found.length ? 'Porównaj kod z ekranem komputera: program SOKÓŁ → Menu → Członkowie.'
    : s.searched ? 'Nie widzę centrum. Połącz telefon z tym samym Wi‑Fi co komputer i włącz na nim program SOKÓŁ. Gdy centrum jest gdzie indziej, zeskanuj kod dla członków.'
    : 'Naciśnij „Szukaj w Wi‑Fi” albo zeskanuj kod dla członków.';
  $('csearch').disabled = s.searching || busy; $('csearch').parentNode.hidden = !!s.server; $('cforget').hidden = !s.server;
  if (!changed('found', [s.found, busy, !!s.local, s.server])) return;
  var list = $('clist'); list.textContent = '';
  if (s.server) { if (s.local && s.local.error) { var again = el('button', 'go wide', 'Wyślij ponownie'); again.type = 'button'; again.disabled = busy; again.onclick = function () { call({ a: 'sendLocal' }); }; list.appendChild(again); } return; }
  s.found.forEach(function (c) {
    var d = el('div', 'cen'); d.appendChild(el('b', '', c.name || 'Centrum SOKÓŁ')); d.appendChild(el('span', 'kod', c.code));
    if (s.local && !c.open) d.appendChild(el('p', 'warn', 'Dowódca wymaga kodu. Zeskanuj kod dla członków.'));
    var b = el('button', 'go', s.local ? 'Kod się zgadza, wyślij konto' : 'Kod się zgadza'); b.type = 'button'; b.disabled = busy;
    b.onclick = function () { call({ a: 'centre', fp: c.fp }); setTimeout(tick, 200); };
    d.appendChild(b); list.appendChild(d);
  });
}
function renderHome(acc) {
  $('numbox').hidden = false; $('macts').hidden = false; $('lacts').hidden = true;
  var p = acc.profile || {}, ok = p.status === 'zatwierdzony';
  $('prank').textContent = p.rank && p.rank !== 'bez stopnia' ? p.rank : 'Członek Sokoła';
  $('pname').textContent = (p.first || '') + ' ' + (p.last || '');
  $('pnum').textContent = acc.number || p.number || '';
  $('pstat').textContent = p.status === 'oczekuje' ? 'Konto czeka na weryfikację przez zarząd.' + (p.wantsLeader ? ' Prosisz o rolę dowódcy drużyny.' : '') : ok ? (p.leader ? 'Dowódca drużyny. Konto zatwierdzone.' : 'Konto zatwierdzone.') : 'Stan konta: ' + (p.status || '…');
  $('pstat').className = ok ? 'ok' : 'warn';
  $('opbox').hidden = !ok;
  var op = acc.op, out = acc.joined === 'usunięty' || acc.joined === 'odrzucony';
  $('optitle').textContent = op ? 'Trwa akcja ' + op.code : 'Brak trwającej akcji';
  $('optext').textContent = !op ? 'Gdy dowódca rozpocznie akcję, pojawi się tutaj. Telefon sprawdza to sam.' : out ? 'Dowódca wycofał Cię z tej akcji.' : op.status === 'planowana' ? 'Akcja jest przygotowywana. Możesz już dołączyć.' : 'Stan akcji: ' + op.status + '.';
  $('funcl').hidden = $('mjoin').hidden = !op || out;
  if (changed('hfuncs', acc.funcs)) fill($('hfunc'), acc.funcs || FUNCS, 'poszukiwacz');
  $('herr').textContent = acc.error || '';
}
function render(a) {
  var s = a.s; st = s;
  if (a.toastId && changed('toastId', a.toastId)) toast(a.toast);
  if (s.note && changed('note', s.note)) toast(s.note);
  if (a.linkId && changed('linkId', a.linkId)) { $('link').value = a.link; call({ a: 'open', link: a.link }); }
  if (hadServer === false && s.server && !s.account && !s.local && !view) view = 'register'; // właśnie wczytano kod dla członków
  hadServer = s.server;
  header(s);
  $('nowa').hidden = !s.update; if (s.update) $('nowa').textContent = 'Jest nowa wersja ' + s.update + '. Pobierz';
  var lead = !!(s.account && s.account.profile && s.account.profile.leader);
  document.querySelectorAll('.codes').forEach(function (b) { b.hidden = !lead; b.disabled = a.busy; });
  if (!lead && !$('mcodes').hidden) $('mcodes').hidden = true;
  if (!$('mcodes').hidden) drawCodes(s.codes, a.busy);
  scanTick(a); filmTick(a);
  if (s.local && changed('localId', s.local.id)) view = '';
  $('gbtn').textContent = a.busy && view === 'register' ? 'Zakładam konto…' : 'Załóż konto';
  ['open', 'jbtn', 'lbtn', 'gbtn', 'rbtn', 'mjoin', 'logout'].forEach(function (id) { $(id).disabled = a.busy; });
  if (s.closed) { $('ctext').textContent = s.closed; show('closed'); closeModals(); $('chat').hidden = true; return; }
  if (s.joined) {
    if (s.status !== 'aktywny') { last.waited = true; show('wait'); $('wtext').textContent = s.first + ' ' + s.last + ', znak ' + (s.call || '…') + (s.opCode ? ', akcja ' + s.opCode : ''); return; }
    var ack = s.sent.filter(function (m) { return m.kind === 'sos' && m.state.indexOf('potwierdzone') === 0; }).length;
    if (ack > (last.ack || 0) && last.ack !== undefined) beep('ok'); last.ack = ack;
    if (last.waited) { last.waited = false; beep('ok'); }
    show('main'); initMap(); drawMap(s); drawPlan(s); orders(s); incoming(); renderChat();
    var f = s.formation || {}; sosBar(s);
    $('formtag').textContent = (s.rank && s.rank !== 'bez stopnia' ? s.rank + ' · ' : '') + (f.name || ''); $('formtag').style.setProperty('--c', f.color || '#b48cff');
    $('share').hidden = s.observer;
    $('share').textContent = s.sharing ? 'Udostępniasz pozycję. Zatrzymaj' : 'Udostępnij moją pozycję';
    $('share').className = 'share' + (s.sharing ? ' on' : ' go');
    $('ginfo').textContent = mySector ? 'Twój sektor: ' + mySector : !s.sharing ? 'Pozycja nie jest wysyłana' : !s.fix ? 'Szukam sygnału GPS…' : 'Dokładność ' + Math.round(s.fix.acc) + ' m, ' + hm(s.fix.t);
    var q = s.queuedPoints + s.queuedItems;
    $('qinfo').textContent = s.error ? s.error : s.sharing && s.opStatus === 'planowana' ? 'Akcja jeszcze nie ruszyła' : s.films && s.films.length && s.online && !s.queuedPoints ? 'Wysyłam film: ' + Math.floor(100 * s.films[0].sent / s.films[0].size) + '%' + (s.films.length > 1 ? ' (filmów: ' + s.films.length + ')' : '') : q ? 'Czeka na wysłanie: ' + q : s.sharing ? 'Wysłano punktów: ' + s.sentPoints : '';
    $('prev').hidden = !a.photo;
    if (a.photo && changed('photo', a.photo.length)) $('pimg').src = a.photo;
    $('media').hidden = false;
    $('fprev').hidden = !s.film; $('film').hidden = !!s.film;
    if (s.film) { $('fsize').textContent = 'Film ' + clock(s.film.sec) + ', ' + mb(s.film.size) + '. Wysyła się, gdy aplikacja jest otwarta albo udostępniasz pozycję.'; $('fimg').hidden = !still; if (still && changed('still', still.length)) $('fimg').src = 'data:image/jpeg;base64,' + still; }
    return;
  }
  $('chat').hidden = true;
  if (s.invite) {
    show('form');
    $('ftitle').textContent = 'Akcja ' + s.invite.code;
    if (changed('pre', [s.invite.first, s.invite.last])) { if (s.invite.first) $('first').value = s.invite.first; if (s.invite.last) $('last').value = s.invite.last; }
    chips(s.invite.formations || [], s.invite.formation || '');
    if (changed('irank', [formation, s.invite.ranks])) fill($('rank'), rankList(s.invite.ranks, formation), 'bez stopnia');
    if (changed('ifunc', s.invite.funcs)) fill($('func'), s.invite.funcs || FUNCS, 'ochotnik');
    return;
  }
  $('cbox').hidden = true;
  if (s.account) { view = ''; show('home'); renderHome(s.account); return; }
  if (s.local && view !== 'register') { view = ''; show('home'); renderLocal(s.local); centre(s, 'home', a.busy); return; }
  if (view) {
    show(view);
    if (view === 'register' && changed('grank', s.ranks)) fill($('grank'), rankList(s.ranks, 'sokol'), 'bez stopnia');
    if (view === 'login' || view === 'reset') { centre(s, view, a.busy); $('lbtn').disabled = $('rbtn').disabled = a.busy || !s.server; }
    if ((view === 'login' || view === 'reset') && s.lastNumber && changed('lastNumber', s.lastNumber)) { $('lnum').value = s.lastNumber; $('rnum').value = s.lastNumber; }
    return;
  }
  show('start');
}
// stan ostatniego SOS stale na ekranie: człowiek w kłopocie ma wiedzieć, czy ktoś o nim wie
function sosBar(s) {
  var m = s.sent.filter(function (x) { return x.kind === 'sos' && Date.now() - x.t < 7200000; }).pop(), z = !m ? '' : m.state === 'czeka' ? 'nie' : m.state.indexOf('potwierdzone') === 0 ? 'ok' : m.state.indexOf('dotarło') === 0 ? 'jest' : 'zle', b = $('sosbar');
  if (z === 'ok' && Date.now() - m.t > 1800000) z = '';
  b.hidden = !z; if (!z || !changed('sosbar', [z, m.clientId])) return;
  b.className = z; b.firstChild.textContent = { nie: 'SOS jeszcze nie dotarł', jest: 'SOS dotarł do sztabu', ok: 'Dowódca potwierdził SOS', zle: 'SOS odrzucony' }[z];
  b.lastChild.textContent = { nie: 'Ponawiam sam. Dotknij, żeby zadzwonić pod 112.', jest: 'Czekam na potwierdzenie dowódcy.', ok: 'Pomoc wie o alarmie. Zostań na miejscu, jeśli możesz.', zle: 'Dotknij, żeby zadzwonić pod 112.' }[z];
}
function tick() { try { render(JSON.parse(Sokol.state())); } catch (e) { console.error(e); } }
// kody QR dowódcy drużyny
var CT = [['join', 'Akcja'], ['app', 'Aplikacja'], ['group', 'Członkowie']], ct = 'join';
function drawCodes(c, busy) {
  if (!changed('codes', [c, ct, busy])) return;
  var tabs = $('ctabs'); tabs.textContent = '';
  CT.forEach(function (x) { var b = el('button', x[0] === ct ? 'on' : '', x[1]); b.type = 'button'; b.onclick = function () { ct = x[0]; drawCodes(st.codes, false); }; tabs.appendChild(b); });
  var t = !c ? '' : ct === 'group' ? c.group && c.group.url : c[ct], cv2 = $('qrc');
  $('qrt').textContent = !c ? (busy ? 'Pobieram kody…' : 'Brak połączenia z serwerem.') : ct === 'join' ? (t ? 'Dołącz do akcji ' + c.op : 'Nie ma teraz trwającej akcji.') : ct === 'app' ? 'Pobierz aplikację SOKÓŁ' : 'Konto członka Sokoła';
  $('qrn').textContent = !t ? '' : ct === 'join' ? 'Dla ochotników i służb. Ważny 12 godzin, do 50 osób. Centrum przyjmuje każdą osobę.' : ct === 'app' ? 'Pokaż najpierw ten kod, jeśli ktoś nie ma aplikacji.' : 'Tylko dla stałej drużyny. Konto i tak weryfikuje zarząd.';
  cv2.hidden = !t; if (!t) return;
  var m = qrEncode(t), k = Math.max(4, Math.floor(880 / m.length)), g; cv2.width = cv2.height = m.length * k; g = cv2.getContext('2d'); g.fillStyle = '#fff'; g.fillRect(0, 0, cv2.width, cv2.width); g.fillStyle = '#000';
  m.forEach(function (r, y) { r.forEach(function (v, x) { if (v) g.fillRect(x * k, y * k, k, k); }); });
}
function closeCodes() { $('mcodes').hidden = true; call({ a: 'hidecodes' }); }
window.back = function () {
  if (!$('mfilm').hidden) { closeFilm(); return true; }
  if (!$('mcodes').hidden) { closeCodes(); return true; }
  if (!$('mscan').hidden) { closeScan(); return true; }
  if (!$('chat').hidden) { $('chat').hidden = true; return true; }
  if (closeModals()) return true;
  if (view) { view = ''; tick(); return true; }
  return false;
};

// ---------- przyciski ----------
$('paste').onclick = function () { call({ a: 'paste' }); };
$('open').onclick = function () { var v = $('link').value.trim(); if (!v) return toast('Wklej kod z kodu QR.'); call({ a: 'open', link: v }); };
$('toLogin').onclick = function () { view = 'login'; if (!st.server) call({ a: 'search' }); tick(); };
$('toReg').onclick = function () { view = 'register'; tick(); };
$('toReset').onclick = function () { view = 'reset'; tick(); };
document.querySelectorAll('.back').forEach(function (b) { b.onclick = function () { view = ''; tick(); }; });
$('lf').onsubmit = function (e) { e.preventDefault(); call({ a: 'login', number: $('lnum').value, pass: $('lpass').value }); $('lpass').value = ''; };
$('gf').onsubmit = function (e) {
  e.preventDefault();
  if ($('gpass').value.length < 8) return toast('Hasło musi mieć co najmniej 8 znaków.');
  if ($('gpass').value !== $('gpass2').value) return toast('Hasła nie są takie same.');
  call({ a: 'register', rank: $('grank').value, first: $('gfirst').value, last: $('glast').value, pass: $('gpass').value, pass2: $('gpass2').value, leader: $('glead').checked });
  $('gpass').value = $('gpass2').value = '';
};
$('rf').onsubmit = function (e) {
  e.preventDefault();
  if ($('rpass').value !== $('rpass2').value) return toast('Hasła nie są takie same.');
  call({ a: 'reset', number: $('rnum').value, code: $('rcode').value, pass: $('rpass').value, pass2: $('rpass2').value });
  $('rpass').value = $('rpass2').value = '';
};
$('csearch').onclick = function () { call({ a: 'search' }); setTimeout(tick, 150); };
$('cforget').onclick = function () { call({ a: 'forget' }); call({ a: 'search' }); setTimeout(tick, 150); };
$('ledit').onclick = function () { $('gfirst').value = st.local.first; $('glast').value = st.local.last; $('glead').checked = !!st.local.leader; view = 'register'; tick(); $('grank').value = st.local.rank; };
$('ldrop').onclick = function () { confirmBox('Usunąć konto z telefonu?', 'Konto nie zostało jeszcze wysłane do centrum, więc zniknie całkiem.', 'Usuń', function () { call({ a: 'dropLocal' }); tick(); }); };
document.querySelectorAll('.codes').forEach(function (b) { b.type = 'button'; b.onclick = function () { ct = 'join'; last.codes = null; $('mcodes').hidden = false; call({ a: 'codes' }); setTimeout(tick, 100); }; });
$('cdclose').onclick = closeCodes;
$('mjoin').onclick = function () { call({ a: 'joinMember', func: $('hfunc').value }); };
$('logout').onclick = function () { confirmBox('Wylogować się?', 'Na tym telefonie trzeba będzie znowu wpisać numer członka i hasło.', 'Wyloguj', function () { call({ a: 'logout' }); }); };
$('jf').onsubmit = function (e) { e.preventDefault(); call({ a: 'join', first: $('first').value, last: $('last').value, formation: formation, rank: $('rank').value, func: $('func').value }); };
$('back2').onclick = function () { $('link').value = ''; call({ a: 'dismiss' }); };
$('cok').onclick = function () { call({ a: 'dismiss' }); };
$('resign').onclick = function () { call({ a: 'leave' }); };
$('share').onclick = function () { follow = true; call({ a: 'share', on: !st.sharing }); setTimeout(tick, 300); };
$('me').onclick = function () { follow = true; if (st.fix) map.setView([st.fix.lat, st.fix.lon], 17); else toast('Brak pozycji. Włącz udostępnianie.'); };
$('base').onchange = function () { setBase(this.value); };
function drawMute() { $('mute').classList.toggle('off', mute); $('mute').setAttribute('aria-label', mute ? 'Włącz dźwięki' : 'Wycisz dźwięki'); }
$('mute').onclick = function () { mute = !mute; try { localStorage.setItem('cisza', mute ? '1' : '0'); } catch (e) { /* */ } drawMute(); toast(mute ? 'Dźwięki w aplikacji wyłączone.' : 'Dźwięki włączone.'); if (!mute) beep('wiadomosc'); };
drawMute();
$('nowa').onclick = function () { call({ a: 'update' }); };
$('c112').onclick = function () { call({ a: 'dial' }); };
$('sosbar').onclick = function () { if (this.className === 'nie' || this.className === 'zle') call({ a: 'dial' }); };
$('leave').onclick = function () { confirmBox('Opuścić akcję?', 'Niewysłane dane i zdjęcia zostaną usunięte z telefonu. Konto członka zostaje.', 'Opuść', function () { call({ a: 'leave' }); }); };
$('chatb').onclick = function () { $('chat').hidden = false; last.tabs = last.msgs = null; renderChat(); };
$('cclose').onclick = function () { $('chat').hidden = true; };
$('cf').onsubmit = function (e) {
  e.preventDefault();
  var v = $('mtext').value.trim(); if (!v) return;
  call({ a: 'msg', text: v, to: chan === 'dm' ? 'dowodca' : chan }); $('mtext').value = ''; setTimeout(tick, 150);
};
function openRep(t) { rtype = t; $('note').value = ''; types(); $('mrep').hidden = false; }
$('rep').onclick = function () { openRep(''); };
function types() {
  var box = $('types'); box.textContent = '';
  Object.keys(TYPES).forEach(function (k) {
    var b = el('button', (URGENT.indexOf(k) >= 0 ? 'urg ' : '') + (rtype === k ? 'on' : ''), TYPES[k]);
    b.type = 'button'; b.setAttribute('role', 'radio'); b.setAttribute('aria-checked', String(rtype === k));
    b.onclick = function () { rtype = k; types(); };
    box.appendChild(b);
  });
}
$('snap').onclick = function () { call({ a: 'camera' }); };
$('film').onclick = openFilm;
$('nofilm').onclick = function () { call({ a: 'nofilm' }); setTimeout(tick, 150); };
$('qphoto').onclick = function () { openRep('material'); call({ a: 'camera' }); };
$('qfilm').onclick = function () { openRep('material'); openFilm(); };
$('gal').onclick = function () { call({ a: 'gallery' }); };
$('nophoto').onclick = function () { call({ a: 'nophoto' }); };
$('send').onclick = function () { if (!rtype) return toast('Wybierz, co zgłaszasz.'); call({ a: 'report', type: rtype, label: TYPES[rtype], note: $('note').value.trim() }); $('mrep').hidden = true; setTimeout(tick, 200); };
document.querySelectorAll('.close').forEach(function (b) { b.onclick = closeModals; });
// SOS wymaga przytrzymania, żeby nie wysłać go przypadkiem
var hold;
function release() { clearTimeout(hold); $('sos').classList.remove('hold'); }
$('sos').addEventListener('pointerdown', function () { release(); $('sos').classList.add('hold'); hold = setTimeout(function () { release(); if (navigator.vibrate) navigator.vibrate(200); call({ a: 'sos' }); }, 1500); });
['pointerup', 'pointerleave', 'pointercancel'].forEach(function (e) { $('sos').addEventListener(e, release); });
$('sos').addEventListener('contextmenu', function (e) { e.preventDefault(); });

// ---------- skaner QR ----------
var cam = null, asking = false, scanT = 0, torchOn = false, cv = document.createElement('canvas');
function info(t) { $('scinfo').textContent = t; }
function openScan() { closeModals(); $('mscan').hidden = false; info('Uruchamiam aparat…'); last.qrImg = null; call({ a: 'camperm' }); tick(); }
function stopScan() { clearTimeout(scanT); if (cam) cam.getTracks().forEach(function (t) { t.stop(); }); cam = null; torchOn = false; $('cam').srcObject = null; $('torch').hidden = true; }
function closeScan() { stopScan(); $('mscan').hidden = true; }
window.pauseScan = function () { stopScan(); if (!$('mfilm').hidden) closeFilm(); };
document.addEventListener('visibilitychange', function () { if (document.hidden) window.pauseScan(); });
function scanTick(a) {
  if (a.qrImg && changed('qrImg', a.qrImg.length + a.qrImg.slice(-40))) { call({ a: 'qrdone' }); fromPicture(a.qrImg); }
  if ($('mscan').hidden || cam || asking || document.hidden || a.vis === false) return;
  if (!a.cam) { info('Zezwól na użycie aparatu. Kod możesz też wczytać z galerii lub wkleić link.'); return; }
  asking = true;
  navigator.mediaDevices.getUserMedia({ audio: false, video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 }, height: { ideal: 720 } } }).then(function (s) {
    asking = false;
    if ($('mscan').hidden) { s.getTracks().forEach(function (t) { t.stop(); }); return; }
    cam = s; $('cam').srcObject = s; $('cam').play().catch(function () { /* autoplay */ });
    var tr = s.getVideoTracks()[0], c = tr.getCapabilities ? tr.getCapabilities() : {};
    $('torch').hidden = !c.torch; info('Skieruj aparat na kod QR.'); look();
  }, function (e) { info('Aparat nie działa (' + e.name + '). Wczytaj kod z galerii lub wklej link.'); setTimeout(function () { asking = false; }, 3000); });
}
// part: jaka część krótszego boku ze środka kadru (0 = cały obraz)
function read(src, w, h, max, part) {
  var q0 = part ? Math.round(Math.min(w, h) * part) : 0, sw = q0 || w, sh = q0 || h, k = Math.min(1, max / Math.max(sw, sh)); cv.width = Math.round(sw * k); cv.height = Math.round(sh * k);
  var g = cv.getContext('2d', { willReadFrequently: true }); g.drawImage(src, (w - sw) / 2, (h - sh) / 2, sw, sh, 0, 0, cv.width, cv.height);
  return qrDecode(g.getImageData(0, 0, cv.width, cv.height).data, cv.width, cv.height) || '';
}
function look() {
  if (!cam) return;
  var v = $('cam'), t = '';
  if (v.readyState >= 2 && v.videoWidth) { look.n = (look.n || 0) + 1; t = look.n % 3 ? read(v, v.videoWidth, v.videoHeight, 1000, look.n % 3 === 1 ? 1 : .65) : read(v, v.videoWidth, v.videoHeight, 1280, 0); }
  if (t && got(t)) return;
  scanT = setTimeout(look, 90);
}
function got(t) {
  t = t.trim();
  if (!/^sokol:\/\//.test(t) && !/^https?:\/\/[^\s]+\/(j|g)#/.test(t) && !/\/pobierz$/.test(t)) { info('To nie jest kod SOKÓŁ. Szukam dalej…'); return false; }
  if (/\/pobierz$/.test(t)) { info('To kod do pobrania aplikacji, a już ją masz. Zeskanuj kod „Dołącz do akcji” albo „Kod dla członków”.'); return false; }
  if (navigator.vibrate) navigator.vibrate(120);
  closeScan(); toast('Kod odczytany. Łączę się…'); call({ a: 'open', link: t }); setTimeout(tick, 200);
  return true;
}
function fromPicture(url) {
  var im = new Image();
  im.onload = function () {
    var t = ''; [1280, 1000, 700, 450].forEach(function (m) { if (!t) t = read(im, im.width, im.height, m, 0); }); if (!t) t = read(im, im.width, im.height, 1000, .7);
    if (t) got(t); else { info('Na tym zdjęciu nie widzę kodu QR.'); toast('Na tym zdjęciu nie widzę kodu QR.'); }
  };
  im.src = url;
}
document.querySelectorAll('.scan').forEach(function (b) { b.type = 'button'; b.onclick = openScan; });
$('sclose').onclick = closeScan;
$('sgal').onclick = function () { call({ a: 'qrpicture' }); };
$('spaste').onclick = function () { closeScan(); call({ a: 'paste' }); };
$('torch').onclick = function () { if (!cam) return; torchOn = !torchOn; cam.getVideoTracks()[0].applyConstraints({ advanced: [{ torch: torchOn }] }).catch(function () { toast('Latarka nie działa na tym telefonie.'); }); };

// ---------- film: do 60 s, 1280×720, zapisywany na bieżąco w telefonie ----------
var FSEC = 60, fs = null, rec = null, fask = false, fstart = 0, still = '', fT = 0;
function clock(n) { return Math.floor(n / 60) + ':' + ('0' + n % 60).slice(-2); }
function mb(n) { return (n / 1048576).toFixed(1).replace('.', ',') + ' MB'; }
function openFilm() { $('mfilm').hidden = false; $('ftime').textContent = 'Film'; $('finfo').textContent = 'Uruchamiam kamerę…'; $('frec').disabled = true; $('frec').textContent = 'Nagrywaj'; call({ a: 'filmperm' }); setTimeout(tick, 300); }
function closeFilm() { if (rec && rec.state === 'recording') rec.stop(); else endCam(); $('mfilm').hidden = true; }
function endCam() { if (fs) fs.getTracks().forEach(function (t) { t.stop(); }); fs = null; $('fcam').srcObject = null; }
function filmTick(a) {
  if ($('mfilm').hidden || fs || fask || a.asking || a.vis === false || document.hidden) return;
  if (!a.cam) { $('finfo').textContent = 'Zezwól na użycie aparatu i mikrofonu.'; return; }
  if (!window.MediaRecorder) { $('finfo').textContent = 'Ten telefon nie potrafi tu nagrywać. Zaktualizuj przeglądarkę lub „Android System WebView”.'; return; }
  fask = true;
  navigator.mediaDevices.getUserMedia({ audio: !!a.mic, video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 }, height: { ideal: 720 }, frameRate: { ideal: 24, max: 30 } } }).then(function (s) {
    fask = false;
    if ($('mfilm').hidden) { s.getTracks().forEach(function (t) { t.stop(); }); return; }
    fs = s; $('fcam').srcObject = s; $('fcam').play().catch(function () { /* autoplay */ });
    $('frec').disabled = false; $('finfo').textContent = 'Do ' + FSEC + ' sekund' + (a.mic ? '.' : ', bez dźwięku (brak zgody na mikrofon).');
  }, function (e) { $('finfo').textContent = 'Kamera nie działa (' + e.name + ').'; setTimeout(function () { fask = false; }, 3000); });
}
function frame() {
  var v = $('fcam'), c = document.createElement('canvas'), k = Math.min(1, 960 / Math.max(v.videoWidth, v.videoHeight, 1));
  if (!v.videoWidth) return '';
  c.width = v.videoWidth * k; c.height = v.videoHeight * k; c.getContext('2d').drawImage(v, 0, 0, c.width, c.height); return c.toDataURL('image/jpeg', .7).split(',')[1];
}
function record() {
  var line = Promise.resolve(), type = ['video/webm;codecs=vp8,opus', 'video/webm;codecs=vp8', 'video/webm', 'video/mp4'].filter(function (t) { return MediaRecorder.isTypeSupported(t); })[0];
  if (!type) { $('finfo').textContent = 'Ten telefon nie potrafi tu nagrywać. Zaktualizuj przeglądarkę lub „Android System WebView”.'; return; }
  still = frame(); last.still = null; call({ a: 'filmstart' });
  rec = new MediaRecorder(fs, { mimeType: type, videoBitsPerSecond: 2000000, audioBitsPerSecond: 48000 });
  rec.ondataavailable = function (e) {
    if (!e.data.size) return;
    line = line.then(function () { return new Promise(function (ok) { var r = new FileReader(); r.onload = function () { try { call({ a: 'filmdata', d: r.result.slice(r.result.lastIndexOf(',') + 1) }); } finally { ok(); } }; r.onerror = ok; r.readAsDataURL(e.data); }); });
  };
  rec.onstop = function () {
    var sec = Math.max(1, Math.round((Date.now() - fstart) / 1000)); clearInterval(fT); $('ftime').className = 'sct'; rec = null; endCam(); $('mfilm').hidden = true;
    line.then(function () { call({ a: 'filmend', sec: Math.min(sec, FSEC), still: still, type: type.indexOf('mp4') > 0 ? 'mp4' : 'webm' }); $('mrep').hidden = false; setTimeout(tick, 100); });
  };
  rec.start(1000); fstart = Date.now(); $('frec').textContent = 'Zakończ nagranie'; $('ftime').className = 'sct on'; $('finfo').textContent = 'Nagrywam…';
  var show = function () { var n = Math.floor((Date.now() - fstart) / 1000); $('ftime').textContent = clock(n) + ' / ' + clock(FSEC); if (n >= FSEC && rec) rec.stop(); }; show(); fT = setInterval(show, 250);
}
$('frec').onclick = function () { if (rec) rec.stop(); else if (fs) record(); };
$('fclose').onclick = closeFilm;
setInterval(tick, 1000); tick();
