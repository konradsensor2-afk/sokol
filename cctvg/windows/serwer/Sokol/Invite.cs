namespace Sokol;

public class Invite
{
	public string Id { get; set; }

	public string Hash { get; set; }

	public string Label { get; set; }

	public string Role { get; set; }

	public string Formation { get; set; }

	public string First { get; set; }

	public string Last { get; set; }

	public long Expires { get; set; }

	public int MaxUses { get; set; }

	public int Uses { get; set; }

	public bool Revoked { get; set; }
}
