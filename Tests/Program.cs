using static Research;
SQLitePCL.Batteries_V2.Init();
string key = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
string dir = Directory.CreateTempSubdirectory().FullName;
using var db = new Store(Path.Combine(dir, "test.db"), key);
Reply Run(Request q, string role = "Admin") => db.Run(q, "Test", role);
void Check(bool ok) { if (!ok) throw new Exception("Test fehlgeschlagen"); }
void Reject(Action a) { try { a(); } catch { return; } throw new Exception("Aktion akzeptiert"); }
var v = Run(new(-1)).Revision;
Check(Run(new(-1)).Data["Stamm"].Count(x => x.V("Gruppe") == "Vorlage") == 15);
var demo = Demo(new DateTime(2026, 12, 14));
Reject(() => Run(new(v, demo, "write"), "Lesen"));
Run(new(v, demo, "write"));
Reject(() => Run(new(v, demo, "write")));
var s = Run(new(-1)); var data = s.Data; var rows = Join(data).ToList();
Check(rows.Count == 12 && rows[0].V("Alter") == "83" && Age("15.12.1943", "14.12.2026") == "82");
Check(rows.Count(x => Fits(x, Children(data, x.Id), "Alter>=60;Device.Produkt:Demo;Status=Erledigt")) == 1);
Check(!Fits(rows[0], Children(data, rows[0].Id), "Device.Produkt=Demo 2;Device.Anzahl=2"));
Reject(() => Run(new(s.Revision, new() { new("Aufgabe", null, Row.Of("Aufgabe", "Rollback")), new("Patient", data["Patient"][0], null) }, "write")));
Check(Run(new(-1)).Data["Aufgabe"].Count == 0);
Run(new(-1, null, "backup"));
using var copy = new Store(Directory.GetFiles(dir, "*.db", SearchOption.AllDirectories).Single(x => x.Contains("Sicherungen")), key);
Check(copy.Run(new(-1), "Test", "Admin").Data["Termin"].Count == 12);
Console.WriteLine("OK: Relationen, Alter, Filter, Leserecht, Versionskonflikt, Rollback, Backup und Wiederöffnung");
var encoded = System.Text.Json.JsonSerializer.Serialize(s);
Check(System.Text.Json.JsonSerializer.Deserialize<Reply>(encoded).Data["Patient"].Count == 12);
var patient = data["Patient"][0]; var update = new Row(patient) { ["Patient"] = "Test ' & <1>" };
var ops = new List<Change> { new("Patient", patient, update) };
var v2 = Run(new(-1)).Revision;
Reject(() => Run(new(v2, new() { new("Stamm", null, new()) }, "write"), "Arzt"));
Run(new(v2, ops, "write"), "Arzt");
Check(Join(Run(new(-1)).Data).First().V("Patient") == update.V("Patient"));
Excel.Write("test.xlsx", new() { new[] { "Titel", "B" }, new[] { "A & <B>", "=1+2" } });
Check(Excel.Quote(" =A1").StartsWith("\"'"));
Console.WriteLine("OK: JSON, Rollen, aktualisierte Patientendaten, CSV-Schutz");
string path = Path.Combine(dir, "test.db");
Reject(() => { using var wrong = new Store(path, new string('X', 64)); });
foreach (var file in Directory.GetFiles(dir, "*.db", SearchOption.AllDirectories))
{
    using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); var bytes = new byte[stream.Length]; stream.ReadExactly(bytes); var raw = System.Text.Encoding.Latin1.GetString(bytes);
    Check(!raw.StartsWith("SQLite format 3") && !raw.Contains("Testperson") && !raw.Contains("DEMO-"));
}
Console.WriteLine("OK: Schlüsselprüfung und verschlüsselte Hauptdatei/Sicherung");
var restricted = Run(new(-1), "Planung");
Check(new[] { "Protokoll", "Zugriff", "Device", "Wert", "Team", "Abfrage" }.All(k => restricted.Data[k].Count == 0));
Check(!restricted.Data["Fall"][0].ContainsKey("Diagnose"));
var limited = restricted.Data["Fall"][0];
var result = Run(new(restricted.Revision, new() { new("Fall", limited, new Row(limited) { ["Station"] = "Test" }) }, "write"), "Planung");
Check(!result.Updates.Single().Value.ContainsKey("Diagnose") && Run(new(-1)).Data["Fall"][0].V("Diagnose") == "Fiktiver Fall");
var snapshot = Run(new(-1)); var v3 = snapshot.Revision;
var entry = snapshot.Data["Termin"][0];
void Invalid(string table, Row old, Row next, string role = "Admin") => Reject(() => Run(new(v3, new() { new(table, old, next) }, "write"), role));
Invalid("Termin", entry, new Row(entry) { ["fallId"] = "2" });
Invalid("Termin", entry, new Row(entry) { ["Zeit"] = "25:90" });
Invalid("Termin", entry, new Row(entry) { ["Status"] = "" });
Invalid("Termin", entry, new Row(entry) { ["Ergebnis"] = "Test" }, "Planung");
Invalid("Patient", patient, new Row(patient) { ["PID"] = "FREMDE-PID" });
Invalid("Patient", null, Row.Of("Patient PID", "Doppelt", " demo-0 "));
Invalid("Device", null, Row.Of("Produkt Anzahl terminId", "Demo", "1", "999999"));
Invalid("Patient", null, Row.Of("Patient Geburt", "Test", "31.02.2020"));
Invalid("Protokoll", snapshot.Data["Protokoll"][0], null);
Invalid("Termin", entry, null);
Reject(() => Run(new(v3, null, "export"), "Planung"));
Check(Run(new(-1)).Revision == v3);
Console.WriteLine("OK: Rollenfilter, Erhalt geschützter Felder, Fremdschlüssel, Kennungen, Pflichtfelder, Datum und Zeit");
var racing = Enumerable.Range(1, 8).Select(i => Task.Run(() =>
{
    try { return Run(new(v3, new() { new("Aufgabe", null, Row.Of("Aufgabe", "Test " + i)) }, "write")); } catch (Exception e) when (e.Message.Contains("Zwischenzeitliche")) { return null; }
})).ToArray();
Task.WaitAll(racing);
Check(racing.Count(t => t.Result != null) == 1);
var view = Join(snapshot.Data).ToList();
Schedule.Apply(snapshot.Data, view, racing.Single(t => t.Result != null).Result.Updates);
Check(snapshot.Data["Aufgabe"].Count == 1);
entry = snapshot.Data["Termin"].First(x => x.V("Status") == "Geplant");
var u = Run(new(Run(new(-1)).Revision, new() { new("Termin", entry, new Row(entry) { ["Zeit"] = "22:15" }) }, "write"));
Schedule.Apply(snapshot.Data, view, u.Updates);
Check(view.Single(r => r.Id == entry.Id).V("Zeit") == "22:15");
Console.WriteLine("OK: 8 konkurrierende Schreibversuche, exakt 1 Commit, 7 Versionskonflikte, Delta übernommen");
Row Slot(string id, string d, string t, string room) => Row.Of("id Datum Zeit Bereich Minuten", id, d, t, room, "60");
var slots = new[] { Slot("1", "01.04.2026", "23:40", "DSA"), Slot("2", "02.04.2026", "00:20", "CT"), Slot("3", "02.04.2026", "01:20", "CT") };
Schedule.Mark(slots, new[] { Row.Of("terminId Mitarbeiter", "1", "A"), Row.Of("terminId Mitarbeiter", "2", "A") });
Check(slots[0].V("Konflikt") != "" && slots[1].V("Konflikt") != "" && slots[2].V("Konflikt") == "");
slots[1]["Status"] = "Abgesagt"; Schedule.Mark(slots, Array.Empty<Row>()); Check(slots.All(r => r.V("Konflikt") == ""));
Console.WriteLine("OK: Tageswechsel, Teamüberschneidung, direkt anschließende Termine und Absage");
var clock = System.Diagnostics.Stopwatch.StartNew();
var many = Enumerable.Range(0, 10000).Select(i => Slot(i.ToString(), Day(new DateTime(2026, 1, 1).AddDays(i / 24)), (i % 24).ToString("00") + ":00", "DSA")).ToList();
clock.Restart(); Schedule.Mark(many, Array.Empty<Row>()); clock.Stop(); Check(many.All(r => r.V("Konflikt") == ""));
Console.WriteLine($"Konfliktprüfung 10000 Termine: {clock.Elapsed.TotalMilliseconds:F1} ms");
for (int batch = 0; batch < 10; batch++)
{
    var more = many.Skip(batch * 100).Take(100).Select(x => new Change("Termin", null, new Row(x) { ["Status"] = "Geplant", ["Art"] = "Diagnostik", ["fallId"] = "1" })).ToList();
    u = Run(new(u.Revision, more, "write"));
}
var opts = new System.Text.Json.JsonSerializerOptions();
long Bytes(Reply x) => System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(x, opts).Length;
var big = Run(new(-1)); long size = Bytes(big); var cached = Join(big.Data).ToList();
var ms = new List<double>(); var full = new List<double>(); long delta = 0;
for (int i = 0; i < 20; i++)
{
    clock.Restart(); var got = Run(new(-1)); Bytes(got); full.Add(clock.Elapsed.TotalMilliseconds);
    clock.Restart(); var wr = Run(new(got.Revision, new() { new("Termin", entry, new Row(entry) { ["Zeit"] = $"08:{i:00}" }) }, "write"));
    Schedule.Apply(big.Data, cached, wr.Updates); delta = Bytes(wr); ms.Add(clock.Elapsed.TotalMilliseconds);
}
Check(delta * 100 < size && cached.Single(x => x.Id == entry.Id).V("Zeit") == "08:19");
Console.WriteLine($"1012 Termine, 20 Wiederholungen: volle Antwort {size} B, Median {full.Order().ElementAt(10):F2} ms | Speichern mit Delta {delta} B, Median {ms.Order().ElementAt(10):F2} ms");
string[] Export(string project) => Run(new(Run(new(-1)).Revision, Action: "export", Project: project, Subjects: new[] { "p1", "t1", "p1" }, Context: "Test"), "Arzt").Ids;
var projectA = Export("Studie_A");
Check(projectA.SequenceEqual(Export("Studie_A")) && projectA[0] == projectA[2] && projectA[0] != projectA[1] && projectA[0] != Export("Studie_B")[0]);
Console.WriteLine("OK: Projekttrennung und stabile Pseudonyme für Personen und Interventionen");

// Regression cases from the independent review of preview 1.
List<string> defects = new();
void Expect(string name, bool ok) { Console.WriteLine($"{(ok ? "OK" : "FEHLER")}: {name}"); if (!ok) defects.Add(name); }
bool Blocked(Action action) { try { action(); return false; } catch (InvalidOperationException) { return true; } }
var completed = Run(new(-1)).Data["Termin"].First(x => x.V("Status") == "Erledigt");
Expect("Direkte Zeitänderung eines abgeschlossenen Termins gesperrt", Blocked(() => Run(new(Run(new(-1)).Revision, new() { new("Termin", completed, new Row(completed) { ["Zeit"] = "23:48" }) }, "write"), "Planung")));
Expect("Abschluss nicht durch Planungsrolle aufgehoben", Blocked(() => Run(new(Run(new(-1)).Revision, new() { new("Termin", completed, new Row(completed) { ["Status"] = "Geplant" }) }, "write"), "Planung")));
var c1 = Row.Of("_type Produkt Anzahl Verwendung", "Device", "A", "2", "Verwendet");
var c2 = Row.Of("_type Produkt Anzahl Verwendung", "Device", "B", "5", "Geplant");
var both = new[] { c1, c2 };
Expect("Ausschluss eines Produkts gilt über alle Device-Zeilen", !Fits(rows[0], both, "Device.Produkt!=A"));
Expect("Zwei verschiedene Produkte gemeinsam finden", Fits(rows[0], both, "Device.Produkt=A;Device2.Produkt=B"));
Expect("Zwei Bedingungen an derselben Zeile", !Fits(rows[0], both, "Device.Produkt=A;Device.Anzahl=5"));
Expect("Schlüsselwort ausschließen", Fits(rows[0], both, "!Unbekannt") && !Fits(rows[0], both, "!Testperson"));
Expect("Uhrzeit als Feldwert in Bereichsabfrage", Fits(Row.Of("Zeit", "08:30"), both, "Zeit>=08:00;Zeit<09:00"));
Expect("Freitext mit Doppelpunkt", Fits(Row.Of("Diagnose", "Hinweis: Beispiel"), both, "Diagnose=Hinweis: Beispiel"));
Expect("Kein Treffer für leere Teiltextsuche", !Fits(rows[0], both, "Patient:"));
var joined = Query.Conjoin("Station=A | Station=B", new() { "ITN=Ja" });
Expect("Zusatzfilter gilt für beide ODER-Zweige", !Fits(Row.Of("Station ITN", "A", "Nein"), both, joined) && Fits(Row.Of("Station ITN", "B", "Ja"), both, joined));
Expect("Zwei Aliase dürfen nicht dieselbe Materialzeile zählen", !Fits(rows[0], both, "Device.Produkt=A;Device2.Produkt=A"));
Expect("Zuordnung von Aliasen unabhängig von Reihenfolge", Fits(rows[0], both, "Device.Anzahl>=1;Device2.Produkt=A"));
Expect("Uhrzeit im Freitext", Fits(Row.Of("Zeit", "08:30"), both, "08:30"));
if (defects.Count != 0) throw new Exception(string.Join(", ", defects));

var identities = Enumerable.Range(0, 3).Select(i =>
{
    using var rsa = System.Security.Cryptography.RSA.Create(2048);
    var req = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=neos-peer", rsa, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
    using var temporary = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-2), DateTimeOffset.UtcNow.AddDays(1));
    return System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12(temporary.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx), "", System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.UserKeySet);
}).ToArray();
var nodes = identities.Select((x, i) => new Node("127.0.0.1", 38251 + i, Mesh.Pin(x), "User" + i, "Admin")).ToArray();
var deviceKeys = nodes.Select(n => Guid.NewGuid().ToString("N")).ToArray();
var stores = nodes.Select((_, i) => new Store(Path.Combine(dir, "node" + i + ".db"), deviceKeys[i])).ToArray();
Mesh Start(int i) { var m = new Mesh(stores[i], nodes, identities[i], "User" + i, true); m.Start(false); return m; }
using (var a = Start(0))
using (var b = Start(1))
{
    var request = new Request(0, Demo(new DateTime(2026, 12, 14)), "write");
    Check(stores[0].Tip().Index == 0);
    a.Stage(request);
    Check(a.Drafts().Count == 1 && b.Drafts().Count == 0 && a.Call(new(-1)).Data["Termin"].Count == 0);

    var draftId = long.Parse(a.Drafts().Single().Id);
    a.Retry(draftId, 0);
    using var c = Start(2); b.Sync(); c.Sync();
    Reject(() => a.Retry(draftId, 1));
    Check(a.Drafts().Count == 0);
    a.Stage(request);
    Check(stores.All(x => x.Tip() == stores[0].Tip()) && c.Call(new(-1)).Data["Termin"].Count == 12);
    Check(stores[1].Confirmations().Any(x => x.V("Device") == nodes[0].Fingerprint && x.V("Digest") == stores[0].Tip().Hash));
    Check(!stores[1].Confirm(nodes[0].Fingerprint, new Head(1, "abweichend")));
    Check(!b.Call(new(-1)).Data.ContainsKey("PeerAck"));
    Reject(() => b.Call(request));
    b.Call(new(1, new() { new("Aufgabe", null, Row.Of("Aufgabe", "Peer B")) }, "write"));
    a.Sync(); c.Sync();
    Check(a.Call(new(-1)).Data["Aufgabe"].Count == 1 && stores.All(x => x.Tip() == stores[0].Tip()));
    var lost = stores[0].CreateEntry(new(2, new() { new("Aufgabe", null, Row.Of("Aufgabe", "Nachholen")) }, "write"), nodes[0], identities[0]);
    Reject(() => (lost with { Actor = "User1" }).Verify(nodes));
    Reject(() => (lost with { Parent = "verändert" }).Verify(nodes));
    Reject(() => lost.Sign(identities[1]).Verify(nodes));
    stores[0].Apply(lost);
    b.Sync(); c.Sync(); b.Sync();
    Check(stores.All(x => x.Tip() == stores[0].Tip()) && b.Call(new(-1)).Data["Aufgabe"].Count == 2);
    Reject(() => stores[1].Apply(lost));
    Check(!a.Call(new(-1)).Data.ContainsKey("PeerDraft"));
    Reject(() => a.Retry(long.Parse(a.Drafts().Single().Id), 3));
    a.RemoveDraft(long.Parse(a.Drafts().Single().Id));
    Check(a.Drafts().Count == 0);
    foreach (var copyStore in stores) copyStore.VerifyChain(nodes);
    Check(b.Overview().Count(x => x.V("Zustand") == "Gleichstand") == 2);
    Check(b.Overview().Count(x => x.V("GleichstandHistorie").StartsWith("Rev. 3 · ")) == 2);
    var oldTask = a.Call(new(-1)).Data["Aufgabe"][0];
    a.Stage(new(3, new() { new("Aufgabe", oldTask, new Row(oldTask) { ["Beschreibung"] = "Entwurf" }) }, "write"));
    b.Call(new(3, new() { new("Aufgabe", null, Row.Of("Aufgabe", "Andere Aufgabe")) }, "write"));
    a.Sync(); a.Retry(long.Parse(a.Drafts().Single().Id), 4); c.Sync(); b.Sync();
    Check(c.Call(new(-1)).Data.Find("Aufgabe", oldTask.Id).V("Beschreibung") == "Entwurf");
    a.Stage(new(3, new() { new("Aufgabe", oldTask, new Row(oldTask) { ["Beschreibung"] = "Konflikt" }) }, "write"));
    Reject(() => a.Retry(long.Parse(a.Drafts().Single().Id), 5));
    Check(a.Drafts().Count == 1);
    Console.WriteLine("OK: Entwurf übernommen, doppelten Versuch und konkurrierende Änderung abgewiesen");
    Console.WriteLine("OK: Herkunft, Signatur, Reihenfolge, Wiederanlaufprüfung und Teilnehmerstatus");
}
foreach (var x in stores) x.Dispose();
using (var reopened = new Store(Path.Combine(dir, "node0.db"), deviceKeys[0]))
{
    using var restored = new Mesh(reopened, nodes, identities[0], "User0", false);
    Check(reopened.Tip().Index == 5 && restored.Drafts().Count == 1 && restored.Call(new(-1)).Data["Termin"].Count == 12);
    Check(!restored.Call(new(-1)).Data.ContainsKey("PeerDraft"));
    Check(reopened.Confirmations().Count > 0);
    var external = Directory.CreateTempSubdirectory();
    reopened.ArchiveRoot = external.FullName;
    restored.Call(new(-1, null, "backup"));
    var archiveFolder = external.GetDirectories().Single().FullName;
    reopened.RecoveryTest(archiveFolder, nodes, "User0");
    Check(restored.Drafts().Count == 1 && reopened.Tip().Index == 5);
    File.AppendAllText(Path.Combine(archiveFolder, "manifest.json"), " ");
    Reject(() => reopened.RecoveryTest(archiveFolder, nodes, "User0"));
    external.Delete(true);
    Console.WriteLine("OK: Isolierte Peer-Wiederherstellung mit Journalprüfung und Ablehnung geänderter Metadaten");
    var relocated = nodes.Select(n => n with { Port = n.Port + 100 }).ToArray();
    using (var moved = new Mesh(reopened, relocated, identities[0], "User0", false))
    {
        Check(moved.Call(new(-1)).Revision == 5);
        moved.Call(new(5, new() { new("Stamm", null, Row.Of("Gruppe Name", "Station", "Teststation")) }, "write"));
        var item = moved.Call(new(-1)).Data["Stamm"].Single(x => x.V("Name") == "Teststation");
        Reject(() => moved.Call(new(6, new() { new("Stamm", item, null) }, "write")));
        Reject(() => moved.Call(new(6, new() { new("Stamm", item, new Row(item) { ["Name"] = "Andere" }) }, "write")));
        Reject(() => moved.Call(new(6, new() { new("Stamm", null, Row.Of("Gruppe Name", "Rolle", "Test")) }, "write")));
        using var remote = new Store(Path.Combine(dir,"node1.db"),deviceKeys[1]);
        using var next = new Mesh(remote, relocated, identities[1], "User1", false);
        moved.Start(false); next.Start(false); next.Sync();
        Check(remote.Tip() == reopened.Tip() && next.Call(new(-1)).Data["Stamm"].Any(r => r.V("Name") == "Teststation"));
        Console.WriteLine("OK: Portwechsel, Katalogabgleich, Lösch-, Rollen- und Umbenennungssperre");
    }
    var incompatible = nodes.ToArray();
    incompatible[1] = incompatible[1] with { Role = "Lesen" };
    Reject(() => new Mesh(reopened, incompatible, identities[0], "User0", false));
    Console.WriteLine("OK: Verschlüsselten Peer neu geöffnet, abweichende Teilnehmerliste abgelehnt");
}
foreach (var x in identities) x.Dispose();
Console.WriteLine("OK: 3 TLS-Peers, Ausfall, Schreibwechsel, Revision, Nachholen und Duplikatschutz");

// Twenty independent TLS endpoints and encrypted files on one machine.
var scaleIds = Enumerable.Range(0, 20).Select(i =>
{
    using var rsa = System.Security.Cryptography.RSA.Create(2048);
    var req = new System.Security.Cryptography.X509Certificates.CertificateRequest("CN=neos-peer", rsa, System.Security.Cryptography.HashAlgorithmName.SHA256, System.Security.Cryptography.RSASignaturePadding.Pkcs1);
    using var temp = req.CreateSelfSigned(DateTimeOffset.UtcNow.AddMinutes(-5), DateTimeOffset.UtcNow.AddDays(1));
    return System.Security.Cryptography.X509Certificates.X509CertificateLoader.LoadPkcs12(temp.Export(System.Security.Cryptography.X509Certificates.X509ContentType.Pfx), "", System.Security.Cryptography.X509Certificates.X509KeyStorageFlags.UserKeySet);
}).ToArray();
var roster = scaleIds.Select((cert, i) => new Node("127.0.0.1", 39400 + i, Mesh.Pin(cert), "Scale" + i, "Admin")).ToArray();
var scaleStores = roster.Select((_, i) => new Store(Path.Combine(dir, "scale" + i + ".db"), Guid.NewGuid().ToString("N"))).ToArray();
var peers = roster.Select((n, i) => new Mesh(scaleStores[i], roster, scaleIds[i], n.Account, true)).ToArray();
try
{
    foreach (var peer in peers) peer.Start(false);
    var measure = System.Diagnostics.Stopwatch.StartNew();
    peers[0].Call(new(0, new() { new("Aufgabe", null, Row.Of("Aufgabe", "Skalierung")) }, "write"));
    foreach (var peer in peers.Skip(1)) peer.Sync();
    Check(peers.All(m => m.Call(new(-1)).Data["Aufgabe"].Single().V("Aufgabe") == "Skalierung"));
    Check(scaleStores.All(x => x.Tip() == scaleStores[0].Tip()));
    var elapsed = measure.ElapsedMilliseconds;
    var shared = peers[0].Call(new(-1)).Data["Aufgabe"].Single();
    for (int j = 0; j < 2; j++) peers[j].Call(new(1, new() { new("Aufgabe", shared, new Row(shared) { [j == 0 ? "Beschreibung" : "Bemerkung"] = "Test" + j }) }, "write"));
    peers[0].Sync(); peers[1].Sync();
    Check(scaleStores[0].Tip() == scaleStores[1].Tip() && !peers[0].Blocked && !peers[1].Blocked);
    var merged = peers[0].Call(new(-1)).Data["Aufgabe"].Single();
    Check(merged.V("Beschreibung") == "Test0" && merged.V("Bemerkung") == "Test1");
    for (int j = 0; j < 2; j++) peers[j].Call(new(3, new() { new("Aufgabe", merged, new Row(merged) { ["Beschreibung"] = "Konflikt" + j }) }, "write"));
    peers[0].Sync(); peers[1].Sync();
    Check(peers[0].Blocked && peers[1].Blocked && peers[0].Issues().Count == 1);
    peers[2].Sync();
    Check(peers[2].Overview().Any(r => r.V("Zustand") == "Konflikt auf Gegenstelle") || peers[2].Blocked);
    Check(!scaleStores[0].Confirm(roster[1].Fingerprint, scaleStores[0].Tip()));
    Console.WriteLine("OK: Unabhängige Aufgabenfelder vereinigt, konkurrierende Werte gesichert und gesperrt");
    Console.WriteLine($"OK: 20 TLS-Endpunkte auf einem Host, eine Aufgabe verteilt und gelesen, gleicher Journalstand, {elapsed} ms");
}
finally
{
    foreach (var peer in peers) peer.Dispose();
    foreach (var store in scaleStores) store.Dispose();
    foreach (var cert in scaleIds.Skip(3)) cert.Dispose();
}

// Three test stores, isolated from the listeners. Seed the delivery order.
var lab = roster.Take(3).ToArray();
var replicas = lab.Select((_, i) => new Store(Path.Combine(dir, $"scenario{i}.db"), Guid.NewGuid().ToString("N"))).ToArray();
try
{
    for (int i = 0; i < 3; i++)
        using (var setup = new Mesh(replicas[i], lab, scaleIds[i], lab[i].Account, true)) { }
    Entry Commit(int i, Row before, Row after)
    {
        var store = replicas[i];
        var e = store.CreateEntry(new(store.Tip().Index, new() { new("Aufgabe", before, after) }, "write"), lab[i], scaleIds[i]);
        store.Apply(e);
        return e;
    }
    for (int seed = 0; seed < 1000; seed++)
    {
        try
        {
            var rng = new Random(seed);
            foreach (var r in replicas) r.ResetScenario();
            var order = Enumerable.Range(0, 3).OrderBy(_ => rng.Next()).ToArray();
            int a = order[0], b = order[1], c = order[2];
            var root = Commit(a, null, Row.Of("Aufgabe", $"Simulation {seed}"));
            replicas[b].Receive(root, lab);
            var original = replicas[a].TaskState();
            bool collision = seed % 5 == 0;
            var left = Commit(a, original, new Row(original) { ["Beschreibung"] = $"A{seed}" });
            var right = Commit(b, original, new Row(original) { [collision ? "Beschreibung" : "Bemerkung"] = $"B{seed}" });
            var first = rng.Next(2) == 0 ? left : right;
            try { replicas[c].Receive(first, lab); throw new Exception("Abhängigkeit ignoriert"); }
            catch (InvalidDataException) { Check(replicas[c].Tip().Index == 0 && !replicas[c].Blocked); }
            replicas[c].Receive(root, lab);
            var queue = new List<(int Peer, Entry Item)> { (a,right), (b,left), (c,left), (c,right) };
            for (int n = rng.Next(1, 7); n > 0; n--) queue.Add(queue[rng.Next(queue.Count)]);
            foreach (var (peer,item) in queue.OrderBy(_ => rng.Next()))
            {
                try { replicas[peer].Receive(item, lab); }
                catch (InvalidDataException) when (collision && replicas[peer].Blocked) { }
            }
            foreach (var r in replicas)
            {
                r.VerifyChain(lab);
                if (collision)
                {
                    Check(r.Blocked && r.Tip().Index == 2 && r.Issues().Single().V("Kennung") ==
                        (r.TaskState().V("Beschreibung") == $"A{seed}" ? right.Hash : left.Hash));
                }
                else
                {
                    Check(!r.Blocked && r.Tip().Index == 3 && r.Tip() == replicas[a].Tip());
                    var task = r.TaskState();
                    Check(task.V("Beschreibung") == $"A{seed}" && task.V("Bemerkung") == $"B{seed}");
                    Check(task.OrderBy(x => x.Key).SequenceEqual(replicas[a].TaskState().OrderBy(x => x.Key)));
                }
            }
            if (collision)
            {
                int owner = Array.IndexOf(lab, Store.Reviewer(lab));
                int other = (owner + 1) % 3;
                var source = replicas[owner];
                var pair = source.InspectChoice(lab);
                var winner = seed % 2 == 0 ? left : right;
                Reject(() => source.Decide(lab, lab[other], scaleIds[other], pair, winner.Hash, "Prüfung"));
                Reject(() => source.Decide(lab, lab[owner], scaleIds[owner], pair, winner.Hash, " "));
                Check(source.Blocked && source.Tip().Index == 2);
                var answer = source.Decide(lab, lab[owner], scaleIds[owner], pair, winner.Hash, "Fachlich geprüft");
                Reject(() => source.Decide(lab, lab[owner], scaleIds[owner], pair, winner.Hash, "Wiederholung"));
                foreach (var replica in replicas)
                {
                    if (replica != source)
                    {
                        var response = source.Missing(replica.PullInventory());
                        Check(response.Hash == answer.Hash);
                        replica.Receive(response, lab);
                    }
                    replica.Receive(answer, lab);
                    replica.VerifyChain(lab);
                    Check(!replica.Blocked && replica.Tip().Index == 4 && replica.Tip() == source.Tip());
                    Check(replica.TaskState().V("Beschreibung") == winner.Write.Changes.Single().After.V("Beschreibung"));
                    Check(replica.TaskState().OrderBy(x => x.Key).SequenceEqual(source.TaskState().OrderBy(x => x.Key)));
                }
            }
        }
        catch (Exception ex) { throw new Exception($"Replikation Seed {seed}", ex); }
    }
    Console.WriteLine("OK: Seeds 0–999, drei Replikate, 800 konvergente Aufgaben, 200 gesperrte und signiert entschiedene Aufgabenkonflikte mit übereinstimmendem Endstand");
}
finally
{
    foreach (var r in replicas) r.Dispose();
    foreach (var cert in scaleIds.Take(3)) cert.Dispose();
}
partial class Store
{
    public Row TaskState() => Read("SELECT * FROM Aufgabe").Single();
    public void ResetScenario()
    {
        Cmd("DELETE FROM PeerIssue; DELETE FROM PeerLog WHERE id>0; DELETE FROM Aufgabe;").ExecuteNonQuery();
    }
}
