namespace Sokol;

public class Sos
{
	public string Id { get; set; }

	public string Pid { get; set; }

	public string ClientId { get; set; }

	public long T { get; set; }

	public double? Lat { get; set; }

	public double? Lon { get; set; }

	public string AckBy { get; set; }

	public long AckT { get; set; }

	public long Recv { get; set; }

	/// <summary>Wiek pozycji w sekundach w chwili alarmu (-1: nieznany).</summary>
	public long FixAge { get; set; } = -1L;
}
