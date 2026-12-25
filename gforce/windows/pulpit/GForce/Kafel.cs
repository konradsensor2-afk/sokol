using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace GForce;

public sealed class Kafel : Grid
{
	public readonly string Id;

	private readonly Podglad pod;

	private readonly string nazwa;

	private readonly Przycisk nag;

	private Nagranie n;

	public bool Nagrywa => n != null;

	public Kafel(string id, string nazwa, string ikona, Action powieksz, Action zamknij, Action koniec)
	{
		Kafel kafel = this;
		Id = id;
		this.nazwa = nazwa;
		pod = new Podglad(id, double.PositiveInfinity, ikona == "termo")
		{
			Cursor = Cursors.Hand,
			ToolTip = "Kliknij, aby powiększyć lub zmniejszyć"
		};
		pod.MouseLeftButtonUp += (object _, MouseButtonEventArgs _) =>
		{
			powieksz();
		};
		pod.Klatka += (byte[] j) =>
		{
			if (kafel.n != null && !kafel.n.Dziala)
			{
				kafel.Stop("Nagrywanie przerwane. Sprawdź wolne miejsce na dysku.");
			}
			kafel.n?.Klatka(j);
		};
		nag = U.P("", "nagraj", Nagraj, Rodzaj.Duch).Dymek("Nagrywaj");
		StackPanel narzedzia = U.Poziom(nag, U.P("", "foto", Zdjecie, Rodzaj.Duch).Dymek("Zapisz zdjęcie"), (koniec == null) ? null : U.P("", "odlacz", koniec, Rodzaj.Duch).Dymek("Zakończ nadawanie z telefonu"), U.P("", "x", zamknij, Rodzaj.Duch).Dymek("Schowaj"));
		Children.Add(U.Panel(nazwa, ikona, pod, narzedzia, przewijaj: false, 2.0));
		Margin = new Thickness(0.0, 0.0, 6.0, 6.0);
	}

	private void Nagraj()
	{
		if (n != null)
		{
			Stop(null);
			return;
		}
		if (pod.Ostatnia == null)
		{
			Okno.Ja.Komunikat("Nie ma jeszcze obrazu do nagrania.", blad: true);
			return;
		}
		try
		{
			n = new Nagranie(nazwa, pod.Obrot);
			nag.Aktywny = true;
			nag.Dymek("Zakończ nagrywanie");
			pod.Nagrywa = true;
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException || ex is Win32Exception) ? true : false)
		{
			n = null;
			Okno.Ja.Komunikat("Nie udało się zacząć nagrywania: " + ex.Message, blad: true);
		}
	}

	private async void Stop(string blad)
	{
		Nagranie x = n;
		n = null;
		nag.Aktywny = false;
		nag.Dymek("Nagrywaj");
		pod.Nagrywa = false;
		if (x != null)
		{
			await x.Zakoncz();
			Okno.Ja.Komunikat(blad ?? ("Nagranie zapisane: " + x.Plik), blad != null);
		}
	}

	private void Zdjecie()
	{
		if (pod.Ostatnia == null)
		{
			Okno.Ja.Komunikat("Nie ma jeszcze obrazu.", blad: true);
			return;
		}
		try
		{
			Directory.CreateDirectory(Nagranie.Folder);
			string text = Nagranie.Nazwa(nazwa, ".jpg");
			File.WriteAllBytes(text, pod.Ostatnia);
			Okno.Ja.Komunikat("Zdjęcie zapisane: " + text);
		}
		catch (Exception ex) when ((ex is IOException || ex is UnauthorizedAccessException) ? true : false)
		{
			Okno.Ja.Komunikat("Nie udało się zapisać zdjęcia: " + ex.Message, blad: true);
		}
	}

	public async Task Zamknij()
	{
		if (n != null)
		{
			Stop(null);
		}
		pod.Zatrzymaj();
		await Task.CompletedTask;
	}
}
