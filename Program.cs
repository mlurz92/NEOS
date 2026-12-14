global using static Research;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Principal;
record Config(string Mode = "local", string Host = "", int Port = 48153, string SPN = "", Dictionary<string, string> Users = null, string RecoveryFingerprint = "", Node[] Peers = null);
static class Program
{
    public static Mesh Network;
    static Config config; static Store db;
    static readonly string Epoch = Guid.NewGuid().ToString("N");
    static string remoteEpoch = "";
    public static string User { get; } = WindowsIdentity.GetCurrent().Name;
    public static bool Local => config.Mode == "local";
    public static Reply Call(Request q)
    {
        if (Network != null) return Network.Call(q);
        if (Local) return db.Run(q, User, "Admin");
        using var client = new TcpClient { ReceiveTimeout = 15000, SendTimeout = 15000 };
        client.ConnectAsync(config.Host, config.Port).WaitAsync(TimeSpan.FromSeconds(6)).GetAwaiter().GetResult();
        using var stream = new NegotiateStream(client.GetStream());
        stream.AuthenticateAsClient(CredentialCache.DefaultNetworkCredentials, config.SPN, ProtectionLevel.EncryptAndSign, TokenImpersonationLevel.Identification);
        Secure(stream);
        Send(stream, q with { Epoch = remoteEpoch });
        var r = Receive<Reply>(stream);
        if (r.Error != "") throw new InvalidOperationException(r.Error);
        if (string.IsNullOrEmpty(r.Epoch)) throw new InvalidOperationException("Inkompatibler Server.");
        if (q.Revision == -1 && q.Action == "read") remoteEpoch = r.Epoch;
        return r;
    }
    static void Secure(NegotiateStream s) { if (!s.IsMutuallyAuthenticated || !s.IsEncrypted || !s.IsSigned) throw new Exception("Gegenseitige Windows-Authentifizierung fehlgeschlagen."); }
    static void Send<T>(Stream stream, T obj) { byte[] b = JsonSerializer.SerializeToUtf8Bytes(obj); stream.Write(BitConverter.GetBytes(b.Length)); stream.Write(b); }
    static T Receive<T>(Stream stream) { byte[] header = new byte[4]; stream.ReadExactly(header); int n = BitConverter.ToInt32(header); if (n < 1 || n > (typeof(T) == typeof(Request) ? 4194304 : 67108864)) throw new Exception("Nachricht zu groß oder ungültig."); byte[] b = new byte[n]; stream.ReadExactly(b); return JsonSerializer.Deserialize<T>(b); }
    static void Serve(TcpClient c)
    {
        using (c) try
            {
                c.ReceiveTimeout = c.SendTimeout = 15000;
                using var stream = new NegotiateStream(c.GetStream());
                stream.AuthenticateAsServer(CredentialCache.DefaultNetworkCredentials, ProtectionLevel.EncryptAndSign, TokenImpersonationLevel.Identification); Secure(stream);
                var user = stream.RemoteIdentity.Name; string role = config.Users.FirstOrDefault(x => x.Key.Equals(user, StringComparison.OrdinalIgnoreCase)).Value;
                if (role == null) return;
                var q = Receive<Request>(stream); Reply r;
                try
                {
                    if (q.Epoch != Epoch && !(q.Action == "read" && q.Revision == -1)) throw new InvalidOperationException("Server wurde neu gestartet. Bitte Daten neu laden.");
                    r = db.Run(q, user, role) with { Epoch = Epoch };
                }
                catch (Exception ex) { Log(ex); r = new(Error: ex is InvalidOperationException ? ex.Message : "Datenbankvorgang abgelehnt. Eingaben und Kennungen prüfen."); }
                Send(stream, r);
            }
            catch (Exception e) { Log(e); }
    }
    static void Server()
    {
        if (config.Users == null || config.Users.Count == 0) throw new Exception("Benutzerliste fehlt.");
        var l = new TcpListener(IPAddress.Parse(config.Host), config.Port); l.Start();
        using var timer = new System.Threading.Timer(_ => { try { db.Run(new(-1, null, "backup"), "System", "Admin"); } catch (Exception e) { Log(e); } }, null, TimeSpan.Zero, TimeSpan.FromDays(1));
        using var slots = new SemaphoreSlim(12);
        while (true) { var c = l.AcceptTcpClient(); if (!slots.Wait(0)) { c.Dispose(); continue; } Task.Run(() => { try { Serve(c); } finally { slots.Release(); } }); }
    }
    public static void Log(Exception e) { try { File.AppendAllText("NEOS.log", $"{DateTime.UtcNow:O} {e.GetType().Name} {e.HResult} {e.TargetSite?.Name}\n"); } catch { } }
    public static void Error(Exception e) { Log(e); if (Environment.GetCommandLineArgs().Contains("--smoke")) { File.WriteAllText("smoke-failure.txt", e.ToString()); Environment.Exit(1); } MessageBox.Show(e.Message, "NEOS · Vorgang prüfen", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    static FileStream LockFolder()
    {
        Directory.CreateDirectory("Data");
        try { return new FileStream("Data/NEOS.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None); }
        catch (IOException) { throw new InvalidOperationException("Dieser Ordner ist bereits in Benutzung oder nicht beschreibbar."); }
    }
    [STAThread]
    static void Main(string[] args)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (s, e) => { if (args.Contains("--smoke")) { Log(e.Exception); Environment.Exit(1); } else Error(e.Exception); };
        try
        {
            config = JsonSerializer.Deserialize<Config>(File.ReadAllText("NEOS.json"));
            if (config.Mode is not ("local" or "server" or "client" or "peer")) throw new Exception("Modus ungültig.");
            if (args.Contains("--smoke") && (!Local || Directory.Exists("Data"))) throw new InvalidOperationException("Nur in leerer Testkopie zulässig.");
            if (config.Mode == "client" && (string.IsNullOrWhiteSpace(config.SPN) || string.IsNullOrWhiteSpace(config.Host))) throw new InvalidOperationException("Servername und SPN erforderlich.");
            if (config.Mode == "server" && (config.Users == null || config.Users.Count == 0 || config.Users.Keys.Distinct(StringComparer.OrdinalIgnoreCase).Count() != config.Users.Count || config.Users.Values.Any(x => x is not ("Arzt" or "Admin" or "Planung" or "Lesen")))) throw new InvalidOperationException("Benutzerzuordnung prüfen.");
            using var owner = config.Mode == "client" ? null : LockFolder();
            bool peer = config.Mode == "peer";
            if (args.Contains("--peer-id"))
            {
                if (!peer) throw new InvalidOperationException("Mode peer auswählen.");
                using var id = PeerIdentity.Open(true);
                File.WriteAllText("Peer-ID.txt", Mesh.Pin(id) + Environment.NewLine + User);
                return;
            }
            if (!peer && config.Mode != "client" && File.Exists("Data/Peer.key")) throw new InvalidOperationException("Peer-Datenordner ausschließlich im Peer-Modus verwenden.");
            if(peer && !args.Contains("--initialize") && !File.Exists("Data/NEOS.db"))throw new InvalidOperationException("Peer-Datenbank fehlt. Keine leere Ersatzdatenbank angelegt.");
            using var identity = peer ? PeerIdentity.Open(false) : null;
            if (config.Mode != "client") { SQLitePCL.Batteries_V2.Init(); db = Vault.Open(config, args); }
            if (peer)
            {
                Network = new Mesh(db, config.Peers, identity, User, args.Contains("--initialize"));
                if (!args.Contains("--initialize") && !args.Contains("--recover"))
                {
                    if (!Directory.GetFiles("Data", DateTime.Today.ToString("yyyyMMdd") + "*.db", SearchOption.AllDirectories).Any()) db.Run(new(-1, null, "backup"), "System", "Admin");
                    Network.Start();
                }
            }
            if (args.Contains("--verify-restart"))
            {
                if (!Local || !File.Exists("smoke.ok")) throw new InvalidOperationException("Fehlender Testbestand.");
                var data = Call(new(-1)).Data;
                if (data["Termin"].Count != 13 || data["Plan"].Count != 2 || !data["Patient"].Any(r => r.V("Patient") == "Testfall Z")) throw new InvalidOperationException("Bestand nach Neustart inkonsistent.");
                Call(new(-1, null, "backup")); File.WriteAllText("restart.ok", "Neustart, Schlüsselzugriff und Sicherung nach Testeingaben erfolgreich"); return;
            }
            if (args.Contains("--recover") || args.Contains("--initialize")) return;
            if (config.Mode == "server") { Server(); return; }
            if (Local && !Directory.GetFiles("Data", DateTime.Today.ToString("yyyyMMdd") + "*.db", SearchOption.AllDirectories).Any()) Call(new(-1, null, "backup"));
            using var main = new MainWindow();
            if (args.Contains("--smoke")) { main.Shown += (s, e) => main.Smoke(); }
            Application.Run(main);
        }
        catch (Exception e) { Environment.ExitCode = 1; if (args.Contains("--smoke") || args.Contains("--verify-restart")) { File.WriteAllText("smoke-failure.txt", e.ToString()); Log(e); Environment.ExitCode = 1; } else Error(e); }
        finally { Network?.Dispose(); db?.Dispose(); }
    }
}
