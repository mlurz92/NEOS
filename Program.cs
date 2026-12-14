global using static Research;
using System.Security.Principal;
record Config(string Mode = "local", string RecoveryFingerprint = "", Node[] Peers = null, string ArchiveRoot = "");
static class Program
{
    public static Mesh Network;
    static Config config; static Store db;
    public static string User { get; } = WindowsIdentity.GetCurrent().Name;
    public static bool Local => config.Mode == "local";
    public static Reply Call(Request q)
    {
        if (Network != null) return Network.Call(q);
        if (Local) return db.Run(q, User, "Admin");
        throw new InvalidOperationException("Peer noch nicht initialisiert.");
    }
    public static void Log(Exception e) { try { File.AppendAllText("NEOS.log", $"{DateTime.UtcNow:O} {e.GetType().Name} {e.HResult} {e.TargetSite?.Name}\n"); } catch { } }
    public static void Error(Exception e) { Log(e); if (Environment.GetCommandLineArgs().Contains("--smoke")) { File.WriteAllText("smoke-failure.txt", e.ToString()); Environment.Exit(1); } MessageBox.Show(e.Message, "NEOS · Vorgang prüfen", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    public static void RecoveryTest(string folder)
    {
        if (Call(new(-1)).Role != "Admin") throw new InvalidOperationException("Nur Administration.");
        db.RecoveryTest(folder, config.Peers, User);
    }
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
            if (config.Mode is not ("local" or "peer")) throw new Exception("Nur local und peer werden unterstützt. Altbestände separat sichern.");
            if (args.Contains("--smoke") && (!Local || Directory.Exists("Data"))) throw new InvalidOperationException("Nur in leerer Testkopie zulässig.");
            using var owner = LockFolder();
            bool peer = config.Mode == "peer";
            if (args.Contains("--peer-id"))
            {
                if (!peer) throw new InvalidOperationException("Mode peer auswählen.");
                using var id = PeerIdentity.Open(true);
                File.WriteAllText("Peer-ID.txt", Mesh.Pin(id) + Environment.NewLine + User);
                return;
            }
            if (!peer && File.Exists("Data/Peer.key")) throw new InvalidOperationException("Peer-Datenordner ausschließlich im Peer-Modus verwenden.");
            if (peer && !args.Contains("--initialize") && !File.Exists("Data/NEOS.db")) throw new InvalidOperationException("Peer-Datenbank fehlt. Keine leere Ersatzdatenbank angelegt.");
            using var identity = peer ? PeerIdentity.Open(false) : null;
            SQLitePCL.Batteries_V2.Init(); db = Vault.Open(config, args);
            db.ArchiveRoot = config.ArchiveRoot; db.RecoveryId = config.RecoveryFingerprint;
            bool due = !string.IsNullOrEmpty(config.ArchiveRoot) || !Directory.Exists("Data/Sicherungen") || !Directory.EnumerateFiles("Data/Sicherungen", DateTime.Today.ToString("yyyyMMdd") + "*.db").Any();
            if (peer)
            {
                Network = new Mesh(db, config.Peers, identity, User, args.Contains("--initialize"));
                if (!args.Contains("--initialize") && !args.Contains("--recover"))
                {
                    if (due) db.Run(new(-1, null, "backup"), "System", "Admin");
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
            if (Local && due) Call(new(-1, null, "backup"));
            using var main = new MainWindow();
            if (args.Contains("--smoke")) { main.Shown += (s, e) => main.Smoke(); }
            Application.Run(main);
        }
        catch (Exception e) { Environment.ExitCode = 1; if (args.Contains("--smoke") || args.Contains("--verify-restart")) { File.WriteAllText("smoke-failure.txt", e.ToString()); Log(e); Environment.ExitCode = 1; } else Error(e); }
        finally { Network?.Dispose(); db?.Dispose(); }
    }
}
