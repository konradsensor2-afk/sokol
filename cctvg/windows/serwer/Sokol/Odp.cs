using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Sokol;

/// <summary>
/// Odpowiedź JSON zapisana do bajtów od razu, czyli jeszcze pod blokadą, pod którą ją zbudowano.
/// Results.Json i Results.Ok zapisują treść dopiero po zwolnieniu blokady: gdy ktoś w tej chwili dołączał albo
/// wciskał SOS, lista zmieniała się w połowie wysyłania, a panel lub telefon dostawał urwaną odpowiedź.
/// </summary>
internal sealed class Odp : IResult
{
	private readonly byte[] tresc;

	private Odp(byte[] tresc) => this.tresc = tresc;

	public static IResult Json(object o, JsonSerializerOptions? op = null) => new Odp(JsonSerializer.SerializeToUtf8Bytes(o, o.GetType(), op ?? Store.Json));

	public Task ExecuteAsync(HttpContext c)
	{
		c.Response.StatusCode = 200;
		c.Response.ContentType = "application/json; charset=utf-8";
		c.Response.ContentLength = tresc.Length;
		return c.Response.Body.WriteAsync(tresc, 0, tresc.Length);
	}
}
