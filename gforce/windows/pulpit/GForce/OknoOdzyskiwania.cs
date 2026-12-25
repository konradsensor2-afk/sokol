using System;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace GForce;

public sealed class OknoOdzyskiwania : Window
{
	public OknoOdzyskiwania()
	{
		Title = "SOKÓŁ G-Force: odzyskiwanie administratora";
		Width = 560.0;
		Height = 470.0;
		WindowStartupLocation = WindowStartupLocation.CenterScreen;
		SetResourceReference(Control.BackgroundProperty, "Tlo1");
		FontFamily = Czcionki.Tekst;
		StackPanel stackPanel = U.Pion();
		Content = U.Przewin(stackPanel.M(24.0, 20.0, 24.0, 20.0));
		stackPanel.Children.Add(U.N("Odzyskiwanie administratora", 24.0));
		Wczytaj(stackPanel);
	}

	private async Task Wczytaj(StackPanel s)
	{
		try
		{
			JsonElement jsonElement = await Klient.Api("odzyskaj/lista", new
			{
				klucz = Podniesione.Klucz()
			});
			if (jsonElement.GetArrayLength() == 0)
			{
				s.Children.Add(U.T("Na tym komputerze nie ma jeszcze administratora sztabu.", 16.0, "Mut").M(0.0, 12.0));
				return;
			}
			ComboBox w = U.Lista(jsonElement.EnumerateArray().Select((JsonElement x) =>
			{
				JsonElement jsonElement2 = x;
				string? item = jsonElement2.GetProperty("login").GetString();
				DefaultInterpolatedStringHandler defaultInterpolatedStringHandler = new DefaultInterpolatedStringHandler(6, 4);
				jsonElement2 = x;
				defaultInterpolatedStringHandler.AppendFormatted(jsonElement2.GetProperty("imie").GetString());
				defaultInterpolatedStringHandler.AppendLiteral(" ");
				jsonElement2 = x;
				defaultInterpolatedStringHandler.AppendFormatted(jsonElement2.GetProperty("nazwisko").GetString());
				defaultInterpolatedStringHandler.AppendLiteral(" (");
				jsonElement2 = x;
				defaultInterpolatedStringHandler.AppendFormatted(jsonElement2.GetProperty("login").GetString());
				defaultInterpolatedStringHandler.AppendLiteral("), ");
				jsonElement2 = x;
				defaultInterpolatedStringHandler.AppendFormatted(jsonElement2.GetProperty("sztab").GetString());
				return (item, defaultInterpolatedStringHandler.ToStringAndClear());
			}));
			ContentControl o = new ContentControl();
			TextBlock b = U.T("", 15.0, "Czerwony", gruby: true);
			s.Children.Add(U.T("Program wyda kod, którym administrator ustawi nowe hasło. Czynność zostanie zapisana w historii sztabu.", 16.0, "Mut").M(0.0, 6.0, 0.0, 16.0));
			s.Children.Add(U.Pole("Administrator", w));
			s.Children.Add(o);
			s.Children.Add(b);
			Przycisk p = U.P("Wydaj kod", "klucz", null, Rodzaj.Glowny);
			p.HorizontalAlignment = HorizontalAlignment.Left;
			s.Children.Add(p);
			p.Click += async delegate
			{
				p.Czeka = true;
				b.Text = "";
				try
				{
					JsonElement jsonElement2 = await Klient.Api("odzyskaj/kod", new
					{
						klucz = Podniesione.Klucz(),
						login = w.Wyb()
					});
					o.Content = U.Ramka(U.Pion(U.Mono(jsonElement2.GetProperty("kod").GetString(), 30.0, "Bursztyn"), U.T("Kod działa raz, przez godzinę. W programie wybierz „Nie pamiętam hasła”, potem „Mam już kod”.", 15.0).M(0.0, 8.0)), "Panel2", "Bursztyn", 14.0).M(0.0, 0.0, 0.0, 14.0);
				}
				catch (Exception ex2) when (((ex2 is BladApi || ex2 is IOException || ex2 is UnauthorizedAccessException) ? 1 : 0) != 0)
				{
					b.Text = ex2.Message;
				}
				p.Czeka = false;
			};
		}
		catch (Exception ex) when (((ex is BladApi || ex is IOException || ex is UnauthorizedAccessException) ? 1 : 0) != 0)
		{
			s.Children.Add(U.T((ex is BladApi) ? ex.Message : "Uruchom to okno jako administrator Windows.", 16.0, "Czerwony").M(0.0, 12.0));
		}
	}
}
