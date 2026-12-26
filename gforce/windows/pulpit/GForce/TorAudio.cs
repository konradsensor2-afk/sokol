using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

namespace GForce;

/// <summary>WinMM: wyłącznie odsłuch z wybranego wejścia na wybrane wyjście.
/// Cztery bufory ~40 ms. Nie ma mechanizmu nadawania ani automatycznego PTT.</summary>
internal static class TorAudio
{
    internal sealed record Urz(int Id,string Nazwa);
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct WeCaps {
        public ushort mid,pid; public uint ver;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
        public uint formats; public ushort channels,reserved;
    }
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct WyCaps {
        public ushort mid,pid; public uint ver;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string name;
        public uint formats; public ushort channels,reserved; public uint support;
    }
    [StructLayout(LayoutKind.Sequential,Pack=2)]
    private struct Format {
        public ushort tag,channels; public uint samples,bytes; public ushort align,bits,extra;
        public Format(uint rate,ushort ch){
            tag=1;channels=ch;samples=rate;align=(ushort)(ch*2);bits=16;extra=0;bytes=rate*align;
        }
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct Header {
        public IntPtr data;public uint length,recorded;public UIntPtr user;public uint flags,loops;public IntPtr next;public UIntPtr reserved;
    }
    private const uint Done=1, InQueue=16;
    private static readonly uint HSize=(uint)Marshal.SizeOf<Header>();
    [DllImport("winmm.dll")] private static extern uint waveInGetNumDevs();
    [DllImport("winmm.dll")] private static extern uint waveOutGetNumDevs();
    [DllImport("winmm.dll",EntryPoint="waveInGetDevCapsW")] private static extern uint waveInGetDevCaps(UIntPtr id,out WeCaps caps,uint size);
    [DllImport("winmm.dll",EntryPoint="waveOutGetDevCapsW")] private static extern uint waveOutGetDevCaps(UIntPtr id,out WyCaps caps,uint size);
    [DllImport("winmm.dll")] private static extern uint waveInOpen(out IntPtr h,UIntPtr id,ref Format f,IntPtr cb,IntPtr user,uint flags);
    [DllImport("winmm.dll")] private static extern uint waveOutOpen(out IntPtr h,UIntPtr id,ref Format f,IntPtr cb,IntPtr user,uint flags);
    [DllImport("winmm.dll")] private static extern uint waveInPrepareHeader(IntPtr h,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutPrepareHeader(IntPtr h,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveInAddBuffer(IntPtr h,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutWrite(IntPtr h,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveInStart(IntPtr h);
    [DllImport("winmm.dll")] private static extern uint waveInReset(IntPtr h);
    [DllImport("winmm.dll")] private static extern uint waveOutReset(IntPtr h);
    [DllImport("winmm.dll")] private static extern uint waveInUnprepareHeader(IntPtr h,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveOutUnprepareHeader(IntPtr h,IntPtr header,uint size);
    [DllImport("winmm.dll")] private static extern uint waveInClose(IntPtr h);
    [DllImport("winmm.dll")] private static extern uint waveOutClose(IntPtr h);

    internal static List<Urz> Urzadzenia(bool we)
    {
        var wynik=new List<Urz>();
        uint n=we?waveInGetNumDevs():waveOutGetNumDevs();
        for(uint i=0;i<n;i++)
        {
            if(we){if(waveInGetDevCaps(new UIntPtr(i),out var a,(uint)Marshal.SizeOf<WeCaps>())==0)wynik.Add(new((int)i,a.name));}
            else if(waveOutGetDevCaps(new UIntPtr(i),out var b,(uint)Marshal.SizeOf<WyCaps>())==0)wynik.Add(new((int)i,b.name));
        }
        return wynik;
    }
    private static void Sprawdz(uint kod,string etap){
        if(kod!=0)throw new InvalidOperationException(etap+" (kod Windows "+kod+").");
    }

    private sealed class Buf
    {
        public readonly IntPtr h,data;
        public bool gotowy;
        public readonly int cap;
        public Buf(int n){
            cap=n;data=Marshal.AllocHGlobal(n);
            try {h=Marshal.AllocHGlobal((int)HSize);}
            catch{Marshal.FreeHGlobal(data);throw;}
            Marshal.StructureToPtr(new Header{data=data,length=(uint)n},h,false);
        }
        public Header Stan()=>Marshal.PtrToStructure<Header>(h);
        public void Dlugosc(int n){var a=Stan();a.length=(uint)n;Marshal.StructureToPtr(a,h,false);}
        public void Zwolnij(IntPtr urz,bool we){
            // Nigdy nie zwalniamy pamięci, którą wciąż trzyma sterownik.
            if(gotowy&&(we?waveInUnprepareHeader(urz,h,HSize):waveOutUnprepareHeader(urz,h,HSize))!=0)return;
            Marshal.FreeHGlobal(h);Marshal.FreeHGlobal(data);
        }
    }

    internal static void Odsluch(int we,int wy,CancellationToken stop,Action gotowe)
    {
        IntPtr input=IntPtr.Zero,output=IntPtr.Zero;
        var ib=new List<Buf>(); var ob=new List<Buf>();
        int size=0;
        try{
            foreach(var spec in new (uint rate,ushort ch)[]{(48000,1),(44100,2),(48000,2),(16000,1)})
            {
                stop.ThrowIfCancellationRequested();
                var f=new Format(spec.rate,spec.ch);
                if(waveInOpen(out input,new UIntPtr((uint)we),ref f,IntPtr.Zero,IntPtr.Zero,0)!=0){input=IntPtr.Zero;continue;}
                if(waveOutOpen(out output,new UIntPtr((uint)wy),ref f,IntPtr.Zero,IntPtr.Zero,0)==0){size=(int)(f.bytes/25/f.align*f.align);break;}
                waveInClose(input);input=IntPtr.Zero;output=IntPtr.Zero;
            }
            if(size==0)throw new InvalidOperationException("Urządzenia nie mają wspólnego formatu audio PCM lub są zajęte.");
            for(int i=0;i<4;i++){
                var a=new Buf(size);ib.Add(a);
                Sprawdz(waveInPrepareHeader(input,a.h,HSize),"Przygotowanie wejścia");
                a.gotowy=true;Sprawdz(waveInAddBuffer(input,a.h,HSize),"Bufor wejścia");
                var b=new Buf(size);ob.Add(b);
                Sprawdz(waveOutPrepareHeader(output,b.h,HSize),"Przygotowanie wyjścia");b.gotowy=true;
            }
            Sprawdz(waveInStart(input),"Start wejścia");gotowe();
            byte[] kopia=new byte[size];
            while(!stop.IsCancellationRequested)
            {
                foreach(Buf a in ib)
                {
                    var stan=a.Stan();if((stan.flags&Done)==0)continue;
                    int ile=(int)Math.Min(stan.recorded,(uint)size);
                    var wolny=ob.Find(b=>(b.Stan().flags&InQueue)==0);
                    if(wolny!=null&&ile>0){
                        Marshal.Copy(a.data,kopia,0,ile);Marshal.Copy(kopia,0,wolny.data,ile);
                        wolny.Dlugosc(ile);Sprawdz(waveOutWrite(output,wolny.h,HSize),"Wyjście audio");
                    }
                    if(!stop.IsCancellationRequested)Sprawdz(waveInAddBuffer(input,a.h,HSize),"Wejście audio");
                }
                stop.WaitHandle.WaitOne(8);
            }
        }
        finally{
            if(input!=IntPtr.Zero)waveInReset(input);
            if(output!=IntPtr.Zero)waveOutReset(output);
            foreach(Buf b in ib)b.Zwolnij(input,true);
            foreach(Buf b in ob)b.Zwolnij(output,false);
            if(input!=IntPtr.Zero)waveInClose(input);
            if(output!=IntPtr.Zero)waveOutClose(output);
        }
    }
}
