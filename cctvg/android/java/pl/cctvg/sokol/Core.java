package pl.cctvg.sokol;

import android.content.Context;
import android.util.Base64;
import java.io.File;
import java.util.List;
import java.util.Map;
import java.util.concurrent.Executors;
import java.util.concurrent.ScheduledExecutorService;
import java.util.concurrent.TimeUnit;
import pl.cctvg.sokol.core.Engine;

/* loaded from: classes.dex */
final class Core {
    private static Context app;
    static Engine engine;
    static ScheduledExecutorService net;
    static volatile boolean serviceRunning;
    static volatile boolean visible;

    Core() {
    }

    static synchronized Engine get(Context context) {
        Engine engine2;
        synchronized (Core.class) {
            if (engine == null) {
                app = context.getApplicationContext();
                engine = new Engine(new File(app.getFilesDir(), "akcja"), new Engine.Base64Coder() { // from class: pl.cctvg.sokol.Core.1
                    @Override // pl.cctvg.sokol.core.Engine.Base64Coder
                    public String encode(byte[] bArr) {
                        return Base64.encodeToString(bArr, 2);
                    }
                });
                engine.setSharing(false);
                net = Executors.newScheduledThreadPool(2);
                net.scheduleWithFixedDelay(new Runnable() { // from class: pl.cctvg.sokol.Core.2
                    @Override // java.lang.Runnable
                    public void run() {
                        try {
                            if (Core.visible || Core.serviceRunning) {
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
                // SOS ma własny wątek: nie czeka na zdjęcia, filmy ani na odpowiedź serwera
                net.scheduleWithFixedDelay(new Runnable() {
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
}
