package org.konradszewcctvg.gforce;

/* loaded from: classes2.dex */
abstract class Zrodlo {
    volatile String blad = "";
    volatile String stan = "";

    Zrodlo() {
    }

    static void spij(long j) {
        try {
            Thread.sleep(j);
        } catch (InterruptedException e) {
            Thread.currentThread().interrupt();
        }
    }

    abstract byte[] jpeg(int i);

    int obrot() {
        return 0;
    }

    abstract void start() throws Exception;

    abstract void stop();
}
