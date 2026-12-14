static class Policy
{
    public static bool PeerCatalog(string group) => group is "Station" or "Personal" or "Produkt" or "Hersteller" or "Verwendung" or "Kategorie";
    static readonly HashSet<string> Clinical = new("Diagnose Notiz Indikation Erfolg Komplikationen Ergebnis FollowUp Bemerkung".Split());
    public static bool Sensitive(string field) => Clinical.Contains(field);
    public static bool Limited(string role) => role is "Lesen" or "Planung";
    public static bool Hidden(string table, string role) =>
        (table is "Protokoll" or "Zugriff" && role != "Admin") || (Limited(role) && table is "Team" or "Device" or "Wert" or "Abfrage");
    public static Row Project(string table, Row source, string role)
    {
        if (source == null || !Limited(role)) return source;
        var copy = new Row(source);
        foreach (var k in Clinical) copy.Remove(k);
        return copy;
    }
    public static void CheckAccess(string t, string role, Change op)
    {
        if (role == "Lesen" || t == "Protokoll" || Hidden(t, role) || t == "Stamm" && role != "Admin")
            throw new InvalidOperationException("Keine Schreibberechtigung.");
        if (op.After == null && (op.Before == null || t is "Patient" or "Fall" || role == "Planung" && t is "Termin" or "Gespräch"))
            throw new InvalidOperationException("Löschen gesperrt. Abgesagte Termine über den Status kennzeichnen.");
    }
    public static bool Locked(Row old, string field, string role)
    {
        if (old.V("Status") is not ("Läuft" or "Erledigt")) return false;
        if (field is "Datum" or "Zeit" or "Bereich" or "Art" or "Untersuchung") return true;
        if (field == "Status" && old.V("Status") == "Erledigt") return true;
        return role == "Planung";
    }
    public static void Normalize(string t, Row row, Row old, string role)
    {
        foreach (string k in row.Keys.ToArray())
        {
            string v = row[k].Trim();
            if (v.Length > 4096 || v.Any(ch => char.IsControl(ch) && ch is not ('\n' or '\r' or '\t'))) throw new InvalidOperationException("Ungültige Eingabe oder mehr als 4096 Zeichen.");
            if (Limited(role) && Clinical.Contains(k))
            {
                if (v.Length > 0) throw new InvalidOperationException("Klinische Angaben gesperrt.");
                row[k] = old?.V(k) ?? ""; continue;
            }
            if (t == "Termin" && old != null && v != old.V(k) && Locked(old, k, role))
                throw new InvalidOperationException("Termin läuft oder wurde abgeschlossen. Änderung dieses Feldes gesperrt.");
            if (t == "Termin" && k == "Status" && old?.V(k) == "Läuft" && v is not ("Läuft" or "Erledigt" or "Abgesagt"))
                throw new InvalidOperationException("Laufende Termine können nur abgeschlossen oder abgesagt werden.");
            if (k.EndsWith("Id", StringComparison.Ordinal) && old != null && old.V(k) != v)
                throw new InvalidOperationException("Bestehende Zuordnung ist geschützt.");
            if (k is "PID" or "Fallnummer")
            {
                v = v.Normalize(NormalizationForm.FormC).ToUpperInvariant();
                if (old != null && old.V(k) != "" && old.V(k) != v) throw new InvalidOperationException("Bestehende Kennung geschützt. Korrektur im Vier-Augen-Verfahren erforderlich.");
            }
            if (v != "" && k is "Datum" or "Frist" or "Erstellt" or "Geburt" or "Wiedervorlage" or "Erledigt")
            {
                var d = Research.Date(v) ?? throw new InvalidOperationException("Ungültiges Datum.");
                if (k == "Geburt" && d > DateTime.Today) throw new InvalidOperationException("Geburt liegt in der Zukunft.");
                v = Research.Day(d);
            }
            if (k == "Zeit" && v != "") v = TimeOnly.TryParseExact(v, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var time) ? time.ToString("HH:mm") : throw new InvalidOperationException("Zeit als HH:mm eingeben.");
            if (k is "Minuten" or "IstMin" or "Anzahl" && v != "" && (!int.TryParse(v, out int n) || n < 1 || n > 100000))
                throw new InvalidOperationException("Anzahl oder Dauer außerhalb des Eingabebereichs.");
            row[k] = v;
        }
        foreach (var k in t switch
        {
            "Patient" => new[] { "Patient" },
            "Termin" => new[] { "Datum", "Bereich", "Art", "Status" },
            "Gespräch" => new[] { "Datum", "Status" },
            "Plan" => new[] { "Typ", "Datum", "Zeile" },
            "Stamm" => new[] { "Gruppe", "Name" },
            "Abfrage" => new[] { "Name" },
            "Aufgabe" => new[] { "Aufgabe" },
            "Device" => new[] { "Produkt", "Anzahl" },
            "Team" => new[] { "Mitarbeiter" },
            "Wert" => new[] { "Feld" },
            _ => Array.Empty<string>()
        }) if (row.V(k) == "") throw new InvalidOperationException("Bitte zuerst ausfüllen: " + k);
        if (t == "Plan" && row.V("Typ") is not ("Dienst" or "Woche")) throw new InvalidOperationException("Plantyp ist ungültig.");
    }
}
