using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;

internal static class Program
{
	public const string Title = "SOKÓŁ CCTVG";

	public const string Host = "sokol.example";

	private const string Offline = "https://sokol.example/index.html";

	public static string Home;

	public static CentreCode Remote;

	public static CentreCode BackupOf;

	public static bool Again;

	private static readonly string Base = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SokolCCTVG");

	private static Process server;

	private static string OwnRuntime => Path.Combine(Base, "dotnet");

	public static bool ServerRunning
	{
		get
		{
			if (server != null)
			{
				return !server.HasExited;
			}
			return false;
		}
	}

	[DllImport("user32.dll")]
	private static extern bool SetProcessDpiAwarenessContext(IntPtr v);

	[DllImport("kernel32.dll")]
	private static extern uint SetThreadExecutionState(uint flags);

	/// <summary>Laptop nie zaśnie sam, dopóki działa serwer: uśpiony sztab nie odbierze SOS.</summary>
	private static void NieUsypiaj(bool tak)
	{
		try
		{
			SetThreadExecutionState(tak ? 0x80000003u : 0x80000000u);
		}
		catch (Exception)
		{
		}
	}

	/// <summary>Numer bieżącego uruchomienia serwera. StopServer go zmienia, więc stary strażnik nigdy nie odpali drugiego serwera.</summary>
	private static int zmiana;

	/// <summary>Gdy serwer padnie w trakcie akcji, wstaje sam po sekundzie i czyta dziennik z dysku.</summary>
	private static void Pilnuj(Process p)
	{
		int moja;
		lock (startGate)
		{
			moja = zmiana;
		}
		new Thread(() =>
		{
			int przerwa = 1000;
			while (true)
			{
				Thread.Sleep(przerwa);
				try
				{
					lock (startGate)
					{
						if (moja != zmiana)
						{
							return;
						}
						if (!p.HasExited)
						{
							przerwa = 1000;
							continue;
						}
						// gdy serwer pada raz za razem, próbujemy coraz rzadziej, najwyżej co 15 s
						przerwa = Math.Min(15000, przerwa * 2);
						Process n = new Process { StartInfo = p.StartInfo };
						n.OutputDataReceived += zapis;
						n.ErrorDataReceived += zapis;
						n.Start();
						server = p = n;
						n.BeginOutputReadLine();
						n.BeginErrorReadLine();
					}
				}
				catch (Exception)
				{
				}
			}
		}) { IsBackground = true }.Start();
	}

	private static readonly object startGate = new object();

	private static DataReceivedEventHandler zapis;

	[STAThread]
	private static int Main(string[] args)
	{
		if (args.Length == 1 && args[0] == "--zarejestruj")
		{
			return Upgrader.Zarejestruj(Application.StartupPath);
		}
		if (args.Length == 1 && args[0] == "--wyrejestruj")
		{
			return Upgrader.Wyrejestruj();
		}
		bool createdNew;
		using (new Mutex(initiallyOwned: true, "SokolCCTVG_CommandCenter", out createdNew))
		{
			if (!createdNew)
			{
				MessageBox.Show("SOKÓŁ jest już uruchomiony.", "SOKÓŁ CCTVG", (MessageBoxButtons)0, (MessageBoxIcon)64);
				return 0;
			}
			try
			{
				SetProcessDpiAwarenessContext(new IntPtr(-4));
			}
			catch (Exception)
			{
			}
			Application.EnableVisualStyles();
			Application.SetCompatibleTextRenderingDefault(false);
			Directory.CreateDirectory(Base);
			if (!Ready())
			{
				return 0;
			}
			Upgrader.Pilnuj();
			do
			{
				Again = false;
				CentreCode centreCode = Settings.Load(Base);
				Remote = ((centreCode != null && !centreCode.Backup) ? centreCode : null);
				BackupOf = ((centreCode != null && centreCode.Backup) ? centreCode : null);
				if (Remote != null)
				{
					Home = Remote.Url + "/#k=" + Uri.EscapeDataString(Remote.Key);
				}
				else if (!StartCenter())
				{
					if (!Again)
					{
						break;
					}
					continue;
				}
				try
				{
					Run();
				}
				finally
				{
					StopServer();
				}
			}
			while (Again);
		}
		return 0;
	}

	private static bool Ready()
	{
		string value = null;
		try
		{
			value = Probe();
		}
		catch (Exception)
		{
		}
		if (!string.IsNullOrEmpty(value))
		{
			return true;
		}
		if ((int)MessageBox.Show("Brakuje składnika Microsoft Edge WebView2 Runtime.\n\nOtworzyć stronę pobierania Microsoftu?", "SOKÓŁ CCTVG", (MessageBoxButtons)4, (MessageBoxIcon)48) == 6)
		{
			Open("https://go.microsoft.com/fwlink/p/?LinkId=2124703");
		}
		return false;
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static string Probe()
	{
		return CoreWebView2Environment.GetAvailableBrowserVersionString();
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Run()
	{
		Application.Run((Form)(object)new Shell(null));
	}

	public static void Open(string url)
	{
		try
		{
			Process.Start(new ProcessStartInfo(url)
			{
				UseShellExecute = true
			});
		}
		catch (Exception)
		{
		}
	}

	private static bool TrainingOnly(string why)
	{
		if ((int)MessageBox.Show(why + "\n\nUruchomić sam tryb szkolenia (bez telefonów)?", "SOKÓŁ CCTVG", (MessageBoxButtons)4, (MessageBoxIcon)48) != 6)
		{
			return false;
		}
		Home = "https://sokol.example/index.html";
		return true;
	}

	private static bool StartCenter()
	{
		string text = NetRuntime.Find(OwnRuntime);
		if (text == null)
		{
			if ((int)MessageBox.Show("Żeby telefony mogły łączyć się z tym komputerem, SOKÓŁ potrzebuje darmowego składnika Microsoft ASP.NET Core 10.\n\nPobrać go teraz z serwerów Microsoftu? Trwa to zwykle kilka minut i jest potrzebne tylko raz.", "SOKÓŁ CCTVG", (MessageBoxButtons)4, (MessageBoxIcon)64) == 6)
			{
				Download download = new Download(OwnRuntime);
				try
				{
					((Form)download).ShowDialog();
					if (download.Error != null)
					{
						return TrainingOnly("Nie udało się pobrać składnika: " + download.Error + "\n\nMożna go też zainstalować ręcznie: dotnet.microsoft.com, ASP.NET Core Runtime 10, " + NetRuntime.Arch + ".");
					}
				}
				finally
				{
					((IDisposable)(object)download)?.Dispose();
				}
			}
			text = NetRuntime.Find(OwnRuntime);
			if (text == null)
			{
				return TrainingOnly("Bez tego składnika telefony nie połączą się z centrum.");
			}
		}
		string text2 = Path.Combine(Application.StartupPath, "server");
		string text3 = Path.Combine(Base, (BackupOf == null) ? "serwer" : ("serwer-zapas-" + BackupOf.Pin.Substring(0, 12)));
		string log = Path.Combine(text3, "serwer.log");
		try
		{
			Directory.CreateDirectory(text3);
			string text4 = "";
			if (BackupOf != null)
			{
				string text5 = Path.Combine(text3, "kod-zapasu.txt");
				File.WriteAllText(text5, Settings.Text(Base));
				text4 = " --zapas-plik \"" + text5 + "\"";
			}
			File.WriteAllText(log, "");
			ProcessStartInfo processStartInfo = new ProcessStartInfo(text, "\"" + Path.Combine(text2, "Sokol.Server.dll") + "\" --web \"" + Path.Combine(Application.StartupPath, "web") + "\" --apk \"" + Path.Combine(text2, "sokol.apk") + "\" --data \"" + text3 + "\"" + text4 + " --parent " + Process.GetCurrentProcess().Id);
			processStartInfo.UseShellExecute = false;
			processStartInfo.CreateNoWindow = true;
			processStartInfo.WorkingDirectory = text2;
			processStartInfo.RedirectStandardOutput = true;
			processStartInfo.RedirectStandardError = true;
			processStartInfo.EnvironmentVariables["DOTNET_ROOT"] = Path.GetDirectoryName(text);
			processStartInfo.EnvironmentVariables["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
			server = new Process
			{
				StartInfo = processStartInfo
			};
			object gate = new object();
			DataReceivedEventHandler value = (object s, DataReceivedEventArgs e) =>
			{
				if (e.Data != null)
				{
					lock (gate)
					{
						try
						{
							File.AppendAllText(log, e.Data + Environment.NewLine);
						}
						catch (Exception)
						{
						}
					}
				}
			};
			zapis = value;
			server.OutputDataReceived += value;
			server.ErrorDataReceived += value;
			server.Start();
			server.BeginOutputReadLine();
			server.BeginErrorReadLine();
			for (int num = 0; num < 160; num++)
			{
				if (server.HasExited)
				{
					break;
				}
				if (Answers() && !server.HasExited)
				{
					Home = "http://127.0.0.1:5090/#k=" + Uri.EscapeDataString(File.ReadAllText(Path.Combine(text3, "klucz-dowodcy.txt")).Trim());
					Pilnuj(server);
					NieUsypiaj(true);
					return true;
				}
				Thread.Sleep(250);
			}
			if (BackupOf != null && server.HasExited && server.ExitCode == 3)
			{
				DialogResult val = MessageBox.Show("Nie udało się połączyć z głównym serwerem: " + BackupOf.Url + "\n\nPrzy pierwszym uruchomieniu główny serwer musi działać. Sprawdź, czy oba komputery są w tej samej sieci Wi‑Fi (albo czy działa internet) i czy na głównym jest włączony SOKÓŁ.\n\nTak – spróbuj ponownie\nNie – zmień serwer", "SOKÓŁ CCTVG", (MessageBoxButtons)3, (MessageBoxIcon)48);
				if ((int)val == 6)
				{
					Again = true;
				}
				else if ((int)val == 7)
				{
					ChooseServer(null);
					Again = true;
				}
				return false;
			}
			StopServer();
			return TrainingOnly("Serwer dla telefonów nie wystartował. Możliwe, że port 5090 lub 5443 zajmuje inny program.\nSzczegóły: " + log);
		}
		catch (Exception ex)
		{
			StopServer();
			return TrainingOnly("Nie udało się uruchomić serwera: " + ex.Message);
		}
	}

	private static bool Answers()
	{
		try
		{
			HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:5090/pobierz");
			httpWebRequest.Proxy = null;
			httpWebRequest.Timeout = 1000;
			using (httpWebRequest.GetResponse())
			{
				return true;
			}
		}
		catch (Exception)
		{
			return false;
		}
	}

	private static void StopServer()
	{
		NieUsypiaj(false);
		lock (startGate)
		{
			zmiana++;
			try
			{
				if (ServerRunning)
				{
					server.Kill();
					server.WaitForExit(5000);
				}
			}
			catch (Exception)
			{
			}
			server = null;
		}
	}

	public static bool ChooseServer(IWin32Window owner)
	{
		ServerDialog serverDialog = new ServerDialog((Remote != null) ? 1 : ((BackupOf != null) ? 2 : 0));
		try
		{
			if ((int)((Form)serverDialog).ShowDialog(owner) != 1)
			{
				return false;
			}
			Settings.Save(Base, serverDialog.Code);
			Again = true;
			return true;
		}
		finally
		{
			((IDisposable)(object)serverDialog)?.Dispose();
		}
	}
}
