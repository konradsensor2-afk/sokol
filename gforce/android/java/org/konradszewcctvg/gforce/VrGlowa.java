package org.konradszewcctvg.gforce;

/** Ruch głowy w trzech osiach z czujnika obrotu (3DoF). Bez położenia w pokoju. Matematyka bez Androida, żeby dało się ją sprawdzić. */
final class VrGlowa {
    /** Wyprzedzenie: tyle mija od próbki do pokazania klatki. */
    private static final double NAPRZOD_S = .03;
    private final double[] q0 = {1, 0, 0, 0}, q1 = {1, 0, 0, 0};
    private long t0, t1;
    private int probek;
    private double azymut;
    private boolean srodek = true;
    /** Obrót palcem, gdy nie ma żyroskopu. W radianach: w lewo i w górę dodatnio. */
    private double reka, rekaGora;

    /** Kwaternion telefonu względem ziemi (x wschód, y północ, z góra). */
    synchronized void probka(float w, float x, float y, float z, long ns) {
        double d = Math.sqrt(w * w + x * x + y * y + z * z);
        if (!(d > .5 && d < 1.5) || ns <= t1) return;
        System.arraycopy(q1, 0, q0, 0, 4);
        t0 = t1;
        double s = q0[0] * w + q0[1] * x + q0[2] * y + q0[3] * z < 0 ? -1 / d : 1 / d;
        q1[0] = w * s; q1[1] = x * s; q1[2] = y * s; q1[3] = z * s;
        t1 = ns;
        probek++;
    }

    synchronized int probek() { return probek; }

    synchronized long ostatnia() { return t1; }

    /** Obecny kierunek patrzenia staje się przodem. Pochylenia nie rusza: poziom ma zostać poziomem. */
    synchronized void wycentruj() { srodek = true; reka = 0; rekaGora = 0; }

    synchronized void palec(double wLewo, double wGore) {
        reka += wLewo;
        rekaGora = Math.max(-1.3, Math.min(1.3, rekaGora + wGore));
    }

    private static double[] mnoz(double[] a, double[] b) {
        return new double[]{a[0] * b[0] - a[1] * b[1] - a[2] * b[2] - a[3] * b[3], a[0] * b[1] + a[1] * b[0] + a[2] * b[3] - a[3] * b[2], a[0] * b[2] - a[1] * b[3] + a[2] * b[0] + a[3] * b[1], a[0] * b[3] + a[1] * b[2] - a[2] * b[1] + a[3] * b[0]};
    }

    private double[] przewidz(long teraz) {
        double dt = (t1 - t0) / 1e9;
        if (t0 == 0 || dt <= 0 || dt > .1) return q1;
        double[] d = mnoz(q1, new double[]{q0[0], -q0[1], -q0[2], -q0[3]});
        double s = Math.sqrt(d[1] * d[1] + d[2] * d[2] + d[3] * d[3]);
        if (s < 1e-9) return q1;
        double kat = 2 * Math.atan2(s, d[0]), ile = Math.min(.06, Math.max(0, (teraz - t1) / 1e9) + NAPRZOD_S) / dt;
        kat = Math.max(-.35, Math.min(.35, kat * ile));
        double h = Math.sin(kat / 2) / s;
        return mnoz(new double[]{Math.cos(kat / 2), d[1] * h, d[2] * h, d[3] * h}, q1);
    }

    /**
     * Macierz głowa→świat 3×3 wierszami. Świat gogli: x w prawo, y w górę, przód to −z.
     * @param obrot obrót ekranu z Display.getRotation(): 0, 1 (90°), 2, 3 (270°)
     */
    synchronized double[] macierz(int obrot, long teraz) {
        double[] m;
        if (probek > 0) {
            double[] q = przewidz(teraz);
            double w = q[0], x = q[1], y = q[2], z = q[3];
            // telefon → ziemia
            double[] r = {1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w), 2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w), 2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)};
            // osie ekranu wyrażone w osiach telefonu
            double[][] os = {{1, 0, 0, 1}, {0, 1, -1, 0}, {-1, 0, 0, -1}, {0, -1, 1, 0}};
            double[] o = os[obrot & 3];
            m = new double[9];
            for (int i = 0; i < 3; i++) {
                double a = r[i * 3] * o[0] + r[i * 3 + 1] * o[1], b = r[i * 3] * o[2] + r[i * 3 + 1] * o[3], c = r[i * 3 + 2];
                // ziemia (wschód, północ, góra) → świat gogli (prawo, góra, do tyłu)
                int g = i == 0 ? 0 : i == 1 ? 2 : 1;
                double zn = i == 1 ? -1 : 1;
                m[g * 3] = zn * a; m[g * 3 + 1] = zn * b; m[g * 3 + 2] = zn * c;
            }
            if (srodek) {
                // przód głowy to −z; gdy patrzy prawie pionowo, kierunek bierzemy z góry głowy
                double fx = -m[2], fz = -m[8];
                if (Math.hypot(fx, fz) < .3) { double zn2 = -m[5] > 0 ? -1 : 1; fx = zn2 * m[1]; fz = zn2 * m[7]; }
                azymut = Math.atan2(-fx, -fz);
                srodek = false;
            }
            m = razy(obrotY(-azymut), m);
        } else {
            m = razy(new double[]{1, 0, 0, 0, 1, 0, 0, 0, 1}, obrotX(rekaGora));
        }
        return razy(obrotY(reka), m);
    }

    static double[] obrotY(double a) { double c = Math.cos(a), s = Math.sin(a); return new double[]{c, 0, s, 0, 1, 0, -s, 0, c}; }

    static double[] obrotX(double a) { double c = Math.cos(a), s = Math.sin(a); return new double[]{1, 0, 0, 0, c, -s, 0, s, c}; }

    static double[] razy(double[] a, double[] b) {
        double[] w = new double[9];
        for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) w[i * 3 + j] = a[i * 3] * b[j] + a[i * 3 + 1] * b[3 + j] + a[i * 3 + 2] * b[6 + j];
        return w;
    }
}
