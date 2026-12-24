namespace Sokol;

public class Participant
{
	public string Id { get; set; }

	public string Call { get; set; }

	public string First { get; set; }

	public string Last { get; set; }

	public string Formation { get; set; }

	public string Func { get; set; }

	public string Role { get; set; }

	public string DeviceId { get; set; }

	public string SecretHash { get; set; }

	public string InviteId { get; set; }

	public string MemberId { get; set; }

	public string Rank { get; set; }

	public string Status { get; set; } = "oczekuje";

	public long Created { get; set; }

	public long Approved { get; set; }

	public long LeaseUntil { get; set; }

	public long LastSeen { get; set; }

	public long LastSeq { get; set; }

	public long MsgSeen { get; set; }

	/// <summary>O ile ms poprawiamy godziny z tego telefonu.</summary>
	public long ClockOff { get; set; }
}
