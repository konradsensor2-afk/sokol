using System;
using System.Text.Json.Serialization;

namespace GForce;

public class Jednostka
{
	public string id { get; set; }

	public string nad { get; set; }

	public string nazwa { get; set; }

	public string znak { get; set; }

	public string szczebel { get; set; }

	public string typ { get; set; }

	public string dowodca { get; set; }

	public int etat { get; set; }

	public int stan { get; set; }

	public string gotowosc { get; set; }

	public string zadanie { get; set; }

	public string woda { get; set; }

	public string zywnosc { get; set; }

	public string paliwo { get; set; }

	public string baterie { get; set; }

	public string medyczne { get; set; }

	public double? lat { get; set; }

	public double? lon { get; set; }

	public string uwagi { get; set; }

	public string kolor { get; set; } = "#7FE04A";

	public long zmiana { get; set; }

	[JsonIgnore]
	public string Litery
	{
		get
		{
			string text = znak;
			if (text != null && text.Length > 0)
			{
				if (znak.Length <= 4)
				{
					return znak;
				}
				return znak.Substring(0, 4);
			}
			string[] array = (nazwa ?? "").Split(new char[3] { ' ', '-', '.' }, StringSplitOptions.RemoveEmptyEntries);
			string text2;
			if (array.Length > 1)
			{
				text2 = $"{array[0][0]}{array[1][0]}";
			}
			else
			{
				text2 = ((array.Length == 1) ? array[0].Substring(0, Math.Min(2, array[0].Length)) : "?");
			}
			return text2.ToUpper();
		}
	}
}
