using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace Sokol;

public class Member
{
	public string Id { get; set; }

	public string Number { get; set; }

	public string Rank { get; set; }

	public string First { get; set; }

	public string Last { get; set; }

	public string Formation { get; set; }

	public string Status { get; set; } = "oczekuje";

	public string PassHash { get; set; }

	public string PassSalt { get; set; }

	public int PassIter { get; set; }

	public List<Device> Devices { get; set; } = new List<Device>();

	public string ResetHash { get; set; }

	public long ResetUntil { get; set; }

	public long Created { get; set; }

	public long Approved { get; set; }

	public string RegId { get; set; }

	public string Via { get; set; }

	public string Role { get; set; } = "";

	public bool WantsLeader { get; set; }

	public bool Board { get; set; }

	public string VerifiedBy { get; set; }

	[JsonIgnore]
	public long LastSeen { get; set; }
}
