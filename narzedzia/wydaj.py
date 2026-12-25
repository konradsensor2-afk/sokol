# Dodaje instalator do folderu „wydania”, skąd pobiera go CCTVG Programy. Użycie: python3 narzedzia/wydaj.py sokol-gforce 1.1.1 plik.exe
# Tylko gdy Konrad da znak. Potem commit i push. W folderze zostają dwie ostatnie wersje każdego programu.
import datetime, hashlib, json, os, re, shutil, sys
prog, wer, plik = sys.argv[1:]
kat = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), 'wydania'); spis = os.path.join(kat, 'wersje.json')
assert prog in ('sokol-gforce', 'sokol-cctvg') and re.fullmatch(r'\d+\.\d+\.\d+', wer) and wer in os.path.basename(plik)
b = open(plik, 'rb').read(); assert b[:2] == b'MZ' and len(b) < 99_000_000, 'GitHub przyjmuje pliki do 100 MB'
os.makedirs(kat, exist_ok=True); l = json.load(open(spis)) if os.path.exists(spis) else []
nr = lambda x: tuple(map(int, x['wersja'].split('.')))
assert all(nr(x) < tuple(map(int, wer.split('.'))) for x in l if x['program'] == prog), 'ta albo nowsza wersja już jest wydana'
shutil.copy(plik, kat)
l.insert(0, dict(program=prog, wersja=wer, plik=os.path.basename(plik), bajty=len(b), sha256=hashlib.sha256(b).hexdigest(), data=datetime.datetime.now(datetime.timezone.utc).strftime('%Y-%m-%dT%H:%M:%SZ')))
for x in sorted((x for x in l if x['program'] == prog), key=nr, reverse=True)[2:]: l.remove(x); os.remove(os.path.join(kat, x['plik']))
json.dump(l, open(spis, 'w'), ensure_ascii=False, indent=1); print(prog, wer, len(b))
