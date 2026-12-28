using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GForce;

public abstract class NfcW : Widok
{
    private sealed class Rejestr
    {
        public Rejestr() {}
        public bool wolno { get; set; }
        public List<Tag> tagi { get; set; } = new();
        public List<Scan> odczyty { get; set; } = new();
    }
    private sealed class Tag
    {
        public Tag() {}
        public string uid { get; set; }
        public string nazwa { get; set; }
        public string opis { get; set; }
        public bool aktywny { get; set; }
    }
    private sealed class Scan
    {
        public Scan() {}
        public string uid { get; set; }
        public string osoba { get; set; }
        public string tresc { get; set; }
        public string stan { get; set; }
        public string nazwa { get; set; }
        public long czas { get; set; }
    }

    private static async Task<Rejestr> Pobierz() => (await Klient.Api("nfc")).Deserialize<Rejestr>(Klient.J);
    public static void Pokaz() => Rob(async () => Buduj(await Pobierz()));

    private static void Buduj(Rejestr r)
    {
        var host=new ContentControl{Content=Lista(r)};
        var status=U.T("Połączony — rejestr sztabu",14,"Mut");
        var sc=new ScrollViewer{Content=U.Pion(status.M(0,0,0,6),host),VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=650};
        Okno.Ja.Dialog("NFC — rejestr sztabu","telefon",sc,700);
        string znak=JsonSerializer.Serialize(r);
        bool czeka=false;
        var zeg=new DispatcherTimer{Interval=System.TimeSpan.FromSeconds(4)};
        zeg.Tick+=async delegate{
            if(!sc.IsVisible){zeg.Stop();return;}
            if(czeka)return;
            czeka=true;
            try{
                var a=await Pobierz();
                string nowy=JsonSerializer.Serialize(a);
                if(sc.IsVisible){status.Text="Połączony — rejestr sztabu";if(nowy!=znak){znak=nowy;host.Content=Lista(a);}}
            }catch(BladApi){status.Text="Brak aktualnych danych — widok ostatniego odczytu."; }
            finally{czeka=false;}
        };zeg.Start();
    }

    private static StackPanel Lista(Rejestr r)
    {
        StackPanel lista = U.Pion(
            U.T("Użytkownik przykłada telefon do tagu w aplikacji Android. Nadaj konkretnemu UID nazwę, np. sprzętu lub punktu kontrolnego. Nie zapisujemy hasła na tagu; UID nie jest zabezpieczeniem dostępu.",15,"Mut"),
            U.Zawin(r.wolno ? U.P("Nadaj tag NFC", "plus", () => Edytuj("", "", ""),Rodzaj.Glowny) : null,
                U.P("Odśwież", "ponow", Pokaz)).M(0,10,0,10),
            U.T("Rejestr tagów",18,"Tekst",gruby:true));
        if (r.tagi.Count==0) lista.Children.Add(U.T("Brak przypisanych tagów.",15,"Mut"));
        foreach (Tag t in r.tagi)
        {
            lista.Children.Add(U.Ramka(U.Pion(U.Wiersz(t.nazwa,t.aktywny?"AKTYWNY":"WYCOFANY",t.aktywny?"Zielony":"Bursztyn"),
                U.T("UID: "+t.uid,14,"Mut"),U.T(t.opis??"",14,"Mut"),
                r.wolno?U.Zawin(U.P(t.aktywny?"Edytuj":"Przypisz ponownie","edycja",()=>Edytuj(t.uid,t.nazwa,t.opis)),
                    t.aktywny?U.P("Wycofaj","kosz",()=>Okno.Ja.Zapytaj("Wycofać tag?","Historia jego odczytów zostanie zachowana.","Wycofaj",async delegate { await Klient.Api("nfc/wycofaj",new{uid=t.uid}); Pokaz(); })):null):null
            ),"Panel2","Linia",10).M(0,4,0,4));
        }
        lista.Children.Add(U.T("Ostatnie odczyty",18,"Tekst",gruby:true).M(0,14,0,6));
        if(r.odczyty.Count==0) lista.Children.Add(U.T("Jeszcze nie odebrano odczytu.",15,"Mut"));
        foreach(Scan a in r.odczyty)
        {
            var known = r.tagi.FirstOrDefault(x=>x.uid==a.uid);
            lista.Children.Add(U.Ramka(U.Pion(U.Wiersz(a.uid,a.stan.ToUpperInvariant(),a.stan=="przypisany"?"Zielony":"Bursztyn"),
                U.T(Geo.Dhm(a.czas)+" • "+a.osoba,14,"Mut"),U.T(a.nazwa??"",15),U.T(a.tresc??"",14,"Mut"),
                r.wolno&&(known==null||!known.aktywny)?U.P("Przypisz ten UID","plus",()=>Edytuj(a.uid,known?.nazwa??"",known?.opis??"")):null
            ),"Panel2","Linia",10).M(0,4,0,4));
        }
        return lista;
    }

    private static void Edytuj(string uid,string nazwa,string opis)
    {
        TextBox u=U.Tx(uid,"Odczytany UID, np. 04A1B2C3",60),n=U.Tx(nazwa,"Nazwa tagu",80),o=U.Tx(opis??"","Opis",200);
        if(uid!="") u.IsReadOnly=true;
        Okno.Ja.Dialog("Nadaj znacznik NFC","telefon",U.Pion(U.Pole("UID",u),U.Pole("Nazwa",n),U.Pole("Opis",o),
            U.Zawin(U.Pa("Zapisz przypisanie","ok",async()=>{await Klient.Api("nfc/przypisz",new{uid=u.Text,nazwa=n.Text,opis=o.Text});Pokaz();},Rodzaj.Glowny),
                U.P("Wróć",null,Pokaz))),500);
    }
}
