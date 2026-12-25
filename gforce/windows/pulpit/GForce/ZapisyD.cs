using System.Collections.Generic;

namespace GForce;

public class ZapisyD
{
	public bool wolno { get; set; }

	public bool czuwanie { get; set; }

	public string poStarcie { get; set; }

	public string katalog { get; set; }

	public List<ZapD> lista { get; set; } = new List<ZapD>();
}
