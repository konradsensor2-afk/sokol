using System.Text.Json;

namespace Sokol;

public class Op
{
	public string Id { get; set; }

	public string Code { get; set; }

	public string Goal { get; set; }

	public string Status { get; set; } = "planowana";

	public long Start { get; set; }

	public long End { get; set; }

	public double Lat { get; set; }

	public double Lon { get; set; }

	public JsonElement? Plan { get; set; }

	public bool ChatAll { get; set; } = true;
}
