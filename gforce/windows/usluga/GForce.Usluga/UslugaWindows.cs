using System;
using System.Runtime.Versioning;
using System.ServiceProcess;

namespace GForce.Usluga;

[SupportedOSPlatform("windows")]
public sealed class UslugaWindows : ServiceBase
{
	private readonly string dane;

	private readonly int port;

	private Serwer s;

	public UslugaWindows(string dane, int port)
	{
		this.dane = dane;
		this.port = port;
		ServiceName = "SOKOLGForce";
		CanStop = true;
		CanShutdown = true;
		AutoLog = false;
	}

	protected override void OnStart(string[] a)
	{
		RequestAdditionalTime(60000);
		try
		{
			s = new Serwer(dane, port);
			s.Start();
			Log.Pisz("Usługa działa");
		}
		catch (Exception ex)
		{
			Log.Pisz("Usługa nie wystartowała: " + ex);
			ExitCode = 1064;
			throw;
		}
	}

	protected override void OnStop()
	{
		s?.Dispose();
		s = null;
	}

	protected override void OnShutdown()
	{
		OnStop();
	}
}
