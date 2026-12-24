using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Sokol;

public class Store
{
	public const int MaxSeats = 90;

	public static readonly string[] ReportTypes = new string[7] { "slad", "rzecz", "osoba", "medyczna", "zagrozenie", "material", "inne" };

	public const long LeaseMs = 300000L;

	public static readonly JsonSerializerOptions Json = new JsonSerializerOptions(JsonSerializerDefaults.Web);

	public readonly object Gate = new object();

	public readonly string Dir;

	public Op Op;

	public readonly Dictionary<string, Invite> Invites = new Dictionary<string, Invite>();

	public readonly Dictionary<string, Participant> Parts = new Dictionary<string, Participant>();

	public readonly List<Pos> Positions = new List<Pos>();

	public readonly Dictionary<string, Report> Reports = new Dictionary<string, Report>();

	public readonly List<Msg> Msgs = new List<Msg>();

	public long MsgSeq;

	public long PlanVer = 1L;

	public readonly Dictionary<string, Sos> Alarms = new Dictionary<string, Sos>();

	public readonly List<Audit> Log = new List<Audit>();

	public List<Formation> Formations = new List<Formation>
	{
		new Formation("sokol", "Sokół", "#26c6b0"),
		new Formation("policja", "Policja", "#4a90ff"),
		new Formation("wojsko", "Wojsko", "#9ccc3c"),
		new Formation("psp", "Straż pożarna (PSP/OSP)", "#ff7a3d"),
		new Formation("medyk", "Ratownictwo medyczne", "#ff6fb1"),
		new Formation("gpr", "Grupa poszukiwawcza", "#ffc233"),
		new Formation("k9", "Pies tropiący", "#c98a4b"),
		new Formation("ochotnik", "Ochotnicy", "#b48cff")
	};

	private Ledger log;

	private readonly HashSet<(string, long, long)> have = new HashSet<(string, long, long)>();

	public Ledger Ledger => log;

	public static long Now => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

	public bool Closed
	{
		get
		{
			if (Op != null)
			{
				return Op.Status == "zakończona";
			}
			return true;
		}
	}

	public static string ServerId(string dir)
	{
		string path = Path.Combine(dir, "serwer-id.txt");
		if (!File.Exists(path))
		{
			Directory.CreateDirectory(dir);
			File.WriteAllText(path, Id());
		}
		return File.ReadAllText(path).Trim();
	}

	public Store(string dir)
	{
		Dir = dir;
		Directory.CreateDirectory(Path.Combine(dir, "zdjecia"));
		log = new Ledger(Path.Combine(dir, "dziennik.jsonl"), ServerId(dir), () => Op?.Id, Apply);
		KeepTeam();
	}

	public void KeepTeam()
	{
		if (Formations.All((Formation f) => f.Id != "sokol"))
		{
			Formations.Insert(0, new Formation("sokol", "Sokół", "#26c6b0"));
		}
	}

	public void Rotate()
	{
		string text = Path.Combine(Dir, "archiwum");
		Directory.CreateDirectory(text);
		log.Rotate(Path.Combine(text, $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{Op.Id}.jsonl"));
		Clear();
		Op = null;
		Write("formations", Formations);
	}

	private void Apply(string k, JsonElement d)
	{
		if (k == null)
		{
			return;
		}
		switch (k.Length)
		{
		case 6:
			switch (k[0])
			{
			case 'i':
				if (k == "invite")
				{
					Invite invite = R<Invite>();
					if (Invites.TryGetValue(invite.Id, out var value))
					{
						invite.Revoked |= value.Revoked;
						invite.Uses = Math.Max(invite.Uses, value.Uses);
					}
					Invites[invite.Id] = invite;
				}
				break;
			case 'r':
				if (k == "report")
				{
					Report report = R<Report>();
					Reports[report.Id] = report;
				}
				break;
			}
			break;
		case 3:
			switch (k[0])
			{
			case 'p':
			{
				if (!(k == "pos"))
				{
					break;
				}
				Pos pos = R<Pos>();
				if (have.Add((pos.Pid, pos.Seq, pos.T)))
				{
					Positions.Add(pos);
					if (Parts.TryGetValue(pos.Pid, out var value3))
					{
						value3.LastSeq = Math.Max(value3.LastSeq, pos.Seq);
						value3.LastSeen = Math.Max(value3.LastSeen, pos.Recv);
					}
				}
				break;
			}
			case 'm':
				if (k == "msg")
				{
					Msg m = R<Msg>();
					if (!Msgs.Any((Msg x) => x.Id == m.Id))
					{
						m.N = ++MsgSeq;
						Msgs.Add(m);
					}
				}
				break;
			case 's':
				if (k == "sos")
				{
					Sos sos = R<Sos>();
					if (!Alarms.TryGetValue(sos.Id, out var value2) || value2.AckT <= 0 || sos.AckT != 0L)
					{
						Alarms[sos.Id] = sos;
					}
				}
				break;
			}
			break;
		case 2:
			if (k == "op")
			{
				Op op = R<Op>();
				if (Op == null || Op.Id != op.Id)
				{
					Clear();
				}
				else if (Op.Status == "zakończona")
				{
					op.Status = Op.Status;
					op.End = Op.End;
				}
				Op = op;
				PlanVer++;
			}
			break;
		case 4:
		{
			if (!(k == "part"))
			{
				break;
			}
			Participant participant = R<Participant>();
			if (Parts.TryGetValue(participant.Id, out var value4))
			{
				if (value4.SecretHash == participant.SecretHash)
				{
					participant.LastSeq = Math.Max(participant.LastSeq, value4.LastSeq);
				}
				participant.LastSeen = Math.Max(participant.LastSeen, value4.LastSeen);
				participant.MsgSeen = value4.MsgSeen;
				if (participant.Status == "aktywny")
				{
					participant.LeaseUntil = Math.Max(participant.LeaseUntil, value4.LeaseUntil);
				}
			}
			Parts[participant.Id] = participant;
			break;
		}
		case 5:
			if (k == "audit")
			{
				Log.Add(R<Audit>());
			}
			break;
		case 10:
			if (k == "formations")
			{
				Formations = R<List<Formation>>();
				KeepTeam();
			}
			break;
		case 7:
		case 8:
		case 9:
			break;
		}
		T R<T>()
		{
			return d.Deserialize<T>(Json);
		}
	}

	private void Clear()
	{
		Invites.Clear();
		Parts.Clear();
		Positions.Clear();
		have.Clear();
		Reports.Clear();
		Msgs.Clear();
		MsgSeq = 0L;
		Alarms.Clear();
		Log.Clear();
	}

	public void Import(IEnumerable<string> lines)
	{
		foreach (string line in lines)
		{
			log.Import(line, Accept, Apply);
		}
	}

	private bool Accept(string k, JsonElement d, string p)
	{
		if (k == "formations")
		{
			return true;
		}
		if (k == "op")
		{
			string text = d.GetProperty("id").GetString();
			if (text != Op?.Id)
			{
				if (Op != null && d.GetProperty("start").GetInt64() <= Op.Start)
				{
					return false;
				}
				if (Op != null)
				{
					Rotate();
				}
				return true;
			}
		}
		return p == Op?.Id;
	}

	public Msg AddMsg(Msg m)
	{
		m.N = ++MsgSeq;
		m.T = Now;
		Msgs.Add(m);
		Write("msg", m);
		return m;
	}

	public bool Visible(Msg m, Participant p)
	{
		if (!(m.To == "all") && !(m.To == "f:" + p.Formation) && !(m.To == p.Id))
		{
			return m.Pid == p.Id;
		}
		return true;
	}

	public void Write(string kind, object data)
	{
		log.Add(kind, data, (kind == "formations") ? null : Op?.Id);
	}

	public void Note(string who, string text)
	{
		Audit audit = new Audit
		{
			T = Now,
			Who = who,
			Text = text
		};
		Log.Add(audit);
		Write("audit", audit);
	}

	public static string Id()
	{
		return Convert.ToHexString(RandomNumberGenerator.GetBytes(6)).ToLowerInvariant();
	}

	public static string Same(string pid, string cid)
	{
		return Hash(pid + "|" + cid).Substring(0, 12);
	}

	public static string Token()
	{
		return Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_')
			.TrimEnd('=');
	}

	public static string Hash(string s)
	{
		return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s ?? ""))).ToLowerInvariant();
	}

	public int Seats(string except = null)
	{
		return Enumerable.Count(Parts.Values, (Participant p) => p.Status == "aktywny" && p.LeaseUntil > Now && p.Id != except);
	}
}
