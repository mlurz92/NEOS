partial class MainWindow
{
    bool FitsFilter(Row r) => parsed.Test(r, Array.Empty<Row>());
    Row Blank(string area) => Row.Of("Datum Bereich Status Art Minuten", Day(day), area, "Geplant", area.StartsWith("DSA") ? "Intervention" : "Diagnostik", "30");
    IEnumerable<Row> Selected(bool all = false)
    {
        var list = visits.Where(r => all || (week ? Date(r.V("Datum")) >= Monday && Date(r.V("Datum")) < Monday.AddDays(7) : r.V("Datum") == Day(day))).ToList();
        Schedule.Mark(visits, state["Team"]);
        return list.Where(FitsFilter).OrderBy(x => Date(x.V("Datum"))).ThenBy(x => x.V("Zeit"));
    }
    DataGridView VisitGrid(IEnumerable<Row> items, string area, bool small = false)
    {
        var g = Grid(small ? Basic : Full, items, VisitEdit, () => { var r = Blank(area); if (page == 3) r["Art"] = "Intervention"; return r; }, "Aufklärung Alter", small);
        if (!Policy.Limited(role)) RowMenu(g, "Devices, Team und Zusatzfelder", Details);
        if (role != "Lesen")
        {
            RowMenu(g, "Aufklärung planen", AddConsent);
            RowMenu(g, "Termin verschieben …", r => MoveOrCopy(r, false));
            RowMenu(g, "Termin kopieren …", r => MoveOrCopy(r, true));
            if (!Policy.Limited(role)) RowMenu(g, "Termin löschen", r => { if (Confirm("Termin löschen? Zugeordnete Details verhindern das Löschen.") && Write(new Change("Termin", r, null))) Render(); });
        }
        return g;
    }
    void AddConsent(Row visit)
    {
        if (state["Gespräch"].Any(x => x.V("terminId") == visit.Id)) { MessageBox.Show("Aufklärung ist bereits verknüpft."); return; }
        if (Write(new Change("Gespräch", null, Row.Of("terminId Datum Zeit Status", visit.Id, visit.V("Datum"), visit.V("Zeit"), "Offen")))) { day = Date(visit.V("Datum")) ?? day; Go(5); }
    }
    DataGridView Consents(bool compact)
    {
        bool Matches(Row visit, Row consent)
        {
            if (filter == "") return true;
            var projection = new Row(visit);
            foreach (var pair in consent) projection[pair.Key] = pair.Value;
            return FitsFilter(projection);
        }
        var rows = from c in state["Gespräch"] join v in visits on c.V("terminId") equals v.Id where c.V("Datum") == Day(day) && Matches(v, c) orderby c.V("Zeit") select new Row(c) { ["Patient"] = v.V("Patient"), ["Station"] = v.V("Station"), ["Bereich"] = v.V("Bereich"), ["Untersuchung"] = v.V("Untersuchung") };
        var g = Grid(compact ? Consent[6..] : Consent, rows, (r, k, v) => Upsert("Gespräch", r, k, v), null, "Patient Station Bereich Untersuchung", compact);
        if (!Policy.Limited(role)) RowMenu(g, "Aufklärung löschen", r => { if (Confirm("Aufklärung entfernen?") && Write(new Change("Gespräch", r, null))) Render(); }); return g;
    }
    void PickConsent()
    {
        using var f = Dialog("Aufklärung · Termin doppelt anklicken"); var g = Grid("Datum Zeit Patient Fallnummer Bereich Untersuchung", visits.Where(x => x.V("Aufklärung") == "Fehlt").OrderBy(x => Math.Abs(((Date(x.V("Datum")) ?? day) - day).Days)));
        g.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) { var r = Current(g); f.Close(); AddConsent(r); } }; f.Controls.Add(g); f.ShowDialog(this); grids.Remove(g);
    }
    void Overview()
    {
        var areas = Names("Bereich").ToList(); var selected = Selected().ToList();
        areas.AddRange(selected.Select(r => r.V("Bereich")).Except(areas).ToArray());
        int columns = ClientSize.Width < P(1240) ? 1 : 2; int rows = (areas.Count + columns) / columns; var scroll = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = columns, RowCount = rows };
        for (int i = 0; i < columns; i++) layout.ColumnStyles.Add(new(SizeType.Percent, 100f / columns));
        for (int i = 0; i < rows; i++) layout.RowStyles.Add(new(SizeType.Percent, 100f / rows));
        void Arrange()
        {
            int next = scroll.ClientSize.Width >= P(1030) ? 2 : 1;
            if (next != columns && layout.Controls.Count == areas.Count + 1)
            {
                layout.SuspendLayout();
                columns = next;
                rows = (areas.Count + columns) / columns;
                var cards = layout.Controls.Cast<Control>().ToArray();
                layout.Controls.Clear();
                layout.ColumnStyles.Clear(); layout.RowStyles.Clear();
                layout.ColumnCount = columns; layout.RowCount = rows;
                for (int j = 0; j < columns; j++) layout.ColumnStyles.Add(new(SizeType.Percent, 100f / columns));
                for (int j = 0; j < rows; j++) layout.RowStyles.Add(new(SizeType.Percent, 100f / rows));
                for (int j = 0; j < cards.Length; j++)
                {
                    layout.Controls.Add(cards[j], j % columns, j / columns);
                    layout.SetColumnSpan(cards[j], j == areas.Count && j % columns == 0 ? columns : 1);
                }
                layout.ResumeLayout(true);
            }
            layout.Height = Math.Max(scroll.ClientSize.Height, rows * P(245));
        }
        scroll.Resize += (s, e) => Arrange();
        for (int i = 0; i <= areas.Count; i++)
        {
            bool consent = i == areas.Count; string name = consent ? "Aufklärungen" : areas[i]; var g = consent ? Consents(true) : VisitGrid(selected.Where(r => r.V("Bereich") == name), name, true);
            var card = Card(name + "    ·    " + (g.RowCount - (!consent && role != "Lesen" ? 1 : 0)), g, consent ? PickConsent : () => New(g)); layout.Controls.Add(card, i % columns, i / columns);
            if (columns == 2 && consent && i % 2 == 0) layout.SetColumnSpan(card, 2);
        }
        scroll.Controls.Add(layout); body.Controls.Add(scroll); Arrange();
        if (Program.Local && visits.Count == 0 && role == "Admin") Tool("Fiktive Testdaten laden", Seed, true);
        Status($"{selected.Count} Termine    ·    {selected.Count(x => x.V("Konflikt") != "")} mit Überschneidung    ·    Rechtsklick für Details");
    }
    void Seed() { if (Program.Local && Confirm("12 fiktive Termine am gewählten Datum anlegen?") && Write(Demo(day).ToArray())) Render(); }
    void ListPage()
    {
        if (page == 5) { var c = Consents(false); ConfigureColumns(c); body.Controls.Add(Card("Aufklärungen   ·   " + Day(day), c, PickConsent)); return; }
        var items = Selected(page == 3).Where(x => page != 3 || x.V("Art") == "Intervention").ToList();
        var g = VisitGrid(items, Names("Bereich").FirstOrDefault() ?? "");
        body.Controls.Add(Card((page == 3 ? "Interventionen   ·   alle Termine" : week ? "Patientenwoche   ·   KW " + ISOWeek.GetWeekOfYear(day) : "Tagesplanung   ·   " + Day(day)) + "    /    " + items.Count, g, () => New(g)));
        ConfigureColumns(g); if (page == 3) InterventionFooter(items);
        if (!Policy.Limited(role)) Tool("Details", () => { if (Current(g) is Row r && r.Id != "") Details(r); else Status("Termin auswählen."); });
        Status(string.Join("     •     ", items.GroupBy(x => x.V("Status")).Select(x => x.Key + "  " + x.Count())));
    }
    Form Dialog(string title) => new() { Text = title, StartPosition = FormStartPosition.CenterParent, Size = new(P(1040), P(530)), Font = Font, Icon = Icon, BackColor = pale, Padding = new(P(10)) };
    void Details(Row r)
    {
        using var f = Dialog(r.V("Patient") + "    ·    " + r.V("Untersuchung") + "    /    " + r.V("Datum"));
        var tabs = new TabControl { Dock = DockStyle.Fill }; f.Controls.Add(tabs); var old = active;
        foreach (var (table, fields, title) in new[] { ("Device", Devices, "Material / Devices"), ("Team", "Mitarbeiter Rolle", "Beteiligte"), ("Wert", "Feld Wert", "Zusatzfelder") })
        {
            var tab = new TabPage(title); tabs.TabPages.Add(tab); var rows = state[table].Where(x => x.V("terminId") == r.Id);
            var g = role == "Planung" ? Grid(fields, rows) : Standard(table, fields, rows, () => Row.Of("terminId Anzahl", r.Id, "1")); tab.Controls.Add(g);
        }
        f.ShowDialog(this); active = old; Render();
    }
    void Patients()
    {
        var split = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 }; split.RowStyles.Add(new(SizeType.Percent, 48)); split.RowStyles.Add(new(SizeType.Percent, 52));
        var matching = filter == "" ? new HashSet<string>() : visits.Where(FitsFilter).Select(x => x.V("patientId")).ToHashSet(); var g = Standard("Patient", "Patient Geburt Geschlecht PID Notiz", state["Patient"].Where(p => FitsFilter(p) || matching.Contains(p.Id)), () => new());
        var lower = new Panel { Dock = DockStyle.Fill }; split.Controls.Add(Card("Patienten", g, () => New(g))); split.Controls.Add(lower); body.Controls.Add(split);
        void History()
        {
            grids.RemoveAll(x => x.IsDisposed); Clear(lower); var p = Current(g); if (p == null || p.Id == "") return;
            var h = Grid("Datum Zeit Fallnummer Station Diagnose Untersuchung Bereich Status Aufklärung Alter", visits.Where(v => v.V("patientId") == p.Id));
            if (!Policy.Limited(role)) RowMenu(h, "Material und Team", Details);
            if (role != "Lesen") RowMenu(h, "Weiterer Termin im selben Fall", v => { var r = Blank(Names("Bereich").FirstOrDefault() ?? ""); r["fallId"] = v.V("fallId"); if (Write(new Change("Termin", null, r))) Go(1); });
            lower.Controls.Add(Card("Historie   ·   " + p.V("Patient") + "   /   + neuer Fall am " + Day(day), h, () => { var r = Blank(Names("Bereich").FirstOrDefault() ?? ""); r["patientId"] = p.Id; if (VisitEdit(r, "Status", "Geplant")) Go(1); }));
        }
        string shown = null;
        void SyncHistory() { if (g.IsDisposed || lower.IsDisposed || !g.IsHandleCreated) return; string id = Current(g)?.Id; if (shown == id) return; shown = id; History(); }
        g.SelectionChanged += (s, e) => SyncHistory(); g.HandleCreated += (s, e) => BeginInvoke(SyncHistory); g.CellEndEdit += (s, e) => BeginInvoke(SyncHistory);
        if (g.Rows.Count > 0) { g.CurrentCell = g[0, 0]; History(); }
    }
    void Tasks()
    {
        var g = Standard("Aufgabe", "Aufgabe Beschreibung Personal Priorität Erstellt Frist Status Wiedervorlage Bemerkung Erledigt", state["Aufgabe"].Where(FitsFilter), () => Row.Of("Erstellt Priorität Status", Day(DateTime.Today), "Normal", "Offen"));
        if (role != "Lesen") RowMenu(g, "Serie anlegen …", RepeatTask);
        body.Controls.Add(Card("Aufgaben     ·     " + state["Aufgabe"].Count(x => x.V("Status") != "Erledigt" && Date(x.V("Frist")) < DateTime.Today) + " überfällig", g, () => New(g)));
    }
}
