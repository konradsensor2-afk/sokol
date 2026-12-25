package pl.cctvg.sokol;

import android.content.Context;
import android.util.Base64;
import java.io.File;
import java.util.Collections;
import java.util.List;
import java.util.Map;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.TimeUnit;
import pl.cctvg.sokol.core.Engine;
import pl.cctvg.sokol.core.Json;

/* loaded from: classes.dex */
final class Core {
    private static Context app;
    static Engine engine;
    static ScheduledExecutorService net;
    /** Tylko dla SOS. Filmy, zdjęcia i przyciski nigdy nie zajmą tego wątku. */
    static ScheduledExecutorService sos;
    static volatile boolean sosRunning;
    /** Telefon ubił aplikację w trakcie udostępniania pozycji. */
    static volatile boolean broken;
    static volatile boolean serviceRunning;
    static volatile boolean visible;

    Core() {
    }

    static synchronized Engine get(Context context) {
        Engine engine2;
        synchronized (Core.class) {
            if (engine == null) {
                app = context.getApplicationContext();
                try {
                    Engine.wersja = app.getPackageManager().getPackageInfo(app.getPackageName(), 0).versionName;
                } catch (Exception e) {
                    Engine.wersja = "9999"; // nie wiadomo, co jest zainstalowane, więc nie proponujemy niczego
                }
                engine = new Engine(new File(app.getFilesDir(), "akcja"), new Engine.Base64Coder() { // from class: pl.cctvg.sokol.Core.1
                    @Override // pl.cctvg.sokol.core.Engine.Base64Coder
                    public String encode(byte[] bArr) {
                        return Base64.encodeToString(bArr, 2);
                    }
                });
                broken = engine.sharing();
                engine.setSharing(false);
                net = Executors.newScheduledThreadPool(3);
                sos = Executors.newSingleThreadScheduledExecutor();
                net.scheduleWithFixedDelay(new Runnable() { // from class: pl.cctvg.sokol.Core.2
                    @Override // java.lang.Runnable
                    public void run() {
                        try {
                            if (Core.visible || Core.serviceRunning || Core.sosRunning) {
                                Core.engine.sync();
                                List<Map<String, Object>> takeEvents = Core.engine.takeEvents();
                                if (Core.visible) {
                                    return;
                                }
                                Alerts.show(Core.app, takeEvents);
                            }
                        } catch (Throwable th) {
                        }
                    }
                }, 1L, 3L, TimeUnit.SECONDS);
                sos.scheduleWithFixedDelay(new Runnable() {
                    @Override
                    public void run() {
                        try {
                            Core.engine.sosNow();
                        } catch (Throwable th) {
                        }
                    }
                }, 1L, 1L, TimeUnit.SECONDS);
            }
            engine2 = engine;
        }
        return engine2;
    }

    /** Jednorazowa informacja, że pozycja przestała być wysyłana nie z woli użytkownika. */
    static void tellBroken(Context context) {
        if (broken && !serviceRunning) {
            broken = false;
            Alerts.show(context, Collections.singletonList(Json.map("title", "Pozycja nie jest już wysyłana", "text", "Telefon zatrzymał SOKOŁA w tle. Otwórz aplikację i włącz udostępnianie jeszcze raz.", "prio", true)));
        }
    }
}
