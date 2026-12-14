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
            if (e.Write.Epoch == Decision) { Finish(e, members); return; }
            Validate(e, seen);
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

record TaskChoice(string Id, string Title, string Field, Entry Local, Entry Remote);
partial class Store
{
    const string Decision = "task-choice/1";
    public static Node Reviewer(Node[] nodes) => nodes.Where(n => n.Role == "Admin")
        .OrderBy(n => n.Fingerprint, StringComparer.Ordinal).FirstOrDefault();
    public string[] PullInventory()
    {
        lock (db) return Known().Concat(Issues().Select(x => x.V("Kennung"))).ToArray();
    }
    static bool EqualFields(Row a, Row b, string except = null) =>
        a != null && b != null && a.Keys.Union(b.Keys).All(k => k == except || a.V(k) == b.V(k));
    public TaskChoice InspectChoice(Node[] nodes)
    {
        lock (db)
        {
            var pending = Read("SELECT Hash,Payload FROM PeerIssue").Single();
            var remote = JsonSerializer.Deserialize<Entry>(pending.V("Payload"));
            remote.Verify(nodes);
            var known = Known().ToHashSet();
            Validate(remote, known);
            var extra = known.Except(remote.Dependencies).ToArray();
            if (extra.Length != 1 || remote.Hash != pending.V("Hash")) throw new InvalidOperationException("Weitere Änderungen vorhanden.");
            var local = JsonSerializer.Deserialize<Entry>((string)Cmd("SELECT Payload FROM PeerLog WHERE Hash=@p0", extra[0]).ExecuteScalar());
            local.Verify(nodes);
            if (local.Hash != extra[0] || local.Device == remote.Device ||
                !local.Dependencies.SequenceEqual(remote.Dependencies) ||
                new[] { local, remote }.Any(x => x.Write.Epoch == Decision || x.Write.Changes.Count != 1 ||
                    x.Write.Changes[0].Table != "Aufgabe" || x.Write.Changes[0].Before == null || x.Write.Changes[0].After == null))
                throw new InvalidOperationException("Keine parallelen Einzeländerungen einer Aufgabe.");
            var a = local.Write.Changes.Single(); var b = remote.Write.Changes.Single();
            if (!long.TryParse(a.Before.Id, out var id) || !EqualFields(a.Before, b.Before))
                throw new InvalidOperationException("Unterschiedliche Ausgangslage.");
            var currentRow = Read($"SELECT * FROM Aufgabe WHERE id={id}").Single();
            foreach (var field in new[] { "Beschreibung", "Bemerkung" })
            {
                if (a.After.V(field) == b.After.V(field) || a.Before.V(field) == a.After.V(field) ||
                    b.Before.V(field) == b.After.V(field) || !EqualFields(a.Before, a.After, field) ||
                    !EqualFields(b.Before, b.After, field) || !EqualFields(currentRow, a.After)) continue;
                var proposed = new Row(b.After);
                Policy.CheckAccess("Aufgabe", remote.Role, b);
                Policy.Normalize("Aufgabe", proposed, b.Before, remote.Role);
                if (EqualFields(proposed, b.After))
                    return new(a.Before.Id, currentRow.V("Aufgabe"), field, local, remote);
            }
            throw new InvalidOperationException("Nur einander widersprechende Änderungen desselben Aufgabenfreitexts sind entscheidbar.");
        }
    }
    public Entry Decide(Node[] nodes, Node actor, X509Certificate2 certificate, TaskChoice view, string chosen, string reason)
    {
        lock (db)
        {
            if (Reviewer(nodes) != actor) throw new InvalidOperationException("Entscheidung nur am zuständigen Administrationsgerät.");
            var pair = InspectChoice(nodes);
            if (pair.Local.Hash != view.Local.Hash || pair.Remote.Hash != view.Remote.Hash)
                throw new InvalidOperationException("Konflikt erneut prüfen.");
            var deps = PullInventory().Order(StringComparer.Ordinal).ToArray();
            var selected = new[] { pair.Local, pair.Remote }.Single(x => x.Hash == chosen);
            var request = new Request(deps.Length, selected.Write.Changes, "write", Decision, chosen, null, reason.Trim());
            var sequence = Convert.ToInt64(Cmd("SELECT count(*) FROM PeerLog WHERE Source=@p0", actor.Fingerprint).ExecuteScalar());
            var signed = new Entry(deps.Length + 1, Root(deps), actor.Account, actor.Role, request)
            {
                Network = networkId, Device = actor.Fingerprint, Dependencies = deps,
                Events = new[] { Guid.NewGuid() }, Sequence = sequence + (pair.Remote.Device == actor.Fingerprint ? 2 : 1)
            }.Sign(certificate);
            Finish(signed, nodes);
            return signed;
        }
    }
    void Finish(Entry decision, Node[] nodes)
    {
        decision.Verify(nodes);
        var pair = InspectChoice(nodes);
        var keys = PullInventory().ToHashSet();
        Validate(decision, keys);
        var q = decision.Write;
        var chosen = new[] { pair.Local, pair.Remote }.SingleOrDefault(x => x.Hash == q.Project);
        if (decision.Device != Reviewer(nodes)?.Fingerprint || chosen == null || decision.Dependencies.Length != keys.Count ||
            string.IsNullOrWhiteSpace(q.Context) || q.Context.Trim().Length is < 5 or > 500 ||
            JsonSerializer.Serialize(q.Changes) != JsonSerializer.Serialize(chosen.Write.Changes))
            throw new InvalidDataException("Entscheidung oder Begründung ungültig.");
        using var tx = db.BeginTransaction(); current = tx;
        long index = keys.Count - 1;
        foreach (var e in new[] { pair.Remote, decision })
        {
            if (e.Sequence != Convert.ToInt64(Cmd("SELECT count(*) FROM PeerLog WHERE Source=@p0", e.Device).ExecuteScalar()) + 1)
                throw new InvalidDataException("Sequenzbruch.");
            Cmd("INSERT INTO PeerLog(id,Hash,Payload,Source,Sequence) VALUES(@p0,@p1,@p2,@p3,@p4)",
                (++index).ToString(), e.Hash, JsonSerializer.Serialize(e), e.Device, e.Sequence.ToString()).ExecuteNonQuery();
        }
        if (Cmd($"UPDATE Aufgabe SET [{pair.Field}]=@p0 WHERE id=@p1", chosen.Write.Changes.Single().After.V(pair.Field), pair.Id).ExecuteNonQuery() != 1 ||
            Cmd("DELETE FROM PeerIssue WHERE Hash=@p0", pair.Remote.Hash).ExecuteNonQuery() != 1)
            throw new InvalidOperationException("Konflikt verändert.");
        Audit(decision.Actor, "Aufgabenentscheidung", pair.Id, pair.Local.Hash + "/" + pair.Remote.Hash,
            JsonSerializer.Serialize(new { q.Project, q.Context, decision.Transaction }));
        tx.Commit();
    }
}
