using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GForce;

public class ObszarD
{
	private List<double[]> k;

	public string id { get; set; }

	public string nazwa { get; set; }

	public string rodzaj { get; set; }

	public string ksztalt { get; set; }

	public string jednostka { get; set; }

	public string stan { get; set; }

	public string stankto { get; set; }

	public long czas { get; set; }

	[JsonIgnore]
	public List<double[]> K => k ?? (k = JsonSerializer.Deserialize<List<double[]>>(ksztalt));
}
