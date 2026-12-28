using System.Threading.Tasks;
using System.Text.Json;
using System.Diagnostics;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace GForce;

public sealed class DziennikW : Widok
{
	private readonly StackPanel l = new StackPanel();

	private readonly Przycisk[] z;

	private int kt;

	private readonly TextBox t = U.Tx("", "Wpis do dziennika", 500);

	private readonly Grid wp;

	public DziennikW()
	{
		Margin = new Thickness(8.0);
		z = new string[3] { "Dziennik operacji", "Historia kont i zmian", "Zakończone operacje" }.Select((string n, int i) => U.P(n, null, () =>
		{
			kt = i;
			Odswiez();
		}, Rodzaj.Zakladka)).ToArray();
		wp = U.Siatka("*,8,auto", null, t, null, U.Pa("Dodaj wpis", "plus", async () =>
		{
			await Widok.Api("operacja/wpis", new
			{
				tekst = t.Text
			});
			t.Text = "";
		}, Rodzaj.Glowny));
		Grid element = new Grid
		{
			Children = 
			{
				(UIElement)new PlytaTlo
				{
					Nag = false
				},
				(UIElement)U.Siatka("*", "auto,auto,*", U.Siatka("*,*,*,auto,auto", null, z[0], z[1], z[2], rap.M(8.0, 4.0, 0.0, 4.0), U.P("Zapisz do pliku", "plik", Zapisz).M(8.0, 4.0, 8.0, 4.0)).M(1.0, 1.0, 1.0), wp.M(14.0, 12.0, 14.0), U.Przewin(l.M(14.0, 12.0, 14.0, 12.0)))
			}
		};
		Children.Add(element);
	}

	private static UIElement W(string czas, string kol, string a, string b, string kto)
	{
		return U.Siatka("150,6,190,*,220", null, U.Mono(czas, 14.0, "Mut"), new Border
		{
			Background = Motyw.B(kol),
			Width = 4.0,
			HorizontalAlignment = HorizontalAlignment.Left
		}, U.T(a, 15.0, "Tekst", gruby: true).M(8.0), U.T(b).M(8.0, 0.0, 12.0), U.T(kto, 14.0, "Mut")).M(0.0, 4.0, 0.0, 4.0);
	}

	private static string Wyn(MisjaD m)
	{
		if (m != null)
		{
			return $"{m.Pkt} z {m.Max} pkt";
		}
		return "";
	}

	private readonly Przycisk rap = U.Pa("Raport", "plik", () => Raport(Widok.D.operacja.id));

	public override void Odswiez()
	{
		for (int i = 0; i < 3; i++)
		{
			z[i].Aktywny = i == kt;
		}
		z[1].Wid(Widok.D.Admin);
		wp.Wid(kt == 0 && Widok.D.operacja != null);
		rap.Wid(kt == 0 && Widok.D.Dowodzi && Widok.D.operacja != null);
		l.Children.Clear();
		if (kt == 0)
		{
			foreach (WpisD item in Enumerable.Reverse(Widok.D.dziennik))
			{
				l.Children.Add(W(Geo.Dhm(item.czas), OsCzasu.Kol(item.rodzaj), (item.rodzaj == "jednostka") ? "formacja" : item.rodzaj, item.tekst, item.autor));
			}
			if (Widok.D.dziennik.Count == 0)
			{
				l.Children.Add(U.T("Dziennik zapełni się po założeniu operacji.", 16.0, "Mut"));
			}
			return;
		}
		if (kt == 1)
		{
			foreach (HistD historium in Widok.D.historia)
			{
				UIElementCollection children = l.Children;
				string czas = Geo.Czas(historium.czas).ToString("dd.MM HH:mm:ss");
				string wynik = historium.wynik;
				string kol = ((wynik == "błędne hasło" || wynik == "odrzucono") ? "Czerwony" : "Aktywny");
				string dzialanie = historium.dzialanie;
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(3, 3);
				defaultInterpolatedStringHandler.AppendFormatted(historium.kontonazwa);
				string opis = historium.opis;
				object obj;
				if (opis == null || opis.Length <= 0)
				{
					obj = "";
				}
				else
				{
					opis = historium.kontonazwa;
					obj = ((opis != null && opis.Length > 0) ? ": " : "") + historium.opis;
				}
				defaultInterpolatedStringHandler.AppendFormatted((string)obj);
				defaultInterpolatedStringHandler.AppendLiteral(" (");
				defaultInterpolatedStringHandler.AppendFormatted(historium.wynik);
				defaultInterpolatedStringHandler.AppendLiteral(")");
				children.Add(W(czas, kol, dzialanie, defaultInterpolatedStringHandler.ToStringAndClear(), historium.autor));
			}
			return;
		}
		foreach (Operacja item2 in Widok.D.archiwum)
		{
			UIElementCollection children2 = l.Children;
			string czas2 = Geo.Czas(item2.koniec.GetValueOrDefault()).ToString("dd.MM.yyyy");
			string kryptonim = item2.kryptonim;
			string rodzaj = item2.rodzaj;
			string miejsce = item2.miejsce;
			string text = ((miejsce != null && miejsce.Length > 0) ? (", " + item2.miejsce) : "");
			long? start = item2.start;
			object obj2;
			if (start.HasValue)
			{
				long valueOrDefault = start.GetValueOrDefault();
				obj2 = ", trwała " + TimeSpan.FromMilliseconds((item2.koniec ?? valueOrDefault) - valueOrDefault).ToString("hh\\:mm");
			}
			else
			{
				obj2 = ", nierozpoczęta";
			}
			children2.Add(W(czas2, "Bursztyn", kryptonim, rodzaj + text + (string)obj2, Wyn(item2.Misja)));
			string idOp = item2.id;
			children2.Add(U.Zawin(U.Pa("Raport", "plik", () => Raport(idOp)), item2.start.HasValue ? U.Pa("Przekaż służbom", "tarcza", () => PrzekazW.Pokaz(idOp, kryptonim)) : null, item2.start.HasValue ? U.Pa("Odtwórz przebieg", "prawo", () => Zapisz("odtworz/" + idOp, "Przebieg", "Zapisano. Odtwarzacz otworzy się w przeglądarce. Plik zawiera nazwy i pozycje ludzi, więc udostępniaj go ostrożnie.")) : null, item2.start.HasValue ? U.Pa("Wyniki i ocena", "ok", () => OcenaW.Pokaz(idOp, kryptonim)) : null).M(164.0, 0.0, 0.0, 8.0));
		}
		if (Widok.D.archiwum.Count == 0)
		{
			l.Children.Add(U.T("Nie ma jeszcze zakończonych operacji.", 16.0, "Mut"));
		}
	}

	/// <summary>Zapisuje raport i otwiera go w przeglądarce. Tam: Drukuj, Zapisz jako PDF.</summary>
	private static Task Raport(string id) => Zapisz("raport/" + id, "Raport", "Raport zapisany. W przeglądarce kliknij „Drukuj albo zapisz PDF”.");

	private static async Task Zapisz(string skad, string opis, string gotowe)
	{
		Zachowaj(await Klient.Api(skad), opis, gotowe);
	}

	/// <summary>Zapisuje stronę z serwera i otwiera ją w przeglądarce. Zwraca false, gdy człowiek zrezygnował.</summary>
	public static bool Zachowaj(JsonElement r, string opis, string gotowe)
	{
		SaveFileDialog z = new SaveFileDialog { FileName = r.GetProperty("nazwa").GetString(), Filter = opis + "|*.html" };
		if (z.ShowDialog() != true) return false;
		try { File.WriteAllText(z.FileName, r.GetProperty("html").GetString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true)); }
		catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { throw new BladApi(500, "Nie udało się zapisać pliku: " + e.Message); }
		Okno.Ja.Komunikat(gotowe);
		try { Process.Start(new ProcessStartInfo(z.FileName) { UseShellExecute = true }); } catch (System.ComponentModel.Win32Exception) { }
		return true;
	}

	private void Zapisz()
	{
		IEnumerable<string[]> source = ((kt == 1) ? Widok.D.historia.Select((HistD h) => new string[6]
		{
			Geo.Dhm(h.czas),
			h.autor,
			h.dzialanie,
			h.kontonazwa,
			h.wynik,
			h.opis
		}).Prepend(new string[6] { "Czas", "Autor", "Działanie", "Konto", "Wynik", "Opis" }) : Widok.D.dziennik.Select((WpisD x) =>
		{
			string[] array = new string[5]
			{
				Geo.Dhm(x.czas),
				(x.rodzaj == "jednostka") ? "formacja" : x.rodzaj,
				x.tekst,
				x.autor,
				null
			};
			double? lat = x.lat;
			object obj = ((!lat.HasValue) ? "" : Geo.Mgrs(lat.GetValueOrDefault(), x.lon.Value));
			array[4] = (string)obj;
			return array;
		}).Prepend(new string[5] { "Czas", "Rodzaj", "Treść", "Autor", "MGRS" }));
		SaveFileDialog saveFileDialog = new SaveFileDialog
		{
			FileName = ((kt == 1) ? "historia-" : "dziennik-") + DateTime.Now.ToString("yyyy-MM-dd") + ".csv",
			Filter = "Arkusz CSV|*.csv"
		};
		if (saveFileDialog.ShowDialog() == true)
		{
			File.WriteAllText(saveFileDialog.FileName, string.Join("\r\n", source.Select((string[] r) => string.Join(";", r.Select(Q)))), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
			Okno.Ja.Komunikat("Zapisano plik.");
		}
		static string Q(string s)
		{
			s = (s ?? "").Replace("\n", " ");
			if (s.Length > 0 && "=+-@".Contains(s[0]))
			{
				s = "'" + s;
			}
			return "\"" + s.Replace("\"", "\"\"") + "\"";
		}
	}
}
