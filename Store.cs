global using System.Globalization;
global using System.Text.Json;
global using System.Text;
using Microsoft.Data.Sqlite;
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
record Request(long Revision, List<Change> Changes = null, string Action = "read");
record Reply(long Revision = -1, State Data = null, string Role = "", string Error = "", string[] Ids = null);
class Store : IDisposable
{
    readonly SqliteConnection db;
    readonly Dictionary<string, string[]> fields = new();
    public Store(string path)
    {
        db = new(new SqliteConnectionStringBuilder { DataSource = path, ForeignKeys = true, Pooling = false }.ToString()); db.Open();
        if (Convert.ToInt32(Cmd("PRAGMA user_version").ExecuteScalar()) > 1) throw new Exception("Datenbank ist neuer als die Anwendung.");
        Cmd(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "schema.sql"))).ExecuteNonQuery();
        foreach (var t in Read("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'").Select(x => x["name"]))
            fields[t] = Read($"PRAGMA table_info([{t}])").Select(x => x["name"]).Skip(1).ToArray();
        if (Revision() == 0 && Read("SELECT * FROM Stamm").Count == 0) Run(new(0, Defaults()), "System", "Admin");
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
    long Revision() => Convert.ToInt64(Cmd("SELECT ifnull(max(id),0) FROM Protokoll").ExecuteScalar());
    public Reply Run(Request q, string user, string role)
    {
        lock (db)
        {
            if (role is not ("Admin" or "Lesen" or "Planung" or "Arzt")) throw new Exception("Kein Zugriff.");
            if (q.Action == "backup")
            {
                if (role != "Admin") throw new Exception("Nur Administration.");
                string dir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(db.DataSource)), "Sicherungen"); Directory.CreateDirectory(dir);
                string path = Path.Combine(dir, DateTime.Now.ToString("yyyyMMdd-HHmmss-fffffff") + ".db");
                using var target = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString()); target.Open(); db.BackupDatabase(target);
                using var check = target.CreateCommand(); check.CommandText = "PRAGMA integrity_check"; if ((string)check.ExecuteScalar() != "ok") throw new Exception("Sicherung nicht intakt.");
                Audit(user, "Sicherung", "", "", Path.GetFileName(path));
            }
            using var tx = db.BeginTransaction(); current = tx;
            var rev = Revision(); List<string> ids = new();
            if (q.Action == "write")
            {
                if (role == "Lesen") throw new Exception("Nur Leserecht.");
                if (q.Revision != rev) throw new Exception("Zwischenzeitliche Änderung. Bitte neu laden und Eingabe prüfen.");
                foreach (var op in q.Changes)
                {
                    string t = op.Table;
                    if (!fields.TryGetValue(t, out var cols) || t == "Protokoll" || t == "Stamm" && role != "Admin" || role == "Planung" && t is ("Team" or "Wert" or "Device" or "Abfrage")) throw new Exception("Keine Schreibberechtigung.");
                    string id = op.Before?.Id;
                    Row previous = null;
                    if (id != null) { long key = long.Parse(id); previous = Read($"SELECT * FROM [{t}] WHERE id={key}").Single(); }
                    if (op.After == null) Cmd($"DELETE FROM [{t}] WHERE id=@p0", id).ExecuteNonQuery();
                    else
                    {
                        var vals = cols.Select(k => { var v = op.After.V(k); return v.StartsWith("$ref:") && k.EndsWith("Id") ? ids[int.Parse(v[5..])] : v; }).ToArray();
                        if (id == null)
                        {
                            var names = string.Join(",", cols.Select(k => "[" + k + "]")); var pars = string.Join(",", cols.Select((k, i) => "@p" + i));
                            id = Cmd($"INSERT INTO [{t}] ({names}) VALUES ({pars}); SELECT last_insert_rowid()", vals).ExecuteScalar().ToString();
                        }
                        else
                        {
                            var sets = string.Join(",", cols.Select((k, i) => $"[{k}]=@p{i}"));
                            Cmd($"UPDATE [{t}] SET {sets} WHERE id=@p{cols.Length}", vals.Append(id).ToArray()).ExecuteNonQuery();
                        }
                    }
                    ids.Add(id); Audit(user, t, id, JsonSerializer.Serialize(previous), JsonSerializer.Serialize(op.After == null ? null : Read($"SELECT * FROM [{t}] WHERE id={long.Parse(id)}").Single()));
                }
            }
            else if (q.Action == "export") { if (role is "Lesen" or "Planung") throw new Exception("Export gesperrt."); Audit(user, "Export", "", "", "Ausgabe angefordert"); }
            long next = Revision(); State data = null;
            if (q.Action == "read" && next != q.Revision) { data = new(); foreach (string t in fields.Keys) data[t] = t == "Protokoll" && role != "Admin" ? new() : Read($"SELECT * FROM [{t}]" + (t == "Protokoll" ? " ORDER BY id DESC LIMIT 500" : "")); }
            tx.Commit(); return new(next, data, role, "", ids.ToArray());
        }
    }
    void Audit(string u, string t, string id, string a, string b) => Cmd("INSERT INTO Protokoll(UTC,Benutzer,Tabelle,Schlüssel,Vorher,Nachher) VALUES(@p0,@p1,@p2,@p3,@p4,@p5)", DateTime.UtcNow.ToString("O"), u, t, id, a, b).ExecuteNonQuery();
    public void Dispose() => db.Dispose();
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
