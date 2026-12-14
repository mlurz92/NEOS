using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
record Head(long Index, string Hash);
record Entry(long Index, string Parent, string Actor, string Role, Request Write)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string Origin { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string Signature { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string CreatedUtc { get; init; }
    byte[] Message() => Encoding.UTF8.GetBytes("NEOS/v5/" + JsonSerializer.Serialize(this with { Signature = null }));
    public Entry Sign(X509Certificate2 certificate)
    {
        var item = this with { Origin = Convert.ToBase64String(certificate.RawData), CreatedUtc = DateTime.UtcNow.ToString("O", CultureInfo.InvariantCulture) };
        using var key = certificate.GetRSAPrivateKey();
        return item with { Signature = Convert.ToBase64String(key.SignData(item.Message(), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1)) };
    }
    public void Verify(Node[] nodes)
    {
        if (Write?.Action != "write" || Write.Revision != Index - 1 || Origin == null || Signature == null || CreatedUtc == null) throw new InvalidDataException("Unvollständiger Journaleintrag.");
        using var certificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(Origin));
        using var key = certificate.GetRSAPublicKey();
        if (!nodes.Any(n => n.Fingerprint == Mesh.Pin(certificate) && n.Account == Actor && n.Role == Role) || key == null || !key.VerifyData(Message(), Convert.FromBase64String(Signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            throw new InvalidDataException("Herkunft nicht bestätigt.");
    }
    [System.Text.Json.Serialization.JsonIgnore]
    public string Hash => Digest(JsonSerializer.Serialize(this));
    public static string Digest(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s)));
    public bool Valid(Request q, string user, string role) => Actor == user && Role == role && Write == q && q.Action == "write";
}
partial class Store
{
    bool peer;
    public void Enroll(string group, string node, bool initialize)
    {
        lock (db)
        {
            if (!peer)
            {
                if (!initialize || Revision() != Defaults().Count || fields.Keys.Where(t => t is not ("Stamm" or "Protokoll")).Any(t => Read($"SELECT 1 FROM [{t}] LIMIT 1").Count > 0))
                    throw new InvalidOperationException("Peer-Modus benötigt eine neue, leere Testinstallation und --initialize.");
                using var tx = db.BeginTransaction(); current = tx;
                Cmd("CREATE TABLE PeerLog(id INTEGER PRIMARY KEY,Hash TEXT NOT NULL,Payload TEXT NOT NULL)").ExecuteNonQuery();
                Cmd("INSERT INTO PeerLog VALUES(0,@p0,@p1)", group, node).ExecuteNonQuery();
                tx.Commit(); peer = true;
            }
            Cmd("CREATE TABLE IF NOT EXISTS PeerDraft(id INTEGER PRIMARY KEY AUTOINCREMENT,Stamp TEXT,Payload TEXT)").ExecuteNonQuery();
            var root = Read("SELECT * FROM PeerLog WHERE id=0").Single();
            if (root.V("Hash") != group || root.V("Payload") != node) throw new InvalidOperationException("Teilnehmerliste oder Geräteidentität geändert.");
        }
    }
    public void Stage(Request q)
    {
        lock (db)
        {
            if (!peer || q.Action != "write" || q.Changes == null || q.Changes.Count == 0) throw new InvalidOperationException();
            Cmd("INSERT INTO PeerDraft(Stamp,Payload) VALUES(@p0,@p1)", DateTime.UtcNow.ToString("O"), JsonSerializer.Serialize(q)).ExecuteNonQuery();
        }
    }
    public List<Row> Drafts()
    {
        lock (db) return Read("SELECT * FROM PeerDraft ORDER BY id DESC");
    }
    public void RemoveDraft(long id)
    {
        lock (db) Cmd("DELETE FROM PeerDraft WHERE id=@p0", id.ToString()).ExecuteNonQuery();
    }
    public void VerifyChain(Node[] nodes)
    {
        lock (db)
        {
            using var cmd = Cmd("SELECT id,Hash,Payload FROM PeerLog ORDER BY id");
            using var reader = cmd.ExecuteReader();
            if (!reader.Read() || reader.GetInt64(0) != 0) throw new InvalidDataException();
            string parent = reader.GetString(1);
            long index = 0;
            bool signed = false;
            while (reader.Read())
            {
                var item = JsonSerializer.Deserialize<Entry>(reader.GetString(2));
                if (reader.GetInt64(0) != ++index || item.Index != index || item.Parent != parent || item.Hash != reader.GetString(1)) throw new InvalidDataException("Journal unterbrochen. Keine Synchronisation.");
                if (signed || item.Signature != null) { item.Verify(nodes); signed = true; }
                parent = item.Hash;
            }
        }
    }
    public Head Tip()
    {
        lock (db)
        {
            var r = Read("SELECT id,Hash FROM PeerLog ORDER BY id DESC LIMIT 1").Single();
            return new(long.Parse(r.Id), r.V("Hash"));
        }
    }
    public Entry Next(Head after)
    {
        lock (db)
        {
            var r = Read($"SELECT Hash FROM PeerLog WHERE id={after.Index}").Single();
            if (r.V("Hash") != after.Hash) throw new InvalidOperationException("Historienkonflikt. Keine Übernahme.");
            if (after.Index == Tip().Index) return null;
            return JsonSerializer.Deserialize<Entry>(Read($"SELECT Payload FROM PeerLog WHERE id={after.Index + 1}").Single().V("Payload"));
        }
    }
    public Reply Apply(Entry e, long? draftId = null) => Run(e.Write, e.Actor, e.Role, e, draftId);
}
