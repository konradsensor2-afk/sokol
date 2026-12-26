using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace GForce;

/// <summary>Odsłuch audio z radiotelefonu przez interfejs audio komputera.
/// Nie zmienia częstotliwości, nie steruje nadajnikiem i nie włącza PTT.</summary>
public static class RadioAudioW
{
    private static CancellationTokenSource aktywny;
    public static void Pokaz()
    {
        if (aktywny != null) { Okno.Ja.Komunikat("Zatrzymaj poprzedni odsłuch radia."); return; }
        var we = TorAudio.Urzadzenia(true);
        var wy = TorAudio.Urzadzenia(false);
        ComboBox wejscie = U.Lista(we.Select(x=>(x.Id.ToString(),x.Nazwa)),"");
        ComboBox wyjscie = U.Lista(wy.Select(x=>(x.Id.ToString(),x.Nazwa)),"");
        TextBlock stan = U.T(we.Count==0||wy.Count==0 ? "Nie widać wejścia i wyjścia audio. Podłącz interfejs USB lub sparuj zgodne urządzenie audio." : "Odsłuch wyłączony.",16,"Mut",gruby:true);
        CancellationTokenSource moj = null;
        StackPanel panel = U.Pion(
            U.T("Krótkofalówki, CB i inne radiotelefony z wyjściem audio. Podłącz radio przez zgodny interfejs audio USB lub urządzenie Bluetooth obsługiwane przez Windows. Wybierz wejście radia i słuchawki/głośnik. Nadawanie i PTT pozostają na radiu.",15,"Mut").M(0,0,0,10),
            U.Pole("Wejście audio radia",wejscie),
            U.Pole("Wyjście odsłuchu",wyjscie),
            stan.M(0,8,0,8),
            U.Zawin(U.Pa("Włącz odsłuch","lacznosc",async()=>{
                if(aktywny!=null)return;
                if(!int.TryParse(wejscie.Wyb(),out int a)||!int.TryParse(wyjscie.Wyb(),out int b)){stan.Text="Wybierz wejście i wyjście audio.";return;}
                var cs=new CancellationTokenSource();
                moj=aktywny=cs;
                stan.Text="Uruchamiam odsłuch…";
                try{
                    await Task.Run(()=>TorAudio.Odsluch(a,b,cs.Token,()=>stan.Dispatcher.BeginInvoke(new Action(()=>stan.Text="ODSŁUCH AKTYWNY — PTT na radiu"))));
                    stan.Text="Odsłuch zatrzymany.";
                }catch(OperationCanceledException){stan.Text="Odsłuch zatrzymany.";}catch(Exception ex){stan.Text="Nie uruchomiono odsłuchu: "+ex.Message;}
                finally{if(aktywny==cs)aktywny=null;moj=null;cs.Dispose();}
            },Rodzaj.Glowny),U.P("Zatrzymaj","x",()=>moj?.Cancel()),U.P("Odśwież urządzenia","ponow",()=>{moj?.Cancel();if(aktywny==null)Pokaz();})));
        Okno.Ja.Dialog("Radio CB / krótkofalówki — interfejs audio","lacznosc",panel,640);
        var zeg=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(250)};
        zeg.Tick += delegate { if(!panel.IsVisible){moj?.Cancel();zeg.Stop();} };
        zeg.Start();
    }
}
