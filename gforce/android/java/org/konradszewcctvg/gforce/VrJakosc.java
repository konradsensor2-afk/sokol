package org.konradszewcctvg.gforce;

import java.util.Arrays;

/** Pomiar klatek i dobór ostrości. Przy przeciążeniu spada rozdzielczość oka, a nie ostrzeżenia ani czas danych. */
final class VrJakosc {
    static final float[] STOPNIE = {1f, .85f, .7f, .55f};
    private final float[] ms = new float[600];
    private int ile, poz, zleSek, dobreSek, wSek, zlychWSek;
    private long ost, sekOd;
    private int stopien;
    long klatek, przerw;

    /** @return true, gdy trzeba zmienić rozdzielczość */
    synchronized boolean klatka(long ns) {
        if (ost == 0) { ost = ns; sekOd = ns; return false; }
        float d = (ns - ost) / 1e6f;
        ost = ns;
        if (d <= 0 || d > 1000) { sekOd = ns; wSek = zlychWSek = 0; return false; } // pauza, a nie powolna klatka
        ms[poz] = d; poz = (poz + 1) % ms.length; ile = Math.min(ms.length, ile + 1);
        klatek++;
        if (d > 50) przerw++;
        wSek++;
        if (d > 21) zlychWSek++;
        if (ns - sekOd < 1000000000L) return false;
        boolean zla = zlychWSek * 5 > wSek;
        sekOd = ns; wSek = zlychWSek = 0;
        zleSek = zla ? zleSek + 1 : 0;
        dobreSek = zla ? 0 : dobreSek + 1;
        if (zleSek >= 3 && stopien < STOPNIE.length - 1) { stopien++; zleSek = 0; dobreSek = 0; return true; }
        // wraca wyżej dopiero po dłuższym spokoju, żeby obraz nie skakał
        if (dobreSek >= 60 && stopien > 0) { stopien--; dobreSek = 0; return true; }
        return false;
    }

    synchronized void pauza() { ost = 0; }
    synchronized float skala() { return STOPNIE[stopien]; }

    /** Średnia liczba klatek, czas 95% klatek, najdłuższa. */
    synchronized float[] wynik() {
        if (ile == 0) return new float[]{0, 0, 0};
        float[] a = Arrays.copyOf(ms, ile);
        Arrays.sort(a);
        float s = 0;
        for (float x : a) s += x;
        return new float[]{1000 * ile / s, a[(int) (ile * .95f)], a[ile - 1]};
    }
}
