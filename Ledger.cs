using System.Security.Cryptography.X509Certificates;
using System.Text.Json.Serialization;
using System.Security.Cryptography;
record Head(long Index, string Hash);
record Entry(long Index, string Parent, string Actor, string Role, Request Write)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string Origin { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string Signature { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public string CreatedUtc { get; init; }
    public Guid Transaction { get; init; } = Guid.NewGuid();
    public Guid[] Events { get; init; } = Array.Empty<Guid>();
    public string Network { get; init; }
    public string[] Dependencies { get; init; } = Array.Empty<string>();
    public string Device { get; init; }
    public long Sequence { get; init; }
    public string RowKey(int i) => ((BitConverter.ToInt64(Events[i].ToByteArray(), 0) & 0x3fffffffffffffffL) | 0x4000000000000000L).ToString(CultureInfo.InvariantCulture);
    byte[] Message() => Encoding.UTF8.GetBytes("NEOS/v7/" + JsonSerializer.Serialize(this with { Signature = null }));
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
        if (Device != Mesh.Pin(certificate) || !nodes.Any(n => n.Fingerprint == Mesh.Pin(certificate) && n.Account == Actor && n.Role == Role) || key == null || !key.VerifyData(Message(), Convert.FromBase64String(Signature), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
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
    string networkId;
    public bool Blocked { get { lock (db) return peer && Cmd("SELECT 1 FROM PeerIssue LIMIT 1").ExecuteScalar() != null; } }
    public List<Row> Issues() { lock (db) return Read("SELECT Hash AS Kennung,Actor AS Ursprung,Kind AS Bereich FROM PeerIssue"); }
    public void Enroll(string group, string node, bool initialize)
    {
        lock (db)
        {
            if (!peer)
            {
                if (!initialize || Revision() != Defaults().Count || fields.Keys.Where(t => t is not ("Stamm" or "Protokoll")).Any(t => Read($"SELECT 1 FROM [{t}] LIMIT 1").Count > 0))
                    throw new InvalidOperationException("Peer-Modus benötigt eine neue, leere Testinstallation und --initialize.");
                using var tx = db.BeginTransaction(); current = tx;
                Cmd("CREATE TABLE PeerLog(id INTEGER PRIMARY KEY,Hash TEXT NOT NULL UNIQUE,Payload TEXT NOT NULL,Source TEXT,Sequence INTEGER,UNIQUE(Source,Sequence))").ExecuteNonQuery();
                Cmd("INSERT INTO PeerLog(id,Hash,Payload) VALUES(0,@p0,@p1)", group, node).ExecuteNonQuery();
                tx.Commit(); peer = true;
            }
            networkId = group;
            Cmd("CREATE TABLE IF NOT EXISTS PeerAck(Device TEXT PRIMARY KEY, Revision INTEGER NOT NULL, Digest TEXT NOT NULL, Stamp TEXT NOT NULL)").ExecuteNonQuery();
            Cmd("CREATE TABLE IF NOT EXISTS PeerIssue(Hash TEXT PRIMARY KEY,Actor TEXT,Kind TEXT,Payload TEXT)").ExecuteNonQuery();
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
    public string[] Known() { lock (db) return Read("SELECT Hash FROM PeerLog WHERE id>0 ORDER BY Hash").Select(r => r.V("Hash")).ToArray(); }
    string Root(string[] keys) => Entry.Digest(networkId + string.Join("", keys));
    public Head Tip() { lock (db) { var keys = Known(); return new(keys.Length, Root(keys)); } }
    public bool Confirm(string device, Head remote)
    {
        lock (db)
        {
            if (Blocked || remote == null || remote != Tip()) return false;
            Cmd("INSERT INTO PeerAck VALUES(@p0,@p1,@p2,@p3) ON CONFLICT(Device) DO UPDATE SET Revision=excluded.Revision,Digest=excluded.Digest,Stamp=excluded.Stamp WHERE PeerAck.Digest<>excluded.Digest",
                device, remote.Index.ToString(), remote.Hash, DateTime.UtcNow.ToString("O")).ExecuteNonQuery();
            return true;
        }
    }
    public List<Row> Confirmations()
    {
        lock (db) return Read("SELECT Device,Revision,Digest,Stamp FROM PeerAck");
    }
    public Entry CreateEntry(Request q, Node me, X509Certificate2 cert)
    {
        lock (db)
        {
            var dependencies = Known();
            if (q.Revision != dependencies.Length) throw new Unsent("Geänderter Stand. Neu laden.");
            var n = Convert.ToInt64(Cmd("SELECT count(*) FROM PeerLog WHERE Source=@p0", me.Fingerprint).ExecuteScalar());
            return new Entry(q.Revision + 1, Root(dependencies), me.Account, me.Role, q)
            {
                Network = networkId,
                Dependencies = dependencies,
                Device = me.Fingerprint,
                Sequence = n + 1,
                Events = q.Changes.Select(_ => Guid.NewGuid()).ToArray()
            }.Sign(cert);
        }
    }
    void Validate(Entry e, HashSet<string> seen)
    {
        if (e.Network != networkId || e.Index != e.Dependencies.Length + 1 || e.Parent != Root(e.Dependencies) ||
            e.Events.Length != e.Write.Changes.Count || e.Events.Distinct().Count() != e.Events.Length ||
            !e.Dependencies.SequenceEqual(e.Dependencies.Distinct().Order(StringComparer.Ordinal)) ||
            !e.Dependencies.All(seen.Contains) || seen.Contains(e.Hash)) throw new InvalidDataException("Journal oder Abhängigkeit ungültig.");
    }
    public void VerifyChain(Node[] nodes)
    {
        lock (db)
        {
            var seen = new HashSet<string>();
            var seq = new Dictionary<string, long>();
            foreach (var r in Read("SELECT * FROM PeerLog WHERE id>0 ORDER BY id"))
            {
                var e = JsonSerializer.Deserialize<Entry>(r.V("Payload")); e.Verify(nodes); Validate(e, seen);
                if (r.Id != (seen.Count + 1).ToString() || r.V("Sequence") != e.Sequence.ToString() || e.Hash != r.V("Hash") || e.Device != r.V("Source") || e.Sequence != seq.GetValueOrDefault(e.Device) + 1) throw new InvalidDataException("Journal unterbrochen.");
                seq[e.Device] = e.Sequence; seen.Add(e.Hash);
            }
        }
    }
    public Entry Missing(string[] known)
    {
        lock (db)
        {
            var seen = known.ToHashSet();
            foreach (var r in Read("SELECT id,Hash FROM PeerLog WHERE id>0 ORDER BY id"))
                if (!seen.Contains(r.V("Hash"))) return JsonSerializer.Deserialize<Entry>((string)Cmd("SELECT Payload FROM PeerLog WHERE id=@p0", r.Id).ExecuteScalar());
            return null;
        }
    }
    public void Receive(Entry e, Node[] members)
    {
        e.Verify(members);
        lock (db)
        {
            var seen = Known().ToHashSet();
            if (seen.Contains(e.Hash)) return;
            Validate(e, seen);
            if (e.Write.Changes.Any(x => x.Table == "Stamm")) throw new InvalidDataException("Stammdaten im Peer-Test gesperrt.");
            var prior = Read("SELECT Source,Sequence,Hash FROM PeerLog WHERE id>0").Where(r => r.V("Source") == e.Device).ToArray();
            if (e.Sequence != prior.Length + 1 || prior.Any(r => !e.Dependencies.Contains(r.V("Hash")))) throw new InvalidDataException("Ursprungsfolge ungültig.");
            if (Blocked) throw new InvalidDataException("Konflikt offen");
            try { Apply(e, null, true); }
            catch (Exception err) when (err is InvalidOperationException || err is Microsoft.Data.Sqlite.SqliteException sql && sql.SqliteErrorCode == 19)
            {
                Cmd("INSERT OR IGNORE INTO PeerIssue VALUES(@p0,@p1,@p2,@p3)", e.Hash, e.Actor, string.Join(", ", e.Write.Changes.Select(x => x.Table).Distinct()), JsonSerializer.Serialize(e)).ExecuteNonQuery();
                throw new InvalidDataException("Konflikt gesichert.", err);
            }
        }
    }
    public Reply Apply(Entry e, long? draftId = null, bool incoming = false) => Run(e.Write, e.Actor, e.Role, e, draftId, incoming);
}
