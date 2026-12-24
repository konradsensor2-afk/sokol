using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Sokol;

public class Members
{
	public static readonly string[] Military = new string[22]
	{
		"bez stopnia", "szeregowy", "starszy szeregowy", "kapral", "starszy kapral", "plutonowy", "sierżant", "starszy sierżant", "młodszy chorąży", "chorąży",
		"starszy chorąży", "starszy chorąży sztabowy", "podporucznik", "porucznik", "kapitan", "major", "podpułkownik", "pułkownik", "generał brygady", "generał dywizji",
		"generał broni", "generał"
	};

	public static readonly string[] Police = new string[18]
	{
		"bez stopnia", "posterunkowy", "starszy posterunkowy", "sierżant", "starszy sierżant", "sierżant sztabowy", "młodszy aspirant", "aspirant", "starszy aspirant", "aspirant sztabowy",
		"podkomisarz", "komisarz", "nadkomisarz", "podinspektor", "młodszy inspektor", "inspektor", "nadinspektor", "generalny inspektor"
	};

	public static readonly string[] Fire = new string[20]
	{
		"bez stopnia", "strażak", "starszy strażak", "sekcyjny", "starszy sekcyjny", "młodszy ogniomistrz", "ogniomistrz", "starszy ogniomistrz", "młodszy aspirant", "aspirant",
		"starszy aspirant", "aspirant sztabowy", "młodszy kapitan", "kapitan", "starszy kapitan", "młodszy brygadier", "brygadier", "starszy brygadier", "nadbrygadier", "generał brygadier"
	};

	public static readonly Dictionary<string, string[]> RankLists = new Dictionary<string, string[]>
	{
		["wojskowe"] = Military,
		["policyjne"] = Police,
		["pozarnicze"] = Fire
	};

	public static readonly string[] Funcs = new string[10] { "ochotnik", "poszukiwacz", "dowódca sekcji", "zastępca dowódcy", "koordynator GPS", "operator drona", "przewodnik K9", "ratownik medyczny", "łącznościowiec", "obserwator służb" };

	private const int Iter = 600000;

	private const int MaxDevices = 5;

	public readonly object Gate = new object();

	public readonly Dictionary<string, Member> All = new Dictionary<string, Member>();

	public readonly Dictionary<string, GroupCode> Codes = new Dictionary<string, GroupCode>();

	private readonly string lanOff;

	private int seq;

	private readonly bool backup;

	public Ledger Ledger { get; }

	public bool HasBoard => All.Values.Any((Member m) => m.Board && m.Status == "zatwierdzony");

	public bool LanOpen
	{
		get
		{
			return !File.Exists(lanOff);
		}
		set
		{
			if (value)
			{
				File.Delete(lanOff);
			}
			else
			{
				File.WriteAllText(lanOff, "");
			}
		}
	}

	public static string ListFor(string formation)
	{
		if (!(formation == "policja"))
		{
			if (!(formation == "psp"))
			{
				return "wojskowe";
			}
			return "pozarnicze";
		}
		return "policyjne";
	}

	public static bool ValidRank(string r)
	{
		if (!Military.Contains(r) && !Police.Contains(r))
		{
			return Fire.Contains(r);
		}
		return true;
	}

	public Members(string dir, bool backup = false)
	{
		lanOff = Path.Combine(dir, "konta-tylko-z-kodem");
		string file = Path.Combine(dir, "czlonkowie.jsonl");
		this.backup = backup;
		Ledger = new Ledger(file, Store.ServerId(dir), () => (string)null, Apply);
		string path = Path.Combine(dir, "odzyskaj-zarzad");
		if (!File.Exists(path))
		{
			return;
		}
		foreach (Member item in All.Values.Where((Member m) => m.Board).ToList())
		{
			item.Board = false;
			Save(item);
		}
		File.Delete(path);
	}

	private void Apply(string k, JsonElement d)
	{
		if (k == "group")
		{
			GroupCode groupCode = d.Deserialize<GroupCode>(Store.Json);
			if (Codes.TryGetValue(groupCode.Id, out var value))
			{
				groupCode.Revoked |= value.Revoked;
			}
			Codes[groupCode.Id] = groupCode;
			return;
		}
		Member member = d.Deserialize<Member>(Store.Json);
		if (member.Status == "usunięty")
		{
			All.Remove(member.Id);
			return;
		}
		if (All.TryGetValue(member.Id, out var value2))
		{
			member.LastSeen = value2.LastSeen;
		}
		All[member.Id] = member;
	}

	public void Import(IEnumerable<string> lines)
	{
		foreach (string line in lines)
		{
			Ledger.Import(line, (string _, JsonElement _, string _) => true, Apply);
		}
	}

	public void Save(Member m)
	{
		Ledger.Add("member", m, null);
	}

	public void Save(GroupCode g)
	{
		Ledger.Add("group", g, null);
	}

	public string NextNumber()
	{
		return NewNumber();
	}

	private string NewNumber()
	{
		int from = (backup ? 9000 : 0);
		int to = (backup ? int.MaxValue : 9000);
		seq = Math.Max(seq, All.Values.Select((Member m) => (int.TryParse(m.Number?.Split('-').Last(), out var result) && result > from && result <= to) ? result : 0).DefaultIfEmpty(0).Max());
		return $"S-{seq = Math.Max(seq, from) + 1:0000}";
	}

	public GroupCode ValidGroup(string token)
	{
		if (token == null || token.Length < 16)
		{
			return null;
		}
		return Codes.Values.FirstOrDefault((GroupCode g) => !g.Revoked && CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(g.Token), Encoding.UTF8.GetBytes(token)));
	}

	public Member ByNumber(string number)
	{
		return All.Values.FirstOrDefault((Member m) => string.Equals(m.Number, number?.Trim(), StringComparison.OrdinalIgnoreCase));
	}

	public Member ByToken(string token)
	{
		if (string.IsNullOrEmpty(token))
		{
			return null;
		}
		string h = Store.Hash(token);
		return All.Values.FirstOrDefault((Member m) => m.Devices.Any((Device d) => d.Hash == h));
	}

	public string AddDevice(Member m, string deviceId)
	{
		string text = Store.Token();
		m.Devices.RemoveAll((Device d) => d.DeviceId == deviceId);
		m.Devices.Add(new Device
		{
			Hash = Store.Hash(text),
			DeviceId = deviceId,
			Created = Store.Now
		});
		while (m.Devices.Count > 5)
		{
			m.Devices.RemoveAt(0);
		}
		Save(m);
		return text;
	}

	public static (string hash, string salt, int iter) HashPass(string pass)
	{
		byte[] bytes = RandomNumberGenerator.GetBytes(16);
		return (hash: Convert.ToBase64String(Rfc2898DeriveBytes.Pbkdf2(pass, bytes, 600000, HashAlgorithmName.SHA256, 32)), salt: Convert.ToBase64String(bytes), iter: 600000);
	}

	public static bool GoodHash(string hash, string salt, double? iter)
	{
		Span<byte> bytes = stackalloc byte[64];
		Span<byte> bytes2 = stackalloc byte[64];
		if (iter == 600000.0 && hash != null && hash.Length <= 60 && salt != null && salt.Length <= 60 && Convert.TryFromBase64String(hash, bytes, out var bytesWritten) && bytesWritten == 32 && Convert.TryFromBase64String(salt, bytes2, out var bytesWritten2))
		{
			return bytesWritten2 == 16;
		}
		return false;
	}

	public static bool CheckPass(string pass, string hash, string salt, int iter)
	{
		if (hash == null || salt == null)
		{
			return false;
		}
		byte[] array = Rfc2898DeriveBytes.Pbkdf2(pass ?? "", Convert.FromBase64String(salt), iter, HashAlgorithmName.SHA256, 32);
		return CryptographicOperations.FixedTimeEquals(array, Convert.FromBase64String(hash));
	}

	public static string PassProblem(string pass)
	{
		if (pass != null && pass.Length >= 8)
		{
			if (pass.Length <= 100)
			{
				return null;
			}
			return "Hasło jest za długie.";
		}
		return "Hasło musi mieć co najmniej 8 znaków.";
	}
}
