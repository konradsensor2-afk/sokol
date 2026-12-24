namespace Sokol;

public class Report
{
	public string Id { get; set; }

	public string Pid { get; set; }

	public string ClientId { get; set; }

	public string Type { get; set; }

	public string Note { get; set; }

	public double? Lat { get; set; }

	public double? Lon { get; set; }

	public double Acc { get; set; }

	public long T { get; set; }

	public long Recv { get; set; }

	public string Status { get; set; } = "nowe";

	public string Photo { get; set; }

	public string Film { get; set; }

	public long FilmSize { get; set; }

	public int FilmSec { get; set; }
}
