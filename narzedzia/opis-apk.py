# Robi opis obok podpisanego APK. Po nim sztab wie, co wydaje, a telefony widzą nowszą wersję. Użycie: python3 narzedzia/opis-apk.py plik.apk
import hashlib, json, re, subprocess, sys
f = sys.argv[1]; b = open(f, 'rb').read(); t = subprocess.run(['aapt2', 'dump', 'badging', f], capture_output=True, text=True).stdout
m = re.search(r"name='org\.konradszewcctvg\.gforce' versionCode='(\d+)' versionName='([\d.]+)'", t); assert m, 'to nie jest aplikacja G-Force'
json.dump(dict(kod=int(m[1]), nazwa=m[2], sha256=hashlib.sha256(b).hexdigest(), bajty=len(b)), open(f[:-4] + '.json', 'w')); print(open(f[:-4] + '.json').read())
