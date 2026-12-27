# jeden plik do wysłania: three.js w środku, działa bez internetu
import re,subprocess,pathlib,os
os.chdir(os.path.dirname(os.path.abspath(__file__)))
s=pathlib.Path('index.html').read_text(encoding='utf-8')
m=re.search(r'<script type="importmap">.*?</script>\s*<script type="module">(.*?)</script>',s,re.S)
pathlib.Path('wejscie.mjs').write_text(m[1],encoding='utf-8')
subprocess.run(['node','-e',"require('esbuild').buildSync({entryPoints:['wejscie.mjs'],bundle:true,minify:true,format:'esm',charset:'utf8',legalComments:'inline',logLevel:'warning',outfile:'paczka.js'})"],check=True)
j=pathlib.Path('paczka.js').read_text(encoding='utf-8').replace('</script','<\\/script')
s=s[:m.start()]+'<!-- three.js: licencja MIT, © three.js authors. Mapa: © autorzy OpenStreetMap (ODbL). -->\n<script type="module">'+j+'</script>'+s[m.end():]
s=re.sub(r'<meta name="claude:search".*?>\n?','',s)
pathlib.Path('Sokol-G-Force-symulacja-VR.html').write_text(s,encoding='utf-8')
