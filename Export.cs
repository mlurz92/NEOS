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
        if (page == 9) menu.Items.Add("Pseudonymisierte Kohorte · Excel", null, (s, e) => Output("Excel", true));
        menu.Show(Cursor.Position);
    }
    void Output(string mode, bool pseudo)
    {
        var g = active; if (g == null || g.IsDisposed) return; g.EndEdit();
        if (!Confirm(pseudo ? "Pseudonymisierte Daten mit zufälligem Schlüssel je Datei ausgeben?" : "Aktive Tabelle einschließlich sichtbarer personenbezogener Daten ausgeben?")) return;
        var rows = new List<string[]>();
        if (pseudo)
        {
            byte[] key = RandomNumberGenerator.GetBytes(32);
            string Hash(string s) => Convert.ToHexString(HMACSHA256.HashData(key, Encoding.UTF8.GetBytes(s)))[..24];
            rows.Add("Person Eingriff Jahr Alter Geschlecht IstMin Minuten AnzahlDevices".Split());
            foreach (DataGridViewRow l in grids[0].Rows) { var r = (Row)l.Tag; rows.Add(new[] { Hash("p" + r.V("patientId")), Hash("t" + r.Id), Date(r.V("Datum"))?.Year.ToString() ?? "", r.V("Alter"), r.V("Geschlecht"), r.V("IstMin"), r.V("Minuten"), state["Device"].Count(x => x.V("terminId") == r.Id).ToString() }); }
        }
        else
        {
            rows.Add(g.Columns.Cast<DataGridViewColumn>().Select(c => c.HeaderText.Replace("\n", " ")).ToArray());
            foreach (DataGridViewRow l in g.Rows)
            {
                if (l.Tag is Row item && item.Id == "" && !item.ContainsKey("Zeile") && !item.ContainsKey("Merkmal")) continue;
                rows.Add(l.Cells.Cast<DataGridViewCell>().Select(c => c.Value?.ToString() ?? "").ToArray());
            }
        }
        revision = Program.Call(new(revision, null, "export")).Revision;
        if (mode == "Druckvorschau / PDF") { PrintRows(rows); return; }
        using var dialog = new SaveFileDialog { FileName = "NEOS_" + (pseudo ? "Kohorte" : titles[page]), Filter = mode == "Excel" ? "Excel|*.xlsx" : "CSV|*.csv" };
        if (dialog.ShowDialog() != DialogResult.OK) return;
        if (mode == "Excel") Excel.Write(dialog.FileName, rows); else File.WriteAllLines(dialog.FileName, rows.Select(r => string.Join(";", r.Select(Excel.Quote))), new UTF8Encoding(true)); Status("Export abgeschlossen");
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
            e.Graphics.DrawString("NEOS    /    " + titles[page] + "     ·     " + Day(day) + "     /     Spalten " + (col + 1) + "–" + (col + n), heading, Brushes.MidnightBlue, b.X, b.Y);
            int y = b.Y + 38;
            void Line(string[] row, bool head, int h)
            {
                for (int j = 0; j < n; j++)
                {
                    var rect = new RectangleF(b.X + j * w, y, w, h);
                    e.Graphics.FillRectangle(head ? Brushes.LightBlue : index % 2 == 0 ? Brushes.AliceBlue : Brushes.White, rect);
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
