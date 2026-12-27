package org.konradszewcctvg.gforce;

import java.io.IOException;

/**
 * Gogle na smartfon: odległości, soczewki i siatka korekcji. Wzory i znaczenie pól są takie jak w otwartym Google Cardboard SDK
 * (Apache 2.0), ale kod jest własny: SDK wymaga NDK albo Unity, a ta aplikacja jest w czystej Javie.
 */
final class VrOptyka {
    String nazwa;
    /** W metrach: ekran–soczewka, rozstaw soczewek, podstawka–soczewka. */
    float ekran, rozstaw, podstawka;
    /** 0 = telefon stoi na podstawce, 1 = na środku, 2 = od góry. */
    int uklad;
    /** Pole widzenia soczewki w stopniach: na zewnątrz, do środka, dół, góra. */
    final float[] pole = new float[4];
    float[] k;

    static final String[] LISTA = {"cardboard2", "cardboard1"};
    private static final double ST = Math.PI / 180;

    static VrOptyka zListy(String id) {
        if ("cardboard2".equals(id)) return nowa("Cardboard 2 (I/O 2015)", .039f, .064f, .035f, 0, 60, .34f, .55f);
        if ("cardboard1".equals(id)) return nowa("Cardboard 1 (I/O 2014)", .042f, .060f, .035f, 0, 40, .441f, .156f);
        return null;
    }

    private static VrOptyka nowa(String n, float e, float r, float p, int u, float f, float... k) {
        VrOptyka o = new VrOptyka();
        o.nazwa = n; o.ekran = e; o.rozstaw = r; o.podstawka = p; o.uklad = u; o.k = k;
        for (int i = 0; i < 4; i++) o.pole[i] = f;
        return o;
    }

    /** Kod QR producenta: https://google.com/cardboard/cfg?p=... (protobuf). Niczego nie pobiera z internetu. */
    static VrOptyka zKodu(String url) throws IOException {
        String u = url == null ? "" : url.trim().replaceFirst("^(?i)https?://(www\\.)?", "");
        if (u.equals("g.co/cardboard")) return zListy("cardboard1");
        if (!u.startsWith("google.com/cardboard/cfg?")) throw new IOException(u.startsWith("goo.gl/") ? "Ten kod to skrócony link, a nie sam profil. Wybierz gogle z listy." : "To nie jest kod z gogli na telefon.");
        int i = u.indexOf("p=");
        if (i < 0) throw new IOException("Kod z gogli jest niepełny.");
        byte[] d = Rdzen.zB64(u.substring(i + 2).split("[&#=]")[0]);
        VrOptyka o = nowa("Gogle z kodu QR", .042f, .060f, .035f, 0, 40, 0, 0);
        String prod = "", model = "";
        try {
            for (int p = 0; p < d.length; ) {
                int tag = d[p++] & 255, typ = tag & 7, pole = tag >> 3;
                if (typ == 5) {
                    float f = liczba(d, p); p += 4;
                    if (pole == 3) o.ekran = f; else if (pole == 4) o.rozstaw = f; else if (pole == 6) o.podstawka = f;
                } else if (typ == 2) {
                    int l = d[p++] & 255;
                    if (l > 127) { l = (l & 127) | (d[p++] & 255) << 7; }
                    if (p + l > d.length) throw new IOException();
                    if (pole == 1) prod = new String(d, p, l, Rdzen.UTF);
                    else if (pole == 2) model = new String(d, p, l, Rdzen.UTF);
                    else if (pole == 5) for (int q = 0; q < 4 && q < l / 4; q++) o.pole[q] = liczba(d, p + 4 * q);
                    else if (pole == 7) { o.k = new float[l / 4]; for (int q = 0; q < l / 4; q++) o.k[q] = liczba(d, p + 4 * q); }
                    p += l;
                } else if (typ == 0) {
                    long v = 0; int s = 0, b;
                    do { b = d[p++] & 255; v |= (long) (b & 127) << s; s += 7; } while (b > 127 && s < 64);
                    if (pole == 11) o.uklad = (int) v;
                } else if (typ == 1) p += 8;
                else throw new IOException();
            }
        } catch (IOException | RuntimeException e) {
            throw new IOException("Kod z gogli jest uszkodzony. Zeskanuj go jeszcze raz albo wybierz z listy.");
        }
        String n = (prod + " " + model).replaceAll("[^\\p{L}\\p{N} .,()/+-]", "").trim();
        if (n.length() > 0) o.nazwa = n.length() > 40 ? n.substring(0, 40) : n;
        if (!o.sensowna()) throw new IOException("Kod z gogli podaje niemożliwe wymiary. Wybierz gogle z listy.");
        return o;
    }

    private static float liczba(byte[] d, int p) {
        return Float.intBitsToFloat((d[p] & 255) | (d[p + 1] & 255) << 8 | (d[p + 2] & 255) << 16 | (d[p + 3] & 255) << 24);
    }

    boolean sensowna() {
        boolean ok = ekran > .015f && ekran < .12f && rozstaw > .045f && rozstaw < .085f && podstawka >= 0 && podstawka < .1f && uklad >= 0 && uklad < 3 && k.length <= 6;
        for (float f : pole) ok &= f >= 20 && f < 80;
        for (float f : k) ok &= f > -1.5f && f < 3;
        return ok;
    }

    String zapis() {
        StringBuilder s = new StringBuilder(nazwa.replace('|', ' ')).append('|').append(ekran).append('|').append(rozstaw).append('|').append(podstawka).append('|').append(uklad);
        for (float f : pole) s.append('|').append(f);
        for (float f : k) s.append('|').append(f);
        return s.toString();
    }

    static VrOptyka zZapisu(String z) {
        try {
            String[] c = z.split("\\|");
            VrOptyka o = new VrOptyka();
            o.nazwa = c[0]; o.ekran = Float.parseFloat(c[1]); o.rozstaw = Float.parseFloat(c[2]); o.podstawka = Float.parseFloat(c[3]); o.uklad = Integer.parseInt(c[4]);
            for (int i = 0; i < 4; i++) o.pole[i] = Float.parseFloat(c[5 + i]);
            o.k = new float[c.length - 9];
            for (int i = 0; i < o.k.length; i++) o.k[i] = Float.parseFloat(c[9 + i]);
            return o.sensowna() ? o : null;
        } catch (RuntimeException e) {
            return null;
        }
    }

    /** Promień w tangensach: gdzie soczewka pokaże punkt ekranu r. */
    double soczewka(double r) {
        double r2 = r * r, w = 0;
        for (int i = k.length - 1; i >= 0; i--) w = (w + k[i]) * r2;
        return r * (1 + w);
    }

    /** Odwrotność: gdzie narysować punkt, żeby oko zobaczyło go pod kątem r. */
    double odwrotnie(double r) {
        if (r == 0) return 0;
        double a = r / 2, b = r / 3, da = r - soczewka(a);
        for (int i = 0; i < 40 && Math.abs(b - a) > 1e-7; i++) {
            double db = r - soczewka(b), c = b - db * ((b - a) / (db - da));
            a = b; b = c; da = db;
        }
        return b;
    }

    /** Wysokość środka soczewki nad dolną krawędzią ekranu. */
    private float oko(float wys) { return uklad == 1 ? wys / 2 : uklad == 0 ? podstawka - .003f : wys - (podstawka - .003f); }

    /** Tangensy pola lewego oka: lewo, prawo, dół, góra. Prawe jest lustrzane. Nie więcej niż pokazuje soczewka i niż mieści ekran. */
    float[] tangensy(float szer, float wys) {
        double y = oko(wys);
        double[] ekr = {(szer - rozstaw) / 2, rozstaw / 2, y, wys - y};
        float[] t = new float[4];
        for (int i = 0; i < 4; i++) t[i] = (float) Math.min(soczewka(Math.max(.002, ekr[i]) / ekran), Math.tan(pole[i] * ST));
        return t;
    }

    static final int SIATKA = 24;

    /** Wierzchołki jednego oka: x, y na całym ekranie (−1..1), u, v w obrazie oka (0..1), jasność przy brzegu. */
    float[] siatka(boolean lewe, float szer, float wys) {
        float[] t = tangensy(szer, wys);
        double srodekX = lewe ? (szer - rozstaw) / 2 : (szer + rozstaw) / 2, srodekY = oko(wys);
        double l = lewe ? t[0] : t[1], p = lewe ? t[1] : t[0];
        float[] w = new float[(SIATKA + 1) * (SIATKA + 1) * 5];
        int i = 0;
        for (int y = 0; y <= SIATKA; y++) for (int x = 0; x <= SIATKA; x++) {
            double u = x / (double) SIATKA, v = y / (double) SIATKA, tx = -l + u * (l + p), ty = -t[2] + v * (t[2] + t[3]), r = Math.hypot(tx, ty), s = r == 0 ? 0 : odwrotnie(r) / r;
            w[i++] = (float) ((srodekX + tx * s * ekran) / szer * 2 - 1);
            w[i++] = (float) ((srodekY + ty * s * ekran) / wys * 2 - 1);
            w[i++] = (float) u;
            w[i++] = (float) v;
            w[i++] = x == 0 || y == 0 || x == SIATKA || y == SIATKA ? 0 : 1;
        }
        return w;
    }
}
