using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;

static class Vault
{
    const string KeyFile = "Data/NEOS.key", Recovery = "Data/NEOS.recovery", Database = "Data/NEOS.db";
    static byte[] Purpose => Encoding.UTF8.GetBytes(File.Exists("Data/Peer.key") ? "NEOS/v2/peer" : Program.Local ? "NEOS/v2/database" : "NEOS/v2/server");
    static void NewFile(string path, byte[] bytes)
    {
        using var output = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        output.Write(bytes); output.Flush(true);
    }
    public static Store Open(Config config, string[] args)
    {
        Directory.CreateDirectory("Data");
        bool server = config.Mode == "server";
        if (File.Exists(Database) && (new FileInfo(Database).Length < 100 || Header(Database).SequenceEqual("SQLite format 3\0"u8.ToArray()))) throw new InvalidOperationException("Alte oder beschädigte Datenbank. Keine Änderungen durchgeführt. In einem neuen Ordner starten.");
        byte[] key = null;
        try
        {
            if (args.Contains("--recover"))
            {
                if (!File.Exists(Database) || File.Exists(KeyFile)) throw new InvalidOperationException("Wiederherstellung nur mit separater Datenbank ohne vorhandene Schlüsseldatei.");
                using var certs = new X509Store(StoreName.My, StoreLocation.CurrentUser);
                certs.Open(OpenFlags.ReadOnly);
                using var cert = certs.Certificates.Cast<X509Certificate2>().Single(c => c.HasPrivateKey && c.GetCertHashString(HashAlgorithmName.SHA256).Equals(config.RecoveryFingerprint, StringComparison.OrdinalIgnoreCase));
                using var rsa = cert.GetRSAPrivateKey();
                key = rsa.Decrypt(File.ReadAllBytes(Recovery), RSAEncryptionPadding.OaepSHA256);
                using (var verified = new Store(Database, Convert.ToHexString(key))) { }
                NewFile(KeyFile, ProtectedData.Protect(key, Purpose, DataProtectionScope.CurrentUser));
            }
            if (File.Exists(KeyFile))
            {
                if (!File.Exists(Database)) throw new InvalidOperationException("Bestand fehlt. Keine leere Ersatzdatenbank angelegt.");
                key = ProtectedData.Unprotect(File.ReadAllBytes(KeyFile), Purpose, DataProtectionScope.CurrentUser);
            }
            else
            {
                if (File.Exists(Database) || File.Exists(Recovery) || Directory.Exists("Data/Sicherungen")) throw new InvalidOperationException("Schlüssel fehlt. Wiederherstellung erforderlich.");
                if (server && !args.Contains("--initialize")) throw new InvalidOperationException("Serverbestand fehlt. Initialisierung durch IT erforderlich.");
                key = RandomNumberGenerator.GetBytes(32);
                if (server || config.RecoveryFingerprint != "")
                {
                    using var cert = X509CertificateLoader.LoadCertificateFromFile("Recovery.cer");
                    if (!cert.GetCertHashString(HashAlgorithmName.SHA256).Equals(config.RecoveryFingerprint, StringComparison.OrdinalIgnoreCase) || cert.NotBefore > DateTime.Now || cert.NotAfter < DateTime.Now) throw new InvalidOperationException("Wiederherstellungszertifikat prüfen.");
                    using var rsa = cert.GetRSAPublicKey();
                    if (rsa == null || rsa.KeySize < 3072) throw new InvalidOperationException("RSA-Zertifikat mit mindestens 3072 Bit benötigt.");
                    NewFile(Recovery, rsa.Encrypt(key, RSAEncryptionPadding.OaepSHA256));
                }
                NewFile(KeyFile, ProtectedData.Protect(key, Purpose, DataProtectionScope.CurrentUser));
            }
            return new Store(Database, Convert.ToHexString(key));
        }
        finally { if (key != null) CryptographicOperations.ZeroMemory(key); }
    }
    static byte[] Header(string path) { using var input = File.OpenRead(path); var b = new byte[16]; input.ReadExactly(b); return b; }
}
