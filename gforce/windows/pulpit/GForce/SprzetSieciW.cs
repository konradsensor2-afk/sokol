using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

/// <summary>Diagnostyka lokalnych adapterów i gateway. Sprzęt sieciowy jest konfigurowany przez Windows/producenta.
/// Nie zmienia mocy nadajnika, tras ani ustawień Starlink.</summary>
public static class SprzetSieciW
{
    private static readonly (string,string)[] Typy={
        ("starlink","Starlink / router satelitarny"),
        ("wifi","Wi-Fi / punkt dostępowy"),
        ("repeater","Wzmacniacz / repeater Wi-Fi"),
        ("antena","Adapter z anteną zewnętrzną"),
        ("ethernet","Ethernet / router"),
        ("inne","Inne urządzenie sieciowe")
    };
    public static void Pokaz()
    {
        var nics=NetworkInterface.GetAllNetworkInterfaces().Where(x=>x.NetworkInterfaceType!=NetworkInterfaceType.Loopback).ToList();
        ComboBox typ=U.Lista(Typy,Ustawienia.Czytaj("sprzet.typ")??"starlink");
        var urz=U.Lista(nics.Select(x=>(x.Id,x.Name+" · "+x.OperationalStatus)),Ustawienia.Czytaj("sprzet.nic"));
        if(urz.SelectedIndex<0&&urz.Items.Count>0)urz.SelectedIndex=0;
        TextBox nazwa=U.Tx(Ustawienia.Czytaj("sprzet.nazwa")??"","np. Starlink – router na zapleczu",100);
        StackPanel info=new();
        TextBlock stan=U.T("",15,"Mut");
        void Rysuj(){
            info.Children.Clear();
            var a=nics.FirstOrDefault(x=>x.Id==urz.Wyb());
            if(a==null){info.Children.Add(U.T("Nie znaleziono karty sieciowej."));return;}
            try{
                var pr=a.GetIPProperties();
                info.Children.Add(U.Wiersz("Stan",a.OperationalStatus.ToString(),a.OperationalStatus==OperationalStatus.Up?"Zielony":"Bursztyn"));
                info.Children.Add(U.Wiersz("Typ karty",a.NetworkInterfaceType.ToString()));
                info.Children.Add(U.Wiersz("Adresy IPv4",string.Join(", ",pr.UnicastAddresses.Where(x=>x.Address.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork).Select(x=>x.Address.ToString()))));
                info.Children.Add(U.Wiersz("Brama",string.Join(", ",pr.GatewayAddresses.Select(x=>x.Address.ToString()))));
                info.Children.Add(U.Wiersz("Prędkość raportowana przez kartę",a.Speed>0?$"{a.Speed/1_000_000.0:F0} Mb/s":"brak danych"));
            }catch(NetworkInformationException ex){info.Children.Add(U.T("Brak danych karty: "+ex.Message,14,"Bursztyn"));}
        }
        void Profil(){
            string id=urz.Wyb();
            if(id==null)return;
            U.Ustaw(typ,Ustawienia.Czytaj("sprzet."+id+".typ")??"starlink");
            nazwa.Text=Ustawienia.Czytaj("sprzet."+id+".nazwa")??"";
        }
        urz.SelectionChanged+=delegate{Profil();Rysuj();};Profil();Rysuj();
        var wifiInfo=new TextBox{IsReadOnly=true,TextWrapping=TextWrapping.Wrap,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=220,Visibility=Visibility.Collapsed};
        var panel=U.Pion(
            U.T("Podłącz router Starlink, repeater lub adapter zewnętrzny zgodnie z instrukcją producenta (Wi-Fi/Ethernet/USB). Wybierz kartę Windows, żeby sprawdzić jej stan. Program nie podnosi mocy radiowej ani nie zastępuje anteny.",15,"Mut").M(0,0,0,10),
            U.Pole("Rodzaj rozszerzenia",typ),U.Pole("Nazwa własna",nazwa),U.Pole("Karta sieciowa",urz),info,
            U.Zawin(U.P("Zapisz profil","ok",()=>{
                string id=urz.Wyb();if(id==null){stan.Text="Wybierz kartę sieciową.";return;}
                Ustawienia.Zapisz("sprzet."+id+".typ",typ.Wyb()??"inne");
                Ustawienia.Zapisz("sprzet.nic",id);
                Ustawienia.Zapisz("sprzet."+id+".nazwa",nazwa.Text.Trim());stan.Text=Ustawienia.Czytaj("sprzet."+id+".nazwa")==nazwa.Text.Trim()&&Ustawienia.Czytaj("sprzet.nic")==id?"Profil zapisany na tym komputerze.":"Nie można zapisać ustawień.";
            },Rodzaj.Glowny),U.P("Odśwież adaptery","ponow",Pokaz),
                U.P("Ustawienia sieci Windows","lacznosc",()=>{try{Process.Start(new ProcessStartInfo("ms-settings:network-status"){UseShellExecute=true});}catch(Exception){stan.Text="Otwórz ustawienia sieci systemu Windows.";} })),
            U.Zawin(U.Pa("Sprawdź bramę","lacznosc",async()=>{
                try{
                    var a=nics.FirstOrDefault(x=>x.Id==urz.Wyb());
                    var gw=a?.GetIPProperties().GatewayAddresses.Select(x=>x.Address).FirstOrDefault(x=>x.AddressFamily==System.Net.Sockets.AddressFamily.InterNetwork&&!x.Equals(IPAddress.Any));
                    if(gw==null){stan.Text="Brak bramy IPv4 na wybranym adapterze.";return;}
                    using var ping=new Ping();
                    stan.Text="Sprawdzam połączenie z bramą…";
                    var r=await ping.SendPingAsync(gw,1500);
                    stan.Text=r.Status==IPStatus.Success?$"Brama {gw} odpowiada ({r.RoundtripTime} ms). To nie jest pomiar prędkości internetu.":$"Brama {gw} nie odpowiedziała na ICMP ({r.Status}); może blokować ping.";
                }catch(Exception e){stan.Text="Nie udało się sprawdzić bramy: "+e.Message;}
            }),U.Pa("Diagnostyka Wi-Fi","lacznosc",async()=>{
                wifiInfo.Visibility=Visibility.Visible;wifiInfo.Text="Odczytuję dane Windows…";
                try{
                    using var proc=new Process{StartInfo=new ProcessStartInfo("netsh.exe","wlan show interfaces"){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true}};
                    proc.Start();var read=proc.StandardOutput.ReadToEndAsync();var err=proc.StandardError.ReadToEndAsync();var exit=proc.WaitForExitAsync();
                    if(await Task.WhenAny(exit,Task.Delay(5000))!=exit){try{proc.Kill();}catch{} wifiInfo.Text="Diagnostyka przekroczyła limit czasu.";return;}
                    var output=await read;var errors=await err;
                    wifiInfo.Text=string.IsNullOrWhiteSpace(output)?(string.IsNullOrWhiteSpace(errors)?"Brak danych Wi-Fi.":errors):output;
                }catch(Exception e){wifiInfo.Text="Nie udało się odczytać danych Wi-Fi: "+e.Message;}
            })),
            stan.M(0,8,0,6),wifiInfo);
        Okno.Ja.Dialog("Rozszerzenia łączności — Starlink, Wi-Fi, anteny","lacznosc",new ScrollViewer{Content=panel,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,MaxHeight=650},670);
    }
}
