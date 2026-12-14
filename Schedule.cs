static class Schedule
{
    public static void Mark(IEnumerable<Row> visits, IEnumerable<Row> team)
    {
        var staff = team.ToLookup(x => x.V("terminId"), x => x.V("Mitarbeiter"));
        var latest = new Dictionary<string, (DateTime End, Row Visit)>(StringComparer.OrdinalIgnoreCase);
        var sorted = visits.Select(r => (Visit: r, Date: Research.Date(r.V("Datum")), Time: r.V("Zeit"))).OrderBy(x => x.Date).ThenBy(x => x.Time, StringComparer.Ordinal);
        foreach (var (r, d, t) in sorted)
        {
            r.Remove("Konflikt");
            if (r.V("Status") == "Abgesagt" || d == null || !TimeOnly.TryParse(t, out var time)) continue;
            var start = d.Value + time.ToTimeSpan();
            var minutes = int.TryParse(r.V("Minuten"), out int n) && n > 0 ? n : 30;
            DateTime end = DateTime.MaxValue - start < TimeSpan.FromMinutes(minutes) ? DateTime.MaxValue : start.AddMinutes(minutes);
            var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (r.V("Bereich") != "") keys.Add("R:" + r.V("Bereich"));
            if (r.V("patientId") != "") keys.Add("P:" + r.V("patientId"));
            foreach (string name in staff[r.Id].Append(r.V("Personal"))) if (name != "") keys.Add("M:" + name);
            foreach (string key in keys)
            {
                if (latest.TryGetValue(key, out var last) && last.End > start)
                {
                    r["Konflikt"] = "Überschneidung mit " + last.Visit.V("Datum") + " " + last.Visit.V("Zeit") + " · " + last.Visit.V("Bereich");
                    last.Visit["Konflikt"] = "Überschneidung mit " + r.V("Datum") + " " + t + " · " + r.V("Bereich");
                    if (last.End >= end) continue;
                }
                latest[key] = (end, r);
            }
        }
    }

    public static void Apply(State s, List<Row> visits, List<Delta> changes)
    {
        var affected = new HashSet<string>();
        foreach (var change in changes)
        {
            var rows = s[change.Table];
            int i = rows.FindIndex(x => x.Id == change.Id);
            Row prev = i < 0 ? null : rows[i];
            if (change.Value == null) { if (i >= 0) rows.RemoveAt(i); }
            else if (i < 0) rows.Add(change.Value); else rows[i] = change.Value;
            switch (change.Table)
            {
                case "Termin": affected.Add(change.Id); break;
                case "Gespräch": affected.Add((prev ?? change.Value).V("terminId")); break;
                case "Patient":
                case "Fall":
                    string key = change.Table == "Patient" ? "patientId" : "fallId";
                    foreach (var v in visits.Where(x => x.V(key) == change.Id)) affected.Add(v.Id);
                    break;
            }
        }
        if (affected.Count == 0) return;
        visits.RemoveAll(x => affected.Contains(x.Id));
        if (affected.Count > 16) { visits.Clear(); visits.AddRange(Research.Join(s)); }
        else foreach (var id in affected)
        {
            var t = s.Find("Termin", id); if (t.Id == "") continue;
            var f = s.Find("Fall", t.V("fallId")); var p = s.Find("Patient", f.V("patientId"));
            visits.Add(Research.Merge(t, f, p, s["Gespräch"].FirstOrDefault(c => c.V("terminId") == id)));
        }
    }
}
