package org.konradszewcctvg.gforce;

import java.util.ArrayList;
import java.util.HashMap;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;
import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

/** Stan jednej akcji w goglach. Tylko w pamięci. Powtórki, stare wersje i spóźnione odpowiedzi niczego nie psują. */
final class VrScena {
    enum Wynik { PRZYJETE, LUKA, STARE }

    static final class Ob {
        String id, r, k, t, o, st, zr;
        long cz, w;
        /** false = sztab nie podał miejsca. Taki obiekt jest tylko w dzienniku, nigdy w punkcie 0,0. */
        boolean ma;
        double la, lo;
        double[][] ks;
    }

    private final Map<String, Ob> ob = new LinkedHashMap<String, Ob>();
    private final Map<String, Long> usuniete = new HashMap<String, Long>();
    private String epoka = "";
    private long n;
    private int pokolenie = 1;
    private int zmian;
    int czeka;
    JSONObject akcja = new JSONObject();

    /** Nowa akcja, wylogowanie albo koniec: stare dane znikają, a odpowiedzi, które są jeszcze w drodze, przepadają. */
    synchronized int wyczysc() {
        ob.clear();
        usuniete.clear();
        epoka = "";
        n = 0;
        czeka = 0;
        akcja = new JSONObject();
        zmian++;
        return ++pokolenie;
    }

    synchronized int pokolenie() { return pokolenie; }
    synchronized long n() { return n; }
    synchronized String epoka() { return epoka; }
    synchronized int zmian() { return zmian; }

    synchronized Wynik przyjmij(JSONObject j, int zPokolenia) throws JSONException {
        if (zPokolenia != pokolenie) return Wynik.STARE;
        boolean pelny = j.getBoolean("pelny");
        String ep = j.getString("epoka");
        long nn = j.getLong("n");
        if (pelny) {
            if (ep.equals(epoka) && nn < n) return Wynik.STARE;
            ob.clear();
            usuniete.clear();
        } else {
            if (!ep.equals(epoka) || j.getLong("od") > n) return Wynik.LUKA;
            if (nn < n) return Wynik.STARE;
        }
        JSONArray z = j.getJSONArray("zmiany");
        for (int i = 0; i < z.length(); i++) {
            JSONObject x = z.getJSONObject(i);
            String id = x.getString("id");
            long w = x.getLong("w");
            Ob byl = ob.get(id);
            Long us = usuniete.get(id);
            if ((byl != null && byl.w > w) || (us != null && us >= w)) continue;
            if ("usun".equals(x.getString("typ"))) {
                ob.remove(id);
                usuniete.put(id, w);
                zmian++;
            } else if (byl == null || byl.w < w) {
                ob.put(id, czytaj(id, w, x.getJSONObject("o")));
                zmian++;
            }
        }
        epoka = ep;
        n = nn;
        int c = j.optInt("czeka");
        JSONObject a = j.getJSONObject("akcja");
        if (c != czeka || pelny || !a.toString().equals(akcja.toString())) zmian++;
        czeka = c;
        akcja = a;
        return Wynik.PRZYJETE;
    }

    private static Ob czytaj(String id, long w, JSONObject o) {
        Ob b = new Ob();
        b.id = id;
        b.w = w;
        b.r = o.optString("r");
        b.k = o.optString("k");
        b.t = o.optString("t");
        b.o = o.optString("o");
        b.st = o.optString("st");
        b.zr = o.optString("zr");
        b.cz = o.optLong("cz");
        b.la = o.optDouble("la", Double.NaN);
        b.lo = o.optDouble("lo", Double.NaN);
        b.ma = Math.abs(b.la) <= 85 && Math.abs(b.lo) <= 180;
        JSONArray k = o.optJSONArray("ks");
        if (k != null) {
            b.ks = new double[k.length()][];
            for (int i = 0; i < b.ks.length; i++) {
                JSONArray p = k.optJSONArray(i);
                b.ks[i] = new double[]{p.optDouble(0), p.optDouble(1)};
            }
        }
        return b;
    }

    synchronized List<Ob> wszystko() { return new ArrayList<Ob>(ob.values()); }

    synchronized Ob daj(String id) { return ob.get(id); }

    synchronized boolean pusta() { return ob.isEmpty() && epoka.length() == 0; }
}
