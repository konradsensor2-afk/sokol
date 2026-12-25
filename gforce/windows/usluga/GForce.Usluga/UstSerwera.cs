using System.Collections.Generic;

namespace GForce.Usluga;

public sealed class UstSerwera
{
	public string Rola { get; set; } = "glowny";

	public bool Siec { get; set; }

	public int Port { get; set; } = 5191;

	public List<string> Adresy { get; set; } = new List<string>();

	public string Stan { get; set; } = "czynny";

	public long Epoka { get; set; } = 1L;

	public bool Samoczynnie { get; set; } = true;

	public bool Wnioski { get; set; } = true;

	public string ZapasSkrot { get; set; }

	public long ZapasWygasa { get; set; }

	public List<string> ZapasAdresy { get; set; } = new List<string>();

	public long ZapasBylo { get; set; }

	public List<string> GlownyAdresy { get; set; } = new List<string>();

	public string GlownyOdcisk { get; set; }

	public string GlownyToken { get; set; }

	public long OstatniaKopia { get; set; }
}
