import base64
b=lambda p:base64.b64encode(open(p,'rb').read()).decode();Z='../../windows/pulpit/zasoby/'
s=open('symulacja.html').read()
for k,v in{'@B5':Z+'barlow-500.ttf','@B7':Z+'barlow-700.ttf','@BO':Z+'blackops.ttf','@MAPA':'mapa.jpg'}.items(): s=s.replace(k,b(v))
open('index.html','w').write(s)
