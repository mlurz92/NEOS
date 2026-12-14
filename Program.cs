global using static Research;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Principal;
record Config(string Mode = "local", string Host = "", int Port = 48153, string SPN = "", Dictionary<string, string> Users = null);
static class Program
{
    static Config config; static Store db;
    public static string User => WindowsIdentity.GetCurrent().Name;
    public static bool Local => config.Mode == "local";
    public static Reply Call(Request q)
    {
        if (Local) return db.Run(q, User, "Admin");
        using var client = new TcpClient { ReceiveTimeout = 15000, SendTimeout = 15000 };
        client.ConnectAsync(config.Host, config.Port).WaitAsync(TimeSpan.FromSeconds(6)).GetAwaiter().GetResult();
        using var stream = new NegotiateStream(client.GetStream());
        stream.AuthenticateAsClient(CredentialCache.DefaultNetworkCredentials, config.SPN, ProtectionLevel.EncryptAndSign, TokenImpersonationLevel.Identification);
        Secure(stream); Send(stream, q); var r = Receive<Reply>(stream); if (r.Error != "") throw new Exception(r.Error); return r;
    }
    static void Secure(NegotiateStream s) { if (!s.IsMutuallyAuthenticated || !s.IsEncrypted || !s.IsSigned) throw new Exception("Gegenseitige Windows-Authentifizierung fehlgeschlagen."); }
    static void Send<T>(Stream stream, T obj) { byte[] b = JsonSerializer.SerializeToUtf8Bytes(obj); stream.Write(BitConverter.GetBytes(b.Length)); stream.Write(b); }
    static T Receive<T>(Stream stream) { byte[] header = new byte[4]; stream.ReadExactly(header); int n = BitConverter.ToInt32(header); if (n < 1 || n > 67108864) throw new Exception("Nachricht zu groß oder ungültig."); byte[] b = new byte[n]; stream.ReadExactly(b); return JsonSerializer.Deserialize<T>(b); }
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
                try { r = db.Run(q, user, role); } catch (Exception ex) { Log(ex); r = new(Error: ex.Message); }
                Send(stream, r);
            }
            catch (Exception e) { Log(e); }
    }
    static void Server()
    {
        if (config.Users == null || config.Users.Count == 0) throw new Exception("Benutzerliste fehlt.");
        var l = new TcpListener(IPAddress.Parse(config.Host), config.Port); l.Start();
        using var timer = new System.Threading.Timer(_ => { try { db.Run(new(-1, null, "backup"), "System", "Admin"); } catch (Exception e) { Log(e); } }, null, TimeSpan.Zero, TimeSpan.FromDays(1));
        while (true) { var c = l.AcceptTcpClient(); Task.Run(() => Serve(c)); }
    }
    public static void Log(Exception e) { try { File.AppendAllText("NEOS.log", $"{DateTime.UtcNow:O} {e.GetType().Name} {e.HResult} {e.TargetSite?.Name}\n"); } catch { } }
    public static void Error(Exception e) { Log(e); MessageBox.Show(e.Message, "NEOS · Vorgang prüfen", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    [STAThread]
    static void Main(string[] args)
    {
        Directory.SetCurrentDirectory(AppContext.BaseDirectory);
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2); Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (s, e) => Error(e.Exception);
        try
        {
            config = JsonSerializer.Deserialize<Config>(File.ReadAllText("NEOS.json"));
            if (config.Mode is not ("local" or "server" or "client")) throw new Exception("Modus ungültig.");
            if (config.Mode != "client") { SQLitePCL.raw.SetProvider(new SQLitePCL.SQLite3Provider_winsqlite3()); Directory.CreateDirectory("Data"); db = new Store("Data/NEOS.db"); }
            if (config.Mode == "server") { Server(); return; }
            if (Local && !Directory.Exists("Data/Sicherungen/" + DateTime.Today.ToString("yyyyMMdd")) && !Directory.GetFiles("Data", DateTime.Today.ToString("yyyyMMdd") + "*.db", SearchOption.AllDirectories).Any()) Call(new(-1, null, "backup"));
            using var main = new MainWindow();
            if (args.Contains("--smoke")) { main.Shown += (s, e) => main.Smoke(); }
            Application.Run(main);
        }
        catch (Exception e) { if (args.Contains("--smoke")) { Log(e); Environment.ExitCode = 1; } else Error(e); }
        finally { db?.Dispose(); }
    }
}
