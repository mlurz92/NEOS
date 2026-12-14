using System.Net;
using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
record Node(string Address, int Port, string Fingerprint, string Account, string Role);
record Packet(string Group, string Op, Head Head = null, Entry Item = null, string[] Known = null, bool Conflict = false);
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
        var history = db.Confirmations();
        foreach (var n in members)
        {
            var v = contacts.GetValueOrDefault(n);
            var ack = history.FirstOrDefault(x => x.V("Device") == n.Fingerprint);
            var stamp = ack == null ? "–" : "Rev. " + ack.V("Revision") + " · " + DateTimeOffset.Parse(ack.V("Stamp")).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
            yield return Row.Of("Adresse Konto Rolle Zustand Kontakt Revision Fingerabdruck GleichstandHistorie", n.Address + ":" + n.Port, n.Account, n.Role, n == me ? "Dieser PC" : v.At != null && v.At != local ? "Erneut abgleichen" : v.Text ?? "Ausstehend", v.Last?.ToString("dd.MM. HH:mm:ss") ?? "–", (n == me ? local : v.At)?.Index.ToString() ?? "–", n.Fingerprint, stamp);
        }
    }
    readonly Node[] others;
    readonly X509Certificate2 cert;
    readonly string group;
    readonly TcpListener listener;
    readonly SemaphoreSlim gate = new(1), slots = new(32);
    readonly CancellationTokenSource stop = new();
    public volatile string Status = "P2P · Abgleich ausstehend";
    static IPAddress BindAddress(string value)
    {
        if (IPAddress.TryParse(value, out var literal)) return literal;
        var local = System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces()
            .SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => a.Address).ToHashSet();
        return Dns.GetHostAddresses(value).FirstOrDefault(local.Contains) ?? throw new InvalidOperationException("Der eigene DNS-Name zeigt auf keine lokale Adresse.");
    }
    public static string Pin(X509Certificate c) => c.GetCertHashString(HashAlgorithmName.SHA256);
    public Mesh(Store store, Node[] nodes, X509Certificate2 identity, string account, bool initialize)
    {
        if (nodes != null) nodes = nodes.Select(n => n.Port == 0 ? n with { Port = 47650 } : n).ToArray();
        if (nodes == null || nodes.Length < 2 || nodes.Length > 20 || nodes.Any(n => n.Port is < 1 or > 65535 || Uri.CheckHostName(n.Address) == UriHostNameType.Unknown || string.IsNullOrWhiteSpace(n.Account) || n.Fingerprint.Length != 64 || !n.Fingerprint.All(Uri.IsHexDigit) || n.Role is not ("Admin" or "Arzt" or "Planung" or "Lesen")) || nodes.Select(n => n.Fingerprint).Distinct().Count() != nodes.Length || nodes.Select(n => (n.Address, n.Port)).Distinct().Count() != nodes.Length)
            throw new InvalidOperationException("Peer-Liste prüfen (2–20 eindeutige Teilnehmer).");
        db = store; cert = identity;
        me = nodes.Single(n => n.Fingerprint == Pin(cert));
        if (!me.Account.Equals(account, StringComparison.OrdinalIgnoreCase)) throw new InvalidOperationException("Falsches Windows-Konto.");
        others = nodes.Where(n => n != me).ToArray();
        group = Entry.Digest("NEOS-Peer-11/" + JsonSerializer.Serialize(nodes.OrderBy(n => n.Fingerprint, StringComparer.Ordinal).Select(n => new { n.Fingerprint, n.Account, n.Role })));
        members = nodes;
        db.Enroll(group, me.Fingerprint, initialize);
        db.VerifyChain(nodes);
        group = Entry.Digest("NEOS-Wire-11/" + group);
        listener = new(BindAddress(me.Address), me.Port);
    }
    public Task Initial { get; private set; } = Task.CompletedTask;
    public void Start(bool poll = true)
    {
        listener.Start(); _ = Accept();
        if (poll)
        {
            Initial = Task.Run(() => SyncCore(true));
            _ = Poll();
        }
    }
    async Task Poll()
    {
        try
        {
            await Initial.ConfigureAwait(false);
            while (!stop.IsCancellationRequested)
            {
                await pending.WaitAsync(12000, stop.Token).ConfigureAwait(false);
                Sync();
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested) { }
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
        var c = new TcpClient(IPAddress.TryParse(node.Address, out var addr) ? addr.AddressFamily : AddressFamily.InterNetwork) { SendTimeout = 5000, ReceiveTimeout = 5000 };
        try
        {
            c.ConnectAsync(node.Address, node.Port).WaitAsync(TimeSpan.FromSeconds(3)).GetAwaiter().GetResult();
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
        var p = Read(s);
        if (p.Op != "pull" || p.Known == null) return;
        var head = db.Tip();
        Send(s, new(group, "next", head, db.Missing(p.Known), Conflict: Blocked));
        if (!Blocked && p.Known.Length > head.Index) Wake();
    }
    public Node Reviewer => Store.Reviewer(members);
    public bool CanReview => me == Reviewer;
    public TaskChoice InspectChoice() => CanReview ? db.InspectChoice(members) : throw new InvalidOperationException("Keine Freigabeberechtigung.");
    public void Decide(TaskChoice view, string chosen, string reason)
    {
        db.Decide(members, me, cert, view, chosen, reason);
        Status = "P2P · Entscheidung gespeichert · Abgleich offen";
        Wake();
    }
    public bool Blocked => db.Blocked;
    public List<Row> Issues() => db.Issues();
    readonly SemaphoreSlim pending = new(0, 1);
    void Wake() { try { pending.Release(); } catch (SemaphoreFullException) { } }
    public void Sync() => SyncCore(false);
    void SyncCore(bool initial)
    {
        if (!gate.Wait(initial ? Timeout.Infinite : 0)) return;
        try
        {
            Parallel.ForEach(others, new ParallelOptions { MaxDegreeOfParallelism = 6 }, node =>
            {
                var last = contacts.GetValueOrDefault(node).Last;
                try
                {
                    contacts[node] = ("Nachholen", last, null);
                    for (int i = 0; (initial || i < 100) && !stop.IsCancellationRequested; i++)
                    {
                        var tip = db.Tip();
                        using var s = Connect(node);
                        Send(s, new(group, "pull", tip, null, db.PullInventory()));
                        var p = Read(s); last = DateTime.Now;
                        if (p.Op == "behind") { contacts[node] = ("Gegenstelle zurück", last, null); break; }
                        if (p.Op != "next") throw new InvalidDataException();
                        if (p.Conflict && p.Item == null) { contacts[node] = ("Konflikt auf Gegenstelle", last, null); break; }
                        if (p.Item == null)
                        {
                            bool match = db.Confirm(node.Fingerprint, p.Head);
                            contacts[node] = (match ? "Gleichstand" : "Abgleich offen", last, match ? p.Head : null);
                            break;
                        }
                        db.Receive(p.Item, members);
                    }
                }
                catch (InvalidDataException) { contacts[node] = ("Journal prüfen", last, null); }
                catch (System.Security.Authentication.AuthenticationException) { contacts[node] = ("TLS prüfen", last, null); }
                catch (Exception) { contacts[node] = ("Verbindung prüfen", last, null); }
            });
            var final = db.Tip();
            int ok = others.Count(n => contacts.GetValueOrDefault(n).At == final);
            Status = Blocked ? "P2P · KONFLIKT · Schreiben gesperrt" : contacts.Values.Any(v => v.Text == "Konflikt auf Gegenstelle") ? "P2P · Konflikt auf Gegenstelle · Abgleich offen" : ok == others.Length ? "P2P · zuletzt abgeglichen" : "P2P · Abgleich offen " + ok + "/" + others.Length;
        }
        finally { gate.Release(); }
    }
    public void Stage(Request q) => db.Stage(q);
    public List<Row> Drafts() => db.Drafts();
    public void RemoveDraft(long id) => db.RemoveDraft(id);
    public Reply Retry(long id, long expected)
    {
        var draft = db.Drafts().SingleOrDefault(x => x.Id == id.ToString()) ?? throw new InvalidOperationException("Entwurf fehlt.");
        var request = JsonSerializer.Deserialize<Request>(draft.V("Payload"));
        if (request.Action != "write" || request.Changes.Any(c => c.After == null)) throw new InvalidOperationException("Löschungen bitte im aktuellen Datensatz erneut prüfen.");
        if (request.Revision != expected)
        {
            var latest = db.Run(new(-1), me.Account, me.Role);
            if (latest.Revision != expected) throw new Unsent("Ansicht veraltet. Neu laden.");
            foreach (var op in request.Changes)
            {
                if (op.Before == null) throw new Unsent("Neuanlage bei geändertem Stand manuell auf Dubletten prüfen.");
                var now = latest.Data.Find(op.Table, op.Before.Id);
                if (now.Id == "" || now.Any(k => !op.Before.ContainsKey(k.Key) || op.Before.V(k.Key) != k.Value))
                    throw new Unsent("Konflikt im betroffenen Datensatz. Entwurf bleibt erhalten.");
            }
        }
        return Execute(request with { Revision = expected }, id);
    }
    public Reply Call(Request q) => Execute(q, null);
    Reply Execute(Request q, long? draftId)
    {
        if (q.Epoch == "task-choice/1") throw new InvalidOperationException("Konfliktdialog verwenden.");
        if (q.Action == "export") throw new InvalidOperationException("Export im Peer-Test gesperrt.");
        if (q.Action != "write") return db.Run(q, me.Account, me.Role);
        if (Blocked) throw new Unsent("Konflikt gesichert. Schreiben gesperrt.");
        var entry = db.CreateEntry(q, me, cert);
        if (JsonSerializer.SerializeToUtf8Bytes(entry).Length > 3900000) throw new InvalidOperationException("Transaktion zu groß.");
        var result = db.Apply(entry, draftId);
        Status = "P2P · lokal gespeichert · Abgleich offen";
        Wake();
        return result;
    }
    public void Dispose() { stop.Cancel(); listener.Stop(); gate.Wait(); gate.Release(); }
}
