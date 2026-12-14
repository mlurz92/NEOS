using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
record Node(string Address, int Port, string Fingerprint, string Account, string Role);
record Packet(string Group, string Op, Head Head = null, Entry Item = null);
sealed class Unsent(string reason) : Exception(reason) { }
sealed class Mesh : IDisposable
{
    readonly Store db;
    readonly Node me;
    readonly Node[] members;
    readonly System.Collections.Concurrent.ConcurrentDictionary<Node, (string Text, DateTime? Last, Head At)> contacts = new();
    public IEnumerable<Row> Overview()
    {
        var local = db.Tip();
        foreach (var n in members)
        {
            var v = contacts.GetValueOrDefault(n);
            yield return Row.Of("Adresse Konto Rolle Zustand Kontakt Revision Fingerabdruck", n.Address + ":" + n.Port, n.Account, n.Role, n == me ? "Dieser PC" : v.At != null && v.At != local ? "Erneut abgleichen" : v.Text ?? "Ausstehend", v.Last?.ToString("dd.MM. HH:mm:ss") ?? "–", (n == me ? local : v.At)?.Index.ToString() ?? "–", n.Fingerprint);
        }
    }
    readonly Node[] others;
    readonly X509Certificate2 cert;
    readonly string group;
    readonly TcpListener listener;
    readonly SemaphoreSlim gate = new(1), slots = new(16);
    readonly CancellationTokenSource stop = new();
    public volatile string Status = "P2P · Abgleich ausstehend";
    public static string Pin(X509Certificate c) => c.GetCertHashString(HashAlgorithmName.SHA256);
    public Mesh(Store store, Node[] nodes, X509Certificate2 identity, string account, bool initialize)
    {
        if (nodes == null || nodes.Length < 2 || nodes.Length > 12 || nodes.Any(n => n.Port is < 1 or > 65535 || !IPAddress.TryParse(n.Address, out _) || string.IsNullOrWhiteSpace(n.Account) || n.Fingerprint.Length != 64 || !n.Fingerprint.All(Uri.IsHexDigit) || n.Role is not ("Admin" or "Arzt" or "Planung" or "Lesen")) || nodes.Select(n => n.Fingerprint).Distinct().Count() != nodes.Length || nodes.Select(n => (n.Address, n.Port)).Distinct().Count() != nodes.Length)
            throw new InvalidOperationException("Peer-Liste prüfen (2–12 eindeutige Teilnehmer).");
        db = store; cert = identity;
        me = nodes.Single(n => n.Fingerprint == Pin(cert));
        if (!me.Account.Equals(account, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Falsches Windows-Konto.");
        others = nodes.Where(n => n != me).ToArray();
        group = Entry.Digest("NEOS-Peer-1/" + JsonSerializer.Serialize(nodes.OrderBy(n => n.Fingerprint, StringComparer.Ordinal)));
        members = nodes;
        db.Enroll(group, me.Fingerprint, initialize);
        db.VerifyChain(nodes);
        group = Entry.Digest("NEOS-Wire-5/" + group);
        listener = new(IPAddress.Parse(me.Address), me.Port);
    }
    public void Start(bool poll = true)
    {
        listener.Start(); _ = Accept();
        if (poll) _ = Task.Run(async () => { while (!stop.IsCancellationRequested) { Sync(); try { await Task.Delay(12000, stop.Token); } catch (OperationCanceledException) { return; } } });
    }
    async Task Accept()
    {
        while (!stop.IsCancellationRequested)
        {
            TcpClient c;
            try { c = await listener.AcceptTcpClientAsync(stop.Token); } catch when (stop.IsCancellationRequested) { return; }
            if (!slots.Wait(0)) { c.Dispose(); continue; }
            _ = Task.Run(() => { using (c) try { Serve(c); } catch (Exception ex) { System.Diagnostics.Trace.WriteLine(ex.GetType().Name); } finally { slots.Release(); } });
        }
    }
    static bool Live(X509Certificate c) => c is X509Certificate2 x && DateTime.Now >= x.NotBefore && DateTime.Now <= x.NotAfter;
    static void Send(Stream s, Packet p)
    {
        var b = JsonSerializer.SerializeToUtf8Bytes(p); if (b.Length > 4194304) throw new IOException("Änderung zu groß.");
        s.Write(BitConverter.GetBytes(b.Length)); s.Write(b);
    }
    Packet Read(Stream s)
    {
        byte[] h = new byte[4]; s.ReadExactly(h); int n = BitConverter.ToInt32(h);
        if (n < 1 || n > 4194304) throw new IOException();
        byte[] b = new byte[n]; s.ReadExactly(b); var p = JsonSerializer.Deserialize<Packet>(b);
        if (p.Group != group) throw new IOException("Andere Teilnehmerliste."); return p;
    }
    SslStream Connect(Node node)
    {
        var c = new TcpClient { SendTimeout = 5000, ReceiveTimeout = 5000 };
        try
        {
            c.ConnectAsync(IPAddress.Parse(node.Address), node.Port).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
            var s = new SslStream(c.GetStream(), false, (_, x, _, _) => Live(x) && Pin(x) == node.Fingerprint, (_, _, _, _, _) => cert);
            s.AuthenticateAsClient(new SslClientAuthenticationOptions { TargetHost = "neos-peer", ClientCertificates = new X509CertificateCollection { cert }, AllowTlsResume = false });
            if (!s.IsMutuallyAuthenticated) throw new IOException(); return s;
        }
        catch { c.Dispose(); throw; }
    }
    void Serve(TcpClient c)
    {
        c.SendTimeout = c.ReceiveTimeout = 8000;
        using var s = new SslStream(c.GetStream(), false, (_, x, _, _) => Live(x) && others.Any(n => n.Fingerprint == Pin(x)));
        s.AuthenticateAsServer(new SslServerAuthenticationOptions { ServerCertificate = cert, ClientCertificateRequired = true, AllowTlsResume = false });
        if (!s.IsMutuallyAuthenticated) return;
        var source = others.Single(n => n.Fingerprint == Pin(s.RemoteCertificate));
        var p = Read(s);
        if (p.Op == "pull")
        {
            if (p.Head.Index > db.Tip().Index) { Send(s, new(group, "behind")); return; }
            Send(s, new(group, "next", null, db.Next(p.Head))); return;
        }
        if (p.Op != "reserve" || !gate.Wait(0)) return;
        try
        {
            if (p.Head != db.Tip()) return;
            Send(s, new(group, "ready", p.Head));
            var op = Read(s);
            if (op.Op != "commit" || op.Item.Actor != source.Account || op.Item.Role != source.Role || op.Item.Write.Action != "write") return;
            op.Item.Verify(new[] { source }); db.Apply(op.Item); Send(s, new(group, "done", db.Tip()));
        }
        finally { gate.Release(); }
    }
    public void Sync()
    {
        if (!gate.Wait(0)) return;
        try
        {
            foreach (var node in others)
            {
                var last = contacts.GetValueOrDefault(node).Last;
                try
                {
                    contacts[node] = ("Nachholen", last, null);
                    for (int i = 0; i < 100 && !stop.IsCancellationRequested; i++)
                    {
                        var tip = db.Tip();
                        using var s = Connect(node);
                        Send(s, new(group, "pull", tip));
                        var p = Read(s); last = DateTime.Now;
                        if (p.Op == "behind") { contacts[node] = ("Gegenstelle zurück", last, null); break; }
                        if (p.Op != "next") throw new InvalidDataException();
                        if (p.Item == null) { contacts[node] = ("Gleichstand", last, tip); break; }
                        p.Item.Verify(members);
                        db.Apply(p.Item);
                    }
                }
                catch (InvalidDataException) { contacts[node] = ("Journal prüfen", last, null); }
                catch (System.Security.Authentication.AuthenticationException) { contacts[node] = ("TLS prüfen", last, null); }
                catch (Exception) { contacts[node] = ("Verbindung prüfen", last, null); }
            }
            var final = db.Tip();
            int ok = others.Count(n => contacts.GetValueOrDefault(n).At == final);
            Status = ok == others.Length ? "P2P · zuletzt abgeglichen" : "P2P · Abgleich offen " + ok + "/" + others.Length;
        }
        finally { gate.Release(); }
    }
    public void Stage(Request q) => db.Stage(q);
    public List<Row> Drafts() => db.Drafts();
    public void RemoveDraft(long id) => db.RemoveDraft(id);
    public Reply Call(Request q)
    {
        if (q.Action == "export") throw new InvalidOperationException("Export im Peer-Test gesperrt.");
        if (q.Action != "write") return db.Run(q, me.Account, me.Role);
        if (!gate.Wait(0)) throw new Unsent("Abgleich läuft. Neu laden und erneut prüfen.");
        var links = new List<SslStream>(); bool saved = false;
        try
        {
            var tip = db.Tip(); if (q.Revision != tip.Index) throw new Unsent("Geänderter Datenstand. Bitte neu laden."); var e = new Entry(tip.Index + 1, tip.Hash, me.Account, me.Role, q).Sign(cert);
            var packet = new Packet(group, "commit", null, e);
            if (JsonSerializer.SerializeToUtf8Bytes(packet).Length > 4194304) throw new InvalidOperationException("Änderung zu groß.");
            foreach (var node in others)
            {
                var s = Connect(node); links.Add(s); Send(s, new(group, "reserve", tip)); var p = Read(s);
                if (p.Op != "ready" || p.Head != tip) throw new IOException();
            }
            var result = db.Apply(e); saved = true;
            foreach (var s in links) Send(s, packet);
            foreach (var s in links) { var p = Read(s); if (p.Op != "done" || p.Head != db.Tip()) throw new IOException(); }
            foreach (var node in others) contacts[node] = ("Bestätigt", DateTime.Now, db.Tip()); Status = "P2P · alle bestätigt"; return result;
        }
        catch (Exception ex) when (saved || ex is not InvalidOperationException)
        {
            Status = "P2P · Abgleich offen";
            if (!saved) throw new Unsent("Keine gemeinsame Schreibfreigabe. Teilnehmer und Stand prüfen.");
            throw new InvalidOperationException(saved ? "Lokal gespeichert, Bestätigung fehlt. Nicht erneut eingeben. Stand neu laden." : "Nicht gespeichert. Alle Teilnehmer müssen erreichbar, frei und synchron sein.", ex);
        }
        finally { try { foreach (var s in links) s.Dispose(); } finally { gate.Release(); } }
    }
    public void Dispose() { stop.Cancel(); listener.Stop(); gate.Wait(); gate.Release(); }
}
