# jeden plik do wysłania: three.js w środku, działa bez internetu
import re,subprocess,pathlib
s=pathlib.Path('index.html').read_text()
m=re.search(r'<script type="importmap">.*?</script>\s*<script type="module">(.*?)</script>',s,re.S)
pathlib.Path('wejscie.mjs').write_text(m[1])
subprocess.run(['npx','esbuild','wejscie.mjs','--bundle','--minify','--format=esm','--charset=utf8','--legal-comments=inline','--log-level=warning','--outfile=paczka.js'],check=True)
j=pathlib.Path('paczka.js').read_text().replace('</script','<\\/script')
s=s[:m.start()]+'<!-- three.js: licencja MIT, © three.js authors. Mapa: © autorzy OpenStreetMap (ODbL). -->\n<script type="module">'+j+'</script>'+s[m.end():]
s=re.sub(r'<meta name="claude:search".*?>\n?','',s)
pathlib.Path('Sokol-G-Force-symulacja-VR.html').write_text(s)
