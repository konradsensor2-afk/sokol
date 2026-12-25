using System.Text.Json.Serialization;

namespace GForce;

public class ZglD
{
	public string id { get; set; }

	public string sluzba { get; set; }

	public string sluzbanazwa { get; set; }

	public string osoba { get; set; }

	public string typ { get; set; }

	public string rodzaj { get; set; }

	public string nazwa { get; set; }

	public string tresc { get; set; }

	public int pilne { get; set; }

	public double? lat { get; set; }

	public double? lon { get; set; }

	public string plik { get; set; }

	public long czas { get; set; }

	public string stan { get; set; }

	public string kto { get; set; }

	public long? kiedy { get; set; }

	public string uwagi { get; set; }

	[JsonIgnore]
	public string Tytul => typ switch
	{
		"pozycja" => "Pozycja" + ((nazwa != "") ? (": " + nazwa) : ""), 
		"punkt" => nazwa, 
		"prosba" => "Prośba o działanie", 
		_ => "Meldunek", 
	};
}
