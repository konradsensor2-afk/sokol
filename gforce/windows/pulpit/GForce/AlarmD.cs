namespace GForce;

public class AlarmD
{
	public string id { get; set; }

	public string konto { get; set; }

	public string nazwa { get; set; }

	public string tresc { get; set; }

	public double? lat { get; set; }

	public double? lon { get; set; }

	public long czas { get; set; }

	public string potwierdzil { get; set; }

	public long? potwierdzono { get; set; }

	public long? odwolano { get; set; }
}
