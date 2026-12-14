using System.Text.RegularExpressions;

// OR alternatives contain AND clauses. Conditions on one alias must bind to
// one physical child row. Different positive aliases require distinct rows.
sealed class Query
{
    static readonly Regex Field = new(@"^(?:(Device|Team|Wert)([1-9]\d?)?\.)?([\p{L}\d_]+)\s*(!=|!:|<=|>=|=|:|<|>)(.*)$", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(200));
    sealed record Term(string Scope, string Alias, string Key, string Op, string Value, bool Negative)
    {
        public bool Test(Row row)
        {
            if (Key == "") return row.Any(x => x.Key is not ("_type" or "id" or "patientId" or "fallId" or "terminId" or "Konflikt") && x.Value.Contains(Value, StringComparison.OrdinalIgnoreCase));
            string a = row.TryGetValue(Key, out var s) ? s : row.FirstOrDefault(x => x.Key.Equals(Key, StringComparison.OrdinalIgnoreCase)).Value;
            if (a == null) return false;
            if (Op == ":") return a.Contains(Value, StringComparison.OrdinalIgnoreCase);
            if (Op == "=") return a.Equals(Value, StringComparison.OrdinalIgnoreCase);
            int cmp;
            if (Research.Date(a) is DateTime da && Research.Date(Value) is DateTime db) cmp = da.CompareTo(db);
            else if (TimeOnly.TryParseExact(a, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var ta) && TimeOnly.TryParseExact(Value, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tb)) cmp = ta.CompareTo(tb);
            else if (decimal.TryParse(a.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var x) && decimal.TryParse(Value.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var y)) cmp = x.CompareTo(y);
            else return false;
            return Op switch { ">=" => cmp >= 0, "<=" => cmp <= 0, ">" => cmp > 0, "<" => cmp < 0, _ => false };
        }
    }
    sealed class Group
    {
        public Term[] Direct, Exclusions;
        public (string Scope, Term[][] Aliases)[] Positive;
        public Group(Term[] terms)
        {
            Direct = terms.Where(t => t.Scope == "").ToArray();
            Exclusions = terms.Where(t => t.Scope != "" && t.Negative).ToArray();
            Positive = terms.Where(t => t.Scope != "" && !t.Negative).GroupBy(t => t.Scope).Select(g => (g.Key, g.GroupBy(x => x.Alias).Select(xs => xs.ToArray()).ToArray())).ToArray();
        }
        public bool Test(Row row, IEnumerable<Row> children)
        {
            foreach (var t in Direct)
            {
                if (t.Negative && t.Key != "" && !row.Keys.Any(k => k.Equals(t.Key, StringComparison.OrdinalIgnoreCase))) return false;
                bool hit = t.Test(row) || t.Key == "" && children.Any(t.Test);
                if (hit == t.Negative) return false;
            }
            foreach (var t in Exclusions) if (children.Any(c => c.V("_type") == t.Scope && t.Test(c))) return false;
            foreach (var (scope, aliases) in Positive)
            {
                if (aliases.Length == 1) { if (!children.Any(c => c.V("_type") == scope && aliases[0].All(t => t.Test(c)))) return false; continue; }
                var choices = children.Where(c => c.V("_type") == scope).ToArray();
                if (choices.Length < aliases.Length) return false;
                var owner = Enumerable.Repeat(-1, choices.Length).ToArray();
                bool Bind(int alias, bool[] visited)
                {
                    for (int i = 0; i < choices.Length; i++)
                    {
                        if (visited[i] || !aliases[alias].All(t => t.Test(choices[i]))) continue;
                        visited[i] = true;
                        if (owner[i] < 0 || Bind(owner[i], visited)) { owner[i] = alias; return true; }
                    }
                    return false;
                }
                for (int i = 0; i < aliases.Length; i++) if (!Bind(i, new bool[choices.Length])) return false;
            }
            return true;
        }
    }
    readonly List<Group> groups = new();
    public string Error { get; private set; } = "";
    public static string Conjoin(string expression, List<string> terms)
    {
        if (terms.Count == 0) return expression.Trim();
        string suffix = string.Join("; ", terms);
        return string.IsNullOrWhiteSpace(expression) ? suffix : string.Join(" | ", expression.Split('|').Select(x => x.Trim() + "; " + suffix));
    }
    public Query(string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        if (text.Length > 1800) { Error = "Suchausdruck zu lang."; return; }
        foreach (var part in text.Split('|'))
        {
            var list = new List<Term>();
            foreach (var raw in part.Split(';'))
            {
                string term = raw.Trim(); bool neg = term.StartsWith('!');
                if (neg) term = term[1..].Trim();
                if (term == "") { Error = "Leere Suchbedingung."; return; }
                var match = Field.Match(term);
                if (!match.Success || TimeOnly.TryParseExact(term, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                {
                    if (term.IndexOfAny(['=', '<', '>']) >= 0) { Error = "Vergleich prüfen: " + term; return; }
                    list.Add(new("", "", "", "", term, neg)); continue;
                }
                string scope = match.Groups[1].Value.ToLowerInvariant() switch { "device" => "Device", "team" => "Team", "wert" => "Wert", _ => "" };
                string key = match.Groups[3].Value, op = match.Groups[4].Value, v = match.Groups[5].Value.Trim();
                if (scope != "" && !ChildFields[scope].Contains(key)) { Error = "Unbekanntes Feld: " + key; return; }
                if (op.StartsWith('!')) { op = op[1..]; neg = !neg; }
                if (v == "" && op != "=") { Error = "Vergleichswert fehlt."; return; }
                string alias = match.Groups[2].Success ? match.Groups[2].Value : "1";
                list.Add(new(scope, alias, key, op, v, neg));
            }
            groups.Add(new Group(list.ToArray()));
        }
    }
    static readonly Dictionary<string, HashSet<string>> ChildFields = new()
    {
        ["Device"] = new("Produkt Hersteller Kategorie Modell Durchmesser Länge Innen Außen Größe Anzahl REF LOT UDI Beschichtung Material Generation Implantiert Verwendung Bemerkung".Split(), StringComparer.OrdinalIgnoreCase),
        ["Team"] = new("Mitarbeiter Rolle".Split(), StringComparer.OrdinalIgnoreCase),
        ["Wert"] = new("Feld Wert".Split(), StringComparer.OrdinalIgnoreCase)
    };
    public bool Test(Row row, IEnumerable<Row> children) => Error == "" && (groups.Count == 0 || groups.Any(g => g.Test(row, children)));
}
