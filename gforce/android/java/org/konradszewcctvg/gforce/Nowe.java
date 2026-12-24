package org.konradszewcctvg.gforce;

import android.app.Activity;
import android.app.Notification;
import android.app.NotificationManager;
import android.app.Service;
import android.content.Context;
import android.content.Intent;
import android.media.AudioAttributes;
import android.net.Uri;
import android.os.Build;
import android.os.Vibrator;
import java.lang.reflect.InvocationHandler;
import java.lang.reflect.Method;
import java.lang.reflect.Proxy;

/* loaded from: classes.dex */
final class Nowe {
    static final int DANE = 1;
    static final int KAMERA = 64;
    static final int LOKALIZACJA = 8;
    static final int SPECJALNA = 1073741824;

    private Nowe() {
    }

    static void kanal(Context context, String str, String str2, String str3, int i, Uri uri, AudioAttributes audioAttributes, long[] jArr) {
        try {
            Class<?> cls = Class.forName("android.app.NotificationChannel");
            Object newInstance = cls.getConstructor(String.class, CharSequence.class, Integer.TYPE).newInstance(str, str2, Integer.valueOf(i));
            cls.getMethod("setDescription", String.class).invoke(newInstance, str3);
            cls.getMethod("setSound", Uri.class, AudioAttributes.class).invoke(newInstance, uri, audioAttributes);
            Method method = cls.getMethod("enableVibration", Boolean.TYPE);
            Object[] objArr = new Object[DANE];
            objArr[0] = Boolean.valueOf(jArr != null);
            method.invoke(newInstance, objArr);
            if (jArr != null) {
                cls.getMethod("setVibrationPattern", long[].class).invoke(newInstance, jArr);
            }
            cls.getMethod("setLockscreenVisibility", Integer.TYPE).invoke(newInstance, 0);
            NotificationManager.class.getMethod("createNotificationChannel", cls).invoke(context.getSystemService("notification"), newInstance);
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }

    static boolean naWierzchu(Service service, Notification notification, int i) {
        if (Build.VERSION.SDK_INT < 29) {
            service.startForeground(DANE, notification);
            return true;
        }
        try {
            Service.class.getMethod("startForeground", Integer.TYPE, Notification.class, Integer.TYPE).invoke(service, Integer.valueOf(DANE), notification, Integer.valueOf(i));
            return true;
        } catch (Exception e) {
            return false;
        }
    }

    static void odrazu(Notification.Builder builder) {
        if (Build.VERSION.SDK_INT >= 31) {
            try {
                Notification.Builder.class.getMethod("setForegroundServiceBehavior", Integer.TYPE).invoke(builder, Integer.valueOf(DANE));
            } catch (Exception e) {
            }
        }
    }

    static boolean pelnyEkran(Context context) {
        if (Build.VERSION.SDK_INT < 34) {
            return true;
        }
        try {
            return ((Boolean) NotificationManager.class.getMethod("canUseFullScreenIntent", new Class[0]).invoke(context.getSystemService("notification"), new Object[0])).booleanValue();
        } catch (Exception e) {
            return true;
        }
    }

    static int podstawa() {
        return Build.VERSION.SDK_INT >= 34 ? SPECJALNA : DANE;
    }

    static Notification.Builder powiadomienie(Context context, String str) {
        try {
            return (Notification.Builder) Notification.Builder.class.getConstructor(Context.class, String.class).newInstance(context, str);
        } catch (Exception e) {
            return new Notification.Builder(context);
        }
    }

    static void uruchom(Context context, Intent intent) {
        try {
            Context.class.getMethod("startForegroundService", Intent.class).invoke(context, intent);
        } catch (Exception e) {
            try {
                context.startService(intent);
            } catch (IllegalStateException e2) {
            }
        }
    }

    static void wibruj(Vibrator vibrator, long[] jArr) {
        if (vibrator == null || !vibrator.hasVibrator()) {
            return;
        }
        vibrator.vibrate(jArr, -1);
    }

    static boolean wstecz(Activity activity, final Runnable runnable) {
        if (Build.VERSION.SDK_INT < 33) {
            return false;
        }
        try {
            Class<?> cls = Class.forName("android.window.OnBackInvokedCallback");
            Object newProxyInstance = Proxy.newProxyInstance(cls.getClassLoader(), new Class[]{cls}, new InvocationHandler() { // from class: org.konradszewcctvg.gforce.Nowe.1
                @Override // java.lang.reflect.InvocationHandler
                public Object invoke(Object obj, Method method, Object[] objArr) {
                    String name = method.getName();
                    if (name.equals("onBackInvoked")) {
                        runnable.run();
                    }
                    if (name.equals("hashCode")) {
                        return Integer.valueOf(System.identityHashCode(obj));
                    }
                    if (name.equals("equals")) {
                        return Boolean.valueOf(obj == objArr[0]);
                    }
                    if (name.equals("toString")) {
                        return "wstecz";
                    }
                    return null;
                }
            });
            Class.forName("android.window.OnBackInvokedDispatcher").getMethod("registerOnBackInvokedCallback", Integer.TYPE, cls).invoke(Activity.class.getMethod("getOnBackInvokedDispatcher", new Class[0]).invoke(activity, new Object[0]), 0, newProxyInstance);
            return true;
        } catch (Exception e) {
            return false;
        }
    }
}
