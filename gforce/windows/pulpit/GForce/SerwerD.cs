using System.Collections.Generic;

namespace GForce;

public class SerwerD
{
	public bool wnioski { get; set; }

	public string numer { get; set; }

	public string odcisk { get; set; }

	public string rola { get; set; }

	public string stan { get; set; }

	public long epoka { get; set; }

	public bool siec { get; set; }

	public string blad { get; set; }

	public int port { get; set; }

	public List<string> adresy { get; set; }

	public List<string> wlasne { get; set; }

	public bool samoczynnie { get; set; }

	public bool zapas { get; set; }

	public long zapasBylo { get; set; }

	public bool polaczony { get; set; }

	public long kopia { get; set; }

	public List<string> glowny { get; set; }

	public string opis { get; set; }
}
