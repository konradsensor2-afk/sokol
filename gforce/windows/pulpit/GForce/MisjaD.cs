using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace GForce;

public class MisjaD
{
	public string nazwa { get; set; }

	public int limit { get; set; }

	public List<ZadD> zadania { get; set; } = new List<ZadD>();

	public List<WydD> wydarzenia { get; set; } = new List<WydD>();

	[JsonIgnore]
	public int Pkt => zadania.Where((ZadD z) => z.stan == "wykonane").Sum((ZadD z) => z.pkt);

	[JsonIgnore]
	public int Max => zadania.Sum((ZadD z) => z.pkt);
}
