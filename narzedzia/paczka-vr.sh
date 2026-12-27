#!/bin/bash
# paczka modułu VR do dalszej pracy: narzedzia/paczka-vr.sh GOTOWA-SYMULACJA.html WYNIK.zip (bierze to, co jest w commicie)
set -e; cd "$(dirname "$0")/.."; V12=${V12:-origin/gforce/straznik-polaczenia-1.4.2}; W=$(realpath -m "$2"); T=$(mktemp -d); K=$T/Sokol-G-Force-modul-VR; mkdir -p $K/gotowe
git archive HEAD gforce/vr testy/vr-krok testy/vr-gforce.test.js narzedzia/modul-vr.py gforce/windows/wspolne/VrKrok.cs gforce/windows/pulpit/GForce/VrW.cs gforce/windows/usluga/GForce.Usluga/Vr{,Modul,Widok}.cs gforce/windows/pulpit/zasoby/{barlow-500,barlow-700,blackops}.ttf | tar x -C $K
mv $K/gforce/vr/CZYTAJ.md $K/; cp "$1" $K/gotowe/Sokol-G-Force-symulacja-VR.html
git diff --binary $V12 HEAD > $K/zmiany-wzgledem-V12.patch
rm -f "$W"; (cd $T && zip -qr "$W" Sokol-G-Force-modul-VR); rm -r "$T"
