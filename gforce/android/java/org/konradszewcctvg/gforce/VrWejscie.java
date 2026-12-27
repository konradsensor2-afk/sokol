package org.konradszewcctvg.gforce;

import java.util.HashMap;
import java.util.Map;

/** Pad i prosty pilot: przyciski na czynności, strefa martwa, zatrzymanie ruchu po rozłączeniu. */
final class VrWejscie {
    static final String[] CZYNNOSCI = {"wybierz", "zamknij", "dziennik", "centruj"};
    static final String[] NAZWY = {"Otwórz / wybierz", "Zamknij kartę / menu", "Dziennik", "Wycentruj widok"};
    private static final float MARTWA = .18f;
    private final Map<Integer, String> mapa = new HashMap<Integer, String>();
    private float lx, ly, px, py;
    private boolean skok;
    private boolean pad;
    private int strzalki;

    VrWejscie(String zapis) {
        // kody z android.view.KeyEvent: A 96, B 97, X 99, Y 100, środek krzyżaka 23, Enter 66, spacja 62, Escape 111
        int[] k = {96, 97, 99, 100, 23, 66, 62, 111};
        int[] c = {0, 1, 2, 3, 0, 0, 0, 1};
        for (int i = 0; i < k.length; i++) mapa.put(k[i], CZYNNOSCI[c[i]]);
        if (zapis != null) for (String s : zapis.split(",")) {
            String[] x = s.split("=");
            if (x.length == 2 && x[1].matches("\\d{1,4}")) przypisz(x[0], Integer.parseInt(x[1]));
        }
    }

    /** Własny przycisk. Systemowe Wstecz (4), Home (3) i głośność (24, 25) zostają systemowe. */
    boolean przypisz(String czynnosc, int kod) {
        if (!wolno(kod)) return false;
        for (String c : CZYNNOSCI) if (c.equals(czynnosc)) { mapa.put(kod, c); return true; }
        return false;
    }

    static boolean wolno(int kod) { return kod > 0 && kod != 3 && kod != 4 && kod != 24 && kod != 25 && kod != 26 && (kod < 19 || kod > 22); }

    synchronized String przycisk(int kod) { return mapa.get(kod); }

    private static float martwa(float v) {
        float a = Math.abs(v);
        return !(a > MARTWA) ? 0 : Math.signum(v) * Math.min(1, (a - MARTWA) / (.95f - MARTWA));
    }

    synchronized void drazki(float a, float b, float c, float d) { lx = martwa(a); ly = martwa(b); px = martwa(c); py = martwa(d); }

    /** Krzyżak pilota: 19 góra, 20 dół, 21 lewo, 22 prawo. */
    synchronized boolean strzalka(int kod, boolean w) {
        if (kod < 19 || kod > 22) return false;
        int b = 1 << kod - 19;
        strzalki = w ? strzalki | b : strzalki & ~b;
        return true;
    }

    /** Rozłączenie, pauza, wyjście z okna: nic nie może dalej jechać. */
    synchronized void puscWszystko() { lx = ly = px = py = 0; strzalki = 0; skok = false; }

    synchronized void pad(boolean jest) { if (pad && !jest) puscWszystko(); pad = jest; }

    synchronized boolean pad() { return pad; }

    /** Przesuwanie mapy: x w prawo, y w dal. */
    synchronized float[] ruch() {
        float x = lx + ((strzalki & 8) != 0 ? .7f : 0) - ((strzalki & 4) != 0 ? .7f : 0), y = -ly + ((strzalki & 1) != 0 ? .7f : 0) - ((strzalki & 2) != 0 ? .7f : 0);
        return new float[]{Math.max(-1, Math.min(1, x)), Math.max(-1, Math.min(1, y))};
    }

    /** Skala: w górę przybliża. Gdy drążek idzie głównie na bok, to jest obrót, a nie skala. */
    synchronized float skala() { return Math.abs(py) > Math.abs(px) ? -py : 0; }

    /** Obrót stołu skokami: jeden ruch drążka to jeden skok. */
    synchronized int skok() {
        if (Math.abs(px) < .3f) { skok = false; return 0; }
        if (skok || Math.abs(px) < .6f || Math.abs(py) > Math.abs(px)) return 0;
        skok = true;
        return px > 0 ? 1 : -1;
    }
}
