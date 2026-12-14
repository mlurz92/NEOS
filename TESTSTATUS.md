# Testprotokoll · 1.0 Preview 1 · 14.12.2026

Ausschließlich synthetische Testfälle. Kein produktiver Einsatz.

| Prüfung | Ergebnis |
| --- | --- |
| Release-Publish für win-x64 auf Linux | Erfolgreich kompiliert, .NET-Laufzeit im Paket |
| SQLite unter Linux, dotnet run --project Tests | Bestanden mit zwölf fiktiven Fällen. Anlage verknüpfter Daten, Alter vor/nach Geburtstag, kombinierte Filter, Ablehnung veralteter Revision und unzulässiger Rollen, Rollback bei Fremdschlüsselfehler, Backup und Wiederöffnung, JSON-Rundlauf und Identitätsänderung. |
| Export | XLSX-Testdatei mit openpyxl geöffnet. Sonderzeichen und als Text gespeicherte Formel geprüft. CSV-Test für führendes Gleichheitszeichen bestanden. |
| Windows-Start und Oberfläche | Im lokalen Linux-Build nicht ausgeführt. Windows-Workflow mit --smoke vorhanden. Erst durch erfolgreichen Lauf nachgewiesen. |
| Netzwerk, Windows-Anmeldung und gleichzeitige Clients | Nicht praktisch getestet. |
| Druck/PDF, DPI, Windows 10/11, restriktive IT-Umgebung, Leistung und Langzeitstabilität | Nicht abgenommen. |

## Offene Anforderungen

- Keine klinische Freigabe, keine Code-Signatur, keine integrierte Verschlüsselung der Datenbank oder der Exporte, kein manipulationssicheres externes Audit, keine automatischen Aufbewahrungsfristen. Keine fein granulare Forschungsrolle ohne Identitätszugriff. Die gebündelte Laufzeit vor produktiver Nutzung auf einen freigegebenen, unterstützten Patchstand aktualisieren.
- Mehrbenutzerbetrieb ist eine experimentelle Serverimplementierung. Keine Offline-Warteschlange, kein Konfliktvergleich einzelner Zellen. Globaler Konfliktschutz kann voneinander unabhängige Änderungen abweisen. Änderungen und Filter können die UI während der Datenübertragung blockieren. Kein Lasttest, kein automatisches Wiederanlaufen des Servers.
- Tabellen aktualisieren Sortierung, abhängige Ansichten und einige Farben beim erneuten Laden. Keine vollständige Excel-Kompatibilität, kein Undo oder Drag-and-drop. Mehrzelliges Einfügen ist nicht atomar. Bei leerem Namen können unvollständige Fälle entstehen. Keine automatische Zusammenführung von Dubletten. Kein eigener Editor für unzugeordnete Fälle.
- Wochenplan hat eine gemeinsame Vorlage, keine versionierten Vorlagensätze oder regelbasierten Wiederholungen. Keine automatische Dienstübernahme, keine vollumfängliche Abwesenheitsprüfung, keine wiederkehrenden Aufgabenerinnerungen. Dienstzeiten sind nicht als Intervalle validiert.
- Konfigurierbare Zusatzwerte sind Textfelder. Produkte und Personal werden als Namenswerte übernommen. Keine typisierten indikationsspezifischen Formulare oder automatische Produktvariantenübernahme. Keine vollständige grafische Abfragebaum- oder Berichtserstellung. Diagramme als Balkenverteilung. Keine Hintergrundabfragen und keine direkte PDF-Erzeugung ohne Windows-Drucker. Wiederherstellung erfolgt manuell. 
- Grafische Übereinstimmung mit den Vorlagen ist noch nicht visuell auf Windows geprüft.

## Nächste Abnahme

In einer frischen Kopie je Windows-Zielsystem mit Standardbenutzer starten. Die elf Module bei 100, 125 und 150 Prozent öffnen. Testfälle anlegen, neu starten, Aufklärung verknüpfen, mehrere Geräte erfassen, Fallzuordnung und Wochenkopie prüfen. Zwei Testkonten mit derselben Revision gleichzeitig speichern lassen, Verbindung während des Speicherns unterbrechen, Neuabgleich prüfen. Backup getrennt wiederherstellen und mit der Quelle vergleichen. Nur mit fiktiven Daten.
