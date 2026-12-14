partial class MainWindow
{
    void FilterDialog()
    {
        using var f = Dialog("Filter kombinieren");
        f.ClientSize = new(P(800), P(454));
        var input = new TextBox { Bounds = new(P(22), P(326), P(753), P(32)), Text = search.Text };
        var fields = new List<string> { "Datum", "Station", "Bereich", "Status", "Untersuchung", "Personal", "Patient", "Fallnummer", "Alter", "Geschlecht", "ITN", "Diagnose" };
        if (page == 9) fields.AddRange(new[] { "Device.Produkt", "Device.Hersteller", "Device.Kategorie", "Device.Durchmesser", "Device.Länge", "Device.Verwendung", "Team.Mitarbeiter", "Team.Rolle", "Wert.Feld", "Wert.Wert" });
        for (int i = 0; i < fields.Count; i++)
        {
            string k = fields[i]; int x = 22 + i % 4 * 190, y = 10 + i / 4 * 50;
            f.Controls.Add(LabelOf(k, x, y, 180, 21, ink, 9, true));
            var box = new ComboBox { Bounds = new(P(x), P(y + 22), P(180), P(26)), AutoCompleteMode = AutoCompleteMode.SuggestAppend, AutoCompleteSource = AutoCompleteSource.ListItems };
            var parts = k.Split('.'); var src = parts.Length == 2 ? state[parts[0]] : visits;
            box.Items.AddRange(src.Select(a => a.V(parts.Last())).Where(v => v != "").Distinct().Order().ToArray());
            box.Tag = k; f.Controls.Add(box);
        }
        f.Controls.Add(input); f.Controls.Add(LabelOf("Vorhandener Suchausdruck · Neue Felder werden mit UND ergänzt. Zahlen z. B. als >=60 eingeben.", 22, 354, 755, 32, ink, 9));
        var apply = ButtonOf("Übernehmen", () =>
        {
            var list = new List<string>();
            foreach (var b in f.Controls.OfType<ComboBox>()) { string v = b.Text.Trim(); if (v.Contains(';') || v.Contains('|')) { MessageBox.Show(f, "UND und ODER bitte im Suchausdruck unten eingeben."); b.Focus(); return; } if (v != "") list.Add(b.Tag + ("=<>!:".Contains(v[0]) ? "" : "=") + v); }
            string result = Query.Conjoin(input.Text, list);
            var candidate = new Query(result);
            if (candidate.Error != "") { MessageBox.Show(f, candidate.Error); return; }
            filter = result; f.DialogResult = DialogResult.OK;
        }, true);
        apply.Location = new(P(22), P(399)); f.Controls.Add(apply); f.AcceptButton = apply;
        if (f.ShowDialog(this) == DialogResult.OK) Render();
    }
}
