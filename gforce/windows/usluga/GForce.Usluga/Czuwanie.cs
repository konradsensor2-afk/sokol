using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace GForce.Usluga;

public static class Czuwanie
{
	private static volatile bool wl;

	private static readonly AutoResetEvent zm = new AutoResetEvent(initialState: false);

	private static Thread w;

	public static bool Wlaczone => wl;

	[DllImport("kernel32")]
	private static extern uint SetThreadExecutionState(uint f);

	public static void Start(Baza b)
	{
		wl = b.Jeden("SELECT v FROM meta WHERE k='czuwanie'")?.S("v") != "0";
		if (!OperatingSystem.IsWindows() || w != null)
		{
			return;
		}
		w = new Thread(() =>
		{
			while (true)
			{
				SetThreadExecutionState(wl ? 2147483649u : 2147483648u);
				zm.WaitOne(60000);
			}
		})
		{
			IsBackground = true,
			Name = "czuwanie"
		};
		w.Start();
	}

	public static void Ustaw(Baza b, bool v)
	{
		b.W("DELETE FROM meta WHERE k='czuwanie'");
		b.W("INSERT INTO meta(k,v) VALUES('czuwanie',?)", v ? "1" : "0");
		wl = v;
		zm.Set();
	}
}
