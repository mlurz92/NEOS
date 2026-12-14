partial class MainWindow
{
    readonly Dictionary<int, HashSet<string>> hidden = new();
    readonly Dictionary<string, Row> lastCells = new();
    void ConfigureColumns(DataGridView grid)
    {
        if (!hidden.TryGetValue(page, out var keys)) hidden[page] = keys = new();
        foreach (DataGridViewColumn column in grid.Columns) column.Visible = !keys.Contains(column.Name);
        grid.AllowUserToOrderColumns = true;
        Tool("Spalten", () =>
        {
            using var f = Dialog("Spalten auswählen"); f.ClientSize = new(P(455), P(488));
            var list = new CheckedListBox { CheckOnClick = true, MultiColumn = true, ColumnWidth = P(210), Bounds = new(P(8), P(12), P(432), P(405)), Font = F(10) };
            foreach (DataGridViewColumn c in grid.Columns) list.Items.Add(c.Name, c.Visible);
            var apply = ButtonOf("Übernehmen", () => f.DialogResult = DialogResult.OK, true); apply.Location = new(P(15), P(431));
            var all = ButtonOf("Alle anzeigen", () => { for (int i = 0; i < list.Items.Count; i++) list.SetItemChecked(i, true); }); all.Location = new(P(160), P(431));
            f.Controls.AddRange(new Control[] { list, apply, all }); if (f.ShowDialog(this) != DialogResult.OK) return;
            keys.Clear();
            foreach (DataGridViewColumn c in grid.Columns) if (!list.GetItemChecked(c.Index) && c.Name is not ("Patient" or "Datum" or "Zeit")) keys.Add(c.Name);
            Render();
        });
    }
    void MoveOrCopy(Row row, bool copy)
    {
        using var f = Dialog(copy ? "Termin kopieren" : "Termin verschieben");
        f.ClientSize = new(P(522), P(208));
        var heading = LabelOf(row.V("Patient") + "    ·    " + row.V("Geburt") + "    ·    " + row.V("Fallnummer"), 18, 8, 479, 31, navy, 11, true);
        var date = new DateTimePicker { Format = DateTimePickerFormat.Short, Value = Date(row.V("Datum")) ?? day, Bounds = new(P(18), P(87), P(147), P(30)) };
        var time = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Value = DateTime.Today + (TimeOnly.TryParse(row.V("Zeit"), out var t) ? t : new TimeOnly(8, 0)).ToTimeSpan(), Bounds = new(P(180), P(87), P(98), P(30)) };
        var area = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new(P(295), P(87), P(193), P(31)) };
        area.Items.AddRange(Names("Bereich")); area.SelectedItem = row.V("Bereich");
        var ok = ButtonOf(copy ? "Kopie anlegen" : "Verschieben", () => { if (area.SelectedItem != null) f.DialogResult = DialogResult.OK; }, true); ok.Location = new(P(18), P(147));
        f.Controls.AddRange(new Control[] { heading, LabelOf("Zieldatum", 18, 51, 150, 29, ink), LabelOf("Uhrzeit", 180, 51, 102, 29, ink), LabelOf("Arbeitsbereich", 295, 51, 195, 29, ink), date, time, area, ok });
        if (f.ShowDialog(this) != DialogResult.OK) return;
        var old = state.Find("Termin", row.Id);
        if (!copy && old.V("Status") is "Läuft" or "Erledigt") { MessageBox.Show("Laufende oder abgeschlossene Termine sind für diese Aktion gesperrt."); return; }
        var next = new Row(old) { ["Datum"] = Day(date.Value), ["Zeit"] = time.Value.ToString("HH:mm"), ["Bereich"] = area.Text };
        if (copy)
        {
            foreach (var k in new[] { "id", "IstMin", "Erfolg", "Komplikationen", "Ergebnis", "FollowUp", "Bemerkung" }) next.Remove(k);
            next["Status"] = "Geplant";
        }
        var preview = new Row(next) { ["patientId"] = row.V("patientId") };
        var test = visits.Where(v => copy || v.Id != row.Id).Select(x => new Row(x)).Append(preview);
        Schedule.Mark(test, state["Team"]);
        if (preview.V("Konflikt") != "" && !Confirm(preview.V("Konflikt") + ". Trotzdem eintragen?")) return;
        if (!copy && state["Gespräch"].Any(c => c.V("terminId") == row.Id) && !Confirm("Das verknüpfte Gespräch behält seinen bisherigen Zeitpunkt. Fortfahren?")) return;
        if (Write(new Change("Termin", copy ? null : old, next))) { day = date.Value.Date; Go(1); }
    }
    void MatrixClipboard(DataGridView g, string type)
    {
        string scope = type + "-" + g.Columns[g.Columns.Count - 1].Name;
        bool ApplyCells(Dictionary<(string line, string date), string> cells, bool undo)
        {
            var changes = new List<Change>(); var reverse = new Row(); int overwritten = 0;
            foreach (var ((line, date), v) in cells)
            {
                var old = state["Plan"].SingleOrDefault(x => x.V("Typ") == type && x.V("Datum") == date && x.V("Zeile") == line);
                if ((old?.V("Inhalt") ?? "") == v) continue;
                if (old?.V("Inhalt").Length > 0) overwritten++;
                reverse[JsonSerializer.Serialize(new[] { line, date })] = old?.V("Inhalt") ?? "";
                changes.Add(new("Plan", old, Row.Of("Typ Datum Zeile Inhalt", type, date, line, v)));
            }
            if (changes.Count == 0) return false;
            if (!Confirm($"{changes.Count} Zellen ändern, davon {overwritten} belegt?")) return false;
            if (!Write(changes.ToArray())) return false;
            lastCells.Clear(); if (!undo) lastCells[scope + "-" + revision] = reverse; Render(); return true;
        }
        if (lastCells.TryGetValue(scope + "-" + revision, out var reverse))
        {
            Tool("Einfügen rückgängig", () => ApplyCells(reverse.ToDictionary(x => { var a = JsonSerializer.Deserialize<string[]>(x.Key); return (a[0], a[1]); }, x => x.Value), true));
        }
        Tool("Bereich einfügen", () =>
        {
            if (g.CurrentCell == null || g.CurrentCell.ReadOnly) { MessageBox.Show("Erste Zielzelle auswählen."); return; }
            var values = Clipboard.GetText().TrimEnd('\r', '\n').Split('\n');
            var cells = new Dictionary<(string, string), string>();
            int y = g.CurrentCell.RowIndex;
            foreach (var line in values)
            {
                int x = g.CurrentCell.ColumnIndex;
                foreach (var value in line.TrimEnd('\r').Split('\t'))
                {
                    if (x >= g.ColumnCount || y >= g.RowCount || g[x, y].ReadOnly) { MessageBox.Show("Zielbereich ist zu klein. Keine Zellen geändert."); return; }
                    cells[(((Row)g.Rows[y].Tag)["Zeile"], g.Columns[x++].Name)] = value.Trim();
                }
                y++;
            }
            ApplyCells(cells, false);
        });
    }
}
