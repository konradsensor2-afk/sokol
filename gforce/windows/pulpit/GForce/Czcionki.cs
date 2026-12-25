using System;
using System.Windows.Media;

namespace GForce;

public static class Czcionki
{
	private static readonly Uri U = new Uri("pack://application:,,,/");

	public static readonly FontFamily Tekst = new FontFamily(U, "./Zasoby/#SokolTekst, Segoe UI");

	public static readonly FontFamily Szablon = new FontFamily(U, "./Zasoby/#SokolSzablon, Segoe UI Black");

	public static readonly FontFamily Stala = new FontFamily(U, "./Zasoby/#SokolCyfry, Consolas");
}
