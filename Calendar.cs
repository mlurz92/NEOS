partial class MainWindow
{
    static string Holiday(DateTime d)
    {
        int y = d.Year, a = y % 19, b = y / 100, c = y % 100, h = (19 * a + b - b / 4 - (b - (b + 8) / 25 + 1) / 3 + 15) % 30, l = (32 + 2 * (b % 4) + 2 * (c / 4) - h - c % 4) % 7, p = h + l - 7 * ((a + 11 * h + 22 * l) / 451) + 114;
        DateTime easter = new(y, p / 31, p % 31 + 1);
        if (d.Month == 11 && d.Day >= 16 && d.Day <= 22 && d.DayOfWeek == DayOfWeek.Wednesday) return "Buß- und Bettag";
        return d.ToString("MMdd") switch { "0101" => "Neujahr", "0501" => "Tag der Arbeit", "1003" => "Dt. Einheit", "1031" => "Reformationstag", "1225" => "1. Weihnachtstag", "1226" => "2. Weihnachtstag", _ => (d - easter).Days switch { -2 => "Karfreitag", 1 => "Ostermontag", 39 => "Himmelfahrt", 50 => "Pfingstmontag", _ => "" } };
    }
    void Calendar()
    {
        var first = new DateTime(day.Year, day.Month, 1); var start = first.AddDays(-((int)first.DayOfWeek + 6) % 7);
        var data = visits.Where(FitsFilter).ToLookup(r => r.V("Datum"));
        var g = Grid("KW Montag Dienstag Mittwoch Donnerstag Freitag Samstag Sonntag", Array.Empty<Row>());
        g.Columns[0].MinimumWidth = P(45); g.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; g.Columns[0].Width = P(46);
        foreach (DataGridViewColumn col in g.Columns) { col.SortMode = DataGridViewColumnSortMode.NotSortable; if (col.Index > 0) col.MinimumWidth = P(78); }
        for (var d = start; d < first.AddMonths(1); d = d.AddDays(7))
        {
            var line = g.Rows[g.Rows.Add()]; line.MinimumHeight = P(99); line.Cells[0].Value = ISOWeek.GetWeekOfYear(d);
            for (int j = 0; j < 7; j++)
            {
                var t = d.AddDays(j); var cell = line.Cells[j + 1]; var list = data[Day(t)].ToList(); string holiday = Holiday(t); cell.Tag = t;
                cell.ToolTipText = string.Join("\n", list.Select(x => x.V("Zeit") + " " + x.V("Untersuchung") + " · " + x.V("Bereich"))); cell.Value = t.ToString("dd.MM.") + "   " + (list.Count > 0 ? "· " + list.Count : "") + " " + holiday + "\n" + string.Join("\n", list.Take(2).Select(x => x.V("Zeit") + " " + x.V("Bereich"))) + (list.Count > 2 ? "\n+ " + (list.Count - 2) + " weitere" : "");
                cell.Style.Alignment = DataGridViewContentAlignment.TopLeft; cell.Style.BackColor = t == day ? C("c7e9ff") : holiday != "" ? C("ffe2e6") : j > 4 || t.Month != day.Month ? C("eef2f6") : Color.White;
            }
        }
        g.CellDoubleClick += (s, e) => { if (g.CurrentCell?.Tag is DateTime t) { day = t; page = 1; week = false; Render(); } };
        body.Controls.Add(Card("Monatsplanung    /    " + day.ToString("MMMM yyyy") + "     ·     Doppelklick öffnet Tagesplanung", g));
    }
    void Matrix()
    {
        bool duty = page == 7; string type = duty ? "Dienst" : "Woche";
        var start = duty ? new DateTime(day.Year, day.Month, 1) : Monday;
        int count = duty ? DateTime.DaysInMonth(day.Year, day.Month) : 5;
        var dates = Enumerable.Range(0, count).Select(i => start.AddDays(i)).ToArray();
        var plan = state["Plan"].Where(x => x.V("Typ") == type && dates.Contains(Date(x.V("Datum")) ?? DateTime.MinValue)).ToList();
        var master = Master(duty ? "Personal" : "Vorlage").ToList();
        var names = master.Select(x => x.V("Name")).Union(plan.Select(x => x.V("Zeile"))).Where(x => x != "").ToArray();
        var rows = new List<Row>();
        foreach (string name in names)
        {
            var r = Row.Of("Zeile", name); int n = 0;
            foreach (var d in dates) { string val = plan.FirstOrDefault(x => x.V("Datum") == Day(d) && x.V("Zeile") == name)?.V("Inhalt") ?? ""; r[Day(d)] = val; if (val != "" && val is not ("Frei" or "Krank" or "Urlaub")) n++; }
            r["Σ"] = n.ToString(); if (!duty || FitsFilter(r)) rows.Add(r);
        }
        bool Edit(Row r, string k, string v)
        {
            Row old = state["Plan"].SingleOrDefault(x => x.V("Typ") == type && x.V("Datum") == k && x.V("Zeile") == r["Zeile"]);
            if (duty && v != "" && v is not ("Krank" or "Frei" or "Urlaub") && state["Plan"].Any(x => x.V("Typ") == type && x.V("Datum") == k && x.V("Inhalt") == v && x.V("Zeile") != r["Zeile"]) && !Confirm("Dienst bereits vergeben. Trotzdem eintragen?")) return false;
            var next = Row.Of("Typ Datum Zeile Inhalt", type, k, r["Zeile"], v);
            return Write(new Change("Plan", old, next));
        }
        var g = Grid((duty ? "Zeile Σ " : "Zeile ") + string.Join(" ", dates.Select(Day)), rows, Edit, null, "Zeile Σ");
        g.Columns[0].HeaderText = duty ? "Mitarbeiter" : "Bereich / Tätigkeit"; g.Columns[0].MinimumWidth = P(duty ? 155 : 248); g.Columns[0].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; g.Columns[0].Frozen = true;
        if (duty) { g.Columns[1].MinimumWidth = P(44); g.Columns[1].Width = P(44); g.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.None; }
        g.ColumnHeadersHeight = P(48);
        foreach (var d in dates) { var col = g.Columns[Day(d)]; col.HeaderText = d.ToString(duty ? "ddd\ndd" : "dddd\ndd.MM."); col.MinimumWidth = P(duty ? 68 : 112); col.ToolTipText = Holiday(d); }
        foreach (DataGridViewRow line in g.Rows)
        {
            var r = (Row)line.Tag; line.MinimumHeight = P(39); var color = Tint(master.FirstOrDefault(x => x.V("Name") == r.V("Zeile"))?.V("Farbe") ?? "", pale);
            line.Cells[0].Style.BackColor = color; line.Cells[0].Style.Font = F(9, true);
            foreach (var d in dates)
            {
                var cell = line.Cells[Day(d)]; var bg = d == day ? C("c6e7ff") : Holiday(d) != "" ? C("ffdedc") : d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? C("eef1f6") : Color.White;
                cell.Style.BackColor = duty ? Tint(Master("Dienst").FirstOrDefault(x => x.V("Name") == r.V(Day(d)))?.V("Farbe") ?? "", bg) : d == day ? bg : Color.FromArgb((color.R + 510) / 3, (color.G + 510) / 3, (color.B + 510) / 3);
            }
        }
        void Copy(DateTime source)
        {
            var changes = new List<Change>();
            for (int i = 0; i < count; i++)
            {
                var src = source.AddDays(i); if (duty && src.Month != source.Month) break;
                foreach (var x in state["Plan"].Where(x => x.V("Typ") == type && x.V("Datum") == Day(src)))
                {
                    var old = state["Plan"].Where(z => z.V("Typ") == type).FirstOrDefault(z => z.V("Zeile") == x.V("Zeile") && z.V("Datum") == Day(dates[i]));
                    changes.Add(new("Plan", old, new Row(x) { ["Datum"] = Day(dates[i]) }));
                }
            }
            if (changes.Count == 0) { MessageBox.Show("Quellzeitraum ohne Einträge."); return; }
            if (Confirm($"{changes.Count} Zellen ab {Day(source)} übernehmen? Übereinstimmende Zielzellen werden ersetzt.") && Write(changes.ToArray())) Render();
        }
        if (role != "Lesen")
        {
            MatrixClipboard(g, type); Tool(duty ? "Vormonat kopieren" : "Vorwoche kopieren", () => Copy(duty ? start.AddMonths(-1) : start.AddDays(-7)));
            if (!duty) Tool("Woche wählen …", () => { using var f = Dialog("Quellwoche auswählen"); var cal = new MonthCalendar(); f.ClientSize = cal.Size; f.Controls.Add(cal); cal.DateSelected += (s, e) => { f.Close(); Copy(e.Start.AddDays(-((int)e.Start.DayOfWeek + 6) % 7)); }; f.ShowDialog(this); });
        }
        if (!duty && role != "Lesen") Tool("Wochenmuster ▾", () => Templates(g, start));
        Tool(duty ? "Diensttypen" : "Zeilen und Farben", () => { Go(10); if (body.Controls.OfType<TabControl>().FirstOrDefault() is TabControl tabs) tabs.SelectedIndex = duty ? 10 : 11; });
        body.Controls.Add(Card(duty ? "Dienstplanung    /    " + day.ToString("MMMM yyyy") : "Wochenplan    /    KW " + ISOWeek.GetWeekOfYear(day) + "     ·     " + Day(start) + " – " + Day(start.AddDays(4)), g));
        Status(duty ? "Dienstkürzel direkt eintragen   ·   " + string.Join(" / ", Names("Dienst")) : "Vorlage und Farben über Einstellungen → Stammgruppe Vorlage");
    }
}
