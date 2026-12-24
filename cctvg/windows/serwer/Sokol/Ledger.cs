using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sokol;

public class Ledger
{
	public record Page(string Epoch, int Next, bool More, List<string> Lines);

	public readonly string Origin;

	private readonly string file;

	private FileStream f;

	private readonly List<long> starts = new List<long>();

	private readonly Dictionary<string, long> seen = new Dictionary<string, long>();

	private readonly Dictionary<string, long> newest = new Dictionary<string, long>();

	private long seq;

	private long clock;

	public string Epoch { get; private set; } = Store.Id();

	public Ledger(string file, string origin, Func<string> op, Action<string, JsonElement> apply)
	{
		this.file = file;
		Origin = origin;
		List<string> list = new List<string>();
		bool flag = false;
		if (File.Exists(file))
		{
			foreach (string item in File.ReadLines(file))
			{
				if (item.Length == 0)
				{
					continue;
				}
				try
				{
					JsonObject jsonObject = JsonNode.Parse(item).AsObject();
					string text = item;
					if (!jsonObject.ContainsKey("o"))
					{
						string text2 = (string?)jsonObject["k"];
						jsonObject["o"] = origin;
						jsonObject["s"] = (seq += 1L);
						jsonObject["t"] = 0;
						JsonObject jsonObject2 = jsonObject;
						bool flag2;
						switch (text2)
						{
						case "formations":
						case "member":
						case "group":
							flag2 = true;
							break;
						default:
							flag2 = false;
							break;
						}
						jsonObject2["p"] = (flag2 ? null : ((text2 == "op") ? ((string?)jsonObject["d"]["id"]) : op()));
						text = jsonObject.ToJsonString(Store.Json);
						flag = true;
					}
					Take(JsonDocument.Parse(text).RootElement, apply);
					list.Add(text);
				}
				catch (Exception ex) when ((ex is JsonException || ex is InvalidOperationException || ex is KeyNotFoundException || ex is NullReferenceException) ? true : false)
				{
					flag = true;
				}
			}
			if (flag)
			{
				File.Copy(file, file + ".kopia", overwrite: true);
				File.WriteAllText(file + ".tmp", string.Concat(list.Select((string x) => x + "\n")), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
				File.Move(file + ".tmp", file, overwrite: true);
			}
		}
		Open();
		long num = 0L;
		foreach (string item2 in list)
		{
			starts.Add(num);
			num += Encoding.UTF8.GetByteCount(item2) + 1;
		}
		if (!flag && list.Count > 0 && num != f.Length)
		{
			Reindex();
		}
	}

	private void Open()
	{
		f = new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite);
	}

	private void Reindex()
	{
		starts.Clear();
		byte[] array = File.ReadAllBytes(file);
		long num = 0L;
		for (long num2 = 0L; num2 < array.LongLength; num2++)
		{
			if (array[num2] == 10)
			{
				if (num2 - num > 2)
				{
					starts.Add(num);
				}
				num = num2 + 1;
			}
		}
	}

	private void Take(JsonElement e, Action<string, JsonElement> apply)
	{
		string text = e.GetProperty("o").GetString();
		long @int = e.GetProperty("s").GetInt64();
		long int2 = e.GetProperty("t").GetInt64();
		string text2 = e.GetProperty("k").GetString();
		if (text == Origin)
		{
			seq = Math.Max(seq, @int);
		}
		seen[text] = Math.Max(seen.GetValueOrDefault(text), @int);
		clock = Math.Max(clock, int2);
		if (Newer(text2, e.GetProperty("d"), int2))
		{
			apply(text2, e.GetProperty("d"));
		}
	}

	private bool Newer(string k, JsonElement d, long t)
	{
		bool flag;
		switch (k)
		{
		case "pos":
		case "msg":
		case "audit":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (flag)
		{
			return true;
		}
		string key = ((k == "formations") ? k : (k + ":" + d.GetProperty("id").GetString()));
		if (t < newest.GetValueOrDefault(key))
		{
			return false;
		}
		newest[key] = t;
		return true;
	}

	public void Add(string kind, object data, string op)
	{
		clock = Math.Max(Store.Now, clock + 1);
		string text = JsonSerializer.Serialize(new
		{
			k = kind,
			d = data,
			o = Origin,
			s = ++seq,
			t = clock,
			p = op
		}, Store.Json);
		seen[Origin] = seq;
		bool flag;
		switch (kind)
		{
		case "pos":
		case "msg":
		case "audit":
			flag = true;
			break;
		default:
			flag = false;
			break;
		}
		if (!flag)
		{
			newest[(kind == "formations") ? kind : (kind + ":" + JsonDocument.Parse(text).RootElement.GetProperty("d").GetProperty("id").GetString())] = clock;
		}
		Append(text);
	}

	private void Append(string line)
	{
		starts.Add(f.Position);
		f.Write(Encoding.UTF8.GetBytes(line + "\n"));
		// Zapis ma przetrwać zanik prądu, a nie tylko zamknięcie programu. Pozycje (jest ich najwięcej) najwyżej raz na sekundę.
		long now = Environment.TickCount64;
		bool pozycja = line.StartsWith("{\"k\":\"pos\"");
		if (!pozycja || now - lastSync > 1000)
		{
			f.Flush(flushToDisk: true);
			lastSync = now;
		}
		else
		{
			f.Flush();
		}
	}

	private long lastSync;

	public List<string> Lines()
	{
		using FileStream s = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
		using StreamReader r = new StreamReader(s, Encoding.UTF8);
		List<string> list = new List<string>();
		while (r.ReadLine() is { } line)
		{
			list.Add(line);
		}
		return list;
	}

	public bool Import(string line, Func<string, JsonElement, string, bool> accept, Action<string, JsonElement> apply)
	{
		JsonElement rootElement = JsonDocument.Parse(line).RootElement;
		string text = rootElement.GetProperty("o").GetString();
		long @int = rootElement.GetProperty("s").GetInt64();
		if (text == Origin || @int <= seen.GetValueOrDefault(text))
		{
			return false;
		}
		string arg = rootElement.GetProperty("p").GetString();
		if (!accept(rootElement.GetProperty("k").GetString(), rootElement.GetProperty("d"), arg))
		{
			seen[text] = @int;
			return false;
		}
		Take(rootElement, apply);
		Append(line);
		return true;
	}

	public Page Read(string epoch, int from, string skipOrigin)
	{
		if (epoch != Epoch || from < 0 || from > starts.Count)
		{
			from = 0;
		}
		int num = Math.Min(starts.Count, from + 4000);
		List<string> list = new List<string>();
		if (num > from)
		{
			using FileStream fileStream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
			long num2 = ((num < starts.Count) ? starts[num] : fileStream.Length);
			byte[] array = new byte[num2 - starts[from]];
			fileStream.Position = starts[from];
			fileStream.ReadExactly(array);
			string value = "\"o\":\"" + skipOrigin + "\",\"s\":";
			string[] array2 = Encoding.UTF8.GetString(array).Split('\n');
			foreach (string text in array2)
			{
				if (text.Length > 1 && !text.Contains(value))
				{
					list.Add(text.TrimEnd('\r'));
				}
			}
		}
		return new Page(Epoch, num, num < starts.Count, list);
	}

	public void Rotate(string archive)
	{
		f.Dispose();
		File.Move(file, archive, overwrite: true);
		starts.Clear();
		newest.Clear();
		Epoch = Store.Id();
		Open();
	}
}
