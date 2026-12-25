# Szyfruje instalator i dopisuje go do listy w publicznym repozytorium „aktualizacje”, skąd pobiera go CCTVG Programy.
# Użycie: python3 narzedzia/wydaj.py KATALOG_REPO sokol-gforce 1.2.0 plik.exe   Potem commit i push w KATALOG_REPO. Tylko gdy Konrad da znak.
# Do publicznego repozytorium trafiają wyłącznie pliki .bin i README. Zostają dwie ostatnie wersje każdego programu.
import base64, datetime, hashlib, hmac, json, os, re, sys
from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes
kat, prog, wer, plik = sys.argv[1:]; tu = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
k = base64.b64decode(next(x for x in json.load(open(tu + '/cctvg/windows/aktualizator/zespol.json')) if x['slug'] == prog)['klucz']); assert len(k) == 64
def zamknij(b):
    iv = os.urandom(16); n = 16 - len(b) % 16; e = Cipher(algorithms.AES(k[:32]), modes.CBC(iv)).encryptor(); c = iv + e.update(b + bytes([n]) * n) + e.finalize(); return c + hmac.new(k[32:], c, 'sha256').digest()
def otworz(c):
    assert hmac.compare_digest(hmac.new(k[32:], c[:-32], 'sha256').digest(), c[-32:]), 'zły klucz albo uszkodzony plik'
    d = Cipher(algorithms.AES(k[:32]), modes.CBC(c[:16])).decryptor(); b = d.update(c[16:-32]) + d.finalize(); return b[:-b[-1]]
nr = lambda s: tuple(map(int, s.split('.')))
assert re.fullmatch(r'\d+\.\d+\.\d+', wer) and wer in os.path.basename(plik) and os.path.isdir(kat + '/.git')
b = open(plik, 'rb').read(); assert b[:2] == b'MZ' and len(b) < 99_000_000, 'GitHub przyjmuje pliki do 100 MB'
spis = kat + '/lista.bin'; l = json.loads(otworz(open(spis, 'rb').read())) if os.path.exists(spis) else []
assert all(nr(x['wersja']) < nr(wer) for x in l if x['program'] == prog), 'ta albo nowsza wersja już jest wydana'
naz = os.urandom(12).hex() + '.bin'; open(kat + '/' + naz, 'wb').write(zamknij(b))
l.append(dict(program=prog, wersja=wer, plik=naz, bajty=len(b), sha256=hashlib.sha256(b).hexdigest(), data=datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ')))
for x in sorted((x for x in l if x['program'] == prog), key=lambda x: nr(x['wersja']))[:-2]: l.remove(x); os.remove(kat + '/' + x['plik'])
open(spis, 'wb').write(zamknij(json.dumps(l).encode())); print(prog, wer, naz, len(b))
