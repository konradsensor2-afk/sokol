using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GForce;

public class MeldD
{
	public string id { get; set; }

	public int numer { get; set; }

	public string rodzaj { get; set; }

	public string pola { get; set; }

	public double? lat { get; set; }

	public double? lon { get; set; }

	public string autor { get; set; }

	public string jednostka { get; set; }

	public long czas { get; set; }

	public string przyjal { get; set; }

	public long? przyjeto { get; set; }

	[JsonIgnore]
	public Dictionary<string, string> Pola => JsonSerializer.Deserialize<Dictionary<string, string>>(pola);
}
