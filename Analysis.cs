partial class MainWindow
{
    TabControl Tabs() { var tabs = new TabControl { Dock = DockStyle.Fill, Padding = new(P(16), P(7)), Font = F(10, true) }; body.Controls.Add(tabs); return tabs; }
    void Tab(TabControl tabs, string label, DataGridView grid)
    {
        var tab = new TabPage(label); tab.Controls.Add(grid); tabs.TabPages.Add(tab); tab.Enter += (s, e) => active = grid;
    }
    void Settings()
    {
        var tabs = Tabs();
        string groups = "Bereich Station Status Personal Untersuchung Kategorie Produkt Verwendung Rolle Feld Dienst Vorlage";
        foreach (string group in groups.Split())
        {
            var items = state["Stamm"].Where(r => r.V("Gruppe") == group && FitsFilter(r)).OrderBy(x => int.TryParse(x.V("Position"), out int i) ? i : 999);
            string fields = "Name Position Farbe Details Inaktiv";
            var g = role == "Admin" && (Program.Network == null || Policy.PeerCatalog(group)) ? Standard("Stamm", fields, items, () => Row.Of("Gruppe", group)) : Grid(fields, items);
            Tab(tabs, group, g);
        }
        if (role == "Admin")
        {
            Tab(tabs, "Protokoll", Grid("UTC Benutzer Tabelle Schlüssel Vorher Nachher", state["Protokoll"].Where(FitsFilter)));
            Tab(tabs, "Zugriffe", Grid("UTC Benutzer Rolle Vorgang Stand", state["Zugriff"].Where(FitsFilter))); Tool("Sicherung", () => { Program.Call(new(-1, null, "backup")); Reload(); Render(); Status("Sicherung erstellt und geprüft."); }, true);
            Tool("Rücksicherung testen", async () =>
            {
                using var dialog = new FolderBrowserDialog { Description = "Fertigen Sicherungsordner mit manifest.json auswählen", ShowNewFolderButton = false };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var folder = dialog.SelectedPath;
                Enabled = false;
                try
                {
                    Status("Prüfe isolierte Kopie …");
                    await Task.Run(() => Program.RecoveryTest(folder));
                    Status("Rücksicherung geprüft · Fachbestand unverändert");
                }
                catch (Exception ex) { Program.Log(ex); Status("Prüfung fehlgeschlagen · Sicherung und Schlüssel prüfen"); }
                finally { if (!IsDisposed) Enabled = true; }
            });
            if (Program.Local && visits.Count == 0) Tool("Testdaten", Seed);
        }
        if (Program.Network is Mesh network)
        {
            if (network.Blocked)
            {
                Tab(tabs, "Konflikte · Schreibsperre", Grid("Bereich Ursprung Kennung", network.Issues()));
                Tool("Konflikte", () => tabs.SelectedIndex = tabs.TabCount - 3, true);
                Tool("Aufgabe prüfen", () =>
                {
                    if (!network.CanReview)
                    {
                        Status("Zuständiges Administrationskonto · " + (network.Reviewer?.Account ?? "nicht eingerichtet"));
                        return;
                    }
                    try
                    {
                        if (grids.Any(g => !g.IsDisposed && g.IsCurrentCellDirty)) { Status("Eingabe zuerst abschließen."); return; }
                        var view = network.InspectChoice();
                        using var dialog = new Form { Text = "Aufgabenkonflikt prüfen", StartPosition = FormStartPosition.CenterParent,
                            ClientSize = new Size(P(790), P(460)), MinimumSize = new Size(P(660), P(430)), Font = F(10, false) };
                        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 5, Padding = new Padding(P(14)) };
                        dialog.Controls.Add(layout);
                        for (int i = 0; i < 2; i++) layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                        foreach (var size in new[] { 15, 13, 44, 14, 14 }) layout.RowStyles.Add(new RowStyle(SizeType.Percent, size));
                        var title = new TextBox { ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Vertical, Dock = DockStyle.Fill,
                            Text = view.Title + " · " + view.Field + " · ID " + view.Id };
                        layout.Controls.Add(title, 0, 0); layout.SetColumnSpan(title, 2);
                        string selection = null;
                        var save = new Button { Dock = DockStyle.Fill, Text = "Auswahl verbindlich übernehmen", Enabled = false };
                        var reason = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Begründung (5 bis 500 Zeichen)", MaxLength = 500 };
                        void RefreshSave() => save.Enabled = selection != null && reason.Text.Trim().Length >= 5;
                        reason.TextChanged += (_, _) => RefreshSave();
                        for (int i = 0; i < 2; i++)
                        {
                            var version = i == 0 ? view.Local : view.Remote;
                            var option = new RadioButton { Dock = DockStyle.Fill, Text = (i == 0 ? "Hier" : "Gegenstelle") + " · " + version.Actor + " · " + DateTimeOffset.Parse(version.CreatedUtc).ToLocalTime().ToString("g") };
                            option.CheckedChanged += (_, _) => { if (option.Checked) { selection = version.Hash; RefreshSave(); } };
                            layout.Controls.Add(option, i, 1);
                            layout.Controls.Add(new TextBox { Multiline = true, ReadOnly = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical,
                                Text = version.Write.Changes.Single().After.V(view.Field) }, i, 2);
                        }
                        layout.Controls.Add(reason, 0, 3); layout.SetColumnSpan(reason, 2);
                        layout.Controls.Add(new Button { Text = "Abbrechen", Dock = DockStyle.Fill, DialogResult = DialogResult.Cancel }, 0, 4);
                        layout.Controls.Add(save, 1, 4);
                        save.Click += (_, _) => dialog.DialogResult = DialogResult.OK;
                        if (dialog.ShowDialog(this) != DialogResult.OK) return;
                        network.Decide(view, selection, reason.Text);
                        Reload(); Render(); Status("Entscheidung gespeichert · Abgleich ausstehend");
                    }
                    catch (Exception err) { Program.Error(err); }
                });
            }
            var overview = Grid("Adresse Konto Rolle Zustand Kontakt Revision GleichstandHistorie Fingerabdruck", network.Overview());
            overview.Columns["GleichstandHistorie"].HeaderText = "Zuletzt bestätigt (lokale Zeit)";
            overview.Columns["GleichstandHistorie"].MinimumWidth = P(260);
            overview.Columns["Zustand"].MinimumWidth = P(220);
            Tab(tabs, "Peer-Synchronisation", overview);
            void ShowPeers() { tabs.SelectedTab = (TabPage)overview.Parent; }
            Tool("Teilnehmer", ShowPeers);
            Tool("Jetzt abgleichen", async () =>
            {
                if (active?.EndEdit() == false) return;
                Status("Abgleich läuft …");
                try
                {
                    await Task.Run(network.Sync);
                    if (IsDisposed || tabs.IsDisposed || page != 10) return;
                    if (grids.Any(g => !g.IsDisposed && g.IsCurrentCellDirty)) { Status("Eingabe abschließen und neu laden."); return; }
                    Reload(); Render();
                    var fresh = body.Controls.OfType<TabControl>().First();
                    fresh.SelectedIndex = fresh.TabCount - 2; Status(network.Status);
                }
                catch (Exception err) { if (!IsDisposed) Program.Error(err); }
            }, true);
            var drafts = network.Drafts();
            foreach (var item in drafts)
            {
                var q = JsonSerializer.Deserialize<Request>(item.V("Payload"));
                item["Zeitpunkt"] = DateTime.Parse(item.V("Stamp")).ToLocalTime().ToString("dd.MM.yyyy HH:mm:ss");
                item["Basis"] = q.Revision.ToString();
                item["Tabellen"] = string.Join(", ", q.Changes.Select(x => x.Table).Distinct());
                item["Hinweis"] = "Nicht übernommen";
            }
            var draftTable = Grid("Zeitpunkt Tabellen Basis Hinweis", drafts);
            Tab(tabs, "Entwürfe (" + drafts.Count + ")", draftTable);
            Tool("Entwürfe (" + drafts.Count + ")", () => tabs.SelectedIndex = tabs.TabCount - 1);
            void Inspect(Row row)
            {
                using var f = Dialog("Lokaler Entwurf · Manuell mit dem aktuellen Stand abgleichen");
                f.ClientSize = new(P(760), P(510));
                var q = JsonSerializer.Deserialize<Request>(row.V("Payload"));
                var lines = new List<string> { "Nur lokal · Kein gemeinsamer Eintrag · Basis " + q.Revision + " · Ansicht " + revision, "" };
                foreach (var op in q.Changes)
                {
                    lines.Add(op.Table + " / " + (op.Before?.Id ?? "Neu") + (op.After == null ? " · Löschwunsch" : ""));
                    var current = op.Before == null ? null : state.Find(op.Table, op.Before.Id);
                    foreach (var pair in op.After ?? op.Before)
                    {
                        if (op.After != null && op.Before?.V(pair.Key) == pair.Value) continue;
                        lines.Add(pair.Key + "   |   Damals: " + (op.Before?.V(pair.Key) ?? "–") + "   |   Ansicht: " + (current?.V(pair.Key) ?? "–") + "   |   Entwurf: " + (op.After?.V(pair.Key) ?? "–"));
                    }
                    lines.Add("");
                }
                f.Controls.Add(new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical, Text = string.Join(Environment.NewLine, lines), ShortcutsEnabled = false });
                f.ShowDialog(this);
            }
            RowMenu(draftTable, "Entwurf prüfen", Inspect);
            draftTable.CellDoubleClick += (_, e) => { if (e.RowIndex >= 0) Inspect((Row)draftTable.Rows[e.RowIndex].Tag); };
            RowMenu(draftTable, "Prüfen und erneut speichern …", r =>
            {
                Inspect(r);
                if (!Confirm("Diesen Entwurf jetzt gemeinsam speichern? Bei erfolgreicher lokaler Übernahme entfällt der Entwurf.")) return;
                try
                {
                    network.Retry(long.Parse(r.Id), revision);
                    Reload(); Render(); Status("Entwurf lokal gespeichert · Abgleich ausstehend");
                }
                catch (Exception err) { Program.Error(err); Reload(); Render(); }
            });
            RowMenu(draftTable, "Entwurf entfernen", r => { if (Confirm("Lokalen Entwurf endgültig entfernen? Es erfolgt keine Übernahme.")) { network.RemoveDraft(long.Parse(r.Id)); Render(); } });
        }
        Status("Farbe als sechsstelliger HEX-Wert ohne #     ·     Inaktiv = Ja zum Ausblenden     ·     Änderungen gelten beim nächsten Laden");
    }
    void Analysis()
    {
        var children = new[] { "Device", "Team", "Wert" }.SelectMany(t => state[t].Select(x => new Row(x) { ["_type"] = t })).ToLookup(x => x.V("terminId"));
        var list = visits.Where(x => x.V("Art") == "Intervention" && parsed.Test(x, children[x.Id])).Select(x => new Row(x)).ToList();
        foreach (var r in list) r["Devices"] = string.Join(", ", children[r.Id].Where(x => x.V("_type") == "Device").Select(x => x.V("Produkt")));
        var dev = list.SelectMany(r => children[r.Id].Where(x => x.V("_type") == "Device").Select(x => new Row(x) { ["Datum"] = r.V("Datum"), ["Untersuchung"] = r.V("Untersuchung") })).ToList();
        var tabs = Tabs();
        var results = Grid("Datum Patient Geburt Alter Geschlecht Untersuchung Personal Diagnose Indikation Devices IstMin Status Bereich Station ITN Fallnummer", list);
        RowMenu(results, "Dokumentation", Details); Tab(tabs, "Interventionen", results);
        Tab(tabs, "Device-Zeilen", Grid("terminId Datum Untersuchung " + Devices, dev));
        List<Row> stats = new();
        foreach (string k in new[] { "Alter", "IstMin", "Minuten" })
        {
            var a = list.Select(r => int.TryParse(r.V(k), out int n) ? (double?)n : null).Where(n => n.HasValue).Select(n => n.Value).Order().ToArray();
            if (a.Length == 0) continue;
            double mean = a.Average(), median = (a[a.Length / 2] + a[(a.Length - 1) / 2]) / 2;
            stats.Add(Row.Of("Merkmal N Fehlend Mittelwert Median Min Max SD", k, a.Length.ToString(), (list.Count - a.Length).ToString(), mean.ToString("F1"), median.ToString("F1"), a.Min().ToString(), a.Max().ToString(), a.Length < 2 ? "" : Math.Sqrt(a.Sum(x => Math.Pow(x - mean, 2)) / (a.Length - 1)).ToString("F2")));
        }
        Tab(tabs, "Statistik", Grid("Merkmal N Fehlend Mittelwert Median Min Max SD", stats));
        var counts = new List<Row>();
        foreach (string key in new[] { "Monat", "Untersuchung", "Geschlecht", "Personal", "Status", "Produkt", "Hersteller", "Verwendung" })
        {
            var src = key is "Produkt" or "Hersteller" or "Verwendung" ? dev : list;
            foreach (var group in src.GroupBy(x => key == "Monat" ? Date(x.V("Datum"))?.ToString("yyyy-MM") ?? "" : x.V(key)).OrderByDescending(x => x.Count()))
            {
                var pct = group.Count() * 100.0 / src.Count; counts.Add(Row.Of("Merkmal Gruppe N Anteil Verteilung", key, group.Key == "" ? "(fehlt)" : group.Key, group.Count().ToString(), pct.ToString("F1") + " %", new string('▰', Math.Max(1, (int)Math.Round(pct / 5)))));
            }
        }
        var bars = Grid("Merkmal Gruppe N Anteil Verteilung", counts); bars.Columns["Verteilung"].DefaultCellStyle.ForeColor = blue; bars.Columns["Verteilung"].MinimumWidth = P(285); Tab(tabs, "Verteilungen", bars);
        var queries = Standard("Abfrage", "Name Filter", state["Abfrage"], () => new());
        RowMenu(queries, "Abfrage laden", r => { filter = r.V("Filter"); Render(); }); Tab(tabs, "Gespeicherte Abfragen", queries);
        if (role is "Arzt" or "Admin") Tool("Abfrage speichern", () => { string text = Microsoft.VisualBasic.Interaction.InputBox("Name der Abfrage", "NEOS"); if (text.Trim() != "" && Write(new Change("Abfrage", null, Row.Of("Name Filter", text, search.Text)))) { Apply(); } });
        Tool("Filterhilfe", () => MessageBox.Show("UND mit ;    ODER mit |    Teiltext mit :    Exakt mit =\n\nAlter>=60; Geschlecht=w; Device.Produkt:Demo\nDatum>=01.01.2026; Team.Rolle=Assistenz\nWert.Feld=NIHSS; Wert.Wert>=6\n\nDevice.Produkt!=A schließt jeden Eingriff mit Produkt A aus.\nDevice.Produkt=A;Device2.Produkt=B erfordert zwei Zeilen.\n!Begriff schließt einen Suchbegriff aus. Alle Geräte der Treffer werden angezeigt.", "Filter"));
        string Avg(string k) { var a = list.Select(r => int.TryParse(r.V(k), out int n) ? (double?)n : null).Average(); return a?.ToString("F1") ?? "–"; }
        var strip = new TableLayoutPanel { Dock = DockStyle.Top, Height = P(80), ColumnCount = 5, RowCount = 1 };
        foreach (var t in new[] { list.Count + "   Interventionen", list.Select(r => r.V("patientId")).Distinct().Count() + "   Patienten", "Ø " + Avg("Alter") + "   Jahre", "Ø " + Avg("IstMin") + "   Min.", dev.Count + "   Device-Zeilen" })
        {
            strip.ColumnStyles.Add(new(SizeType.Percent, 20)); var l = LabelOf(t, 0, 0, 140, 60, navy, 11, true); l.Dock = DockStyle.Fill; l.BackColor = Color.White; l.TextAlign = ContentAlignment.MiddleCenter; l.Margin = new(P(4), P(8), P(4), P(8)); strip.Controls.Add(l);
        }
        body.Controls.Add(strip);
        var charts = Charts(list, dev); body.Controls.Add(charts); Tool("Diagramme", () => charts.Visible = !charts.Visible);
        Status("Alle Zeiträume   ·   UND mit ;    ODER mit |    Beispiel   Alter>=60; Device.Produkt:Demo    ·   Rechtsklick zum Laden gespeicherter Abfragen");
    }
}
