using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Sokol;

public class Backup
{
	public readonly string Url;

	public readonly string Pin;

	private readonly string key;

	private readonly HttpClient http;

	private readonly HttpClient big;

	private Task film = Task.CompletedTask;

	public long Last;

	public string Error = "";

	public string MainName = "";

	private Cursor pullS = new Cursor("", 0);

	private Cursor pullM = new Cursor("", 0);

	private Cursor pushS = new Cursor("", 0);

	private Cursor pushM = new Cursor("", 0);

	private string MainOrigin = "-";

	public Backup(string code)
	{
		string[] array = code.Trim().Split('?', 2);
		if (array.Length < 2 || !array[0].StartsWith("sokol://zapas"))
		{
			throw new FormatException("To nie jest kod serwera zapasowego.");
		}
		Dictionary<string, string> dictionary = (from x in array[1].Split('&')
			select x.Split('=', 2) into x
			where x.Length == 2
			select x).ToDictionary((string[] x) => x[0], (string[] x) => Uri.UnescapeDataString(x[1]));
		Url = dictionary["u"].TrimEnd('/');
		if (!Uri.TryCreate(Url, UriKind.Absolute, out var endpoint) || endpoint.Scheme != Uri.UriSchemeHttps || !string.IsNullOrEmpty(endpoint.UserInfo) || !string.IsNullOrEmpty(endpoint.Query) || !string.IsNullOrEmpty(endpoint.Fragment))
		{
			throw new FormatException("Serwer zapasowy wymaga poprawnego adresu HTTPS.");
		}
		Pin = dictionary["f"].ToLowerInvariant();
		key = dictionary["k"];
		http = Client(30);
		big = Client(600);
	}

	private HttpClient Client(int seconds)
	{
		HttpClient httpClient = new HttpClient(new SocketsHttpHandler
		{
			ConnectTimeout = TimeSpan.FromSeconds(5L),
			UseProxy = false,
			AllowAutoRedirect = false,
			SslOptions = 
			{
				RemoteCertificateValidationCallback = (object _, X509Certificate? c, X509Chain? _, SslPolicyErrors _) => c != null && Convert.ToHexString(SHA256.HashData(c.GetRawCertData())).Equals(Pin, StringComparison.OrdinalIgnoreCase)
			}
		})
		{
			Timeout = TimeSpan.FromSeconds(seconds)
		};
		httpClient.DefaultRequestHeaders.Add("X-Sokol-Zapas", key);
		return httpClient;
	}

	public async Task<byte[]> Certificate()
	{
		return await http.GetByteArrayAsync(Url + "/api/replika/certyfikat");
	}

	public async Task Run(Store store, Members members, string name, Func<string[]> urls, CancellationToken stop)
	{
		while (!stop.IsCancellationRequested)
		{
			int wait = 1000;
			try
			{
				if (await Once(store, members, name, urls()))
				{
					wait = 0;
				}
				Last = Store.Now;
				Error = "";
			}
			catch (Exception ex) when (!(ex is OperationCanceledException) || !stop.IsCancellationRequested)
			{
				Error = ((ex is HttpRequestException { StatusCode: HttpStatusCode.Forbidden }) ? "Główny serwer odrzucił kod. Pobierz nowy." : "Brak połączenia z głównym serwerem");
				wait = 2000;
			}
			try
			{
				await Task.Delay(wait, stop);
			}
			catch (OperationCanceledException)
			{
			}
		}
	}

	private async Task<bool> Once(Store store, Members members, string name, string[] urls)
	{
		Ledger.Page ps;
		lock (store.Gate)
		{
			ps = store.Ledger.Read(pushS.Epoch, pushS.At, MainOrigin);
		}
		Ledger.Page pm;
		lock (members.Gate)
		{
			pm = members.Ledger.Read(pushM.Epoch, pushM.At, MainOrigin);
		}
		string content = JsonSerializer.Serialize(new SyncAsk(name, store.Ledger.Origin, urls, pullS, pullM, ps.Lines, pm.Lines), Store.Json);
		using HttpResponseMessage r = await http.PostAsync(Url + "/api/replika/sync", new StringContent(content, Encoding.UTF8, "application/json"));
		r.EnsureSuccessStatusCode();
		SyncReply a = JsonSerializer.Deserialize<SyncReply>(await r.Content.ReadAsStringAsync(), Store.Json);
		MainName = a.Name;
		MainOrigin = a.Origin;
		lock (members.Gate)
		{
			members.Import(a.Members.Lines);
			if (members.LanOpen != a.LanOpen)
			{
				members.LanOpen = a.LanOpen;
			}
		}
		List<string> photos;
		lock (store.Gate)
		{
			store.Import(a.Store.Lines);
			photos = store.MissingPhotos();
		}
		pullS = new Cursor(a.Store.Epoch, a.Store.Next);
		pullM = new Cursor(a.Members.Epoch, a.Members.Next);
		pushS = new Cursor(ps.Epoch, ps.Next);
		pushM = new Cursor(pm.Epoch, pm.Next);
		foreach (string f in photos.Where((string x) => x.EndsWith(".jpg")).Take(5))
		{
			using HttpResponseMessage g = await http.GetAsync(Url + "/api/replika/foto/" + f);
			if (g.IsSuccessStatusCode)
			{
				Store s = store;
				string name2 = f;
				s.SavePhoto(name2, await g.Content.ReadAsByteArrayAsync());
			}
		}
		foreach (string f in a.Missing.Where((string x) => x.EndsWith(".jpg")).Take(5))
		{
			string text = store.Photo(f);
			if (text != null)
			{
				ByteArrayContent byteArrayContent = new ByteArrayContent(await File.ReadAllBytesAsync(text));
				byteArrayContent.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
				(await http.PostAsync(Url + "/api/replika/foto/" + f, byteArrayContent)).Dispose();
			}
		}
		if (film.IsCompleted)
		{
			string get = (from _ in photos
				where !_.EndsWith(".jpg")
				orderby Random.Shared.Next()
				select _).FirstOrDefault();
			string put = a.Missing.Where((string x) => !x.EndsWith(".jpg")).FirstOrDefault((string x) => store.Photo(x) != null);
			if (get != null || put != null)
			{
				film = Task.Run(async () =>
				{
					_ = 2;
					try
					{
						if (get != null)
						{
							using HttpResponseMessage g2 = await big.GetAsync(Url + "/api/replika/foto/" + get);
							if (g2.IsSuccessStatusCode)
							{
								Store s2 = store;
								string name3 = get;
								s2.SavePhoto(name3, await g2.Content.ReadAsByteArrayAsync());
							}
						}
						if (put != null)
						{
							using FileStream s3 = File.OpenRead(store.Photo(put));
							(await big.PostAsync(Url + "/api/replika/foto/" + put, new StreamContent(s3))).Dispose();
						}
					}
					catch (Exception)
					{
					}
				});
			}
		}
		return a.Store.More || a.Members.More || ps.More || pm.More;
	}
}
