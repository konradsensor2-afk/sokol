package org.konradszewcctvg.gforce;

import android.content.ContentValues;
import android.content.Context;
import android.database.Cursor;
import android.database.sqlite.SQLiteDatabase;
import android.database.sqlite.SQLiteOpenHelper;
import java.util.ArrayList;
import java.util.List;
import org.json.JSONObject;
import org.konradszewcctvg.gforce.Rdzen;

/* loaded from: classes.dex */
final class Baza extends SQLiteOpenHelper implements Rdzen.Magazyn {
    Baza(Context context) {
        super(context, "gforce.db", (SQLiteDatabase.CursorFactory) null, 1);
        setWriteAheadLoggingEnabled(true);
    }

    private SQLiteDatabase d() {
        return getWritableDatabase();
    }

    private void ex(String str, Object... objArr) {
        d().execSQL(str, objArr);
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void blad(String str, String str2) {
        ex("UPDATE ko SET err=? WHERE id=?", str2, str);
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void doKolejki(String str, String str2, String str3) {
        ex("INSERT INTO ko(id,j,plik) VALUES(?,?,?)", str, str2, str3);
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void dodajPozycje(String str) {
        ContentValues contentValues = new ContentValues();
        contentValues.put("j", str);
        long insert = d().insert("po", null, contentValues);
        if (insert % 200 == 0) {
            d().execSQL("DELETE FROM po WHERE k<=" + (insert - 20000));
        }
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void dodajZdarzenie(long j, String str) {
        ex("INSERT OR REPLACE INTO zd(n,j) VALUES(?,?)", Long.valueOf(j), str);
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public String kolejka() {
        StringBuilder sb = new StringBuilder("[");
        Cursor rawQuery = d().rawQuery("SELECT j,err FROM ko ORDER BY k", null);
        while (rawQuery.moveToNext()) {
            try {
                if (sb.length() > 1) {
                    sb.append(',');
                }
                sb.append("{\"e\":").append(rawQuery.getString(0)).append(",\"err\":").append(JSONObject.quote(rawQuery.getString(1))).append('}');
            } catch (Throwable th) {
                rawQuery.close();
                throw th;
            }
        }
        rawQuery.close();
        return sb.append(']').toString();
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void koniec(boolean z) {
        if (z) {
            d().setTransactionSuccessful();
        }
        d().endTransaction();
    }

    @Override // android.database.sqlite.SQLiteOpenHelper
    public void onCreate(SQLiteDatabase sQLiteDatabase) {
        sQLiteDatabase.execSQL("CREATE TABLE kv(k TEXT PRIMARY KEY, v TEXT)");
        sQLiteDatabase.execSQL("CREATE TABLE zd(n INTEGER PRIMARY KEY, j TEXT)");
        sQLiteDatabase.execSQL("CREATE TABLE ko(k INTEGER PRIMARY KEY AUTOINCREMENT, id TEXT UNIQUE, j TEXT, plik TEXT, wys TEXT DEFAULT '', err TEXT DEFAULT '')");
        sQLiteDatabase.execSQL("CREATE TABLE po(k INTEGER PRIMARY KEY AUTOINCREMENT, j TEXT)");
    }

    @Override // android.database.sqlite.SQLiteOpenHelper
    public void onUpgrade(SQLiteDatabase sQLiteDatabase, int i, int i2) {
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void plikWyslany(String str, boolean z) {
        Object[] objArr = new Object[2];
        objArr[0] = z ? "1" : "";
        objArr[1] = str;
        ex("UPDATE ko SET wys=? WHERE id=?", objArr);
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void poczatek() {
        d().beginTransaction();
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public List<String> pozycje(int i) {
        ArrayList arrayList = new ArrayList();
        Cursor rawQuery = d().rawQuery("SELECT j FROM po ORDER BY k LIMIT " + i, null);
        while (rawQuery.moveToNext()) {
            try {
                arrayList.add(rawQuery.getString(0));
            } finally {
                rawQuery.close();
            }
        }
        return arrayList;
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void usunPozycje(int i) {
        d().execSQL("DELETE FROM po WHERE k IN (SELECT k FROM po ORDER BY k LIMIT " + i + ")");
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void usunZKolejki(String str) {
        ex("DELETE FROM ko WHERE id=?", str);
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public String wez(String str) {
        Cursor rawQuery = d().rawQuery("SELECT v FROM kv WHERE k=?", new String[]{str});
        try {
            return rawQuery.moveToFirst() ? rawQuery.getString(0) : null;
        } finally {
            rawQuery.close();
        }
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void wyczysc() {
        for (String str : new String[]{"zd", "ko", "po"}) {
            d().execSQL("DELETE FROM " + str);
        }
        d().execSQL("DELETE FROM kv WHERE k='konto'");
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void wyczyscZdarzenia() {
        d().execSQL("DELETE FROM zd");
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public List<String[]> zKolejki(int i) {
        ArrayList arrayList = new ArrayList();
        Cursor rawQuery = d().rawQuery("SELECT id,j,plik,wys FROM ko WHERE err='' ORDER BY k LIMIT " + i, null);
        while (rawQuery.moveToNext()) {
            try {
                arrayList.add(new String[]{rawQuery.getString(0), rawQuery.getString(1), rawQuery.getString(2), rawQuery.getString(3)});
            } finally {
                rawQuery.close();
            }
        }
        return arrayList;
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public void zapisz(String str, String str2) {
        ex("INSERT OR REPLACE INTO kv(k,v) VALUES(?,?)", str, str2);
    }

    @Override // org.konradszewcctvg.gforce.Rdzen.Magazyn
    public String zdarzeniaOd(long j) {
        StringBuilder sb = new StringBuilder("[");
        Cursor rawQuery = d().rawQuery("SELECT j FROM zd WHERE n>? ORDER BY n", new String[]{String.valueOf(j)});
        while (rawQuery.moveToNext()) {
            try {
                if (sb.length() > 1) {
                    sb.append(',');
                }
                sb.append(rawQuery.getString(0));
            } catch (Throwable th) {
                rawQuery.close();
                throw th;
            }
        }
        rawQuery.close();
        return sb.append(']').toString();
    }
}
