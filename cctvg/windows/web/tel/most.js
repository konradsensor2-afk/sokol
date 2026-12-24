'use strict';
// SOKÓŁ w przeglądarce: te same ekrany co w aplikacji Android, a rolę rdzenia (Engine.java) pełni ten plik.
// Tylko wejście z linku zaproszenia do jednej akcji. Konta członków są w aplikacji.
(function () {
  var KEY = 'sokol-akcja', NOLINK = 'Otwórz link zaproszenia od dowódcy.', S, films = {}, draft = null, photo = '', toastText = '', toastId = 0, busy = false, watch = null, lock = null, running = false, down = 0, asked = false, lastPt = 0;
  function fresh(closed) { return { deviceId: rnd(12), closed: closed || '', points: [], outbox: [], films: [], sent: [], messages: [], track: [], n: 0, seq: 0, sentPoints: 0 }; }
  function rnd(n) { return Array.from(crypto.getRandomValues(new Uint8Array(n)), function (b) { return ('0' + b.toString(16)).slice(-2); }).join(''); }
  try { S = JSON.parse(localStorage.getItem(KEY)); } catch (e) { /* pierwszy raz */ }
  if (!S || !S.deviceId) S = fresh();
  function save() { try { localStorage.setItem(KEY, JSON.stringify(S)); } catch (e) { try { localStorage.setItem(KEY, JSON.stringify(Object.assign({}, S, { outbox: S.outbox.filter(function (o) { return !o.body.photo; }), track: [] }))); } catch (x) { /* brak miejsca: zostaje w pamięci karty */ } } }
  function say(t) { toastText = t; toastId++; }
  function wipe(why) { var d = S.deviceId; S = fresh(why); S.deviceId = d; films = {}; draft = null; photo = ''; share(false); save(); }
  function b64(s) { var t = atob(s), a = new Uint8Array(t.length); for (var i = 0; i < t.length; i++) a[i] = t.charCodeAt(i); return a; }
  function req(path, body, raw) {
    var c = new AbortController(), t = setTimeout(function () { c.abort(); }, raw ? 40000 : 15000), h = {};
    if (S.secret) h.Authorization = 'Bearer ' + S.secret; if (body) h['Content-Type'] = raw ? 'application/octet-stream' : 'application/json';
    return fetch('/api/' + path, { method: body ? 'POST' : 'GET', headers: h, body: body ? raw ? body : JSON.stringify(body) : undefined, signal: c.signal, cache: 'no-store' })
      .then(function (r) { return r.json().catch(function () { return {}; }).then(function (j) { return { code: r.status, body: j, error: j.error || 'Błąd serwera ' + r.status }; }); }).finally(function () { clearTimeout(t); });
  }
  function mark(id, state) { S.sent.forEach(function (m) { if (m.clientId === id) m.state = state; }); }
  function here(o, zawsze) { if (S.fix && (zawsze || Date.now() - S.fix.t < 300000)) { if (zawsze) o.fixAge = Math.round((Date.now() - S.fix.t) / 1000); o.lat = S.fix.lat; o.lon = S.fix.lon; o.acc = S.fix.acc; } return o; }
  function queue(kind, body, label, first) {
    var it = { kind: kind, clientId: body.clientId, body: body }; if (first) S.outbox.unshift(it); else S.outbox.push(it);
    S.sent.push({ kind: kind, clientId: body.clientId, label: label, t: Date.now(), state: 'czeka', to: body.to, text: body.text }); S.sent = S.sent.slice(-100); save(); setTimeout(sync, 0);
  }

  // ---------- pozycja ----------
  function point(p) {
    var c = p.coords, t = Date.now(); S.fix = { t: t, lat: c.latitude, lon: c.longitude, acc: c.accuracy };
    if (!S.sharing || t - lastPt < 3000) return; lastPt = t;
    S.points.push({ seq: ++S.seq, t: t, lat: c.latitude, lon: c.longitude, acc: c.accuracy, spd: c.speed || 0, hdg: isFinite(c.heading) ? c.heading : null }); S.points = S.points.slice(-20000);
    S.track.push([c.latitude, c.longitude]); S.track = S.track.slice(-800); save();
  }
  function wake() { if (S.sharing && navigator.wakeLock && !document.hidden) navigator.wakeLock.request('screen').then(function (l) { lock = l; }, function () { /* bez blokady */ }); }
  function share(on) {
    if (watch !== null) navigator.geolocation.clearWatch(watch); watch = null; if (lock) lock.release().catch(function () { /* */ }); lock = null; S.sharing = !!on;
    if (!on) return save();
    if (!navigator.geolocation) { S.sharing = false; return say('Ta przeglądarka nie podaje pozycji.'); }
    watch = navigator.geolocation.watchPosition(point, function (e) { if (e.code === 1) { share(false); say('Bez zgody na lokalizację pozycja nie będzie wysyłana. Zezwól w ustawieniach strony.'); } }, { enableHighAccuracy: true, maximumAge: 2000, timeout: 30000 });
    wake(); save(); say('Zostaw tę stronę otwartą, z włączonym ekranem.');
  }

  // ---------- wymiana z centrum ----------
  function denied(r) { if (r.code === 410 && r.body && r.body.late && (S.outbox.length || S.points.length || S.films.length)) { if (!S.late) say('Akcja zakończona. Wysyłam zaległe dane, nie zamykaj strony.'); S.late = r.error; S.opStatus = 'zakończona'; if (S.sharing) share(false); return false; } if (r.code === 410 || r.code === 401 || r.code === 403) { wipe(r.error); return true; } return false; }
  function session(b) {
    var op = b.op || {}; S.alts = (b.serwery || {}).zapas || [];
    if (b.lastSeq > S.seq) S.seq = b.lastSeq;
    Object.assign(S, { status: b.status, call: b.call, first: b.first, last: b.last, rank: b.rank, formation: b.formation, opCode: op.code, opStatus: op.status, goal: op.goal, chatAll: b.chatAll !== false, planVer: b.planVer });
    if (b.formations) S.formations = b.formations; if (b.plan) S.plan = b.plan;
    (b.messages || []).forEach(function (m) { S.since = Math.max(S.since || 0, m.n); if (!S.messages.some(function (x) { return x.id === m.id; })) S.messages.push(Object.assign({}, m, { n: ++S.n })); }); S.messages = S.messages.slice(-300);
    (b.sos || []).forEach(function (a) { if (a.acked) mark(a.clientId, 'potwierdzone przez dowódcę'); });
    if (b.orders) { S.orders = b.orders; S.ordTag = b.ordTag; S.outbox.forEach(function (o) { if (o.kind === 'odpowiedz') state(o.body.order, o.body.state); }); }
  }
  function state(id, st) { (S.orders || []).forEach(function (o) { if (o.id === id) o.state = st; }); }
  // SOS wychodzi osobno: nie czeka na zdjęcia ani na resztę kolejki
  var sosBusy = false;
  async function sosNow() {
    var it = S.outbox.filter(function (o) { return o.kind === 'sos'; })[0]; if (!it || sosBusy) return; sosBusy = true; var id = S.participantId;
    try {
      var r = await req('sos', Object.assign({}, it.body, { now: Date.now() })); if (S.participantId !== id) return;
      if (r.code === 200 || r.code === 400) { var k = S.outbox.indexOf(it); if (k >= 0) S.outbox.splice(k, 1); mark(it.clientId, r.code === 200 ? 'dotarło, czeka na potwierdzenie' : 'odrzucone: ' + r.error); save(); }
    } catch (e) { /* ponowi za sekundę */ } finally { sosBusy = false; }
  }
  setInterval(sosNow, 1000);
  async function sync() {
    if (running || !S.participantId) return; running = true; var id = S.participantId;
    try {
      var r = await req('session?since=' + (S.since || 0) + '&plan=' + (S.planVer || 0) + '&rozkazy=' + encodeURIComponent(S.ordTag || '')); if (S.participantId !== id) return;
      S.online = true; down = 0;
      if (r.code === 200) { S.late = ''; S.error = ''; session(r.body); } else if (denied(r)) return; else if (!S.late) { S.error = r.error; return; }
      if (S.status !== 'aktywny') return;
      await sosNow(); if (S.participantId !== id) return;
      while (S.outbox.length) {
        var it = S.outbox[0]; if (it.kind === 'sos') { await sosNow(); if (S.outbox.indexOf(it) >= 0) return; continue; } r = await req(it.kind, Object.assign({}, it.body, { now: Date.now() })); if (S.participantId !== id) return;
        if (r.code === 410 || r.code === 401) { wipe(r.error); return; }
        var bad = r.code === 400 || r.code === 413 || (r.code === 403 && it.kind === 'message') || (r.code === 404 && it.kind === 'odpowiedz'); if (r.code !== 200 && !bad) { S.error = r.error; return; }
        var gdzie = S.outbox.indexOf(it); if (gdzie < 0) continue; S.outbox.splice(gdzie, 1);
        if (it.body.film) { if (bad) delete films[it.clientId]; else S.films.push({ id: it.clientId, size: it.body.film, sent: 0 }); }
        mark(it.clientId, bad ? 'odrzucone: ' + r.error : it.kind === 'sos' ? 'dotarło, czeka na potwierdzenie' : 'dotarło');
      }
      while (S.points.length) {
        r = await req('positions', { points: S.points.slice(0, 200), now: Date.now() }); if (S.participantId !== id) return;
        if (r.code !== 200) { if (r.code !== 425) S.error = r.error; break; }
        var k = S.points.length; S.points = S.points.filter(function (p) { return p.seq > r.body.ack; }); S.sentPoints += k - S.points.length; if (k === S.points.length) break;
      }
      var end = Date.now() + 8000;
      while (S.films.length && !S.outbox.length && Date.now() < end) {
        var f = S.films[0], data = films[f.id]; if (!data) { S.films.shift(); mark(f.id, 'dotarło, ale film utracony (strona była zamknięta)'); continue; }
        r = await req('film/' + f.id + '?at=' + f.sent, data.slice(f.sent, f.sent + 524288), true); if (S.participantId !== id) return;
        if (r.code === 404) { S.films.push(S.films.shift()); break; }
        if (r.code !== 200 && r.code !== 400) { S.error = r.error; break; }
        if (r.code === 400 || r.body.done) { S.films.shift(); delete films[f.id]; mark(f.id, r.code === 400 ? 'dotarło, film odrzucony' : 'dotarło z filmem'); } else { f.sent = r.body.at; mark(f.id, 'dotarło, wysyłam film: ' + Math.floor(100 * f.sent / f.size) + '%'); }
      }
      if (S.late && !S.outbox.length && !S.points.length && !S.films.length) wipe(S.late + ' Wszystkie zaległe dane dotarły.');
    } catch (e) { S.online = false; if (!down) down = Date.now(); } finally { running = false; save(); }
  }
  setInterval(function () {
    sync();
    var alt = (S.alts || []).filter(function (u) { return u.indexOf('https://') === 0 && u !== location.origin; })[0];
    if (S.participantId && down && Date.now() - down > 15000 && alt && !asked && window.confirmBox) {
      asked = true; window.confirmBox('Centrum nie odpowiada', 'Jest serwer zapasowy: ' + alt + '. Przejść na niego? Przeglądarka znów pokaże ostrzeżenie. Niewysłane zdjęcia i filmy wyślij potem jeszcze raz.', 'Przejdź', function () { location.href = alt + '/w/#s=' + S.secret + '&p=' + S.participantId + '&d=' + S.deviceId; });
    }
    if (!down) asked = false;
  }, 3000);
  document.addEventListener('visibilitychange', function () { wake(); if (!document.hidden) sync(); });
  addEventListener('beforeunload', function (e) { if (S.outbox.length || S.films.length) { e.preventDefault(); e.returnValue = ''; } });

  // ---------- zdjęcie: zmniejszone, bez danych o miejscu i telefonie ----------
  function pick(camera) {
    var i = document.createElement('input'); i.type = 'file'; i.accept = 'image/*'; i.id = 'plik'; i.hidden = true; if (camera) i.setAttribute('capture', 'environment');
    i.onchange = function () {
      var f = i.files[0]; i.remove(); if (!f) return; var u = URL.createObjectURL(f), im = new Image();
      im.onload = function () { var k = Math.min(1, 1280 / Math.max(im.width, im.height)), c = document.createElement('canvas'); c.width = im.width * k; c.height = im.height * k; c.getContext('2d').drawImage(im, 0, 0, c.width, c.height); photo = c.toDataURL('image/jpeg', .75); URL.revokeObjectURL(u); };
      im.onerror = function () { say('Nie udało się odczytać zdjęcia.'); }; im.src = u;
    };
    var old = document.getElementById('plik'); if (old) old.remove(); document.body.appendChild(i); i.click();
  }
  async function open(token) {
    busy = true;
    try { var r = await req('invite/check', { token: token }); if (r.code !== 200) { S.closed = r.error; return; } S.closed = ''; S.token = token; S.invite = r.body; save(); }
    catch (e) { S.closed = 'Brak połączenia z centrum. Odśwież stronę.'; } finally { busy = false; }
  }
  async function join(m) {
    busy = true; S.secret = rnd(32);
    try {
      var r = await req('join', { token: S.token, secret: S.secret, deviceId: S.deviceId, first: m.first, last: m.last, formation: m.formation, func: m.func, rank: m.rank });
      if (r.code !== 200) { S.secret = ''; say(r.error); return; } S.participantId = r.body.participantId; S.status = r.body.status; S.invite = null; S.token = ''; save(); sync();
    } catch (e) { S.secret = ''; say('Brak połączenia z centrum.'); } finally { busy = false; }
  }
  function report(m) {
    var id = rnd(12), b = here({ clientId: id, type: m.type, note: m.note, t: Date.now() }), still = photo.split(',')[1];
    if (draft && draft.sec) { films[id] = new Blob(draft.parts); b.film = films[id].size; b.filmSec = draft.sec; b.filmType = draft.type; still = still || draft.still; draft = null; }
    if (still) b.photo = still; photo = ''; queue('report', b, m.label); say('Zgłoszenie zapisane. Wyślę je do centrum.');
  }
  var DO = {
    join: join, share: function (m) { share(m.on); }, report: report, camera: function () { pick(true); }, gallery: function () { pick(false); }, nophoto: function () { photo = ''; },
    sos: function () { queue('sos', here({ clientId: rnd(12), t: Date.now() }, true), 'ALARM SOS', true); sosNow(); say('Wysyłam SOS. Czekaj na potwierdzenie.'); },
    msg: function (m) { if (m.to === 'all' && !S.chatAll) return say('Dowódca wyłączył pisanie do wszystkich.'); queue('message', { clientId: rnd(12), text: m.text, to: m.to }, (m.to === 'all' ? 'Do wszystkich: ' : m.to === 'f' ? 'Do formacji: ' : 'Do dowódcy: ') + m.text); },
    answer: function (m) { state(m.order, m.state); queue('odpowiedz', { clientId: rnd(12), order: m.order, state: m.state, note: m.note || '', t: Date.now() }, 'Rozkaz: ' + ({ przyjety: 'przyjęty', wykonany: 'wykonany', odmowa: 'nie mogę' })[m.state]); },
    leave: function () { req('leave', {}).catch(function () { /* miejsce zwolni się samo */ }); wipe('Opuściłeś akcję. Dane akcji usunięte z przeglądarki.'); },
    dial: function () { location.href = 'tel:112'; }, dismiss: function () { S.closed = NOLINK; save(); },
    filmstart: function () { draft = { parts: [], size: 0 }; }, filmdata: function (m) { var d = b64(m.d); if (draft && draft.size + d.length <= 40000000) { draft.parts.push(d); draft.size += d.length; } },
    filmend: function (m) { if (draft && draft.size) Object.assign(draft, { sec: Math.max(1, m.sec), still: m.still, type: m.type }); }, nofilm: function () { draft = null; }
  };
  window.Sokol = {
    call: function (j) { var m = JSON.parse(j); if (DO[m.a] && !(busy && m.a === 'join')) DO[m.a](m); },
    state: function () {
      return JSON.stringify({ toast: toastText, toastId: toastId, busy: busy, photo: photo, gps: true, cam: true, mic: true, asking: false, vis: true, s: {
        joined: !!S.participantId, invite: S.participantId ? null : S.invite, status: S.status, call: S.call, first: S.first, last: S.last, rank: S.rank, formation: S.formation, formations: S.formations, chatAll: S.chatAll !== false,
        opCode: S.opCode, opStatus: S.opStatus, goal: S.goal, observer: false, sharing: !!S.sharing, online: !!S.online, queuedPoints: S.points.length, queuedItems: S.outbox.length + S.films.length, films: S.films, film: draft && draft.sec ? { size: draft.size, sec: draft.sec } : null,
        sentPoints: S.sentPoints, fix: S.fix, track: S.track, plan: S.plan, messages: S.messages, sent: S.sent, orders: S.orders || [], closed: S.closed || (S.participantId || S.invite || busy ? '' : NOLINK), error: S.error } });
    }
  };
  var h = new URLSearchParams(location.hash.slice(1)); history.replaceState(null, '', location.pathname);
  if (h.get('s') && h.get('p')) { S = fresh(); S.secret = h.get('s'); S.participantId = h.get('p'); S.deviceId = h.get('d') || S.deviceId; save(); }
  else if (h.get('t') && !S.participantId) open(h.get('t'));
  if (S.sharing) setTimeout(function () { share(true); }, 500);
  sync();
})();
