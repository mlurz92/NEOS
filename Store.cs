global using System.Globalization;
global using System.Text.Json;
global using System.Text;
using Microsoft.Data.Sqlite;
using System.Security.Cryptography;
class Row : Dictionary<string, string>
{
    public string V(string key) => this.GetValueOrDefault(key, "");
    public string Id => V("id");
    public Row() { }
    public Row(Row r) : base(r) { }
    public static Row Of(string fields, params string[] values)
    {
        var r = new Row(); int i = 0; foreach (var f in fields.Split(' ')) r[f] = values[i++]; return r;
    }
}
class State : Dictionary<string, List<Row>>
{
    public Row Find(string table, string id) => this[table].FirstOrDefault(r => r.Id == id) ?? new();
}
record Change(string Table, Row Before, Row After);
record Request(long Revision, List<Change> Changes = null, string Action = "read", string Epoch = "", string Project = "", string[] Subjects = null, string Context = "");
record Delta(string Table, string Id, Row Value);
record Reply(long Revision = -1, State Data = null, string Role = "", string Error = "", string[] Ids = null, List<Delta> Updates = null, string Epoch = "");
partial class Store : IDisposable
{
    readonly SqliteConnection db;
    readonly Dictionary<string, string[]> fields = new();
    readonly string password;
    public Store(string path, string key)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length < 32) throw new InvalidOperationException("Datenbankschlüssel fehlt.");
        password = key;
        db = new(new SqliteConnectionStringBuilder { DataSource = path, Password = key, ForeignKeys = true, Pooling = false }.ToString());
        try
        {
            db.Open();
            if (string.IsNullOrWhiteSpace(Cmd("PRAGMA cipher_version").ExecuteScalar()?.ToString())) throw new InvalidOperationException("Verschlüsselungsmodul fehlt.");
            Cmd("PRAGMA temp_store=MEMORY;PRAGMA secure_delete=ON;PRAGMA synchronous=EXTRA;PRAGMA trusted_schema=OFF;").ExecuteNonQuery();
            if (Convert.ToInt32(Cmd("PRAGMA synchronous").ExecuteScalar()) != 3 || !new[] { "delete", "wal" }.Contains(Cmd("PRAGMA journal_mode").ExecuteScalar()?.ToString()?.ToLowerInvariant())) throw new InvalidOperationException("Sicherer Journalmodus fehlt.");
            if ((string)Cmd("PRAGMA quick_check").ExecuteScalar() != "ok") throw new InvalidOperationException("Datenbankprüfung fehlgeschlagen.");
            if (Convert.ToInt32(Cmd("PRAGMA user_version").ExecuteScalar()) > 2) throw new Exception("Datenbank ist neuer als die Anwendung.");
            Cmd(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.sql"))).ExecuteNonQuery();
            foreach (var t in Read("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'").Select(x => x["name"]))
                fields[t] = Read($"PRAGMA table_info([{t}])").Select(x => x["name"]).Skip(1).ToArray();
            fields.Remove("PeerAck"); fields.Remove("PeerIssue"); fields.Remove("PeerDraft"); if (fields.Remove("PeerLog")) { peer = true; }
            if (!peer && Read("SELECT * FROM Stamm").Count == 0 && Read("SELECT 1 FROM Protokoll WHERE Tabelle='Stamm' LIMIT 1").Count == 0) Run(new(Revision(), Defaults(), "write"), "System", "Admin");
        }
        catch { db.Dispose(); throw; }
    }
    SqliteTransaction current;
    SqliteCommand Cmd(string sql, params string[] args)
    {
        var c = db.CreateCommand(); if (current?.Connection != null) c.Transaction = current; c.CommandText = sql; for (int i = 0; i < args.Length; i++) c.Parameters.AddWithValue("@p" + i, args[i]); return c;
    }
    List<Row> Read(string sql)
    {
        using var c = Cmd(sql); using var rd = c.ExecuteReader(); List<Row> rows = new();
        while (rd.Read()) { Row r = new(); for (int i = 0; i < rd.FieldCount; i++) r[rd.GetName(i)] = rd.GetValue(i).ToString(); rows.Add(r); }
        return rows;
    }
    long Revision() => peer ? Tip().Index : Convert.ToInt64(Cmd("SELECT ifnull(max(id),0) FROM Protokoll").ExecuteScalar());
    public Reply Run(Request q, string user, string role, Entry entry = null, long? draftId = null, bool incoming = false)
    {
        lock (db)
        {
            if (q.Action is not ("backup" or "read" or "write" or "export") || string.IsNullOrWhiteSpace(user)) throw new InvalidOperationException("Anfrage ungültig.");
            if (role is not ("Admin" or "Lesen" or "Planung" or "Arzt")) throw new Exception("Kein Zugriff.");
            if (q.Action == "backup")
            {
                if (role != "Admin") throw new Exception("Nur Administration.");
                string dir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(db.DataSource)), "Sicherungen"); Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff") + ".db");
                string temp = path + ".partial";
                try
                {
                    using (var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = temp, Password = password, Pooling = false }.ToString()))
                    {
                        target.Open(); db.BackupDatabase(target);
                        target.Close(); target.Open();
                        using var check = target.CreateCommand(); check.CommandText = "PRAGMA integrity_check"; if ((string)check.ExecuteScalar() != "ok") throw new Exception("Sicherung nicht intakt.");
                        check.CommandText = "PRAGMA cipher_integrity_check";
                        using (var integrity = check.ExecuteReader()) if (integrity.Read()) throw new InvalidOperationException("Verschlüsselte Seiten der Sicherung nicht intakt.");
                        check.CommandText = "PRAGMA foreign_key_check"; using var reader = check.ExecuteReader(); if (reader.Read()) throw new InvalidOperationException("Inkonsistente Sicherung.");
                    }
                    File.Move(temp, path); Archive(path); Audit(user, "Sicherung", "", "", Path.GetFileName(path));
                }
                catch { Audit(user, "Sicherung fehlgeschlagen", "", "", ""); throw; }
                finally { if (File.Exists(temp)) File.Delete(temp); }
            }
            using var tx = db.BeginTransaction(); current = tx;
            var rev = Revision(); List<string> ids = new(); List<Delta> updates = new();
            if (peer && q.Action == "write" && (Blocked || entry == null || !incoming && (entry.Parent != Tip().Hash || entry.Index != rev + 1) || !entry.Valid(q, user, role))) throw new InvalidOperationException("Abweichende Peer-Historie.");
            if (q.Action == "write")

            {
                if (role == "Lesen") throw new InvalidOperationException("Nur Leserecht.");
                if (!incoming && q.Revision != rev) throw new InvalidOperationException("Zwischenzeitliche Änderung. Bitte neu laden und Eingabe prüfen.");
                if (q.Changes == null || q.Changes.Count is < 1 or > 2000) throw new InvalidOperationException("Ungültige Transaktionsgröße.");
                foreach (var op in q.Changes)
                {
                    string t = op.Table;
                    if (t is "Protokoll" or "Zugriff" || !fields.TryGetValue(t, out var cols)) throw new InvalidOperationException("Tabelle unbekannt.");
                    Policy.CheckAccess(t, role, op);
                    string id = op.Before?.Id;
                    Row previous = null;
                    if (id != null) { long key = long.Parse(id); previous = Read($"SELECT * FROM [{t}] WHERE id={key}").Single(); }
                    if (peer && t == "Stamm" && (op.After == null || !Policy.PeerCatalog(op.After.V("Gruppe")) ||
                        previous != null && (previous.V("Name") != op.After.V("Name") || previous.V("Gruppe") != op.After.V("Gruppe"))))
                        throw new InvalidOperationException("Nur zugelassene Kataloge bearbeiten. Einträge deaktivieren statt umbenennen oder löschen.");
                    if (incoming && previous != null)
                    {
                        foreach (var field in cols)
                        {
                            if (!op.Before.ContainsKey(field) && Policy.Limited(role) && Policy.Sensitive(field)) continue;
                            if (previous.V(field) == op.Before.V(field)) continue;
                            if (op.After != null && previous.V(field) == op.After.V(field)) continue;
                            if (op.After != null && t == "Aufgabe" && field is ("Beschreibung" or "Bemerkung") && op.After.V(field) == op.Before.V(field))
                            {
                                continue;
                            }
                            throw new InvalidOperationException("Konkurrierende Änderung");
                        }
                    }
                    if (previous != null && t == "Termin" && previous.V("Status") is "Läuft" or "Erledigt" && op.After == null) throw new InvalidOperationException("Laufende und erledigte Termine sind geschützt.");
                    if (op.After == null) Cmd($"DELETE FROM [{t}] WHERE id=@p0", id).ExecuteNonQuery();
                    else
                    {
                        var vals = cols.Select(k => { var v = incoming && previous != null && t == "Aufgabe" && k is ("Beschreibung" or "Bemerkung") && op.After.V(k) == op.Before.V(k) ? previous.V(k) : op.After.V(k); return v.StartsWith("$ref:") && k.EndsWith("Id") ? ids[int.Parse(v[5..])] : v; }).ToArray();
                        var normalized = new Row(); for (int i = 0; i < cols.Length; i++) normalized[cols[i]] = vals[i];
                        Policy.Normalize(t, normalized, previous, role);
                        vals = cols.Select(k => normalized[k]).ToArray();
                        if (id == null)
                        {
                            var names = string.Join(",", cols.Select(k => "[" + k + "]")); var pars = string.Join(",", cols.Select((k, i) => "@p" + i));
                            if (peer) { names = "id," + names; pars = entry.RowKey(ids.Count) + "," + pars; }
                            id = Cmd($"INSERT INTO [{t}] ({names}) VALUES ({pars}); SELECT last_insert_rowid()", vals).ExecuteScalar().ToString();
                        }
                        else
                        {
                            var sets = string.Join(",", cols.Select((k, i) => $"[{k}]=@p{i}"));
                            Cmd($"UPDATE [{t}] SET {sets} WHERE id=@p{cols.Length}", vals.Append(id).ToArray()).ExecuteNonQuery();
                        }
                    }
                    var saved = op.After == null ? null : Read($"SELECT * FROM [{t}] WHERE id={long.Parse(id)}").Single();
                    ids.Add(id); updates.Add(new(t, id, Policy.Project(t, saved, role)));
                    Audit(user, t, id, JsonSerializer.Serialize(previous), JsonSerializer.Serialize(saved));
                }
            }
            else if (q.Action == "export")
            {
                if (q.Revision != rev) throw new InvalidOperationException("Stand geändert. Neu laden.");
                if (Policy.Limited(role)) throw new InvalidOperationException("Export gesperrt.");
                if (q.Context.Length > 2048 || q.Project.Length > 64 || q.Project.Any(c => !(char.IsLetterOrDigit(c) || c is '-' or '_'))) throw new InvalidOperationException("Projektcode oder Abfrage prüfen.");
                if (q.Subjects != null)
                {
                    if (q.Project.Length == 0 || q.Subjects.Length > 100000) throw new InvalidOperationException("Projektcode fehlt oder zu viele Zeilen.");
                    var key = HMACSHA256.HashData(Encoding.UTF8.GetBytes(password), Encoding.UTF8.GetBytes("NEOS/v2/project/" + q.Project));
                    try
                    {
                        foreach (string item in q.Subjects)
                        {
                            if (item.Length < 2 || item[0] is not ('p' or 't') || !long.TryParse(item.AsSpan(1), out var n) || n <= 0) throw new InvalidOperationException("Kennung fehlerhaft.");
                            ids.Add(Convert.ToHexString(HMACSHA256.HashData(key, Encoding.ASCII.GetBytes(item)))[..24]);
                        }
                    }
                    finally { CryptographicOperations.ZeroMemory(key); }
                }
                Audit(user, "Export", q.Project, "", JsonSerializer.Serialize(new { Anfrage = q.Context, AnzahlKennungen = ids.Count, Stand = rev }));
            }
            if (peer && q.Action == "write") Cmd("INSERT INTO PeerLog(id,Hash,Payload,Source,Sequence) VALUES(@p0,@p1,@p2,@p3,@p4)", (rev + 1).ToString(), entry.Hash, JsonSerializer.Serialize(entry), entry.Device, entry.Sequence.ToString()).ExecuteNonQuery();
            long next = Revision(); State data = null;
            if (q.Action == "read" && next != q.Revision)
            {
                Cmd("INSERT INTO Zugriff(UTC,Benutzer,Rolle,Vorgang,Stand) VALUES (@p0,@p1,@p2,@p3,@p4)", DateTime.UtcNow.ToString("O"), user, role, "Bestand", next.ToString()).ExecuteNonQuery();
                data = new(); foreach (string t in fields.Keys) data[t] = Policy.Hidden(t, role) ? new() : Read($"SELECT * FROM [{t}]" + (t is "Protokoll" or "Zugriff" ? " ORDER BY id DESC LIMIT 500" : "")).Select(x => Policy.Project(t, x, role)).ToList();
            }
            if (draftId.HasValue && (!peer || q.Action != "write" || Cmd("DELETE FROM PeerDraft WHERE id=@p0", draftId.Value.ToString()).ExecuteNonQuery() != 1))
                throw new InvalidOperationException("Entwurf bereits verarbeitet.");
            tx.Commit(); return new(next, data, role, "", ids.ToArray(), updates);
        }
    }
    void Audit(string u, string t, string id, string a, string b) => Cmd("INSERT INTO Protokoll(UTC,Benutzer,Tabelle,Schlüssel,Vorher,Nachher) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)", DateTime.UtcNow.ToString("O"), u, t, id, a, b).ExecuteNonQuery();
    public void Dispose() { lock (db) db.Dispose(); }
    static List<Change> Defaults()
    {
        List<Change> list = new();
        void Add(string group, string names, string colors = "")
        {
            int i = 0; foreach (string name in names.Split('|'))
            {
                var c = colors.Split('|').ElementAtOrDefault(i) ?? "";
                list.Add(new("Stamm", null, Row.Of("Gruppe Name Farbe Position", group, name, c, (++i).ToString())));
            }
        }
        Add("Bereich", "DSA biplan|CT|MRT");
        Add("Station", "Stroke Unit|Neurochirurgie|Normalstation|Intensivstation|Onkologie", "ffcdd3|fff0aa|e5eaf0|cdeaff|c8efcd");
        Add("Status", "Geplant|Bestätigt|Läuft|Offen|Erledigt|Abgesagt|Verschoben", "b7defb|ffcf93|92e2ad|e2e8ef|b8e9ae|ffbcbc|ded1ff");
        Add("Dienst", "BD|Rufdienst|Hintergrund|Urlaub|Krank|Frei", "a7d6fa|c4efdc|ffe6a5|cceea7|ffcdcd|e8ebee");
        Add("Personal", "Dr. Demo A|Dr. Demo B|MTR Beispiel");
        Add("Untersuchung", "Thrombektomie|Aneurysma-Coiling|Flow-Diverter|MMA-Embolisation|Diagnostische DSA|Karotisstenting|CT nativ|CT-Angiographie|MRT Schädel|MR-Angiographie");
        Add("Rolle", "Verantwortlich|Erstoperateur|Assistenz|Supervision|Anästhesie|MTR|Pflege");
        Add("Feld", "NIHSS|ASPECTS|Lokalisation|Aneurysmagröße|Rekanalisation|Passagen|Punktion|Reperfusion");
        Add("Verwendung", "Geplant|Geöffnet|Verwendet|Implantiert|Nicht verwendet");
        Add("Kategorie", "Flow-Diverter|Intrakranieller Stent|Extrakranieller Stent|Stent-Retriever|Aspirationskatheter|Führungskatheter|Intermediate-Katheter|Mikrokatheter|Führungsdraht|Coil|Ballon|Embolisat|Schleuse|Verschlusssystem|Sonstiges");
        Add("Vorlage", "CT/MRT|Diagnostische DSA/Aufklärungen|Supervision CT/MRT/Angio|Programm|Aufklärungen|Neurovaskuläres Board 14:30–15:00|Tumorboard 12:00–12:30|Konferenz Neurologie|Sprechstunde 13:00–15:00|Hintergrund interventionell|Dienstarzt NRAD (2718)|Fortbildung|Technik / Wartung|Sonstiges 1|Sonstiges 2", "d5ebff|d5ebff|cbdcee|ffe6d5|ffe6d5|d4efbc|fff1b7|bcd3ff|ffcc9e|e6ebf0|e6ebf0|e6ebf0|e6ebf0|e6ebf0|e6ebf0");
        return list;
    }
}

partial class Store
{
    public string ArchiveRoot { get; set; }
    public string RecoveryId { get; set; }
    record Manifest(Guid Id, DateTime Utc, string Build, int Schema, string Group, Head Journal, string RecoveryId, string Sha256);
    static string FileDigest(string path)
    {
        using var source = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(source));
    }
    static byte[] Authenticate(string secret, byte[] payload)
    {
        var material = Encoding.UTF8.GetBytes(secret);
        var key = HMACSHA256.HashData(material, "NEOS/snapshot/v1"u8);
        try { return HMACSHA256.HashData(key, payload); }
        finally { CryptographicOperations.ZeroMemory(key); CryptographicOperations.ZeroMemory(material); }
    }
    static Manifest CheckArchive(string folder, string secret)
    {
        var bytes = File.ReadAllBytes(Path.Combine(folder, "manifest.json"));
        if (!CryptographicOperations.FixedTimeEquals(Authenticate(secret, bytes), File.ReadAllBytes(Path.Combine(folder, "manifest.mac"))))
            throw new InvalidDataException("Sicherungsnachweis ungültig.");
        var metadata = JsonSerializer.Deserialize<Manifest>(bytes);
        if (metadata?.Schema != 2 || metadata.Sha256 != FileDigest(Path.Combine(folder, "NEOS.db")))
            throw new InvalidDataException("Sicherung unvollständig oder verändert.");
        return metadata;
    }
    public void RecoveryTest(string folder, Node[] nodes, string actor)
    {
        var temp = Directory.CreateTempSubdirectory("NEOS-Recovery-");
        bool ok = false;
        try
        {
            if (Path.TrimEndingDirectorySeparator(folder).EndsWith(".partial", StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
            foreach (var name in new[] { "NEOS.db", "manifest.json", "manifest.mac" })
                File.Copy(Path.Combine(folder, name), Path.Combine(temp.FullName, name));
            var info = CheckArchive(temp.FullName, password);
            using var restored = new Store(Path.Combine(temp.FullName, "NEOS.db"), password);
            if (restored.peer != peer || info.Group != networkId) throw new InvalidDataException("Andere Gruppe.");
            if (peer)
            {
                string source;
                lock (db) source = Read("SELECT Payload FROM PeerLog WHERE id=0").Single().V("Payload");
                restored.Enroll(networkId, source, false);
                restored.VerifyChain(nodes);
                if (restored.Tip() != info.Journal) throw new InvalidDataException("Journalstand abweichend.");
            }
            if (restored.Read("PRAGMA foreign_key_check").Count > 0 ||
                restored.Read("PRAGMA cipher_integrity_check").Count > 0 ||
                restored.Cmd("PRAGMA integrity_check").ExecuteScalar()?.ToString() != "ok")
                throw new InvalidDataException("Wiederherstellungsprüfung fehlgeschlagen.");
            ok = true;
        }
        finally
        {
            temp.Delete(true);
            lock (db) Audit(actor, "Wiederherstellungsprüfung", "", "", ok ? "OK" : "Fehler");
        }
    }
    void Archive(string snapshot)
    {
        if (string.IsNullOrEmpty(ArchiveRoot)) return;
        var sourceDir = Path.GetDirectoryName(Path.GetFullPath(db.DataSource)) + Path.DirectorySeparatorChar;
        if (!Path.IsPathFullyQualified(ArchiveRoot) || !Directory.Exists(ArchiveRoot) ||
            (Path.GetFullPath(ArchiveRoot) + Path.DirectorySeparatorChar).StartsWith(sourceDir, StringComparison.OrdinalIgnoreCase))
            throw new IOException("Separaten Sicherungsordner prüfen.");
        var id = Guid.NewGuid();
        var final = Path.Combine(ArchiveRoot, DateTime.UtcNow.ToString("yyyyMMdd-HHmmss") + "-" + id.ToString("N"));
        var stage = final + ".partial";
        Directory.CreateDirectory(stage);
        var build = System.Reflection.CustomAttributeExtensions.GetCustomAttribute<System.Reflection.AssemblyInformationalVersionAttribute>(typeof(Store).Assembly)?.InformationalVersion ?? "test";
        var payload = JsonSerializer.SerializeToUtf8Bytes(new Manifest(id, DateTime.UtcNow, build, 2, networkId, peer ? Tip() : null, RecoveryId, FileDigest(snapshot)));
        using (var src = File.OpenRead(snapshot))
        using (var target = new FileStream(Path.Combine(stage, "NEOS.db"), FileMode.CreateNew, FileAccess.Write, FileShare.None))
        {
            src.CopyTo(target);
            target.Flush(true);
        }
        foreach (var (name, data) in new[] { ("manifest.json", payload), ("manifest.mac", Authenticate(password, payload)) })
        {
            using var output = new FileStream(Path.Combine(stage, name), FileMode.CreateNew, FileAccess.Write, FileShare.None);
            output.Write(data); output.Flush(true);
        }
        CheckArchive(stage, password);
        Directory.Move(stage, final);
    }
}
