package pl.cctvg.sokol.core;

import java.net.Inet4Address;
import java.net.InetAddress;
import java.net.InetSocketAddress;
import java.net.NetworkInterface;
import java.net.Socket;
import java.net.SocketException;
import java.util.ArrayList;
import java.util.Collections;
import java.util.Iterator;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;
import java.util.concurrent.ExecutorService;
import java.util.concurrent.Executors;
import java.util.concurrent.TimeUnit;

/* loaded from: classes.dex */
public class Finder {
    public int port = 5443;

    public static String code(String str) {
        long parseLong = Long.parseLong(str.substring(0, 14), 16) >>> 6;
        char[] cArr = new char[10];
        for (int i = 9; i >= 0; i--) {
            cArr[i] = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789".charAt((int) (31 & parseLong));
            parseLong >>>= 5;
        }
        String str2 = new String(cArr);
        return str2.substring(0, 4) + "-" + str2.substring(4, 7) + "-" + str2.substring(7);
    }

    public static boolean local(String str) {
        return str.matches("https://(10\\.|192\\.168\\.|172\\.(1[6-9]|2[0-9]|3[01])\\.|127\\.).*");
    }

    public List<String> hosts() {
        ArrayList arrayList = new ArrayList();
        try {
            Iterator it = Collections.list(NetworkInterface.getNetworkInterfaces()).iterator();
            while (it.hasNext()) {
                NetworkInterface networkInterface = (NetworkInterface) it.next();
                String lowerCase = networkInterface.getName().toLowerCase(Locale.ROOT);
                if (networkInterface.isUp() && lowerCase.matches("(wlan|swlan|softap|ap|eth|rndis|usb|bt-pan).*")) {
                    Iterator it2 = Collections.list(networkInterface.getInetAddresses()).iterator();
                    while (it2.hasNext()) {
                        InetAddress inetAddress = (InetAddress) it2.next();
                        if ((inetAddress instanceof Inet4Address) && inetAddress.isSiteLocalAddress()) {
                            String hostAddress = inetAddress.getHostAddress();
                            String substring = hostAddress.substring(0, hostAddress.lastIndexOf(46) + 1);
                            for (int i = 1; i < 255; i++) {
                                if (!hostAddress.equals(substring + i) && !arrayList.contains(substring + i)) {
                                    arrayList.add(substring + i);
                                }
                            }
                        }
                    }
                }
            }
        } catch (SocketException e) {
        }
        return arrayList;
    }

    public List<Map<String, Object>> scan() {
        final List<Map> synchronizedList = Collections.synchronizedList(new ArrayList());
        ExecutorService newFixedThreadPool = Executors.newFixedThreadPool(48);
        for (final String str : hosts()) {
            newFixedThreadPool.execute(new Runnable() { // from class: pl.cctvg.sokol.core.Finder.1
                @Override // java.lang.Runnable
                public void run() {
                    try {
                        Socket socket = new Socket();
                        try {
                            socket.connect(new InetSocketAddress(str, Finder.this.port), 600);
                            socket.close();
                            String str2 = "https://" + str + ":" + Finder.this.port;
                            String[] strArr = new String[1];
                            Map<String, Object> obj = Json.obj(Net.look(str2 + "/centrum", strArr).body);
                            if (Json.str(obj.get("sokol")).length() == 0 || strArr[0] == null) {
                                return;
                            }
                            synchronizedList.add(Json.map("name", Json.str(obj.get("name")), "url", str2, "fp", strArr[0], "code", Finder.code(strArr[0]), "open", Boolean.valueOf(Json.flag(obj.get("open")))));
                        } catch (Throwable th) {
                            socket.close();
                            throw th;
                        }
                    } catch (Exception e) {
                    }
                }
            });
        }
        newFixedThreadPool.shutdown();
        try {
            if (!newFixedThreadPool.awaitTermination(12L, TimeUnit.SECONDS)) {
                newFixedThreadPool.shutdownNow();
            }
        } catch (InterruptedException e) {
            newFixedThreadPool.shutdownNow();
        }
        LinkedHashMap linkedHashMap = new LinkedHashMap();
        synchronized (synchronizedList) {
            for (Map map : synchronizedList) {
                if (!linkedHashMap.containsKey(map.get("fp"))) {
                    linkedHashMap.put(map.get("fp"), map);
                }
            }
        }
        return new ArrayList(linkedHashMap.values());
    }
}
