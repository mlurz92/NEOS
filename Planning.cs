partial class MainWindow
{
    bool FitsFilter(Row r) => Fits(r, Array.Empty<Row>(), filter);
    Row Blank(string area) => Row.Of("Datum Bereich Status Art Minuten", Day(day), area, "Geplant", area.StartsWith("DSA") ? "Intervention" : "Diagnostik", "30");
    IEnumerable<Row> Selected(bool all = false)
    {
        var list = visits.Where(r => all || (week ? Date(r.V("Datum")) >= Monday && Date(r.V("Datum")) < Monday.AddDays(7) : r.V("Datum") == Day(day))).ToList();
        foreach (var group in list.Where(x => x.V("Status") != "Abgesagt").GroupBy(x => x.V("Datum")))
        {
            foreach (var a in group) foreach (var b in group)
                {
                    if (a == b || !TimeOnly.TryParse(a.V("Zeit"), out var t) || !TimeOnly.TryParse(b.V("Zeit"), out var u)) continue;
                    int Dur(Row x) => int.TryParse(x.V("Minuten"), out int n) ? n : 30;
                    if ((u - t).TotalMinutes >= Dur(a) && (t - u).TotalMinutes >= Dur(b)) continue;
                    if (a.V("Bereich") != "" && a.V("Bereich") == b.V("Bereich") || a.V("Personal") != "" && a.V("Personal") == b.V("Personal") || a.V("patientId") == b.V("patientId")) a["Konflikt"] = "Überschneidung mit " + b.V("Zeit") + " · " + b.V("Bereich");
                }
        }
        return list.Where(FitsFilter);
    }
    DataGridView VisitGrid(IEnumerable<Row> items, string area, bool small = false)
    {
        var g = Grid(small ? Basic : Full, items, VisitEdit, () => { var r = Blank(area); if (page == 3) r["Art"] = "Intervention"; return r; }, "Aufklärung Alter", small);
        Menu(g, "Devices, Team und Zusatzfelder", Details);
        if (role != "Lesen")
        {
            Menu(g, "Aufklärung planen", AddConsent);
            Menu(g, "Termin kopieren", r => { var t = new Row(state.Find("Termin", r.Id)) { ["Status"] = "Geplant", ["IstMin"] = "", ["Ergebnis"] = "", ["Erfolg"] = "", ["Komplikationen"] = "", ["FollowUp"] = "" }; if (Write(new Change("Termin", null, t))) Render(); });
            Menu(g, "Termin löschen", r => { if (Confirm("Termin löschen? Zugeordnete Details verhindern das Löschen.") && Write(new Change("Termin", r, null))) Render(); });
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
        var rows = from c in state["Gespräch"] join v in visits on c.V("terminId") equals v.Id where c.V("Datum") == Day(day) orderby c.V("Zeit") select new Row(c) { ["Patient"] = v.V("Patient"), ["Station"] = v.V("Station"), ["Bereich"] = v.V("Bereich"), ["Untersuchung"] = v.V("Untersuchung") };
        var g = Grid(compact ? Consent[6..] : Consent, rows.Where(FitsFilter), (r, k, v) => Upsert("Gespräch", r, k, v), null, "Patient Station Bereich Untersuchung", compact);
        if (role != "Lesen") Menu(g, "Aufklärung löschen", r => { if (Confirm("Aufklärung entfernen?") && Write(new Change("Gespräch", r, null))) Render(); }); return g;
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
        int rows = (areas.Count + 2) / 2; var scroll = new Panel { AutoScroll = true, Dock = DockStyle.Fill };
        var layout = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, RowCount = rows };
        layout.ColumnStyles.Add(new(SizeType.Percent, 50)); layout.ColumnStyles.Add(new(SizeType.Percent, 50));
        for (int i = 0; i < rows; i++) layout.RowStyles.Add(new(SizeType.Percent, 100f / rows));
        scroll.Resize += (s, e) => layout.Height = Math.Max(scroll.ClientSize.Height, rows * P(226));
        for (int i = 0; i <= areas.Count; i++)
        {
            bool consent = i == areas.Count; string name = consent ? "Aufklärungen" : areas[i]; var g = consent ? Consents(true) : VisitGrid(selected.Where(r => r.V("Bereich") == name), name, true);
            var card = Card(name + "    ·    " + (g.RowCount - (!consent && role != "Lesen" ? 1 : 0)), g, consent ? PickConsent : () => New(g)); layout.Controls.Add(card, i % 2, i / 2);
            if (consent && i % 2 == 0) layout.SetColumnSpan(card, 2);
        }
        scroll.Controls.Add(layout); body.Controls.Add(scroll);
        if (visits.Count == 0 && role == "Admin") Tool("Fiktive Testdaten laden", Seed, true);
        Status($"{selected.Count} Termine    ·    {selected.Count(x => x.V("Konflikt") != "")} mit Überschneidung    ·    Rechtsklick für Details");
    }
    void Seed() { if (Confirm("12 fiktive Termine am gewählten Datum anlegen?") && Write(Demo(day).ToArray())) Render(); }
    void ListPage()
    {
        if (page == 5) { body.Controls.Add(Card("Aufklärungen   ·   " + Day(day), Consents(false), PickConsent)); return; }
        var items = Selected(page == 3).Where(x => page != 3 || x.V("Art") == "Intervention").ToList();
        var g = VisitGrid(items, Names("Bereich").FirstOrDefault() ?? "");
        body.Controls.Add(Card((page == 3 ? "Interventionen   ·   alle Termine" : week ? "Patientenwoche   ·   KW " + ISOWeek.GetWeekOfYear(day) : "Tagesplanung   ·   " + Day(day)) + "    /    " + items.Count, g, () => New(g)));
        Tool("Details", () => { if (Current(g) is Row r && r.Id != "") Details(r); else Status("Termin auswählen."); });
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
        var g = Standard("Patient", "Patient Geburt Geschlecht PID Notiz", state["Patient"].Where(p => FitsFilter(p) || visits.Any(v => v.V("patientId") == p.Id && FitsFilter(v))), () => new());
        var lower = new Panel { Dock = DockStyle.Fill }; split.Controls.Add(Card("Patienten", g, () => New(g))); split.Controls.Add(lower); body.Controls.Add(split);
        void History()
        {
            grids.RemoveAll(x => x.IsDisposed); Clear(lower); var p = Current(g); if (p == null || p.Id == "") return;
            var h = Grid("Datum Zeit Fallnummer Station Diagnose Untersuchung Bereich Status Aufklärung Alter", visits.Where(v => v.V("patientId") == p.Id));
            Menu(h, "Material und Team", Details);
            if (role != "Lesen") Menu(h, "Weiterer Termin im selben Fall", v => { var r = Blank(Names("Bereich").FirstOrDefault() ?? ""); r["fallId"] = v.V("fallId"); if (Write(new Change("Termin", null, r))) Go(1); });
            lower.Controls.Add(Card("Historie   ·   " + p.V("Patient") + "   /   + neuer Fall am " + Day(day), h, () => { var r = Blank(Names("Bereich").FirstOrDefault() ?? ""); r["patientId"] = p.Id; if (VisitEdit(r, "Status", "Geplant")) Go(1); }));
        }
        g.SelectionChanged += (s, e) => { if (!g.IsDisposed && !lower.IsDisposed) History(); }; History();
    }
    void Tasks()
    {
        var g = Standard("Aufgabe", "Aufgabe Beschreibung Personal Priorität Erstellt Frist Status Wiedervorlage Bemerkung Erledigt", state["Aufgabe"].Where(FitsFilter), () => Row.Of("Erstellt Priorität Status", Day(DateTime.Today), "Normal", "Offen"));
        body.Controls.Add(Card("Aufgaben     ·     " + state["Aufgabe"].Count(x => x.V("Status") != "Erledigt" && Date(x.V("Frist")) < DateTime.Today) + " überfällig", g, () => New(g)));
    }
}
