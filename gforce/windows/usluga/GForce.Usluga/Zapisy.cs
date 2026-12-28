using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace GForce.Usluga;

public sealed class Zapisy(Rdzen r, string dane, string poStarcie)
{
	private readonly Baza b = r.B;

	private readonly string kat = Path.Combine(dane, "kopie");

	private long zmiany = -1L;

	private long nast;

	private string opLast;

	public static readonly long Od = Rdzen.Teraz;

	private readonly object brama = new object();

	public long? Ostatni
	{
		get
		{
			FileInfo fileInfo = Pliki(kat).FirstOrDefault();
			if (fileInfo == null)
			{
				return null;
			}
			return new DateTimeOffset(fileInfo.LastWriteTimeUtc).ToUnixTimeMilliseconds();
		}
	}

	public static bool Dobra(string f)
	{
		try
		{
			using Baza baza = new Baza(f);
			return baza.Jeden("PRAGMA quick_check(1)")?.Values.First() as string == "ok" && baza.Jeden("SELECT count(*) n FROM sqlite_master WHERE name='konta'").N("n") == 1;
		}
		catch (Exception ex) when (((ex is InvalidOperationException || ex is IOException) ? 1 : 0) != 0)
		{
			return false;
		}
	}

	private static IEnumerable<FileInfo> Pliki(string kat)
	{
		if (!Directory.Exists(kat))
		{
			return Array.Empty<FileInfo>();
		}
		return (from f in new DirectoryInfo(kat).GetFiles("*.db")
			where f.Name.StartsWith("auto-") || f.Name.StartsWith("reczny-") || f.Name.StartsWith("przed-wczytaniem-")
			select f).OrderByDescending((FileInfo f) =>
		{
			string name = f.Name;
			int length = name.Length;
			int num = length - 18;
			return name.Substring(num, length - num);
		});
	}

	public static string PrzyStarcie(string dane)
	{
		string path = Path.Combine(dane, "kopie");
		string text = Path.Combine(dane, "baza", "sokol.db");
		if (File.Exists(text) && new FileInfo(text).Length > 0 && Dobra(text))
		{
			return null;
		}
		bool flag = File.Exists(text) && new FileInfo(text).Length > 0;
		if (!flag && !Pliki(path).Any())
		{
			return null;
		}
		foreach (FileInfo item in Pliki(path))
		{
			if (!Dobra(item.FullName))
			{
				continue;
			}
			string text2 = DateTime.Now.ToString("yyyyMMdd-HHmmss");
			string[] array = new string[3] { "", "-wal", "-shm" };
			foreach (string text3 in array)
			{
				if (File.Exists(text + text3))
				{
					File.Move(text + text3, Path.Combine(path, "uszkodzona-" + text2 + ".db" + text3), overwrite: true);
				}
			}
			File.Copy(item.FullName, text);
			return $"Baza była {(flag ? "uszkodzona" : "niedostępna")}. Wczytano zapis z {item.LastWriteTime:dd.MM.yyyy HH:mm}.";
		}
		if (!flag)
		{
			return null;
		}
		return "Baza jest uszkodzona, a nie ma dobrego zapisu.";
	}

	public string Zapisz(string rodzaj)
	{
		lock (brama)
		{
			string text = Path.Combine(kat, $"{rodzaj}-{DateTime.Now:yyyyMMdd-HHmmss}.db");
			b.Kopia(text + ".tmp");
			File.Move(text + ".tmp", text, overwrite: true);
			zmiany = Zmian();
			nast = Rdzen.Teraz + 3600000;
			Sprzataj();
			return text;
		}
	}

	private long Zmian()
	{
		return b.Jeden("SELECT total_changes() n").N("n");
	}

	private void Sprzataj()
	{
		List<FileInfo> source = (from f in Pliki(kat)
			where f.Name.StartsWith("auto-")
			select f).ToList();
		HashSet<string> dni = (from g in (from f in source
				group f by f.Name.Substring(5, 8)).Take(30)
			select g.First().Name).ToHashSet();
		foreach (FileInfo item in from f in source.Skip(24)
			where !dni.Contains(f.Name)
			select f)
		{
			Usun(item);
		}
		foreach (FileInfo item2 in (from f in Pliki(kat)
			where f.Name.StartsWith("reczny-")
			select f).Skip(20))
		{
			Usun(item2);
		}
		foreach (FileInfo item3 in (from f in Pliki(kat)
			where f.Name.StartsWith("przed-wczytaniem-")
			select f).Skip(10))
		{
			Usun(item3);
		}
		static void Usun(FileInfo f)
		{
			try
			{
				f.Delete();
			}
			catch (IOException)
			{
			}
		}
	}

	public void Tyknij()
	{
		string text = string.Join(",", from x in b.Q("SELECT id, stan FROM operacje WHERE stan<>'planowana' ORDER BY id")
			select x.S("id") + x.S("stan"));
		bool flag = opLast != null && text != opLast;
		opLast = text;
		if (flag || Rdzen.Teraz >= nast)
		{
			if (flag || Zmian() != zmiany)
			{
				string path = Zapisz("auto");
				Log.Pisz("Zapis serwera: " + Path.GetFileName(path));
			}
			else
			{
				nast = Rdzen.Teraz + 3600000;
			}
		}
	}

	public void Zamykanie()
	{
		try
		{
			if (Zmian() != zmiany)
			{
				Zapisz("auto");
			}
		}
		catch (Exception ex)
		{
			Log.Pisz("BŁĄD zapisu przy zamykaniu: " + ex.Message);
		}
	}

	private static IEnumerable<FileInfo> Szyfrowane(string kat)
	{
		return !Directory.Exists(kat) ? Array.Empty<FileInfo>() : new DirectoryInfo(kat).GetFiles("*.sgk").OrderByDescending((FileInfo f) => f.LastWriteTimeUtc);
	}

	/// <summary>Świeża kopia zaszyfrowana hasłem, do wyniesienia na pendrive. Hasła program nigdzie nie zapisuje.</summary>
	private object Eksport(Kto k, JsonElement e)
	{
		if (!Wolno(k))
		{
			throw new Blad(403, "Na tym komputerze jest kilka sztabów. Kopię robi administrator główny.");
		}
		r.Hamuj("eksport", 5, 60);
		Rdzen.SprawdzHaslo(e.Tajne("haslokopii"), e.Tajne("haslokopii2"));
		lock (brama)
		{
			Directory.CreateDirectory(kat);
			string cel = Path.Combine(kat, $"szyfrowana-{DateTime.Now:yyyyMMdd-HHmmss}.sgk");
			string jawny = Path.Combine(dane, "baza", "eksport.tmp");
			try
			{
				File.Delete(jawny);
				b.Kopia(jawny);
				Szyfr.Zaszyfruj(jawny, cel + ".tmp", e.Tajne("haslokopii"));
				File.Move(cel + ".tmp", cel, overwrite: true);
			}
			finally
			{
				File.Delete(jawny);
				File.Delete(cel + ".tmp");
			}
			r.Hist(k.Sztab, k, "zaszyfrowana kopia", null, Path.GetFileName(cel), "wykonano");
			r.Zmiana(k.Sztab);
			return new
			{
				nazwa = Path.GetFileName(cel),
				katalog = kat
			};
		}
	}

	private bool Wolno(Kto k)
	{
		if (!k.Super)
		{
			if (k.Admin)
			{
				return b.Jeden("SELECT count(*) n FROM sztaby").N("n") == 1;
			}
			return false;
		}
		return true;
	}

	private static object Op(FileInfo f)
	{
		string name = f.Name;
		string rodzaj;
		if (f.Name.StartsWith("auto-"))
		{
			rodzaj = "samoczynny";
		}
		else if (f.Name.EndsWith(".sgk"))
		{
			rodzaj = "zaszyfrowany";
		}
		else
		{
			rodzaj = (f.Name.StartsWith("reczny-") ? "ręczny" : "przed wczytaniem");
		}
		return new
		{
			nazwa = name,
			rodzaj = rodzaj,
			czas = new DateTimeOffset(f.LastWriteTimeUtc).ToUnixTimeMilliseconds(),
			rozmiar = f.Length
		};
	}

	public object Lista(Kto k)
	{
		return new
		{
			wolno = Wolno(k),
			lista = (k.Admin ? Szyfrowane(kat).Take(20).Concat(Pliki(kat).Take(80)).Select(Op).ToArray() : Array.Empty<object>()),
			czuwanie = Czuwanie.Wlaczone,
			poStarcie = poStarcie,
			katalog = (k.Admin ? kat : null)
		};
	}

	public object Rob(Kto k, string co, JsonElement e)
	{
		if (!k.Admin)
		{
			throw new Blad(403, "Zapisami serwera zarządza administrator.");
		}
		switch (co)
		{
		case null:
		{
			r.Hamuj("zapis", 10, 60);
			string path = Zapisz("reczny");
			r.Hist(k.Sztab, k, "zapis serwera", null, Path.GetFileName(path), "wykonano");
			r.Zmiana(k.Sztab);
			return new
			{
				nazwa = Path.GetFileName(path)
			};
		}
		case "czuwanie":
			if (!Wolno(k))
			{
				throw new Blad(403, "To ustawienie zmienia administrator główny.");
			}
			Czuwanie.Ustaw(b, e.Tak("wlacz"));
			return new
			{
				ok = true
			};
		case "eksport":
			return Eksport(k, e);
		case "wczytaj":
			return Wczytaj(k, e);
		default:
			throw new Blad(404, "Nieznana czynność.");
		}
	}

	private object Wczytaj(Kto k, JsonElement e)
	{
		if (!Wolno(k))
		{
			throw new Blad(403, "Na tym komputerze jest kilka sztabów. Zapis wczytuje administrator główny.");
		}
		r.Hamuj("wczytaj:" + k.Id, 6, 600);
		if (!Rdzen.Zgodne(b.Jeden("SELECT haslo FROM konta WHERE id=?", k.Id).S("haslo"), e.Tajne("haslo")))
		{
			throw new Blad(403, "Złe hasło.");
		}
		r.Zwolnij("wczytaj:" + k.Id);
		FileInfo z = Szyfrowane(kat).Concat(Pliki(kat)).FirstOrDefault((FileInfo f) => f.Name == e.T("nazwa", 80)) ?? throw new Blad(404, "Nie ma takiego zapisu.");
		if (z.Name.EndsWith(".sgk"))
		{
			r.Hamuj("odszyfruj", 6, 600);
			string jawny = Path.Combine(dane, "baza", "odszyfrowany.db");
			string[] konce = new string[3] { "", "-wal", "-shm" };
			lock (brama)
			{
				try
				{
					foreach (string x in konce)
					{
						File.Delete(jawny + x);
					}
					if (!Szyfr.Odszyfruj(z.FullName, jawny, e.Tajne("haslokopii")))
					{
						throw new Blad(403, "Złe hasło kopii albo plik jest uszkodzony.");
					}
					r.Zwolnij("odszyfruj");
					return WczytajPlik(k, z.Name, jawny);
				}
				finally
				{
					foreach (string x in konce)
					{
						File.Delete(jawny + x);
					}
				}
			}
		}
		return WczytajPlik(k, z.Name, z.FullName);
	}

	private object WczytajPlik(Kto k, string nazwa, string plik)
	{
		if (!Dobra(plik))
		{
			throw new Blad(409, "Ten zapis jest uszkodzony. Wybierz inny.");
		}
		lock (brama)
		{
			string text = Path.Combine(dane, "baza", "wczytywany.db");
			string[] array = new string[3] { "", "-wal", "-shm" };
			foreach (string text2 in array)
			{
				File.Delete(text + text2);
			}
			File.Copy(plik, text);
			using (Baza baza = new Baza(text))
			{
				Schemat.Aktualizuj(baza, kat);
			}
			Zapisz("przed-wczytaniem");
			b.W("ATTACH DATABASE ? AS zapis", text);
			try
			{
				b.Tx(() =>
				{
					b.W("PRAGMA defer_foreign_keys=ON");
					List<Wiersz> list = b.Q("SELECT id, powod FROM konta WHERE stan='zawieszone'");
					List<Wiersz> list2 = b.Q("SELECT * FROM urzadzenia WHERE odlaczono IS NOT NULL");
					List<Wiersz> list3 = b.Q("SELECT * FROM prosby");
					List<Wiersz> list4 = b.Q("SELECT id, wazne FROM sztaby");
					List<Wiersz> dwa = b.Q("SELECT * FROM dwa WHERE wlaczono IS NOT NULL");
					List<Wiersz> dwakody = b.Q("SELECT * FROM dwakody");
					foreach (string item in from x in b.Q("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'")
						select x.S("name") into n
						where n != "meta" && n != "historia" && n != "przekazania"
						select n)
					{
						b.W("DELETE FROM main." + item);
						string value = string.Join(",", from x in b.Q("PRAGMA main.table_info(" + item + ")")
							select x.S("name"));
						b.W($"INSERT INTO main.{item}({value}) SELECT {value} FROM zapis.{item}");
					}
					// wydane protokoły zostają, żeby numer nigdy się nie powtórzył
					b.W("INSERT OR IGNORE INTO main.przekazania SELECT * FROM zapis.przekazania");
					b.W("DELETE FROM sesje");
					b.W("DELETE FROM kody");
					foreach (Wiersz item2 in list)
					{
						b.W("UPDATE konta SET stan='zawieszone', powod=? WHERE id=? AND stan='aktywne'", item2["powod"], item2.S("id"));
					}
					foreach (Wiersz item3 in list2)
					{
						b.W("INSERT INTO urzadzenia(id,konto,nazwa,rodzaj,pierwszy,ostatnio,odlaczono,odlaczyl,powod) SELECT ?,?,?,?,?,?,?,?,? WHERE EXISTS(SELECT 1 FROM konta WHERE id=?) ON CONFLICT(id,konto) DO UPDATE SET odlaczono=excluded.odlaczono, odlaczyl=excluded.odlaczyl, powod=excluded.powod", item3["id"], item3["konto"], item3["nazwa"], item3["rodzaj"], item3["pierwszy"], item3["ostatnio"], item3["odlaczono"], item3["odlaczyl"], item3["powod"], item3["konto"]);
					}
					foreach (Wiersz item4 in list3)
					{
						b.W("INSERT INTO prosby(id,sztab,dane,czas,uzyto) VALUES(?,?,?,?,?) ON CONFLICT(id) DO UPDATE SET uzyto=coalesce(excluded.uzyto, uzyto)", item4["id"], item4["sztab"], item4["dane"], item4["czas"], item4["uzyto"]);
					}
					foreach (Wiersz item5 in list4)
					{
						b.W("UPDATE sztaby SET wazne=? WHERE id=?", item5["wazne"], item5.S("id"));
					}
					// stary zapis nie może wyłączyć drugiego składnika ani ożywić użytych kodów
					foreach (Wiersz x in dwa)
					{
						b.W("DELETE FROM dwakody WHERE konto=?", x.S("konto"));
						b.W("INSERT INTO dwa(konto,sekret,wlaczono,krok) SELECT ?,?,?,? WHERE EXISTS(SELECT 1 FROM konta WHERE id=?) ON CONFLICT(konto) DO UPDATE SET sekret=excluded.sekret, wlaczono=excluded.wlaczono, krok=excluded.krok", x["konto"], x["sekret"], x["wlaczono"], x["krok"], x["konto"]);
						foreach (Wiersz y in dwakody.Where((Wiersz y) => y.S("konto") == x.S("konto")))
						{
							b.W("INSERT INTO dwakody(konto,skrot,uzyto) SELECT ?,?,? WHERE EXISTS(SELECT 1 FROM konta WHERE id=?)", y["konto"], y["skrot"], y["uzyto"], y["konto"]);
						}
					}
					b.W("UPDATE operacje SET odliczanie=NULL");
					r.Hist(k.Sztab, k, "wczytanie zapisu serwera", null, nazwa, "wykonano");
					return 0;
				});
			}
			finally
			{
				b.W("DETACH DATABASE zapis");
				array = new string[3] { "", "-wal", "-shm" };
				foreach (string text3 in array)
				{
					try
					{
						File.Delete(text + text3);
					}
					catch (IOException)
					{
					}
				}
			}
			opLast = null;
			Log.Pisz("Wczytano zapis " + nazwa + ", polecenie: " + k.Nazwa);
			return new
			{
				ok = true
			};
		}
	}
}
