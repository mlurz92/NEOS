using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
static class PeerIdentity
{
    static readonly byte[] purpose = "NEOS/peer/v1"u8.ToArray();
    public static X509Certificate2 Open(bool create)
    {
        const string file = "Data/Peer.key";
        if (!File.Exists(file))
        {
            if (!create || File.Exists("Data/NEOS.db")) throw new InvalidOperationException("Neues Profil zuerst mit --peer-id einrichten.");
            using var rsa = RSA.Create(3072);
            var request = new CertificateRequest("CN=neos-peer", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var cert = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddYears(2));
            byte[] raw = cert.Export(X509ContentType.Pfx);
            try { using var f = new FileStream(file, FileMode.CreateNew, FileAccess.Write); f.Write(ProtectedData.Protect(raw, purpose, DataProtectionScope.CurrentUser)); f.Flush(true); }
            finally { CryptographicOperations.ZeroMemory(raw); }
        }
        byte[] bytes = ProtectedData.Unprotect(File.ReadAllBytes(file), purpose, DataProtectionScope.CurrentUser);
        try { return X509CertificateLoader.LoadPkcs12(bytes, "", X509KeyStorageFlags.UserKeySet); }
        finally { CryptographicOperations.ZeroMemory(bytes); }
    }
}
