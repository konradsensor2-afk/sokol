using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GForce;

public class Operacja
{
	private Dictionary<string, string> r;

	private MisjaD m;

	public long? lobby { get; set; }

	public long? odliczanie { get; set; }

	public string odliczakto { get; set; }

	public string id { get; set; }

	public string kryptonim { get; set; }

	public string rodzaj { get; set; }

	public string stan { get; set; }

	public string miejsce { get; set; }

	public double? lat { get; set; }

	public double? lon { get; set; }

	public int promien { get; set; }

	public string rozkaz { get; set; }

	public string misja { get; set; }

	public long utworzono { get; set; }

	public string autor { get; set; }

	public long? start { get; set; }

	public long? koniec { get; set; }

	[JsonIgnore]
	public Dictionary<string, string> Rozkaz => r ?? (r = JsonSerializer.Deserialize<Dictionary<string, string>>(rozkaz ?? "{}"));

	[JsonIgnore]
	public MisjaD Misja
	{
		get
		{
			object obj;
			if (misja != null)
			{
				obj = m;
				if (obj == null)
				{
					return m = JsonSerializer.Deserialize<MisjaD>(misja, Klient.J);
				}
			}
			else
			{
				obj = null;
			}
			return (MisjaD)obj;
		}
	}
}
