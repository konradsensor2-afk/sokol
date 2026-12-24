namespace Sokol;

public class Pos
{
	public string Pid { get; set; }

	public long Seq { get; set; }

	public long T { get; set; }

	public double Lat { get; set; }

	public double Lon { get; set; }

	public double Acc { get; set; }

	public double Spd { get; set; }

	public double? Hdg { get; set; }

	public double? Alt { get; set; }

	public long Recv { get; set; }
}
