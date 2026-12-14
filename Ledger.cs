using System.Security.Cryptography;
record Head(long Index, string Hash);
record Entry(long Index, string Parent, string Actor, string Role, Request Write)
{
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
            var root = Read("SELECT * FROM PeerLog WHERE id=0").Single();
            if (root.V("Hash") != group || root.V("Payload") != node) throw new InvalidOperationException("Teilnehmerliste oder Geräteidentität geändert.");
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
    public Reply Apply(Entry e) => Run(e.Write, e.Actor, e.Role, e);
}
