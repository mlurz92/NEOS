partial class MainWindow
{
    void Templates(DataGridView grid, DateTime first)
    {
        var menu = new ContextMenuStrip();
        var saved = state["Muster"].GroupBy(r => r.V("Name")).OrderBy(x => x.Key).ToList();
        menu.Items.Add("Aktuelle Woche als Muster speichern …", null, (s, e) =>
        {
            var name = Microsoft.VisualBasic.Interaction.InputBox("Bezeichnung für die Wochenvorlage", "NEOS · Wochenplan").Trim();
            if (name == "") return;
            if (saved.Any(x => x.Key.Equals(name, StringComparison.OrdinalIgnoreCase))) { MessageBox.Show("Diesen Namen gibt es bereits. Bitte einen anderen Namen wählen."); return; }
            var rows = grid.Rows.Cast<DataGridViewRow>().Select(x => (Row)x.Tag).ToList();
            var changes = new List<Change>();
            foreach (var r in rows) for (int i = 0; i < 5; i++)
            {
                string value = r.V(Day(first.AddDays(i)));
                if (value != "") changes.Add(new("Muster", null, Row.Of("Name Zeile Wochentag Inhalt", name, r.V("Zeile"), i.ToString(), value)));
            }
            if (changes.Count == 0) { MessageBox.Show("Die Woche enthält noch keine Einträge."); return; }
            if (Write(changes.ToArray())) Render();
        });
        foreach (var group in saved)
        {
            var action = new ToolStripMenuItem(group.Key); menu.Items.Add(action);
            void ApplyTemplate(bool replace)
            {
                var changes = new List<Change>(); int collisions = 0;
                foreach (var cell in group)
                {
                    string date = Day(first.AddDays(int.Parse(cell["Wochentag"])));
                    var old = state["Plan"].SingleOrDefault(x => x.V("Typ") == "Woche" && x.V("Zeile") == cell["Zeile"] && x.V("Datum") == date);
                    if (old != null && old.V("Inhalt") != "") { if (!replace) continue; collisions++; }
                    changes.Add(new("Plan", old, Row.Of("Typ Zeile Datum Inhalt", "Woche", cell["Zeile"], date, cell["Inhalt"])));
                }
                if (changes.Count == 0) { MessageBox.Show("Keine freien Zielzellen für dieses Muster."); return; }
                if (Confirm($"{changes.Count} Zellen in KW {ISOWeek.GetWeekOfYear(first)} übernehmen? {collisions} belegte Zellen werden ersetzt.") && Write(changes.ToArray())) Render();
            }
            action.DropDownItems.Add("Nur freie Zellen füllen", null, (s, e) => ApplyTemplate(false));
            action.DropDownItems.Add("Auch belegte Zellen ersetzen", null, (s, e) => ApplyTemplate(true));
            action.DropDownItems.Add("Muster löschen", null, (s, e) => { if (Confirm("Vorlage löschen? Die Wochenpläne bleiben erhalten.") && Write(group.Select(x => new Change("Muster", x, null)).ToArray())) Render(); });
        }
        menu.Show(Cursor.Position);
    }
    void RepeatTask(Row r)
    {
        using var f = Dialog("Aufgabenserie"); f.ClientSize = new(P(440), P(235));
        var start = new DateTimePicker { Value = (Date(r.V("Frist")) ?? DateTime.Today).AddDays(7), Format = DateTimePickerFormat.Short, Bounds = new(P(26), P(47), P(172), P(30)) };
        var count = new NumericUpDown { Minimum = 1, Maximum = 52, Value = 4, Bounds = new(P(226), P(47), P(165), P(30)) };
        var frequency = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Bounds = new(P(25), P(116), P(365), P(32)) };
        frequency.Items.AddRange(new[] { "Täglich", "Wöchentlich", "Alle zwei Wochen", "Monatlich" }); frequency.SelectedIndex = 1;
        var create = ButtonOf("Serie anlegen", () => f.DialogResult = DialogResult.OK, true); create.Location = new(P(25), P(170));
        f.Controls.AddRange(new Control[] { LabelOf("Erste neue Frist", 25, 12, 175, 30, navy), LabelOf("Anzahl neuer Aufgaben", 225, 12, 210, 30, navy), LabelOf("Wiederholung", 25, 81, 220, 30, navy), start, count, frequency, create });
        if (f.ShowDialog(this) != DialogResult.OK) return;
        List<Change> changes = new(); for (int i = 0; i < count.Value; i++)
        {
            var d = frequency.SelectedIndex switch { 0 => start.Value.AddDays(i), 1 => start.Value.AddDays(i * 7), 2 => start.Value.AddDays(i * 14), _ => start.Value.AddMonths(i) };
            var next = new Row(r) { ["Frist"] = Day(d), ["Status"] = "Offen", ["Erledigt"] = "", ["Wiedervorlage"] = "", ["Erstellt"] = Day(DateTime.Today) };
            if (state["Aufgabe"].Any(x => x.V("Aufgabe") == next.V("Aufgabe") && x.V("Frist") == next.V("Frist") && x.V("Personal") == next.V("Personal"))) continue;
            changes.Add(new("Aufgabe", null, next));
        }
        if (changes.Count == 0) { MessageBox.Show("Alle Termine dieser Serie sind vorhanden."); return; }
        if (Confirm($"{changes.Count} weitere Aufgaben anlegen?") && Write(changes.ToArray())) Render();
    }
}
