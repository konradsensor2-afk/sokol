using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GForce;

public sealed class BladApi : Exception
{
	private readonly int kod;

	private readonly JsonElement szcz;

	[JsonIgnore]
	public int Kod => kod;

	[JsonIgnore]
	public JsonElement Szcz => szcz;

	[JsonIgnore]
	public string Stan
	{
		get
		{
			if (szcz.ValueKind != JsonValueKind.Object || !szcz.TryGetProperty("stan", out var value))
			{
				return null;
			}
			return value.GetString();
		}
	}

	public BladApi(int kod, string t, JsonElement szcz = default(JsonElement))
		: base(t)
	{
		this.kod = kod;
		this.szcz = szcz;
	}
}
