package org.konradszewcctvg.gforce;

import android.content.Context;
import android.net.ConnectivityManager;
import android.net.NetworkInfo;

/* loaded from: classes2.dex */
final class Obraz {
    private final Context c;
    private volatile boolean dziala;
    private volatile byte[] ost;
    private final Rdzen r;
    final String rodzaj;
    private long start;
    private final Zrodlo z;

    Obraz(Context context, Rdzen rdzen, String str, Zrodlo zrodlo) {
        this.c = context;
        this.r = rdzen;
        this.rodzaj = str;
        this.z = zrodlo;
    }

    public void petla() {
        int jakosc = 45;
        int bledy = 0;
        long wyslano = 0;
        while (this.dziala) {
            byte[] klatka = null;
            try {
                klatka = this.z.jpeg(jakosc);
            } catch (RuntimeException e) {
            }
            long teraz = System.currentTimeMillis();
            if (klatka == null) {
                if (this.ost == null || teraz - wyslano < 2000 || !(this.z instanceof ZEkran)) {
                    Zrodlo.spij(30L);
                    continue;
                }
                klatka = this.ost;
            }
            this.ost = klatka;
            try {
                int odp = this.r.klatka(klatka, this.z.obrot());
                wyslano = System.currentTimeMillis();
                long trwalo = wyslano - teraz;
                if (trwalo > 700 && jakosc > 15) {
                    jakosc -= 5;
                } else if (trwalo < 250 && jakosc < (wifi() ? 70 : 50)) {
                    jakosc += 2;
                }
                bledy = 0;
                Zrodlo.spij(odp == 2 ? Math.max(5L, 100 - trwalo) : odp == 1 ? 3000L : 1500L);
            } catch (Exception e) {
                Zrodlo.spij(Math.min(10000, 1000 << Math.min(bledy, 4)));
                bledy++;
            }
        }
    }

    private boolean wifi() {
        NetworkInfo activeNetworkInfo = ((ConnectivityManager) this.c.getSystemService("connectivity")).getActiveNetworkInfo();
        return activeNetworkInfo != null && activeNetworkInfo.getType() == 1;
    }

    String blad() {
        return this.z.blad;
    }

    long dziala() {
        return System.currentTimeMillis() - this.start;
    }

    byte[] klatka() {
        return this.ost;
    }

    int obrot() {
        return this.z.obrot();
    }

    String stan() {
        return this.z.stan;
    }

    void start() {
        this.start = System.currentTimeMillis();
        this.dziala = true;
        try {
            this.z.start();
            new Thread(new Runnable() { // from class: org.konradszewcctvg.gforce.Obraz.1
                @Override // java.lang.Runnable
                public void run() {
                    Obraz.this.petla();
                }
            }, "gf-obraz").start();
        } catch (Exception e) {
            if (this.z.blad.length() == 0) {
                this.z.blad = "Nie udało się włączyć obrazu.";
            }
            this.z.stop();
        }
    }

    void stop() {
        this.dziala = false;
        this.z.stop();
    }
}
