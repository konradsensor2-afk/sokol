// Port szeregowy Windows tylko do składania bez NuGet (narzedzia/bez-nuget/buduj.sh). Zwykły instalator używa System.IO.Ports od Microsoftu.
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace System.IO.Ports;

public enum Parity { None }
public enum StopBits { None, One }

public sealed class SerialPort : IDisposable
{
	[StructLayout(LayoutKind.Sequential)]
	private struct Dcb { public int Dl, Predkosc, Flagi; public ushort R1, XonLim, XoffLim; public byte Bity, Parzystosc, Stop; public byte Xon, Xoff, Blad, Eof, Evt; public ushort R2; }

	[StructLayout(LayoutKind.Sequential)]
	private struct Czasy { public int OdstepOdczytu, MnoznikOdczytu, StalaOdczytu, MnoznikZapisu, StalaZapisu; }

	[DllImport("kernel32", CharSet = CharSet.Unicode, SetLastError = true)] private static extern SafeFileHandle CreateFileW(string n, uint prawa, uint dziel, IntPtr z, uint tryb, uint atr, IntPtr wz);
	[DllImport("kernel32", SetLastError = true)] private static extern bool GetCommState(SafeFileHandle h, ref Dcb d);
	[DllImport("kernel32", SetLastError = true)] private static extern bool SetCommState(SafeFileHandle h, ref Dcb d);
	[DllImport("kernel32", SetLastError = true)] private static extern bool SetCommTimeouts(SafeFileHandle h, ref Czasy c);
	[DllImport("kernel32", SetLastError = true)] private static extern bool ReadFile(SafeFileHandle h, ref byte b, int n, out int ile, IntPtr o);
	[DllImport("kernel32", SetLastError = true)] private static extern bool WriteFile(SafeFileHandle h, ref byte b, int n, out int ile, IntPtr o);

	private readonly string nazwa; private readonly int predkosc; private readonly byte bity; private Strumien s;

	public int WriteTimeout { get; set; } = 5000;
	public int ReadTimeout { get; set; } = 500;
	public bool DtrEnable { get; set; }
	public bool RtsEnable { get; set; }
	public Stream BaseStream => s ?? throw new InvalidOperationException("Port jest zamknięty.");

	public SerialPort(string n, int p, Parity _, int b, StopBits __) { nazwa = n; predkosc = p; bity = (byte)b; }

	public static string[] GetPortNames()
	{
		var l = new List<string>(); using RegistryKey k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DEVICEMAP\SERIALCOMM");
		if (k != null) foreach (string n in k.GetValueNames()) if (k.GetValue(n) is string w) l.Add(w);
		return l.ToArray();
	}

	public void Open()
	{
		SafeFileHandle h = CreateFileW(nazwa.StartsWith(@"\\") ? nazwa : @"\\.\" + nazwa, 0xC0000000, 0, IntPtr.Zero, 3, 0, IntPtr.Zero);
		if (h.IsInvalid) throw Blad();
		var d = new Dcb { Dl = Marshal.SizeOf<Dcb>() };
		// Odczyt oddaje dane od razu, a bez danych wraca po 50 ms: zapis z innego wątku czeka na koniec odczytu.
		var c = new Czasy { OdstepOdczytu = -1, MnoznikOdczytu = -1, StalaOdczytu = 50, StalaZapisu = WriteTimeout };
		if (GetCommState(h, ref d))
		{
			d.Predkosc = predkosc; d.Bity = bity; d.Parzystosc = 0; d.Stop = 0;
			d.Flagi = 1 | (DtrEnable ? 1 << 4 : 0) | (RtsEnable ? 1 << 12 : 0); // tryb binarny, DTR i RTS na stałe, bez sterowania przepływem
			if (SetCommState(h, ref d) && SetCommTimeouts(h, ref c)) { s = new Strumien(h); return; }
		}
		Exception e = Blad(); h.Dispose(); throw e;
	}

	private static Exception Blad()
	{
		int k = Marshal.GetLastWin32Error(); string t = new Win32Exception(k).Message;
		return k == 5 ? new UnauthorizedAccessException(t) : k == 2 ? new FileNotFoundException(t) : new IOException(t);
	}

	public void Dispose() { s?.Dispose(); s = null; }

	private sealed class Strumien : Stream
	{
		private readonly SafeFileHandle h;
		public Strumien(SafeFileHandle u) { h = u; }
		public override int Read(byte[] b, int o, int n)
		{
			if (!ReadFile(h, ref b[o], n, out int ile, IntPtr.Zero)) throw Blad();
			return ile > 0 ? ile : throw new TimeoutException();
		}
		public override void Write(byte[] b, int o, int n)
		{
			while (n > 0) { if (!WriteFile(h, ref b[o], n, out int ile, IntPtr.Zero)) throw Blad(); if (ile == 0) throw new TimeoutException(); o += ile; n -= ile; }
		}
		protected override void Dispose(bool d) { if (d) h.Dispose(); base.Dispose(d); }
		public override void Flush() { }
		public override bool CanRead => true; public override bool CanWrite => true; public override bool CanSeek => false;
		public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
		public override long Seek(long o, SeekOrigin p) => throw new NotSupportedException(); public override void SetLength(long v) => throw new NotSupportedException();
	}
}
