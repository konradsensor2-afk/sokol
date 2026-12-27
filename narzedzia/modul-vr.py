#!/usr/bin/env python3
"""Moduł VR dla sztabu G-Force (plik .sgm).

  narzedzia/modul-vr.py klucz KATALOG_POZA_REPO
      Nowy klucz wydawcy: modul.klucz (prywatny, zostaje u Konrada) i modul.pub. Plik modul.pub skopiuj do gforce/windows/usluga/ i zbuduj program.
  narzedzia/modul-vr.py pakuj --klucz modul.klucz --apk plik.apk --kod 13 --nazwa 12.1.0 --wersja 1.0.0 --kanal proba|wydanie -o wynik.sgm
Potrzebne: openssl, apksigner (do odczytu podpisu APK)."""
import argparse, hashlib, json, pathlib, re, subprocess, sys, tempfile, zipfile
R = pathlib.Path(__file__).resolve().parent.parent

def klucz(kat):
    k = pathlib.Path(kat).resolve()
    if R in k.parents or k == R: sys.exit('Klucz prywatny nie może leżeć w repozytorium.')
    k.mkdir(parents=True, exist_ok=True); p = k / 'modul.klucz'
    if p.exists(): sys.exit(f'{p} już jest. Nie nadpisuję.')
    subprocess.run(['openssl', 'ecparam', '-name', 'prime256v1', '-genkey', '-noout', '-out', p], check=True); p.chmod(0o600)
    subprocess.run(['openssl', 'ec', '-in', p, '-pubout', '-out', k / 'modul.pub'], check=True, stderr=subprocess.DEVNULL); print('Gotowe:', p, 'i modul.pub')

def surowy(der):  # DER (r, s) -> 64 bajty, tak jak sprawdza Podpis.cs
    assert der[0] == 0x30; i, w = 2, b''
    for _ in range(2): n = der[i + 1]; w += int.from_bytes(der[i + 2:i + 2 + n], 'big').to_bytes(32, 'big'); i += 2 + n
    return w

def pakuj(a):
    apk = pathlib.Path(a.apk).read_bytes()
    c = subprocess.run(['apksigner', 'verify', '--print-certs', a.apk], capture_output=True, text=True); m = re.search(r'SHA-256 digest: ([0-9a-f]{64})', c.stdout)
    if c.returncode or not m: sys.exit('APK nie ma dobrego podpisu.')
    pliki = {'SOKOL-G-FORCE-VR.apk': apk, 'instrukcja.html': (R / 'gforce/vr/instrukcja.html').read_bytes(), 'LICENCJE-VR.txt': (R / 'gforce/vr/LICENCJE-VR.txt').read_bytes()}
    o = {'kod': 'sokol-gforce-vr', 'wersja': a.wersja, 'host_od': '12.1.0', 'host_do': a.host_do, 'protokol': 1, 'kanal': a.kanal, 'architektury': ['x86', 'x64'], 'zmiany': a.zmiany,
         'apk': {'kod': a.kod, 'nazwa': a.nazwa, 'plik': 'SOKOL-G-FORCE-VR.apk', 'podpis': m[1]}, 'pliki': [{'nazwa': n, 'sha256': hashlib.sha256(d).hexdigest(), 'bajty': len(d)} for n, d in pliki.items()]}
    j = json.dumps(o, ensure_ascii=False, indent=1).encode()
    with tempfile.NamedTemporaryFile() as f: f.write(j); f.flush(); p = surowy(subprocess.run(['openssl', 'dgst', '-sha256', '-sign', a.klucz, f.name], capture_output=True, check=True).stdout)
    with zipfile.ZipFile(a.o, 'w', zipfile.ZIP_DEFLATED) as z:
        for n, d in {'modul.json': j, 'modul.json.podpis': p, **pliki}.items(): z.writestr(zipfile.ZipInfo(n, (2026, 12, 27, 0, 0, 0)), d, zipfile.ZIP_DEFLATED)
    print(a.o, len(pathlib.Path(a.o).read_bytes()), 'bajtów, sha256', hashlib.sha256(pathlib.Path(a.o).read_bytes()).hexdigest())

if len(sys.argv) == 3 and sys.argv[1] == 'klucz': klucz(sys.argv[2])
elif len(sys.argv) > 1 and sys.argv[1] == 'pakuj':
    p = argparse.ArgumentParser(); [p.add_argument('--' + x, required=True) for x in ('klucz', 'apk', 'nazwa', 'wersja')]; p.add_argument('--kod', type=int, required=True); p.add_argument('--kanal', choices=['proba', 'wydanie'], default='proba'); p.add_argument('--host-do', default='12.99.99'); p.add_argument('--zmiany', default='Gogle VR: stół z mapą, znaczniki, dziennik i ćwiczenia.'); p.add_argument('-o', required=True); pakuj(p.parse_args(sys.argv[2:]))
else: print(__doc__); sys.exit(2)
