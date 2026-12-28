using System.Text.Json.Serialization;

namespace GForce;

public class Osoba
{
	public string id { get; set; }

	public string login { get; set; }

	public string imie { get; set; }

	public string nazwisko { get; set; }

	public string stopien { get; set; }

	public string stanowisko { get; set; }

	public string proponowane { get; set; }

	public string organizacja { get; set; }

	public string rola { get; set; }

	public string stan { get; set; }

	public string jednostka { get; set; }

	public long fotowersja { get; set; }

	public int mafoto { get; set; }

	public int super { get; set; }

	public int dwa { get; set; }

	public long wersja { get; set; }

	public long utworzono { get; set; }

	public string decyzja { get; set; }

	public string decyzjakto { get; set; }

	public long? decyzjaczas { get; set; }

	public string powod { get; set; }

	[JsonIgnore]
	public string Nazwa => $"{Wojsko.Stopien(stopien)} {Wojsko.Duza(imie)} {Wojsko.Duza(nazwisko)}".Trim();

	[JsonIgnore]
	public string Inicjaly
	{
		get
		{
			string text = imie;
			string obj = ((text != null && text.Length > 0) ? imie.Substring(0, 1) : "");
			text = nazwisko;
			return (obj + ((text != null && text.Length > 0) ? nazwisko.Substring(0, 1) : "")).ToUpper();
		}
	}
}
