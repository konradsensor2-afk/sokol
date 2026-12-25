using System.Collections.Generic;

namespace GForce;

public class StanUslugi
{
	public List<ProbaD> proby { get; set; }

	public bool prowadzi { get; set; } = true;

	public string rola { get; set; }

	public long epoka { get; set; }

	public long od { get; set; }

	public long? zapis { get; set; }

	public string wersja { get; set; }

	public bool baza { get; set; }

	public bool skonfigurowany { get; set; }

	public bool glowny { get; set; }

	public string podpis { get; set; }

	public string dziennik { get; set; }

	public bool? trwa { get; set; }
}
