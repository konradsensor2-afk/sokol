package org.konradszewcctvg.gforce;

import android.app.PendingIntent;
import android.content.Intent;
import android.content.pm.PackageInfo;
import android.content.pm.PackageInstaller;
import android.net.Uri;
import android.os.Build;
import android.provider.Settings;
import java.io.File;
import java.io.FileOutputStream;
import java.io.IOException;
import java.io.OutputStream;
import java.util.concurrent.atomic.AtomicBoolean;
import org.json.JSONObject;

/** Aktualizacja aplikacji z własnego sztabu. Działa bez internetu; instalację zawsze zatwierdza człowiek w oknie Androida. */
final class Aktualizacja {
    static final String WYNIK = "org.konradszewcctvg.gforce.INSTALACJA";
    private static final AtomicBoolean trwa = new AtomicBoolean();

    static void zacznij(final Glowna g, final Rdzen r) {
        final Usluga u = Usluga.ja;
        if (u != null && u.wAkcji()) {
            g.komunikat("Trwa operacja. Zaktualizujesz po jej zakończeniu.");
            return;
        }
        if (!g.getPackageManager().canRequestPackageInstalls()) {
            g.komunikat("Pozwól tej aplikacji instalować aktualizacje, wróć i naciśnij jeszcze raz.");
            try {
                g.startActivity(new Intent(Settings.ACTION_MANAGE_UNKNOWN_APP_SOURCES, Uri.parse("package:" + g.getPackageName())));
            } catch (RuntimeException e) {
                g.komunikat("Włącz w ustawieniach telefonu instalowanie nieznanych aplikacji dla Sokoła.");
            }
            return;
        }
        if (!trwa.compareAndSet(false, true)) {
            return;
        }
        g.komunikat("Pobieram nową wersję ze sztabu.");
        new Thread(() -> {
            try {
                instaluj(g, r.nowaAplikacja());
            } catch (IOException | RuntimeException e) {
                g.komunikat(e instanceof IOException ? Rdzen.opis(e) : "Nie udało się zainstalować aktualizacji.");
            } finally {
                trwa.set(false);
            }
        }, "gf-aktualizacja").start();
    }

    private static void instaluj(Glowna g, byte[] apk) throws IOException {
        File f = new File(g.getCacheDir(), "nowa.apk");
        try {
            try (OutputStream o = new FileOutputStream(f)) {
                o.write(apk);
            }
            PackageInfo n = g.getPackageManager().getPackageArchiveInfo(f.getPath(), 0);
            int moja;
            try {
                moja = g.getPackageManager().getPackageInfo(g.getPackageName(), 0).versionCode;
            } catch (android.content.pm.PackageManager.NameNotFoundException e) {
                throw new IllegalStateException(e);
            }
            if (n == null || !g.getPackageName().equals(n.packageName) || n.versionCode <= moja) {
                throw new IOException("Sztab nie ma nowszej aplikacji.");
            }
        } finally {
            f.delete();
        }
        PackageInstaller p = g.getPackageManager().getPackageInstaller();
        PackageInstaller.SessionParams s = new PackageInstaller.SessionParams(PackageInstaller.SessionParams.MODE_FULL_INSTALL);
        s.setAppPackageName(g.getPackageName());
        s.setSize(apk.length);
        int id = p.createSession(s);
        try (PackageInstaller.Session x = p.openSession(id)) {
            try (OutputStream o = x.openWrite("sokol", 0, apk.length)) {
                o.write(apk);
                x.fsync(o);
            }
            // system dopisuje wynik do tego zamiaru, dlatego od Androida 12 musi być zmienny
            int flagi = PendingIntent.FLAG_UPDATE_CURRENT | (Build.VERSION.SDK_INT >= 31 ? PendingIntent.FLAG_MUTABLE : 0);
            x.commit(PendingIntent.getActivity(g, id, new Intent(g, Glowna.class).setAction(WYNIK), flagi).getIntentSender());
        }
    }

    static void wynik(Glowna g, Intent i) {
        int st = i.getIntExtra(PackageInstaller.EXTRA_STATUS, PackageInstaller.STATUS_FAILURE);
        if (st == PackageInstaller.STATUS_PENDING_USER_ACTION) {
            Intent o = i.getParcelableExtra(Intent.EXTRA_INTENT);
            if (o != null) {
                g.startActivity(o);
            }
        } else if (st == PackageInstaller.STATUS_FAILURE_CONFLICT || st == PackageInstaller.STATUS_FAILURE_INCOMPATIBLE) {
            g.komunikat("Nowa wersja ma inny podpis albo nie pasuje do telefonu. Powiedz o tym w sztabie.");
        } else if (st == PackageInstaller.STATUS_FAILURE_STORAGE) {
            g.komunikat("Za mało miejsca w telefonie.");
        } else if (st != PackageInstaller.STATUS_SUCCESS && st != PackageInstaller.STATUS_FAILURE_ABORTED) {
            g.komunikat("Aktualizacja się nie udała. Stara wersja działa dalej.");
        }
    }

    private Aktualizacja() {
    }
}
