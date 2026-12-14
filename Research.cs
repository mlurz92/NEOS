static class Research
{
    public static DateTime? Date(string s) => DateTime.TryParseExact(s, new[] { "dd.MM.yyyy", "d.M.yyyy", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d) ? d : null;
    public static string Day(DateTime d) => d.ToString("dd.MM.yyyy");
    public static string Age(string birth, string date)
    {
        if (Date(birth) is not DateTime b || Date(date) is not DateTime t || b > t) return "";
        int n = t.Year - b.Year; return (b.AddYears(n) > t ? n - 1 : n).ToString();
    }
    public static IEnumerable<Row> Join(State s)
    {
        var cases = s["Fall"].ToDictionary(x => x.Id); var patients = s["Patient"].ToDictionary(x => x.Id);
        var consents = s["Gespräch"].ToDictionary(x => x.V("terminId"));
        foreach (var t in s["Termin"])
        {
            var f = cases[t.V("fallId")]; var p = patients[f.V("patientId")]; yield return Merge(t, f, p, consents.GetValueOrDefault(t.Id));
        }
    }
    public static Row Merge(Row t, Row f, Row p, Row consent)
    {
        var r = new Row(t);
        foreach (var a in f.Concat(p)) if (a.Key != "id") r[a.Key] = a.Value;
        r["Alter"] = Age(r.V("Geburt"), r.V("Datum"));
        r["Aufklärung"] = consent?.V("Status") ?? "Fehlt"; return r;
    }
    public static bool Match(Row r, string term)
    {
        foreach (string op in new[] { ">=", "<=", "!=", "=", ":", ">", "<" })
        {
            int i = term.IndexOf(op, StringComparison.Ordinal); if (i < 1) continue;
            string key = term[..i].Trim(), v = term[(i + op.Length)..].Trim();
            var a = r.FirstOrDefault(e => e.Key.Equals(key, StringComparison.OrdinalIgnoreCase)).Value;
            if (a == null) return false;
            if (op == ":") return a.Contains(v, StringComparison.OrdinalIgnoreCase);
            if (op == "=" || op == "!=") return a.Equals(v, StringComparison.OrdinalIgnoreCase) == (op == "=");
            double x, y;
            if (Date(a) is DateTime da && Date(v) is DateTime dv) { x = da.Ticks; y = dv.Ticks; }
            else if (!double.TryParse(a.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out x) || !double.TryParse(v.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out y)) return false;
            return op switch { ">=" => x >= y, "<=" => x <= y, ">" => x > y, _ => x < y };
        }
        return r.Values.Any(a => a.Contains(term, StringComparison.OrdinalIgnoreCase));
    }
    public static bool Fits(Row r, IEnumerable<Row> children, string filter)
    {
        if (string.IsNullOrWhiteSpace(filter)) return true; return filter.Split('|', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Any(group =>
        {
            var terms = group.Split(';', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (terms.Length == 0) return false; foreach (var type in new[] { "Device", "Team", "Wert" })
            {
                var fields = terms.Where(x => x.StartsWith(type + ".", StringComparison.OrdinalIgnoreCase)).Select(x => x[(type.Length + 1)..]).ToArray();
                if (fields.Length > 0 && !children.Any(c => c.V("_type") == type && fields.All(f => Match(c, f)))) return false;
            }
            return terms.Where(x => !new[] { "Device.", "Team.", "Wert." }.Any(p => x.StartsWith(p, StringComparison.OrdinalIgnoreCase))).All(t => Match(r, t) || (!t.Any(c => "=<>:".Contains(c)) && children.Any(c => Match(c, t))));
        });
    }
    public static List<Row> Children(State s, string id) => new[] { "Device", "Team", "Wert" }.SelectMany(t => s[t].Where(x => x.V("terminId") == id).Select(x => new Row(x) { ["_type"] = t })).ToList();
    public static List<Change> Demo(DateTime date)
    {
        List<Change> changes = new();
        for (int i = 0; i < 12; i++)
        {
            int n = changes.Count;
            changes.Add(new("Patient", null, Row.Of("Patient Geburt Geschlecht PID", "Testperson " + (char)(65 + i), Day(new DateTime(1943 + i * 3, 2, 12)), i % 2 == 0 ? "w" : "m", "DEMO-" + i)));
            changes.Add(new("Fall", null, Row.Of("patientId Fallnummer Station Diagnose", "$ref:" + n, "TEST-" + i, new[] { "Stroke Unit", "Neurochirurgie", "Normalstation", "Onkologie" }[i % 4], "Fiktiver Fall")));
            changes.Add(new("Termin", null, Row.Of("fallId Datum Zeit Bereich Art Status ITN Untersuchung Personal Minuten IstMin", "$ref:" + (n + 1), Day(date), $"{8 + i % 4 * 2:00}:00", new[] { "DSA biplan", "CT", "MRT" }[i / 4], i < 4 ? "Intervention" : "Diagnostik", new[] { "Erledigt", "Läuft", "Bestätigt", "Geplant" }[i % 4], i == 0 ? "Ja" : "Nein", i < 4 ? new[] { "Thrombektomie", "MMA-Embolisation", "Flow-Diverter", "Aneurysma-Coiling" }[i] : i < 8 ? "CT nativ" : "MRT Schädel", new[] { "Dr. Demo A", "Dr. Demo B", "MTR Beispiel" }[i / 4], i < 4 ? "90" : "30", i % 4 == 0 ? "45" : "")));
            if (i < 4)
            {
                changes.Add(new("Gespräch", null, Row.Of("terminId Datum Zeit Arzt Status", "$ref:" + (n + 2), Day(date), $"{7 + i * 2:00}:30", "Dr. Demo B", i == 0 ? "Erledigt" : "Geplant")));
                changes.Add(new("Device", null, Row.Of("terminId Produkt Anzahl Verwendung", "$ref:" + (n + 2), "Demo " + (i % 2 + 1), "2", i == 0 ? "Verwendet" : "Geplant")));
            }
        }
        return changes;
    }
}
