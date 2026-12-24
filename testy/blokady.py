#!/usr/bin/env python3
"""Szuka operacji blokujących (sieć, pliki, czekanie) wykonywanych pod blokadą synchronized. Użycie: blokady.py plik.java..."""
import re, sys
NET = re.compile(r'\b(Net\.(call|put|look|get)\w*|sync\(\)|syncOp\(\)|submitLocal\(|accountSync\(\)|signedIn\(|localSync\(\)|\w*[sS]can\(|search\(\)|pbkdf2\w*\(|Thread\.sleep|\.wyslij\(|\.zapytaj\(|\.post\(|\.connect\(|getResponseCode|getInputStream|getOutputStream|\.accept\(\)|\.receive\(|\.join\()')
ile = 0
for f in sys.argv[1:]:
    met, stos, gl = '', [], 0
    for nr, l in enumerate(open(f), 1):
        k = re.sub(r'"(\\.|[^"\\])*"', '""', l.split('//')[0])
        m = re.match(r'    (?:public|private|protected|static|final|synchronized|\w[\w<>\[\], .?]*)\s+.*?(\w+)\([^;]*\{\s*$', k)
        if m and gl <= 1:
            met = m.group(1)
            if re.search(r'\bsynchronized\b', k.split('(')[0]): stos.append((gl, 'metoda'))
        s = re.search(r'\bsynchronized \((.*)\) \{', k)
        if s: stos.append((gl, s.group(1)))
        elif stos and NET.search(k) and not m:
            print(f"{f.split('/')[-1]}:{nr} {met} [pod: {', '.join(x[1] for x in stos)}] {l.strip()[:110]}"); ile += 1
        gl += k.count('{') - k.count('}')
        while stos and gl <= stos[-1][0]: stos.pop()
print(ile, 'miejsc')
