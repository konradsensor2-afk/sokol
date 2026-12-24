package pl.cctvg.sokol;

import android.app.Notification;
import android.app.NotificationManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.os.Build;
import java.util.List;
import java.util.Map;
import pl.cctvg.sokol.core.Json;

/* loaded from: classes.dex */
final class Alerts {
    private static int next = 100;

    Alerts() {
    }

    static void builderChannel(Notification.Builder builder, String str) {
        if (Build.VERSION.SDK_INT < 26) {
            return;
        }
        try {
            Notification.Builder.class.getMethod("setChannelId", String.class).invoke(builder, str);
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }

    static void channel(NotificationManager notificationManager, String str, String str2, int i) {
        if (Build.VERSION.SDK_INT < 26) {
            return;
        }
        try {
            Class<?> cls = Class.forName("android.app.NotificationChannel");
            NotificationManager.class.getMethod("createNotificationChannel", cls).invoke(notificationManager, cls.getConstructor(String.class, CharSequence.class, Integer.TYPE).newInstance(str, str2, Integer.valueOf(i)));
        } catch (Exception e) {
            throw new IllegalStateException(e);
        }
    }

    static void show(Context context, List<Map<String, Object>> list) {
        if (list.isEmpty()) {
            return;
        }
        if (Build.VERSION.SDK_INT < 33 || context.checkSelfPermission("android.permission.POST_NOTIFICATIONS") == 0) {
            NotificationManager notificationManager = (NotificationManager) context.getSystemService("notification");
            channel(notificationManager, "czat", "Wiadomości i alarmy", 4);
            PendingIntent activity = PendingIntent.getActivity(context, 0, new Intent(context, (Class<?>) MainActivity.class).addFlags(536870912), 201326592);
            for (Map<String, Object> map : list) {
                Notification.Builder builder = new Notification.Builder(context);
                builderChannel(builder, "czat");
                String str = Json.str(map.get("text"));
                builder.setSmallIcon(R.drawable.stat).setContentTitle(Json.str(map.get("title"))).setContentText(str).setStyle(new Notification.BigTextStyle().bigText(str)).setAutoCancel(true).setContentIntent(activity).setCategory(Json.flag(map.get("prio")) ? "alarm" : "msg").setDefaults(-1);
                int i = next;
                next = i + 1;
                notificationManager.notify(i, builder.build());
            }
        }
    }
}
