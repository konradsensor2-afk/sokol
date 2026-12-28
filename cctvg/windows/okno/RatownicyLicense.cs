using System;
using System.Security.Cryptography;
using System.Text;

// Verification only. Trusted public key must be provisioned by publisher.
// Never call this as a gate for SOS or ongoing mission recovery.
internal static class RatownicyLicense
{
    internal static bool Verify(string token, RSAParameters trustedKey, out string licenseId, out int windowsSeats)
    {
        licenseId = null;
        windowsSeats = 0;
        if (string.IsNullOrEmpty(token) || token.Length > 8192) return false;
        try
        {
            string[] parts = token.Trim().Split('.');
            if (parts.Length != 3 || parts[0] != "RSW2") return false;
            byte[] payload = Decode(parts[1]);
            byte[] signature = Decode(parts[2]);
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.ImportParameters(trustedKey);
                if (rsa.KeySize < 2048 || !rsa.VerifyData(payload, CryptoConfig.MapNameToOID("SHA256"), signature)) return false;
            }
            string[] fields = new UTF8Encoding(false, true).GetString(payload).Split('|');
            if (fields.Length != 6 || fields[0] != "RSW2" || fields[1] != "FULL" || fields[2] != "PERPETUAL") return false;
            Guid id;
            if (!Guid.TryParseExact(fields[3], "D", out id) || id == Guid.Empty) return false;
            if (fields[4] != "5" || fields[5] != "RSW2-7K9M-X4TP-8N6R-W3CZ") return false;
            windowsSeats = 5;
            licenseId = id.ToString("D");
            return true;
        }
        catch (Exception ex) when (ex is FormatException || ex is CryptographicException || ex is ArgumentException)
        {
            return false;
        }
    }

    private static byte[] Decode(string value)
    {
        foreach (char c in value)
            if (!(c >= 'A' && c <= 'Z') && !(c >= 'a' && c <= 'z') && !(c >= '0' && c <= '9') && c != '-' && c != '_')
                throw new FormatException();
        string s = value.Replace('-', '+').Replace('_', '/');
        return Convert.FromBase64String(s.PadRight((s.Length + 3) / 4 * 4, '='));
    }
}
