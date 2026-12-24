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

    /* JADX INFO: Access modifiers changed from: private */
    /* JADX WARN: Can't wrap try/catch for region: R(18:4|5|6|7|(1:60)(2:9|(3:56|57|35)(2:15|16))|17|18|19|20|(2:44|(3:46|(1:48)(1:51)|(1:50)))(1:24)|25|(3:27|28|29)(2:40|(1:42)(1:43))|30|32|33|34|35|2) */
    /* JADX WARN: Code restructure failed: missing block: B:54:0x0083, code lost:
    
        r5 = r2;
     */
    /*
        Code decompiled incorrectly, please refer to instructions dump.
    */
    public void petla() {
        long j;
        int i = 45;
        long j2 = 0;
        int i2 = 0;
        while (this.dziala) {
            byte[] bArr = null;
            try {
                bArr = this.z.jpeg(i);
            } catch (RuntimeException e) {
            }
            long currentTimeMillis = System.currentTimeMillis();
            if (bArr == null) {
                if (this.ost == null || currentTimeMillis - j2 < 2000 || !(this.z instanceof ZEkran)) {
                    Zrodlo.spij(30L);
                } else {
                    bArr = this.ost;
                }
            }
            this.ost = bArr;
            int klatka = this.r.klatka(bArr, this.z.obrot());
            j2 = System.currentTimeMillis();
            long j3 = j2 - currentTimeMillis;
            if (j3 > 700 && i > 15) {
                i -= 5;
            } else if (j3 < 250) {
                if (i < (wifi() ? 70 : 50)) {
                    i += 2;
                }
            }
            if (klatka == 2) {
                try {
                    j = Math.max(5L, 100 - j3);
                } catch (Exception e2) {
                    int i3 = 0;
                    i2 = i3 + 1;
                    Zrodlo.spij(Math.min(10000, 1000 << Math.min(i3, 4)));
                }
            } else {
                j = klatka == 1 ? 3000L : 1500L;
            }
            Zrodlo.spij(j);
            i2 = 0;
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
