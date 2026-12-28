using System;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GForce.Usluga;

/// <summary>Rejestr UID sprzętu i punktów kontrolnych, izolowany według sztabu.
/// UID nie jest dowodem tożsamości ani kluczem dostępu.</summary>
public static class NfcSztabu
{
    public sealed record WynikOdczytu(bool Nowy, string Uid, string Stan, string Nazwa);
    private static void Dow(Kto k)
    {
        if (!k.Dowodzi) throw new Blad(403, "Rejestr NFC widzi sztab.");
    }
    private static void Glowny(Kto k)
    {
        if (!k.Admin || !k.Super) throw new Blad(403, "Tagi nadaje główny administrator sztabu.");
    }

    public static string Uid(string v)
    {
        string u = Regex.Replace(v ?? "", @"[\s:-]", "").ToUpperInvariant();
        if (u.Length < 4 || u.Length > 60 || u.Length % 2 != 0 || !Regex.IsMatch(u, @"\A[0-9A-F]+\z"))
            throw new Blad(400, "Wpisz poprawny UID znacznika NFC (parzysta liczba cyfr szesnastkowych).");
        return u;
    }

    // Wywoływane w istniejącej transakcji odbioru zdarzenia telefonu.
    public static WynikOdczytu Odczyt(Baza b, Kto k, string id, JsonElement e, long czas)
    {
        string uid = Uid(e.T("tag", 60, wymagane: true, "UID NFC"));
        var tag = b.Jeden("SELECT nazwa,aktywny FROM tagi_nfc WHERE sztab=? AND uid=?", k.Sztab, uid);
        string stan = tag == null ? "nieznany" : tag.N("aktywny") == 1 ? "przypisany" : "wycofany";
        string nazwa = tag?.S("nazwa") ?? "";
        int n = b.W("INSERT OR IGNORE INTO odczyty_nfc(sztab,id,uid,konto,osoba,tresc,stan,nazwa,czas) VALUES(?,?,?,?,?,?,?,?,?)",
            k.Sztab,id,uid,k.Id,k.Nazwa,e.T("text",200,wymagane:false,null,wiele:true),stan,nazwa,czas);
        return new(n == 1,uid,stan,nazwa);
    }

    public static object Lista(Rdzen r, Kto k)
    {
        Dow(k);
        return r.B.Tx(() => new {
            wolno = k.Admin && k.Super,
            tagi = r.B.Q("SELECT uid,nazwa,opis,aktywny,czas FROM tagi_nfc WHERE sztab=? ORDER BY aktywny DESC,nazwa,uid", k.Sztab)
                .Select(x => new {uid=x.S("uid"),nazwa=x.S("nazwa"),opis=x.S("opis"),aktywny=x.N("aktywny")==1,czas=x.N("czas")}).ToArray(),
            odczyty = r.B.Q("SELECT uid,osoba,tresc,stan,nazwa,czas FROM odczyty_nfc WHERE sztab=? ORDER BY czas DESC,id DESC LIMIT 100", k.Sztab)
                .Select(x => new {uid=x.S("uid"),osoba=x.S("osoba"),tresc=x.S("tresc"),stan=x.S("stan"),nazwa=x.S("nazwa"),czas=x.N("czas")}).ToArray()
        });
    }

    public static object Rob(Rdzen r,Kto k,string tryb,JsonElement e)
    {
        Glowny(k);
        string uid = Uid(e.T("uid",60,wymagane:true,"UID NFC"));
        r.B.Tx(() => {
            if (tryb == "przypisz")
            {
                string nazwa = e.T("nazwa",80,wymagane:true,"nazwa tagu"), opis = e.T("opis",200,wymagane:false,null,wiele:true);
                if (r.B.Jeden("SELECT 1 x FROM tagi_nfc WHERE sztab=? AND uid=?",k.Sztab,uid)==null &&
                    r.B.Jeden("SELECT count(*) n FROM tagi_nfc WHERE sztab=?",k.Sztab).N("n")>=5000)
                    throw new Blad(409,"Rejestr osiągnął limit 5000 tagów.");
                r.B.W("INSERT INTO tagi_nfc(sztab,uid,nazwa,opis,aktywny,autor,czas) VALUES(?,?,?,?,1,?,?) ON CONFLICT(sztab,uid) DO UPDATE SET nazwa=excluded.nazwa,opis=excluded.opis,aktywny=1,autor=excluded.autor,czas=excluded.czas",
                    k.Sztab,uid,nazwa,opis,k.Id,Rdzen.Teraz);
                r.Hist(k.Sztab,k,"przypisanie tagu NFC",null,nazwa,"wykonano",uid);
            }
            else if (tryb == "wycofaj")
            {
                if(r.B.W("UPDATE tagi_nfc SET aktywny=0,autor=?,czas=? WHERE sztab=? AND uid=?",k.Id,Rdzen.Teraz,k.Sztab,uid)!=1)
                    throw new Blad(404,"Nie ma tego tagu w rejestrze.");
                r.Hist(k.Sztab,k,"wycofanie tagu NFC",null,uid,"wykonano");
            }
            else throw new Blad(404,"Nieznana czynność NFC.");
            return 0;
        });
        r.Zmiana(k.Sztab);
        return new {ok=true};
    }
}
