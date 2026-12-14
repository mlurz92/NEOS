using System.IO.Compression;
using System.Drawing.Printing;
using System.Security.Cryptography;
using System.Security;
partial class MainWindow
{
    void ExportMenu()
    {
        var menu = new ContextMenuStrip();
        if (Program.Local) foreach (string mode in new[] { "Excel", "CSV", "Druckvorschau / PDF" }) menu.Items.Add(mode, null, (s, e) => Output(mode, false));
        if (page == 9)
        {
            menu.Items.Add("Pseudonymisierte Kohorte · Excel", null, (s, e) => Output("Excel", true));
            menu.Items.Add("Pseudonymisierte Kohorte · CSV", null, (s, e) => Output("CSV", true));
        }
        if (Program.Local) menu.Items.Add("Markierte Zellen · Excel", null, (s, e) => Output("Excel", false, true));
        menu.Show(Cursor.Position);
    }
    void Output(string mode, bool pseudo, bool selected = false)
    {
        var g = active; if (g == null || g.IsDisposed) return; g.EndEdit();
        if (!Confirm(pseudo ? "Pseudonymisierte Kohorte ausgeben? Bitte Reidentifikationsrisiko und Zielordner prüfen." : selected ? "Markierte Daten einschließlich Identifikatoren ausgeben?" : "Aktive Tabelle einschließlich sichtbarer personenbezogener Daten ausgeben?")) return;
        using var dialog = new SaveFileDialog { FileName = "NEOS_" + (pseudo ? "Kohorte" : titles[page]), Filter = mode == "Excel" ? "Excel|*.xlsx" : "CSV|*.csv" };
        if (mode != "Druckvorschau / PDF" && dialog.ShowDialog() != DialogResult.OK) return;
        string context = titles[page] + " · " + mode + " · " + Day(day) + " · " + (selected ? "Markierung" : pseudo ? "Kohorte" : "Tabelle") + " · " + filter;
        var rows = new List<string[]>();
        if (pseudo)
        {
            string project = Microsoft.VisualBasic.Interaction.InputBox("Projektcode ohne Personendaten. Gleicher Code liefert im selben Datenbestand stabile Pseudonyme. Für eine einmalige Ausgabe den Zufallscode belassen.", "NEOS · Forschungsprojekt", Guid.NewGuid().ToString("N")).Trim();
            if (project == "") return;
            var cohort = grids[0].Rows.Cast<DataGridViewRow>().Select(x => (Row)x.Tag).ToList();
            var subjects = cohort.SelectMany(x => new[] { "p" + x.V("patientId"), "t" + x.Id }).ToArray();
            var result = Program.Call(new(revision, Action: "export", Project: project, Subjects: subjects, Context: context));
            revision = result.Revision; var byVisit = state["Device"].ToLookup(x => x.V("terminId"));
            rows.Add("Person Eingriff Jahr Alter Geschlecht IstMin Minuten DeviceZeilen Projekt ExportUTC".Split());
            string exported = DateTime.UtcNow.ToString("O");
            for (int i = 0; i < cohort.Count; i++)
            {
                var r = cohort[i];
                rows.Add(new[] { result.Ids[2 * i], result.Ids[2 * i + 1], Date(r.V("Datum"))?.Year.ToString() ?? "", r.V("Alter"), r.V("Geschlecht") is "w" or "m" or "d" ? r.V("Geschlecht") : "", r.V("IstMin"), r.V("Minuten"), byVisit[r.Id].Count().ToString(), project, exported });
            }
        }
        else
        {
            var outputCols = g.Columns.Cast<DataGridViewColumn>().Where(c => c.Visible && (!selected || g.SelectedCells.Cast<DataGridViewCell>().Any(x => x.ColumnIndex == c.Index))).OrderBy(c => c.DisplayIndex).ToList();
            if (outputCols.Count == 0) return;
            rows.Add(outputCols.Select(c => c.HeaderText.Replace("\n", " ")).ToArray());
            foreach (DataGridViewRow l in g.Rows)
            {
                if (l.Tag is Row item && item.Id == "" && !item.ContainsKey("Zeile") && !item.ContainsKey("Merkmal")) continue;
                if (selected && !outputCols.Any(c => l.Cells[c.Index].Selected)) continue;
                rows.Add(outputCols.Select(c => selected && !l.Cells[c.Index].Selected ? "" : l.Cells[c.Index].Value?.ToString() ?? "").ToArray());
            }
            revision = Program.Call(new(revision, Action: "export", Context: context + " · " + (rows.Count - 1))).Revision;
        }
        if (mode == "Druckvorschau / PDF") { PrintRows(rows); return; }
        var temp = dialog.FileName + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            if (mode == "Excel") Excel.Write(temp, rows);
            else File.WriteAllLines(temp, rows.Select(r => string.Join(";", r.Select(Excel.Quote))), new UTF8Encoding(true));
            File.Move(temp, dialog.FileName, true); Status("Export abgeschlossen");
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }
    void PrintRows(List<string[]> rows)
    {
        using var doc = new PrintDocument { DocumentName = "NEOS " + titles[page] };
        doc.DefaultPageSettings.Landscape = true; doc.DefaultPageSettings.Margins = new Margins(35, 35, 45, 45);
        int index = 1, col = 0; doc.BeginPrint += (s, e) => { index = 1; col = 0; };
        doc.PrintPage += (s, e) =>
        {
            var b = e.MarginBounds; int n = Math.Min(8, rows[0].Length - col); float w = b.Width / (float)n;
            using var font = F(8); using var heading = F(12, true);
            using var logo = Art("icon");
            e.Graphics.DrawImage(logo, b.X, b.Y, 30, 30);
            string label = page == 6 ? $"Wochenplan   ·   KW {ISOWeek.GetWeekOfYear(day)}   /   {Day(Monday)} – {Day(Monday.AddDays(4))}" : titles[page] + "     ·     " + Day(day) + "     /     Spalten " + (col + 1) + "–" + (col + n);
            e.Graphics.DrawString("NEOS    /    " + label, heading, Brushes.MidnightBlue, b.X + 39, b.Y + 5);
            int y = b.Y + 38;
            void Line(string[] row, bool head, int h)
            {
                for (int j = 0; j < n; j++)
                {
                    var rect = new RectangleF(b.X + j * w, y, w, h);
                    var fill = head ? C("c7e6fb") : index % 2 == 0 ? C("f3f9ff") : Color.White;
                    if (!head && page == 6) { var color = Tint(Master("Vorlage").FirstOrDefault(r => r.V("Name") == row[0])?.V("Farbe") ?? "", fill); fill = j == 0 ? color : Color.FromArgb((color.R + 510) / 3, (color.G + 510) / 3, (color.B + 510) / 3); }
                    using var brush = new SolidBrush(fill); e.Graphics.FillRectangle(brush, rect);
                    e.Graphics.DrawRectangle(Pens.LightSteelBlue, rect.X, rect.Y, rect.Width, rect.Height);
                    e.Graphics.DrawString(row[col + j], font, Brushes.Black, RectangleF.Inflate(rect, -3, -3));
                }
                y += h;
            }
            Line(rows[0], true, 36);
            while (index < rows.Count) { int h = Math.Min(b.Height - 80, Math.Max(25, (int)rows[index].Skip(col).Take(n).Max(v => e.Graphics.MeasureString(v, font, (int)w - 6).Height) + 10)); if (y + h > b.Bottom) break; Line(rows[index++], false, h); }
            if (index >= rows.Count) { col += n; index = 1; }
            e.HasMorePages = col < rows[0].Length;
        };
        using var preview = new PrintPreviewDialog { Document = doc, Width = P(1040), Height = P(720) };
        using var choose = new PrintDialog { Document = doc, UseEXDialog = true }; if (choose.ShowDialog() == DialogResult.OK) preview.ShowDialog(this);
    }
}
