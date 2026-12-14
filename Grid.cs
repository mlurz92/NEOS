partial class MainWindow
{
    bool synchronizing;
    const string Basic = "Zeit Patient Station Status ITN Untersuchung Personal";
    const string Full = "Datum Zeit Patient Geburt Station Status Untersuchung Bereich Personal ITN Minuten Aufklärung Fallnummer IstMin Art Dringlichkeit Diagnose Indikation Anästhesie Materialbedarf Bemerkung Erfolg Komplikationen Ergebnis FollowUp PID Geschlecht Alter";
    const string Consent = "Datum Zeit Patient Station Untersuchung Bereich Arzt Status Bemerkung";
    const string Devices = "Produkt Hersteller Kategorie Modell Durchmesser Länge Innen Außen Größe Anzahl REF LOT UDI Beschichtung Material Generation Implantiert Verwendung Bemerkung";
    static string[] PatientFields = "Patient Geburt Geschlecht PID Notiz".Split();
    static string[] CaseFields = "Fallnummer Station Diagnose".Split();
    static Row Current(DataGridView g) => g.CurrentRow?.Tag as Row;
    Color Tint(string hex, Color fallback) { try { if (hex.Length == 6) return C(hex); } catch { } return fallback; }
    string[] Choices(string k) => k switch
    {
        "Geschlecht" => new[] { "w", "m", "d", "unbekannt" },
        "ITN" or "Inaktiv" or "Implantiert" => new[] { "Ja", "Nein" },
        "Art" => new[] { "Diagnostik", "Intervention", "Kontrolle", "Notfall" },
        "Priorität" => new[] { "Hoch", "Normal", "Niedrig" },
        "Dringlichkeit" => new[] { "Elektiv", "Dringend", "Notfall" },
        "Arzt" or "Mitarbeiter" => Names("Personal"),
        "Name" or "Gruppe" => Array.Empty<string>(),
        _ => Names(k)
    };
    class Sheet : DataGridView { public Sheet() { DoubleBuffered = true; } }
    DataGridView Grid(string fields, IEnumerable<Row> rows, Func<Row, string, string, bool> edit = null, Func<Row> fresh = null, string locked = "", bool compact = false)
    {
        var g = new Sheet { Dock = DockStyle.Fill, BackgroundColor = Color.White, BorderStyle = BorderStyle.None, RowHeadersVisible = false, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, ColumnHeadersHeight = P(34), EnableHeadersVisualStyles = false, GridColor = C("d5e5f1"), CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal, ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None, SelectionMode = DataGridViewSelectionMode.CellSelect, EditMode = DataGridViewEditMode.EditOnEnter, ClipboardCopyMode = Program.Local ? DataGridViewClipboardCopyMode.EnableWithoutHeaderText : DataGridViewClipboardCopyMode.Disable, Font = F(compact ? 9 : 9.5f) };
        g.ColumnHeadersDefaultCellStyle = new() { BackColor = C("deeffe"), ForeColor = navy, Font = F(9, true), SelectionBackColor = pale, Padding = new(P(3), 0, 0, 0) };
        g.DefaultCellStyle = new() { ForeColor = ink, BackColor = Color.White, SelectionBackColor = C("c0e4fc"), SelectionForeColor = navy, Padding = new(P(3), 0, 0, 0), WrapMode = DataGridViewTriState.True };
        g.AlternatingRowsDefaultCellStyle.BackColor = C("f4f9fd"); g.RowTemplate.Height = P(32); g.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.DisplayedCellsExceptHeaders;
        bool writable = role != "Lesen" && edit != null;
        foreach (var k in fields.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            bool ro = !writable || locked.Split().Contains(k) || Policy.Limited(role) && Policy.Sensitive(k); var choices = ro ? Array.Empty<string>() : Choices(k);
            DataGridViewColumn col = choices.Length > 0 ? new DataGridViewComboBoxColumn { FlatStyle = FlatStyle.Flat, DisplayStyle = DataGridViewComboBoxDisplayStyle.Nothing } : new DataGridViewTextBoxColumn();
            if (col is DataGridViewComboBoxColumn cb) cb.Items.AddRange(choices.Prepend("").Distinct().ToArray());
            int w = k switch { "Zeit" or "ITN" or "Alter" or "id" or "Anzahl" => 58, "Datum" or "Geburt" or "Frist" => 104, "Patient" or "Untersuchung" or "Name" or "Aufgabe" or "Produkt" => 167, "Bemerkung" or "Beschreibung" or "Filter" or "Details" or "Vorher" or "Nachher" => 230, _ => 114 };
            col.Name = k; col.HeaderText = k; col.ReadOnly = ro; col.SortMode = DataGridViewColumnSortMode.Automatic; col.MinimumWidth = P(compact ? Math.Max(43, (int)(w * .61)) : w); col.Width = P(w); col.FillWeight = w; col.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; g.Columns.Add(col);
        }
        bool busy = true;
        void Append(Row r)
        {
            var line = g.Rows[g.Rows.Add()]; line.Tag = r; line.MinimumHeight = P(31);
            foreach (DataGridViewColumn c in g.Columns)
            {
                var k = c.Name; var v = r.V(k); var cell = line.Cells[k];
                if (c is DataGridViewComboBoxColumn && cell is DataGridViewComboBoxCell combo && !combo.Items.Contains(v)) combo.Items.Add(v);
                cell.Value = v;
                if (r.ContainsKey("fallId") && Policy.Locked(r, k, role)) cell.ReadOnly = true;
                if (k is "Status" or "Station" or "Priorität" or "Aufklärung")
                {
                    string color = Master(k == "Aufklärung" ? "Status" : k).FirstOrDefault(x => x.V("Name") == v)?.V("Farbe") ?? "";
                    cell.Style.BackColor = Tint(color, v is "Hoch" or "Fehlt" ? C("ffdfdb") : Color.White);
                }
                if (k == "Frist" && Date(v) < DateTime.Today && r.V("Status") != "Erledigt") cell.Style.BackColor = C("ffcdc9");
                if (k == "Zeit" && r.V("Konflikt") != "") { cell.Style.BackColor = C("ffc6bd"); cell.ToolTipText = r.V("Konflikt"); }
            }
        }
        var entries = rows.ToList();
        if (entries.Count > 0)
        {
            g.SuspendLayout();
            try { foreach (var r in entries) Append(r); } finally { g.ResumeLayout(); }
        }
        if (fresh != null && writable) Append(fresh()); busy = false;
        g.Enter += (s, e) => active = g;
        g.CellMouseDown += (s, e) => { if (e.Button == MouseButtons.Right && e.RowIndex >= 0 && e.ColumnIndex >= 0) g.CurrentCell = g[e.ColumnIndex, e.RowIndex]; };
        g.CurrentCellDirtyStateChanged += (s, e) => { if (!busy && g.IsCurrentCellDirty && g.CurrentCell is DataGridViewComboBoxCell) g.CommitEdit(DataGridViewDataErrorContexts.Commit); };
        g.CellValueChanged += (s, e) =>
        {
            if (synchronizing || busy || !writable || e.RowIndex < 0 || e.ColumnIndex < 0) return;
            var line = g.Rows[e.RowIndex]; if (line.Tag is not Row r) return;
            var cell = line.Cells[e.ColumnIndex]; string key = cell.OwningColumn.Name, v = cell.Value?.ToString()?.Trim() ?? "", old = r.V(key);
            if (key is "PID" or "Fallnummer") v = v.Normalize().ToUpperInvariant(); if (old == v) return;
            busy = true; try
            {
                if (key is "Datum" or "Geburt" or "Frist" or "Wiedervorlage" or "Erstellt" or "Erledigt" && v != "") v = Date(v) is DateTime d ? Day(d) : throw new Exception("Datum als TT.MM.JJJJ eingeben.");
                if (key == "Zeit" && v != "") v = TimeOnly.TryParse(v, out var time) ? time.ToString("HH:mm") : throw new Exception("Zeit als HH:mm eingeben.");
                if (key is "Minuten" or "IstMin" or "Anzahl" && v != "" && (!int.TryParse(v, out var n) || n < 1)) throw new Exception("Positive ganze Zahl erforderlich.");
                bool empty = r.Id == ""; if (!edit(r, key, v)) { cell.Value = old; return; }
                r[key] = v; cell.Value = v;
                if (r.ContainsKey("fallId") && r.Id != "" && r.ContainsKey("patientId"))
                {
                    var lookup = visits.ToDictionary(x => x.Id);
                    synchronizing = true;
                    try
                    {
                        foreach (var grid in grids.Where(x => !x.IsDisposed && x.Columns.Contains("Patient") && x.Columns.Contains("Zeit")))
                            foreach (DataGridViewRow linked in grid.Rows)
                            {
                                if (linked.Tag is not Row current || current.Id == "") continue;
                                bool consent = current.ContainsKey("terminId");
                                if (!lookup.TryGetValue(consent ? current.V("terminId") : current.Id, out var source)) continue;
                                foreach (var pair in source)
                                {
                                    if (consent && pair.Key is not ("Patient" or "Station" or "Bereich" or "Untersuchung")) continue;
                                    current[pair.Key] = pair.Value;
                                    if (!grid.Columns.Contains(pair.Key)) continue;
                                    var target = linked.Cells[pair.Key];
                                    if (target.Value?.ToString() == pair.Value) continue;
                                    if (target is DataGridViewComboBoxCell cb && !cb.Items.Contains(pair.Value)) cb.Items.Add(pair.Value);
                                    target.Value = pair.Value;
                                    if (pair.Key == "Station") target.Style.BackColor = Tint(Master("Station").FirstOrDefault(x => x.V("Name") == pair.Value)?.V("Farbe") ?? "", Color.White);
                                }
                            }
                    }
                    finally { synchronizing = false; }
                }
                if (key == "Status" && r.ContainsKey("fallId")) foreach (DataGridViewCell c in line.Cells)
                    if (Policy.Locked(r, c.OwningColumn.Name, role)) c.ReadOnly = true;
                if (key is "Status" or "Station") cell.Style.BackColor = Tint(Master(key).FirstOrDefault(x => x.V("Name") == v)?.V("Farbe") ?? "", Color.White);
                if (page == 7 && r.ContainsKey("Zeile"))
                {
                    line.Cells["Σ"].Value = r.Count(x => Date(x.Key) != null && x.Value is not ("" or "Frei" or "Krank" or "Urlaub")).ToString();
                    cell.Style.BackColor = Tint(Master("Dienst").FirstOrDefault(x => x.V("Name") == v)?.V("Farbe") ?? "", Color.White);
                }
                if (empty && fresh != null && r.Id != "") Append(fresh());
                if (r.ContainsKey("fallId") && key is "Datum" or "Bereich" or "Zeit" or "Minuten" or "Personal" or "Status")
                {
                    Schedule.Mark(visits, state["Team"]);
                    var now = visits.ToDictionary(x => x.Id);
                    foreach (var existing in grids.Where(x => !x.IsDisposed && x.Columns.Contains("Zeit")))
                    {
                        foreach (DataGridViewRow l in existing.Rows)
                        {
                            if (l.Tag is not Row current || !current.ContainsKey("fallId") || !now.TryGetValue(current.Id, out var src)) continue;
                            l.Cells["Zeit"].Style.BackColor = src.V("Konflikt") == "" ? Color.Empty : C("ffc6bd");
                            l.Cells["Zeit"].ToolTipText = src.V("Konflikt");
                        }
                    }
                    if (now.TryGetValue(r.Id, out var selected) && selected.V("Konflikt") != "") Status("Gespeichert   ·   " + selected.V("Konflikt"));
                }
            }
            catch (Exception ex) { cell.Value = old; Program.Error(ex); }
            finally { busy = false; }
        };
        g.KeyDown += (s, e) =>
        {
            if (page is 6 or 7 && e.Control && e.KeyCode == Keys.V && !g.IsCurrentCellInEditMode) { e.SuppressKeyPress = true; Status("Für mehrere Zellen „Bereich einfügen“ verwenden."); return; }
            if (e.Control && e.KeyCode == Keys.V && g.CurrentCell != null && !g.IsCurrentCellInEditMode)
            {
                e.SuppressKeyPress = true; int y = g.CurrentCell.RowIndex; foreach (var row in Clipboard.GetText().TrimEnd('\r', '\n').Split('\n')) { int x = g.CurrentCell.ColumnIndex; if (y >= g.RowCount) break; foreach (var v in row.TrimEnd('\r').Split('\t')) { if (x >= g.ColumnCount) break; var c = g[x++, y]; if (!c.ReadOnly) c.Value = v; } y++; }
            }
        };
        if (grids.Count == 0) active = g; grids.Add(g); return g;
    }
    void RowMenu(DataGridView g, string title, Action<Row> action)
    {
        g.ContextMenuStrip ??= new(); g.ContextMenuStrip.Items.Add(title, null, (s, e) => { g.EndEdit(); var r = Current(g); if (r != null && r.Id != "") action(r); else Status("Zuerst einen gespeicherten Eintrag auswählen."); });
    }
    bool Upsert(string table, Row r, string key, string v)
    {
        Row next = new(r.Id == "" ? r : state.Find(table, r.Id)) { [key] = v };
        if (!Save(new() { new(table, r.Id == "" ? null : r, next) }, out var ids)) return false;
        r["id"] = ids[0]; return true;
    }
    DataGridView Standard(string table, string fields, IEnumerable<Row> rows, Func<Row> fresh, string locked = "")
    {
        var g = Grid(fields, rows, (r, k, v) => Upsert(table, r, k, v), fresh, locked);
        if (table != "Patient" && role != "Lesen") RowMenu(g, "Eintrag löschen", r => { if (Confirm("Eintrag endgültig löschen?") && Write(new Change(table, r, null))) { if (g.FindForm() == this) Render(); else g.Rows.Remove(g.CurrentRow); } }); return g;
    }
    void New(DataGridView g)
    {
        if (g.Rows.Count == 0) return;
        var target = g.Rows.Cast<DataGridViewRow>().FirstOrDefault(x => x.Tag is Row row && row.Id == ""); if (target == null) return; var cell = g.Columns.Contains("Patient") && !g.Columns["Patient"].ReadOnly ? target.Cells["Patient"] : target.Cells.Cast<DataGridViewCell>().FirstOrDefault(x => !x.ReadOnly);
        if (cell != null) { g.Focus(); g.CurrentCell = cell; g.BeginEdit(true); }
    }
    bool VisitEdit(Row r, string k, string v)
    {
        if (r.Id != "")
        {
            string table = PatientFields.Contains(k) ? "Patient" : CaseFields.Contains(k) ? "Fall" : "Termin";
            var item = state.Find(table, table == "Patient" ? r.V("patientId") : table == "Fall" ? r.V("fallId") : r.Id);
            if (item.Id == "") return false;
            if (k is "Fallnummer" or "PID" && item.V(k) != "") throw new InvalidOperationException("Bestehende Kennungen dürfen nicht überschrieben werden.");
            if (k is "Patient" or "Geburt" && item.V(k) != "" && !Confirm("Diese Änderung gilt für alle Fälle dieser Person. Identität geprüft?")) return false;
            if (!Upsert(table, item, k, v)) return false;
            return true;
        }
        var next = new Row(r) { [k] = v }; var changes = new List<Change>();
        var existing = state["Fall"].FirstOrDefault(x => k == "Fallnummer" && v != "" && x.V(k) == v);
        if (existing != null)
        {
            var person = state.Find("Patient", existing.V("patientId"));
            if (!Confirm("Neuer Termin für " + person.V("Patient") + " · " + person.V("Geburt") + " · Fall " + v + "?")) return false;
            next["fallId"] = existing.Id;
        }
        if (next.V("fallId") == "")
        {
            if (k == "Patient" && state["Patient"].Any(x => x.V(k).Equals(v, StringComparison.OrdinalIgnoreCase)) && !Confirm("Name bereits vorhanden. Neue Person anlegen? Für vorhandene Personen über Patienten planen.")) return false;
            if (next.V("patientId") == "" && next.V("Patient") == "") throw new InvalidOperationException("Zuerst den Patienten oder eine bestehende Fallnummer eingeben."); if (next.V("patientId") == "") { changes.Add(new("Patient", null, next)); next["patientId"] = "$ref:0"; }
            next["fallId"] = "$ref:" + changes.Count; changes.Add(new("Fall", null, next));
        }
        changes.Add(new("Termin", null, next));
        if (!Save(changes, out var ids)) return false; r["id"] = ids.Last(); return RefreshRow(r);
    }
    bool RefreshRow(Row r) { foreach (var pair in visits.Single(x => x.Id == r.Id)) r[pair.Key] = pair.Value; return true; }
}
