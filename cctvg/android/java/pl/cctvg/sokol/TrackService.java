package pl.cctvg.sokol;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.app.Service;
import android.content.Intent;
import android.location.Location;
import android.location.LocationListener;
import android.location.LocationManager;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.IBinder;
import android.os.Looper;
import android.os.PowerManager;
import pl.cctvg.sokol.core.Engine;

/* loaded from: classes.dex */
public class TrackService extends Service implements LocationListener {
    static final String STOP = "pl.cctvg.sokol.STOP";
    private Engine engine;
    private LocationManager lm;
    private PowerManager.WakeLock lock;
    private final Handler handler = new Handler(Looper.getMainLooper());
    private final Runnable watch = new Runnable() { // from class: pl.cctvg.sokol.TrackService.1
        @Override // java.lang.Runnable
        public void run() {
            if (TrackService.this.engine.sharing()) {
                TrackService.this.handler.postDelayed(this, 3000L);
            } else {
                TrackService.this.stopSelf();
            }
        }
    };

    private Notification notification() {
        Notification.Builder builder = new Notification.Builder(this);
        if (Build.VERSION.SDK_INT >= 26) {
            try {
                Class<?> cls = Class.forName("android.app.NotificationChannel");
                NotificationManager.class.getMethod("createNotificationChannel", cls).invoke(getSystemService("notification"), cls.getConstructor(String.class, CharSequence.class, Integer.TYPE).newInstance("gps", "Udostępnianie pozycji", 2));
                Notification.Builder.class.getMethod("setChannelId", String.class).invoke(builder, "gps");
            } catch (Exception e) {
                throw new IllegalStateException(e);
            }
        }
        if (Build.VERSION.SDK_INT >= 31) {
            try {
                Notification.Builder.class.getMethod("setForegroundServiceBehavior", Integer.TYPE).invoke(builder, 1);
            } catch (Exception e2) {
            }
        }
        return builder.setSmallIcon(R.drawable.stat).setContentTitle("SOKÓŁ: udostępniasz pozycję").setContentText("Dowódca akcji widzi Twoją lokalizację.").setOngoing(true).setContentIntent(PendingIntent.getActivity(this, 0, new Intent(this, (Class<?>) MainActivity.class), 67108864)).addAction(new Notification.Action.Builder(0, "Zatrzymaj", PendingIntent.getService(this, 1, new Intent(this, (Class<?>) TrackService.class).setAction(STOP), 201326592)).build()).build();
    }

    @Override // android.app.Service
    public IBinder onBind(Intent intent) {
        return null;
    }

    @Override // android.app.Service
    public void onCreate() {
        super.onCreate();
        this.engine = Core.get(this);
    }

    @Override // android.app.Service
    public void onDestroy() {
        this.handler.removeCallbacks(this.watch);
        if (this.lm != null) {
            this.lm.removeUpdates(this);
        }
        if (this.lock != null && this.lock.isHeld()) {
            this.lock.release();
        }
        Core.serviceRunning = false;
        this.engine.setSharing(false);
        if (!Core.visible && this.engine.hasPending()) {
            SendJob.schedule(this);
        }
        super.onDestroy();
    }

    @Override // android.location.LocationListener
    public void onLocationChanged(Location location) {
        this.engine.addPoint(System.currentTimeMillis(), location.getLatitude(), location.getLongitude(), location.hasAccuracy() ? location.getAccuracy() : 999.0d, location.hasSpeed() ? location.getSpeed() : 0.0d, location.hasBearing() ? Double.valueOf(location.getBearing()) : null);
    }

    @Override // android.location.LocationListener
    public void onProviderDisabled(String str) {
    }

    @Override // android.location.LocationListener
    public void onProviderEnabled(String str) {
    }

    @Override // android.app.Service
    public int onStartCommand(Intent intent, int i, int i2) {
        if (intent == null ? !Core.broken : STOP.equals(intent.getAction())) {
            this.engine.setSharing(false);
            stopSelf();
        } else {
            try {
                startForeground(1, notification());
                if (checkSelfPermission("android.permission.ACCESS_FINE_LOCATION") != 0) {
                    this.engine.setSharing(false);
                    stopSelf();
                } else if (this.lm == null) {
                    this.engine.setSharing(true);
                    Core.serviceRunning = true;
                    Core.broken = false;
                    this.lm = (LocationManager) getSystemService("location");
                    try {
                        this.lm.requestLocationUpdates("gps", 3000L, 0.0f, this, Looper.getMainLooper());
                    } catch (IllegalArgumentException e) {
                        this.lm.requestLocationUpdates("network", 3000L, 0.0f, this, Looper.getMainLooper());
                    }
                    this.lock = ((PowerManager) getSystemService("power")).newWakeLock(1, "sokol:gps");
                    this.lock.acquire(43200000L);
                    this.handler.postDelayed(this.watch, 3000L);
                }
            } catch (RuntimeException e2) {
                this.engine.setSharing(false);
                stopSelf();
                if (intent == null) {
                    Core.tellBroken(this);
                }
            }
        }
        // gdy system ubije aplikację w trakcie akcji, ma ją uruchomić ponownie
        return Core.serviceRunning ? START_STICKY : START_NOT_STICKY;
    }

    @Override // android.location.LocationListener
    public void onStatusChanged(String str, int i, Bundle bundle) {
    }
}
