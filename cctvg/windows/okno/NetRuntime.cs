using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

internal static class NetRuntime
{
	public const int Major = 10;

	public static string Meta = "https://builds.dotnet.microsoft.com/dotnet/release-metadata/10.0/releases.json";

	public static string TrustedHost = "builds.dotnet.microsoft.com";

	public static string Arch = "x86" /* cały Sokół jest 32-bitowy, także na 64-bitowym Windows */;

	public static string Find(string own)
	{
		string[] array = new string[2]
		{
			own,
			Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet")
		};
		foreach (string text in array)
		{
			if (Complete(text))
			{
				return Path.Combine(text, "dotnet.exe");
			}
		}
		return null;
	}

	public static bool Complete(string root)
	{
		if (File.Exists(Path.Combine(root, "dotnet.exe")) && !Is64(Path.Combine(root, "dotnet.exe")) && Has(root, "Microsoft.AspNetCore.App"))
		{
			return Has(root, "Microsoft.NETCore.App");
		}
		return false;
	}

	/// <summary>Program Windows na inny procesor niż 32-bitowy (np. składnik x64 pobrany przez 1.4.2).</summary>
	private static bool Is64(string plik)
	{
		using (BinaryReader r = new BinaryReader(File.Open(plik, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
		{
			if (r.BaseStream.Length < 64 || r.ReadUInt16() != 0x5A4D)
			{
				return false;
			}
			r.BaseStream.Position = 60;
			int pe = r.ReadInt32();
			if (pe < 0 || pe > r.BaseStream.Length - 6)
			{
				return false;
			}
			r.BaseStream.Position = pe + 4;
			return r.ReadUInt16() != 0x14C;
		}
	}

	private static bool Has(string root, string name)
	{
		string path = Path.Combine(root, "shared", name);
		if (!Directory.Exists(path))
		{
			return false;
		}
		string[] directories = Directory.GetDirectories(path);
		for (int i = 0; i < directories.Length; i++)
		{
			if (int.TryParse(Path.GetFileName(directories[i]).Split(new char[1] { '.' })[0], out var result) && result >= 10)
			{
				return true;
			}
		}
		return false;
	}

	public static void Latest(string json, out string url, out string hash, out string version)
	{
		object[] array = (object[])((Dictionary<string, object>)new JavaScriptSerializer
		{
			MaxJsonLength = int.MaxValue
		}.DeserializeObject(json))["releases"];
		for (int i = 0; i < array.Length; i++)
		{
			if (!((Dictionary<string, object>)array[i]).TryGetValue("aspnetcore-runtime", out var value) || value == null)
			{
				continue;
			}
			Dictionary<string, object> dictionary = (Dictionary<string, object>)value;
			version = Convert.ToString(dictionary["version"]);
			if (version.IndexOf('-') >= 0)
			{
				continue;
			}
			object[] array2 = (object[])dictionary["files"];
			for (int j = 0; j < array2.Length; j++)
			{
				Dictionary<string, object> dictionary2 = (Dictionary<string, object>)array2[j];
				if (("aspnetcore-runtime-win-" + Arch + ".zip").Equals(Convert.ToString(dictionary2["name"])))
				{
					url = Convert.ToString(dictionary2["url"]);
					hash = Convert.ToString(dictionary2["hash"]);
					return;
				}
			}
		}
		throw new InvalidDataException("Microsoft nie podał pliku dla Windows " + Arch + ".");
	}

	public static void Install(string own, Action<string, int> progress, Func<bool> cancelled)
	{
		ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
		progress("Sprawdzam najnowszą wersję…", 0);
		string url;
		string hash;
		string version;
		using (MemoryStream memoryStream = new MemoryStream())
		{
			Get(Meta, memoryStream, null, cancelled);
			Latest(Encoding.UTF8.GetString(memoryStream.ToArray()), out url, out hash, out version);
		}
		if (new Uri(url).Host != TrustedHost || hash.Length != 128)
		{
			throw new InvalidDataException("Nieoczekiwany adres pobierania.");
		}
		string text = own + ".tmp";
		string text2 = own + ".zip";
		Directory.CreateDirectory(Path.GetDirectoryName(own));
		if (Directory.Exists(text))
		{
			Directory.Delete(text, recursive: true);
		}
		try
		{
			using (FileStream to = File.Create(text2))
			{
				Get(url, to, (int p) =>
				{
					progress("Pobieram ASP.NET Core " + version + " z Microsoftu…", p);
				}, cancelled);
			}
			progress("Sprawdzam plik…", 100);
			using (FileStream inputStream = File.OpenRead(text2))
			{
				using SHA512 sHA = SHA512.Create();
				if (!BitConverter.ToString(sHA.ComputeHash(inputStream)).Replace("-", "").Equals(hash, StringComparison.OrdinalIgnoreCase))
				{
					throw new InvalidDataException("Pobrany plik jest uszkodzony. Spróbuj ponownie.");
				}
			}
			progress("Rozpakowuję…", 100);
			ZipFile.ExtractToDirectory(text2, text);
			if (!Complete(text))
			{
				throw new InvalidDataException("Pobrany pakiet jest niekompletny.");
			}
			if (Directory.Exists(own))
			{
				Directory.Delete(own, recursive: true);
			}
			Directory.Move(text, own);
		}
		finally
		{
			try
			{
				if (File.Exists(text2))
				{
					File.Delete(text2);
				}
				if (Directory.Exists(text))
				{
					Directory.Delete(text, recursive: true);
				}
			}
			catch (IOException)
			{
			}
		}
	}

	private static void Get(string url, Stream to, Action<int> progress, Func<bool> cancelled)
	{
		HttpWebRequest httpWebRequest = (HttpWebRequest)WebRequest.Create(url);
		httpWebRequest.Timeout = 30000;
		httpWebRequest.ReadWriteTimeout = 60000;
		httpWebRequest.UserAgent = "SokolCCTVG/1.0";
		using WebResponse webResponse = httpWebRequest.GetResponse();
		using Stream stream = webResponse.GetResponseStream();
		byte[] array = new byte[65536];
		long num = 0L;
		int num2 = -1;
		int num3;
		while ((num3 = stream.Read(array, 0, array.Length)) > 0)
		{
			if (cancelled())
			{
				throw new OperationCanceledException();
			}
			to.Write(array, 0, num3);
			num += num3;
			int num4 = (int)((webResponse.ContentLength > 0) ? (num * 100 / webResponse.ContentLength) : 0);
			if (progress != null && num4 != num2)
			{
				num2 = num4;
				progress(num4);
			}
		}
		if (webResponse.ContentLength > 0 && num != webResponse.ContentLength)
		{
			throw new IOException("Pobieranie zostało przerwane.");
		}
	}
}
