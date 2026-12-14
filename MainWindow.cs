using System.Drawing.Drawing2D;
class Band : Panel
{
    public Color From, To;
    public Image Art;
    public Band(Color a, Color b, Image art = null) { From = a; To = b; Art = art; DoubleBuffered = true; }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (Width < 1 || Height < 1) return;
        using var brush = new LinearGradientBrush(ClientRectangle, From, To, 0f);
        if (Art != null) brush.InterpolationColors = new ColorBlend { Colors = new[] { Color.White, Color.FromArgb(197, 227, 247), Color.FromArgb(29, 126, 185), Color.FromArgb(0, 71, 128), To }, Positions = new[] { 0f, Math.Min(0.55f, 505f / Width), 0.60f, 0.72f, 1f } };
        e.Graphics.FillRectangle(brush, ClientRectangle);
        if (Art != null) { int w = Height * 4; e.Graphics.DrawImage(Art, Math.Max((int)(Height * 6.15), Width / 2 - w / 2), -Height / 3, w, w * 3 / 4); }
    }
}
partial class MainWindow : Form
{
    static Color C(string hex) => ColorTranslator.FromHtml("#" + hex);
    static Color navy = C("05365d"), blue = C("0767a5"), pale = C("e7f3fc"), ink = C("123655");
    static string[] titles = { "Übersicht", "Tagesplanung", "Monatsplanung", "Interventionen", "Patienten", "Aufklärungen", "Wochenplan", "Dienstplanung", "Aufgaben", "Auswertungen", "Einstellungen" };
    static string[] icons = { "\uE80F", "\uE787", "\uE8BF", "\uE9D9", "\uE77B", "\uE73E", "\uE8F1", "\uE823", "\uE9D5", "\uE9D2", "\uE713" };
    int P(int n) => (int)Math.Round(n * DeviceDpi / 96f);
    readonly Panel surface = new() { Dock = DockStyle.Fill };
    readonly FlowLayoutPanel bar = new() { Dock = DockStyle.Top, AutoSize = true, BackColor = Color.White };
    readonly Panel body = new() { Dock = DockStyle.Fill };
    readonly Label foot = new() { Dock = DockStyle.Bottom, ForeColor = ink, BackColor = pale, TextAlign = ContentAlignment.MiddleLeft };
    readonly Button[] nav = new Button[11];
    DateTime day = DateTime.Today;
    DateTime Monday => day.AddDays(-((int)day.DayOfWeek + 6) % 7);
    int page; bool week;
    Query parsed = new(""); string filter = "", role; long revision = -1; State state; List<Row> visits;
    TextBox search; DataGridView active; List<DataGridView> grids = new();
    readonly System.Windows.Forms.Timer timer = new() { Interval = 12000 };
    Image Art(string key) => Image.FromFile("Assets/" + key + ".png");
    Font F(float size, bool bold = false) => new("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular);
    Label LabelOf(string text, int x, int y, int w, int h, Color color, float size = 10, bool bold = false) => new() { Text = text, Left = P(x), Top = P(y), Width = P(w), Height = P(h), BackColor = Color.Transparent, ForeColor = color, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Font = F(size, bold) };
    Button ButtonOf(string text, Action click, bool primary = false)
    {
        var b = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new(P(36), P(30)), Padding = new(P(6), 0, P(6), 0), BackColor = primary ? blue : pale, ForeColor = primary ? Color.White : ink, FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Margin = new(P(2)), Font = F(9, true) };
        b.FlatAppearance.BorderColor = primary ? blue : C("c5dbea"); b.Click += (s, e) => click(); return b;
    }
    void Tool(string text, Action click, bool primary = false) => bar.Controls.Add(ButtonOf(text, click, primary));
    public MainWindow()
    {
        Text = "NEOS   ·   Klinik für Neuroradiologie    |    Testbetrieb – ausschließlich fiktive Daten";
        Icon = new Icon("Assets/icon.ico"); Font = F(9.5f); MinimumSize = new(960, 640); WindowState = FormWindowState.Maximized; BackColor = pale; ForeColor = ink;
        var top = new Band(Color.White, navy, Art("header")) { Dock = DockStyle.Top, Height = P(82) };
        var brand = new Band(Color.White, C("c5e3f7")) { Dock = DockStyle.Left, Width = P(505) };
        brand.Controls.Add(new PictureBox { Image = Art("logo"), SizeMode = PictureBoxSizeMode.Zoom, Bounds = new(P(14), P(2), P(144), P(78)) });
        brand.Controls.Add(LabelOf("Neuroradiologisches Organisations-\nund Ressourcen-System", 171, 5, 329, 46, navy, 12, true));
        brand.Controls.Add(LabelOf("Klinik für Neuroradiologie   |   Klinikum St. Georg Leipzig", 171, 49, 332, 24, ink, 8.7f));
        top.Controls.Add(brand);
        var profile = LabelOf($"{DateTime.Today:dddd, dd. MMMM yyyy}  \n{Program.User}    ·    {(Program.Local ? "Lokal" : Program.Network != null ? "P2P" : "Kliniknetz")}    ", 0, 0, 350, 82, Color.White, 10, true); profile.Dock = DockStyle.Right; profile.BackColor = Color.FromArgb(78, 2, 47, 83); profile.TextAlign = ContentAlignment.MiddleRight; top.Controls.Add(profile);
        var side = new Panel { Dock = DockStyle.Left, Width = P(197), AutoScroll = true, BackColor = navy };
        for (int i = 0; i < 11; i++)
        {
            int index = i; var b = nav[i] = ButtonOf(titles[i], () => { if (surface.Enabled) Go(index); });
            b.UseVisualStyleBackColor = false;
            b.BackColor = navy;
            b.FlatAppearance.MouseOverBackColor = C("095786");
            b.FlatAppearance.MouseDownBackColor = C("064870");
            b.Padding = new Padding(P(43), 0, P(3), 0);
            b.AccessibleName = titles[i]; b.AutoSize = false; b.Bounds = new(0, P(8 + i * 41), P(177), P(41)); b.FlatAppearance.BorderSize = 0; b.TextAlign = ContentAlignment.MiddleLeft; b.ForeColor = Color.White; b.Font = F(10);
            var glyph = LabelOf(icons[i], 14, 0, 26, 41, Color.White); glyph.Font = new Font("Segoe MDL2 Assets", 13); glyph.Click += (s, e) => b.PerformClick(); b.Controls.Add(glyph); side.Controls.Add(b);
        }
        var picture = new PictureBox { Image = Art("sidebar"), SizeMode = PictureBoxSizeMode.Zoom };
        side.Width = P(177); side.Controls.Add(picture);
        side.Resize += (s, e) => { int size = Math.Min(P(160), Math.Max(0, side.Height - P(479))); picture.Visible = size > P(60); picture.Bounds = new((side.Width - size) / 2, P(470), size, size); };
        surface.Padding = new(P(12), P(9), P(12), 0); bar.Padding = new(P(5)); foot.Height = P(29); body.Padding = new(0, P(10), 0, 0);
        surface.Controls.AddRange(new Control[] { body, bar, foot }); Controls.AddRange(new Control[] { surface, side, top });
        AttachMarker(side); Reload(); Go(0);
        if (Program.Network is Mesh peers)
        {
            Text = "NEOS · Nur Testdaten · Startabgleich läuft";
            surface.Enabled = false;
            Shown += async (_, _) =>
            {
                try
                {
                    await peers.Initial;
                    if (IsDisposed || Disposing) return;
                    Reload(); Render();
                    Text = "NEOS · Nur Testdaten · " + peers.Status;
                    surface.Enabled = true;
                }
                catch (Exception err) { if (!IsDisposed) { Program.Error(err); Close(); } }
            };
        }
        KeyPreview = true; KeyDown += (s, e) =>
        {
            if (!surface.Enabled) return; if (e.KeyCode == Keys.F5) { e.SuppressKeyPress = true; if (active?.EndEdit() != false) { Reload(); Render(); } }
            if (e.Control && e.KeyCode == Keys.F && search != null && !search.IsDisposed) { e.SuppressKeyPress = true; search.Focus(); search.SelectAll(); }
        };
        timer.Tick += async (s, e) =>
        {
            if (Program.Network != null) Text = "NEOS · Nur Testdaten · " + Program.Network.Status;
            if (!surface.Enabled || Program.Local || !CanPoll()) return;
            timer.Stop(); long before = revision;
            try
            {
                var result = await Task.Run(() => Program.Call(new(before)));
                if (!IsDisposed && revision == before && CanPoll() && result.Data != null) { Install(result); Render(); }
            }
            catch (Exception ex) { if (!IsDisposed) foot.Text = "Verbindung prüfen · Änderungen vor erneutem Speichern abgleichen"; Program.Log(ex); }
            finally { if (!IsDisposed) timer.Start(); }
        }; timer.Start();
        FormClosed += (s, e) => timer.Dispose();
    }
    bool CanPoll() => !IsDisposed && OwnedForms.Length == 0 && !grids.Any(g => !g.IsDisposed && g.IsCurrentCellDirty) && search?.Focused != true && ContainsFocus;
    void Install(Reply res)
    {
        state = res.Data; role = res.Role; revision = res.Revision; visits = Join(state).OrderBy(r => Date(r.V("Datum"))).ThenBy(r => r.V("Zeit")).ToList();
        nav[9].Enabled = !Policy.Limited(role);
        if (page == 9 && !nav[9].Enabled) page = 0;
    }
    void Reload() => Install(Program.Call(new(-1)));
    void Status(string text = "") { foot.Text = $"  TESTVERSION   •   Nur fiktive Daten     |     {role}    ·    Stand {revision}     |     " + text; }
    bool Save(List<Change> changes, out string[] ids)
    {
        ids = null;
        try
        {
            var r = Program.Call(new(revision, changes, "write")); ids = r.Ids;
            if (r.Role != role || r.Updates == null) { Reload(); BeginInvoke(Render); return false; }
            Schedule.Apply(state, visits, r.Updates); revision = r.Revision;
            Status((Program.Network == null ? "Gespeichert" : "Lokal gespeichert · Abgleich offen") + "   ·   " + DateTime.Now.ToString("T")); return true;
        }
        catch (Unsent failure)
        {
            if (Confirm(failure.Message + "\nNicht gespeichert. Eingabe als lokalen Entwurf sichern? Er ist nur unter Einstellungen sichtbar und wird nicht automatisch übernommen."))
            {
                try { Program.Network.Stage(new(revision, changes, "write")); Status("Entwurf lokal gesichert · Nicht im gemeinsamen Bestand"); }
                catch (Exception err) { Program.Error(err); }
            }
            else Status("Eingabe nicht gespeichert");
            return false;
        }
        catch (Exception e) { Status("Speicherstand unklar · Neu laden"); Program.Error(new Exception("Speicherung nicht bestätigt. Bitte neu laden.\n" + e.Message)); return false; }
    }
    bool Write(params Change[] changes) => Save(changes.ToList(), out _);
    static bool Confirm(string msg) => MessageBox.Show(msg, "NEOS", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes;
    void Go(int index) { if (active is { IsDisposed: false } && !active.EndEdit()) return; page = index; week = false; filter = ""; Render(); }
    void Shift(int direction) { day = page is 2 or 7 ? day.AddMonths(direction) : day.AddDays(direction * (week || page == 6 ? 7 : 1)); Render(); }
    IEnumerable<Row> Master(string group) => state["Stamm"].Where(r => r.V("Gruppe") == group && r.V("Inaktiv") != "Ja").OrderBy(r => int.TryParse(r.V("Position"), out int i) ? i : 999);
    string[] Names(string group) => Master(group).Select(r => r.V("Name")).ToArray();
    static void Clear(Control c) { while (c.Controls.Count > 0) c.Controls[0].Dispose(); }
    void BuildPage()
    {
        try
        {
            parsed = new(filter); grids.Clear(); active = null; Clear(body); Clear(bar);
            if (page is not (8 or 10 or 9 or 3))
            {
                Tool("‹", () => Shift(-1)); var picker = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "ddd, dd.MM.yyyy", Value = day, Width = P(154), Margin = new(3, P(6), 3, 0) };
                picker.CloseUp += (s, e) => { day = picker.Value.Date; Render(); }; picker.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { day = picker.Value.Date; Render(); } }; bar.Controls.Add(picker);
                Tool("›", () => Shift(1)); Tool("Heute", () => { day = DateTime.Today; Render(); });
                if (page < 3) { Tool("Tag", () => Go(1), page == 1 && !week); Tool("Woche", () => { page = 1; week = true; Render(); }, week); Tool("Monat", () => Go(2), page == 2); }
            }
            if (page != 6)
            {
                search = new TextBox { Text = filter, PlaceholderText = page == 9 ? "Alter>=60; Device.Produkt:Demo" : "Suche oder Feld=Wert", Width = P(page == 9 ? 310 : 194), Margin = new(6, P(6), 3, 0) };
                search.KeyDown += (s, e) => { if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; Apply(); } }; bar.Controls.Add(search); Tool("Filtern", Apply, true); Tool("×", () => { filter = ""; Render(); });
            }
            if (page is 0 or 1 or 2 or 3 or 5 or 9) Tool("Felder …", FilterDialog); Tool("Neu laden", () => { Reload(); Render(); });
            if (Program.Network == null && role is "Arzt" or "Admin" && (Program.Local || page == 9)) Tool("Ausgabe ▾", ExportMenu);
            Status("Tabellen direkt bearbeiten   ·   Rechtsklick für Aktionen");
            switch (page)
            {
                case 0: Overview(); break;
                case 1: case 3: case 5: ListPage(); break;
                case 2: Calendar(); break;
                case 4: Patients(); break;
                case 6: case 7: Matrix(); break;
                case 8: Tasks(); break;
                case 9: Analysis(); break;
                case 10: Settings(); break;
            }
        }
        finally { if (parsed.Error != "") Status("Filter ungültig · " + parsed.Error); }
    }
    void Apply() { filter = search.Text.Trim(); Render(); }
    Control Card(string title, Control content, Action add = null)
    {
        var box = new Panel { Dock = DockStyle.Fill, BackColor = Color.White, Margin = new(P(5)), Padding = new(1) };
        var head = new Band(C("005184"), C("2686bb")) { Dock = DockStyle.Top, Height = P(39) };
        var label = LabelOf("   " + title, 0, 0, 350, 39, Color.White, 11, true); label.Dock = DockStyle.Fill; head.Controls.Add(label);
        if (add != null && role != "Lesen") { var button = ButtonOf("＋  Eintrag", add); button.Dock = DockStyle.Right; head.Controls.Add(button); }
        content.Dock = DockStyle.Fill; box.Controls.Add(content); box.Controls.Add(head); return box;
    }
    public void Smoke()
    {
        try
        {
            WindowState = FormWindowState.Normal; MinimumSize = new Size(1580, 940); Size = MinimumSize;
            void Require(bool ok, string msg) { if (!ok) throw new InvalidOperationException(msg); }
            void CheckSidebar(int selected)
            {
                for (int n = 0; n < nav.Length; n++)
                {
                    var b = nav[n];
                    Require(b.ForeColor == Color.White && b.BackColor == (n == selected ? blue : navy) && !b.UseVisualStyleBackColor, "Navigation " + n);
                    Require(b.Text == titles[n] && b.FlatAppearance.MouseOverBackColor.GetBrightness() < 0.45f, "Kontrast " + n);
                }
            }
            CheckSidebar(0);
            Require(visits.Count == 0 && Names("Vorlage").Length == 15 && Names("Bereich").Length == 3, "Stammdaten");
            Require(Write(Demo(day).ToArray()), "Testdaten");
            for (int i = 0; i < 11; i++)
            {
                Go(i); Refresh(); CheckSidebar(i); Require(surface.Visible && marked == i, "Modulwechsel " + i);
                Require(grids.Count > 0, "Leere Ansicht " + i);
                if (i == 0) Require(grids.Count == 4 && grids[0].RowCount == 5, "Übersicht");
                if (i == 1) Require(grids[0].RowCount == 13, "Tagesplanung");
                if (i == 3) Require(grids[0].RowCount == 5, "Interventionen");
                if (i == 4) Require(grids.Any(x => !x.IsDisposed && x.Columns.Contains("Aufklärung") && x.RowCount == 1), "Patientenhistorie");
                if (i == 5) Require(grids[0].RowCount == 4, "Aufklärungen");
                if (i == 6 || i == 7)
                {
                    var g = grids[0]; Require(g.RowCount == (i == 6 ? 15 : 3), "Matrix " + i);
                    g.EndEdit(); g[i == 6 ? 1 : 2, 0].Value = i == 6 ? "Dr. Demo A" : "BD";
                    Reload(); Require(state["Plan"].Any(x => x.V("Typ") == (i == 6 ? "Woche" : "Dienst")), "Speicherung " + i);
                }
                if (i == 7) { Go(7); Require(grids[0][1, 0].Value?.ToString() == "1", "Dienstsumme"); }
                if (i == 9) Require(grids[0].RowCount == 4 && grids[1].RowCount == 4, "Analyse");
                using var bmp = new Bitmap(Width, Height); DrawToBitmap(bmp, new Rectangle(0, 0, Width, Height)); bmp.Save("Modul" + i + ".png");
            }
            Go(0);
            var dsa = grids.First(g => g.Columns.Contains("ITN") && g.Rows.Cast<DataGridViewRow>().Any(l => (l.Tag as Row)?.V("Fallnummer") == "TEST-3"));
            dsa.EndEdit();
            var target = dsa.Rows.Cast<DataGridViewRow>().Single(l => (l.Tag as Row)?.V("Fallnummer") == "TEST-3");
            var related = grids.Last().Rows.Cast<DataGridViewRow>().Single(l => (l.Tag as Row)?.V("terminId") == ((Row)target.Tag).Id);
            target.Cells["Station"].Value = "Normalstation";
            Require(related.Cells["Station"].Value?.ToString() == "Normalstation" && related.Cells["Zeit"].Value?.ToString() == "13:30", "Aufklärung synchronisieren");
            Go(5); filter = "Fallnummer=TEST-3;Station=Normalstation"; Render();
            Require(grids[0].RowCount == 1 && grids[0]["Patient", 0].Value?.ToString() == "Testperson D", "Verknüpfter Filter");
            Go(1); var table = grids[0]; table.EndEdit(); table.Rows[^1].Cells["Patient"].Value = "Testfall Z";
            Reload(); Require(visits.Count == 13 && visits.Any(x => x.V("Patient") == "Testfall Z"), "Patienteneingabe");
            File.WriteAllText("smoke.ok", "11 Ansichten, Startkontrast und Modulwechsel, Stammdaten, Patient, Wochen- und Dienstzellen, Stationsabgleich und Aufklärungsfilter geprüft");
        }
        catch (Exception ex) { File.WriteAllText("smoke-failure.txt", ex.ToString()); Program.Log(ex); Environment.ExitCode = 1; }
        finally { Close(); }
    }
}
