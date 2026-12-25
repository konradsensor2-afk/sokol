// Udawane radia MeshCore Companion: odpowiadają tak jak kod firmware (examples/companion_radio/MyMesh.cpp). To NIE jest prawdziwe radio.
const net = require('net'), crypto = require('crypto');
const nap = (s, n) => { const b = Buffer.alloc(n); b.write(s); return b; }, u32 = n => { const b = Buffer.alloc(4); b.writeUInt32LE(n >>> 0); return b; }, i32 = n => { const b = Buffer.alloc(4); b.writeInt32LE(Math.round(n)); return b; };
exports.Radio = class {
  constructor(o = {}) { this.nazwa = o.nazwa || 'Sztab-R'; this.freq = o.freq || 869.618; this.kanaly = Array.from({ length: o.kanalow || 8 }, () => ({ n: '', k: Buffer.alloc(16) })); this.kanaly[0] = { n: 'Public', k: Buffer.from('8b3387e9c5cdea6ac9e5edbaa115cd72', 'hex') }; this.kolejka = []; this.kontakty = []; this.nadane = []; this.pakiety = new Set(); this.powtorki = 0; this.zajete = 0; this.niemy = false; }
  start(port) { return new Promise(ok => { this.srv = net.createServer(s => { this.s?.destroy(); this.podlacz(s); }).listen(port, '127.0.0.1', ok); }); }
  podlacz(s) { this.s = s; let b = Buffer.alloc(0); s.on('error', () => { }); s.write('ESP-ROM:esp32s3 boot: >x\r\n'); s.on('data', d => { b = Buffer.concat([b, d]); while (b.length >= 3) { if (b[0] !== 60) { b = b.subarray(1); continue; } const n = b.readUInt16LE(1); if (b.length < 3 + n) break; const f = Buffer.from(b.subarray(3, 3 + n)); b = b.subarray(3 + n); if (!this.niemy) this.cmd(f); } }); }
  r(...c) { const d = Buffer.concat(c.map(x => typeof x === 'number' ? Buffer.from([x]) : x)); const f = Buffer.concat([Buffer.from([62, d.length & 255, d.length >> 8]), d]); this.s.write(f.subarray(0, 5)); this.s.write(f.subarray(5)); }
  cmd(f) {
    switch (f[0]) {
      case 1: return this.r(5, 1, 22, 22, crypto.createHash('sha256').update(this.nazwa).digest(), i32(0), i32(0), 0, 0, 0, 0, u32(this.freq * 1000), u32(62500), 8, 8, Buffer.from(this.nazwa));
      case 22: return this.r(13, 14, 50, this.kanaly.length, u32(123456), nap('1 Dec 2026', 12), nap('Heltec V3', 40), nap('v1.13', 20), 0, 0);
      case 6: return this.r(1, 6);
      case 31: { const k = this.kanaly[f[1]]; return k ? this.r(18, f[1], nap(k.n, 32), k.k) : this.r(1, 2); }
      case 32: { if (f.length < 50 || !this.kanaly[f[1]]) return this.r(1, 2); this.kanaly[f[1]] = { n: f.subarray(2, 34).toString().replace(/\0.*$/s, ''), k: Buffer.from(f.subarray(34, 50)) }; return this.r(0); }
      case 4: this.r(2, u32(this.kontakty.length)); for (const k of this.kontakty) this.r(3, this.kon(k)); return this.r(4, u32(1));
      case 20: return this.r(12, Buffer.from([0x74, 0x0f]), u32(1), u32(2));
      case 10: return this.kolejka.length ? this.r(this.kolejka.shift()) : this.r(10);
      case 3: { if (this.zajete > 0) { this.zajete--; return this.r(1, 2); } const k = f[2], t = f.subarray(7), pel = Buffer.concat([Buffer.from(this.nazwa + ': '), t]).subarray(0, 160).toString(), id = f.readUInt32LE(3) + pel; if (this.pakiety.has(id)) this.powtorki++; this.pakiety.add(id); this.nadane.push({ kanal: this.kanaly[k].n, tekst: pel.slice(this.nazwa.length + 2) }); return this.r(0); }
      default: return this.r(1, 1);
    }
  }
  kon(k) { return Buffer.concat([crypto.createHash('sha256').update(k.klucz || k.nazwa).digest(), Buffer.from([1, 0, 255]), Buffer.alloc(64), nap(k.nazwa, 32), u32(k.t), i32(k.lat * 1e6), i32(k.lon * 1e6), u32(k.t)]); }
  /** Ktoś w terenie pisze na kanale o podanym numerze. */
  odbierz(od, tekst, { kanal = 1, t = Math.floor(Date.now() / 1000), cicho } = {}) { this.kolejka.push(Buffer.concat([Buffer.from([17, 20, 0, 0, kanal, 2, 0]), u32(t), Buffer.from(od + ': ' + tekst)]).subarray(0, 176)); if (!cicho && this.s) { this.r(0x88, Buffer.from('szum')); this.r(0x83); } }
  rozlacz() { this.s?.destroy(); this.s = null; }
  stop() { this.rozlacz(); return new Promise(ok => this.srv ? this.srv.close(ok) : ok()); }
};
