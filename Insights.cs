using System.Drawing.Drawing2D;
partial class MainWindow
{
    // One cohort powers the result table, metrics and charts.
    Control Charts(List<Row> cohort, List<Row> devices)
    {
        var layout = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = P(210), ColumnCount = 3, RowCount = 1, Padding = new(0, P(7), 0, 0) };
        foreach (float n in new[] { 38f, 30f, 32f }) layout.ColumnStyles.Add(new(SizeType.Percent, n));
        string[] palette = { "0064a5", "14a78e", "e99536", "8d73c7", "d8526f", "8296ae" };
        var byMonth = cohort.Where(x => Date(x.V("Datum")) != null).GroupBy(x => Date(x.V("Datum")).Value.ToString("yyyy-MM")).OrderBy(x => x.Key).TakeLast(12).Select(x => (x.Key, x.Count())).ToArray();
        var products = devices.GroupBy(x => x.V("Produkt")).OrderByDescending(x => x.Count()).Select(x => (x.Key, x.Count())).ToArray();
        var kinds = cohort.GroupBy(x => x.V("Untersuchung")).OrderByDescending(x => x.Count()).Take(5).Select(x => (x.Key, x.Count())).ToArray();
        void Add(string title, int type, (string key, int n)[] values)
        {
            var canvas = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new(P(4)) }; layout.Controls.Add(canvas);
            canvas.Resize += (s, e) => canvas.Invalidate();
            canvas.Paint += (s, e) =>
            {
                var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
                int width = canvas.Width - P(24), height = canvas.Height - P(52);
                if (width < P(80) || height < P(40)) return;
                using var heading = F(10, true); using var normal = F(8.7f); using var big = F(14, true);
                using var line = new Pen(C("d4e4ee"));
                void TextAt(string value, Font font, int x, int y, int w, int h, Color color, bool center = false)
                {
                    TextRenderer.DrawText(g, value, font, new Rectangle(x, y, w, h), color, TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter | (center ? TextFormatFlags.HorizontalCenter : TextFormatFlags.Left));
                }
                TextAt(title, heading, P(10), 0, width, P(37), navy);
                g.DrawLine(line, P(12), P(37), width + P(12), P(37)); g.TranslateTransform(0, 0);
                if (values.Length == 0) { TextAt("Keine Treffer", normal, P(10), P(45), width, height, ink, true); return; }
                int max = values.Max(x => x.n), top = P(44), left = P(12);
                if (type == 0)
                {
                    int step = width / values.Length;
                    for (int i = 0; i < values.Length; i++)
                    {
                        int w = Math.Min(P(32), Math.Max(3, step - P(6))), h = (height - P(46)) * values[i].n / max;
                        int x = left + i * step + (step - w) / 2, y = top + height - P(25) - h;
                        using var brush = new LinearGradientBrush(new Rectangle(x, y, w, Math.Max(2, h)), C("459eda"), blue, 90f);
                        g.FillRectangle(brush, x, y, w, h);
                        TextAt(values[i].n.ToString(), normal, left + i * step, y - P(21), step, P(20), navy, true);
                        TextAt(step > P(63) ? values[i].key : values[i].key[5..], normal, left + i * step, top + height - P(24), step, P(23), ink, true);
                    }
                }
                else if (type == 1)
                {
                    int d = Math.Min(height - P(27), width * 2 / 5 - P(15)), y = top + (height - d) / 2;
                    if (d < P(40)) return;
                    int sum = values.Sum(x => x.n); float angle = -90;
                    var slices = values.Take(5).ToList(); if (values.Length > 5) slices.Add(("Weitere", values.Skip(5).Sum(x => x.n)));
                    for (int i = 0; i < slices.Count; i++)
                    {
                        float arc = 360f * slices[i].n / sum;
                        using var pen = new Pen(C(palette[i]), P(13)); g.DrawArc(pen, left + P(8), y, d, d, angle, arc); angle += arc;
                        int x = left + d + P(32), cy = top + i * (height / 6);
                        using var brush = new SolidBrush(pen.Color); g.FillEllipse(brush, x, cy + P(7), P(8), P(8));
                        TextAt(slices[i].key, normal, x + P(13), cy, width - x - P(22), P(22), ink);
                        TextAt(slices[i].n.ToString(), normal, width - P(19), cy, P(30), P(22), navy, true);
                    }
                    TextAt(sum.ToString(), big, left + P(8), y, d, d, navy, true);
                }
                else
                {
                    for (int i = 0; i < values.Length; i++)
                    {
                        int y = top + i * height / 5, w = width * 44 / 100;
                        TextAt(values[i].key, normal, left, y, width - w - P(29), height / 5, ink);
                        var rect = new Rectangle(left + width - w - P(26), y + height / 10 - P(4), w, P(8));
                        using var brush = new SolidBrush(C(palette[i]));
                        g.FillRectangle(Brushes.AliceBlue, rect); rect.Width = Math.Max(2, rect.Width * values[i].n / max); g.FillRectangle(brush, rect);
                        TextAt(values[i].n.ToString(), normal, width - P(15), y, P(28), height / 5, ink, true);
                    }
                }
            };
        }
        Add("Interventionen pro Monat", 0, byMonth); Add("Device-Zeilen · Top 5", 1, products); Add("Interventionsarten · Top 5", 2, kinds);
        return layout;
    }
    void InterventionFooter(List<Row> list)
    {
        var summary = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = P(155), ColumnCount = 2, RowCount = 1 };
        summary.ColumnStyles.Add(new(SizeType.Percent, 47)); summary.ColumnStyles.Add(new(SizeType.Percent, 53));
        var counters = new FlowLayoutPanel { Dock = DockStyle.Fill, BackColor = Color.White, Padding = new(P(7)), AutoScroll = true };
        foreach (var group in list.GroupBy(x => x.V("Status")).OrderByDescending(x => x.Count()))
        {
            var button = ButtonOf(group.Key + "   " + group.Count(), () => { filter = "Status=" + group.Key; Render(); });
            button.BackColor = Tint(Master("Status").FirstOrDefault(x => x.V("Name") == group.Key)?.V("Farbe") ?? "", pale);
            counters.Controls.Add(button);
        }
        summary.Controls.Add(Card("Status im Ergebnis", counters));
        var now = DateTime.Now;
        var next = list.Where(r => r.V("Status") is not ("Erledigt" or "Abgesagt") && Date(r.V("Datum")) is DateTime d && TimeOnly.TryParse(r.V("Zeit"), out var t) && d + t.ToTimeSpan() >= now).Take(3);
        var upcoming = Grid("Datum Zeit Untersuchung Bereich", next, null, null, "", true);
        if (!Policy.Limited(role)) RowMenu(upcoming, "Dokumentation", Details);
        summary.Controls.Add(Card("Nächste Interventionen", upcoming)); body.Controls.Add(summary);
    }
}
