package pl.cctvg.sokol;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.content.pm.ServiceInfo;
import android.net.Uri;
import android.os.Build;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import pl.cctvg.sokol.core.Engine;

/** Pilnuje SOS przy zgaszonym ekranie: ponawia, aż dotrze, i czeka na potwierdzenie dowódcy. */
public class SosService extends Service {
    private static final int NOTE = 2;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private Engine engine;
    private PowerManager.WakeLock lock;
    private int shown;
    private final Runnable watch = new Runnable() {
        @Override
        public void run() {
            int state = SosService.this.engine.sosState();
            if (state == 0) {
                SosService.this.stopSelf();
                return;
            }
            if (state != SosService.this.shown) {
                SosService.this.shown = state;
                ((NotificationManager) getSystemService(Context.NOTIFICATION_SERVICE)).notify(NOTE, notification(state));
            }
            SosService.this.handler.postDelayed(this, 1000L);
        }
    };

    static void start(Context context) {
        SendJob.schedule(context);
        try {
            context.startForegroundService(new Intent(context, SosService.class));
        } catch (RuntimeException e) {
            // system nie pozwolił na usługę: SOS pilnuje SendJob
        }
    }

    private Notification notification(int state) {
        Alerts.channel((NotificationManager) getSystemService(Context.NOTIFICATION_SERVICE), "sos", "Wysyłanie SOS", 3);
        Notification.Builder b = new Notification.Builder(this, "sos");
        if (Build.VERSION.SDK_INT >= 31) {
            b.setForegroundServiceBehavior(Notification.FOREGROUND_SERVICE_IMMEDIATE);
        }
        String text = state == 1 ? "Ponawiam, aż się uda. Jeśli możesz, zadzwoń pod 112." : "Czekam na potwierdzenie dowódcy.";
        return b.setSmallIcon(R.drawable.stat).setContentTitle(state == 1 ? "SOS jeszcze nie dotarł do sztabu" : "SOS dotarł do sztabu").setContentText(text).setStyle(new Notification.BigTextStyle().bigText(text)).setOngoing(true).setOnlyAlertOnce(true).setCategory(Notification.CATEGORY_ALARM).setVisibility(Notification.VISIBILITY_PUBLIC)
                .setContentIntent(PendingIntent.getActivity(this, 0, new Intent(this, MainActivity.class), PendingIntent.FLAG_IMMUTABLE))
                .addAction(new Notification.Action.Builder(null, "Zadzwoń 112", PendingIntent.getActivity(this, 2, new Intent(Intent.ACTION_DIAL, Uri.parse("tel:112")), PendingIntent.FLAG_IMMUTABLE)).build()).build();
    }

    @Override
    public void onCreate() {
        super.onCreate();
        this.engine = Core.get(this);
    }

    @Override
    public int onStartCommand(Intent intent, int flags, int startId) {
        int state = this.engine.sosState();
        try {
            this.shown = state == 0 ? 1 : state;
            if (Build.VERSION.SDK_INT >= 34) {
                startForeground(NOTE, notification(this.shown), ServiceInfo.FOREGROUND_SERVICE_TYPE_SPECIAL_USE);
            } else {
                startForeground(NOTE, notification(this.shown));
            }
        } catch (RuntimeException e) {
            stopSelf();
            return START_NOT_STICKY;
        }
        if (state == 0) {
            stopSelf();
            return START_NOT_STICKY;
        }
        Core.sosRunning = true;
        if (this.lock == null) {
            this.lock = ((PowerManager) getSystemService(Context.POWER_SERVICE)).newWakeLock(PowerManager.PARTIAL_WAKE_LOCK, "sokol:sos");
            this.lock.setReferenceCounted(false);
        }
        this.lock.acquire(43200000L);
        this.handler.removeCallbacks(this.watch);
        this.handler.postDelayed(this.watch, 1000L);
        return START_STICKY;
    }

    @Override
    public void onDestroy() {
        this.handler.removeCallbacks(this.watch);
        Core.sosRunning = false;
        if (this.lock != null && this.lock.isHeld()) {
            this.lock.release();
        }
        super.onDestroy();
    }

    @Override
    public IBinder onBind(Intent intent) {
        return null;
    }
}
