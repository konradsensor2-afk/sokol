using System.Collections.Generic;

namespace GForce;

public class OglD
{
	public string id { get; set; }

	public string rodzaj { get; set; }

	public string dokogo { get; set; }

	public string tresc { get; set; }

	public string autor { get; set; }

	public long czas { get; set; }

	public bool odczytane { get; set; }

	public List<string> odczyty { get; set; } = new List<string>();
}
