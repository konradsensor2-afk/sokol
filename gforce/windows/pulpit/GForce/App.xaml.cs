using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;

namespace GForce;

public partial class App : Application
{
	private Mutex jedna;

	private EventWaitHandle gotowy;

	public static readonly string Wersja = typeof(App).Assembly.GetName().Version.ToString(3);

	protected override void OnStartup(StartupEventArgs e)
	{
		base.OnStartup(e);
		CultureInfo cultureInfo = new CultureInfo("pl-PL");
		Thread currentThread = Thread.CurrentThread;
		CultureInfo cultureInfo2 = (Thread.CurrentThread.CurrentUICulture = cultureInfo);
		CultureInfo cultureInfo4 = cultureInfo2;
		cultureInfo2 = (currentThread.CurrentCulture = cultureInfo4);
		CultureInfo.DefaultThreadCurrentCulture = (CultureInfo.DefaultThreadCurrentUICulture = cultureInfo2);
		List<string> a = e.Args.ToList();
		if (int.TryParse(Op("--port"), out var result))
		{
			Klient.Port = result;
		}
		string text = Op("--dane");
		if (text != null)
		{
			Klient.KatDanych = text;
		}
		string text2 = Op("--uzytkownik");
		if (text2 != null)
		{
			Klient.KatUzytkownika = text2;
		}
		try
		{
			string path = Path.Combine(AppContext.BaseDirectory, "rola.txt");
			bool flag;
			switch (Op("--rola") ?? (File.Exists(path) ? File.ReadAllText(path).Trim() : null))
			{
			case "glowny":
			case "zapasowy":
			case "sztabowiec":
				flag = true;
				break;
			default:
				flag = false;
				break;
			}
			if (flag)
			{
				Klient.Rola = Op("--rola") ?? File.ReadAllText(path).Trim();
			}
		}
		catch (IOException)
		{
		}
		DispatcherUnhandledException += (object _, DispatcherUnhandledExceptionEventArgs e2) =>
		{
			Zapisz(e2.Exception);
			e2.Handled = true;
			if (Okno.Ja != null)
			{
				Okno.Ja.Komunikat("Wystąpił błąd programu. Opis zapisano w pliku pulpit.log.", blad: true);
			}
			else
			{
				MessageBox.Show(e2.Exception.Message, "SOKÓŁ G-Force");
				Shutdown(1);
			}
		};
		TaskScheduler.UnobservedTaskException += (object? _, UnobservedTaskExceptionEventArgs e2) =>
		{
			Zapisz(e2.Exception);
			e2.SetObserved();
		};
		Motyw.Ustaw(Ustawienia.Czytaj("noc") == "1");
		FrameworkElement.LanguageProperty.OverrideMetadata(typeof(FrameworkElement), new FrameworkPropertyMetadata(XmlLanguage.GetLanguage("pl-PL")));
		string text3 = Op("--potwierdz");
		if (text3 != null)
		{
			Podniesione.Potwierdz(text3);
			return;
		}
		if (a.Contains("--odzyskaj"))
		{
			if (!Podniesione.Administrator)
			{
				Podniesione.Uruchom("--odzyskaj");
				Shutdown();
			}
			else
			{
				new OknoOdzyskiwania().Show();
			}
			return;
		}
		if (a.Contains("--instalator") || a.Contains("--odinstaluj"))
		{
			bool us = a.Contains("--odinstaluj");
			bool flag2 = a.Contains("--cicho");
			if (!Podniesione.Administrator)
			{
				object obj;
				if (us)
				{
					obj = (flag2 ? "--odinstaluj --cicho" : "--odinstaluj");
				}
				else
				{
					string text4 = Op("--rola");
					obj = "--instalator" + ((text4 != null) ? (" --rola " + text4) : "");
				}
				Podniesione.Uruchom((string)obj);
				Shutdown();
				return;
			}
			Mutex mutex = new Mutex(initiallyOwned: true, "SOKOL-G-Force-Instalator-okno", out var createdNew);
			if (!createdNew)
			{
				Shutdown(3);
				return;
			}
			jedna = mutex;
			Exit += delegate
			{
				Silnik.PoZamknieciu();
			};
			bool flag3;
			switch (Op("--rola"))
			{
			case "glowny":
			case "zapasowy":
			case "sztabowiec":
				flag3 = true;
				break;
			default:
				flag3 = false;
				break;
			}
			string ro = (flag3 ? Op("--rola") : null);
			if (flag2)
			{
				int exitCode = 0;
				try
				{
					if (us)
					{
						Silnik.Odinstaluj(zDanymi: false);
					}
					else
					{
						(string, string, string) tuple = Silnik.Zainstalowana();
						new Silnik(ro ?? tuple.Item3 ?? "glowny", tuple.Item2 ?? Op("--folder") ?? Silnik.Domyslny, pulpit: true).Instaluj();
					}
				}
				catch (IOException x)
				{
					Zapisz(x);
					exitCode = 2;
				}
				Shutdown(exitCode);
			}
			else
			{
				ShutdownMode = ShutdownMode.OnMainWindowClose;
				Okno ok = new Okno(() => new Instalator(ro, us));
				ok.ContentRendered += delegate
				{
					gotowy = new EventWaitHandle(initialState: true, EventResetMode.ManualReset, "SOKOL-G-Force-Instalator-gotowy");
					ok.Topmost = true;
					ok.Activate();
					ok.Topmost = false;
				};
				ok.Show();
			}
			return;
		}
		Exit += delegate
		{
			Obraz.Wszystko();
		};
		string text5 = Klient.Port.ToString();
		string text6 = Op("--uzytkownik");
		jedna = new Mutex(initiallyOwned: true, "SOKOL-G-Force-" + text5 + ((text6 != null) ? string.Concat("-", string.Concat(text6.Where(char.IsLetterOrDigit))) : ""), out var createdNew2);
		if (!createdNew2)
		{
			Process[] processesByName = Process.GetProcessesByName(Process.GetCurrentProcess().ProcessName);
			foreach (Process process in processesByName)
			{
				if (process.Id != Environment.ProcessId && process.MainWindowHandle != IntPtr.Zero)
				{
					SetForegroundWindow(process.MainWindowHandle);
				}
			}
			Shutdown();
		}
		else
		{
			new Okno().Show();
			Upgrader.Pilnuj();
		}
		string Op(string n)
		{
			int num2 = a.IndexOf(n);
			if (num2 < 0 || num2 + 1 >= a.Count)
			{
				return null;
			}
			return a[num2 + 1];
		}
	}

	[DllImport("user32")]
	private static extern bool SetForegroundWindow(nint h);

	public static void Zapisz(Exception x)
	{
		try
		{
			Directory.CreateDirectory(Klient.KatUzytkownika);
			File.AppendAllText(Path.Combine(Klient.KatUzytkownika, "pulpit.log"), $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {x}{Environment.NewLine}");
		}
		catch (IOException)
		{
		}
	}
}
