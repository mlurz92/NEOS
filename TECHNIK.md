# NEOS · Technische Dokumentation

## Build

C# / Windows Forms, .NET SDK 8.0.416 beim lokalen Build. Im Projektordner mit NuGet-Zugang für den Build ausführen.

    dotnet publish NEOS.csproj -c Release -r win-x64 --self-contained true -o out

Den Inhalt von out ohne Data, Logs oder lokale Konfigurationen zippen. Die EXE muss neben NEOS.json, schema.sql, Assets und den Laufzeitdateien liegen. NEOS.json wird mit Mode local ausgeliefert. Für den Programmstart ist kein Build-Werkzeug nötig. Microsoft.Data.Sqlite.Core 8.0.22, SQLitePCLRaw.provider.winsqlite3 2.1.11 und das SQLite der Windows-Installation übernehmen Datenzugriffe. Der Linux-Test verwendet SQLitePCLRaw.provider.sqlite3 und libsqlite3. Build und Tests benötigen keine Klinikdaten.

## Datenmodell und Feldverzeichnis

schema.sql enthält die vollständigen Feldnamen und Fremdschlüssel der Version 1. Alle Tabellen haben fortlaufende interne Ganzzahl-IDs. Unbekannte neuere Schemata werden abgelehnt. Noch keine Migration aus Altprogrammen.

| Tabelle | Bedeutung und Beziehung |
| --- | --- |
| Patient | Identität, Geburt, Geschlecht, externe PID und Notiz. Nichtleere PID eindeutig. |
| Fall | N zu 1 Patient. Nichtleere Fallnummer eindeutig. Station und Diagnose gelten je Fall. |
| Termin | N zu 1 Fall. Art trennt Intervention und Diagnostik. Minuten geplant, IstMin tatsächlich, ITN als Auswahl. Datum TT.MM.JJJJ, Zeit HH:mm. |
| Gespräch | Optional 1 zu 1 Termin. Eigener Status, Arzt und Zeitpunkt. |
| Device | N zu 1 Termin. Anzahl als positive Stückzahl, Maße ohne automatische Einheitenumrechnung, REF Artikel, LOT Charge, UDI Kennung. Maßeinheiten vor Auswertung vereinheitlichen. |
| Team, Wert | Je N zu 1 Termin. Mitarbeiter/Rolle sowie Zusatzfeld/Wert. |
| Stamm | Gruppe und Name eindeutig. Werte werden in Vorgänge als Text übernommen. Farbe RGB, Position numerische Reihenfolge, Inaktiv Ja blendet aus. |
| Plan | Eindeutige Kombination aus Typ, Datum und Zeile. Inhalt ist der Zellentext. |
| Aufgabe, Abfrage | Aufgaben samt Fristen und Wiedervorlage bzw. benannte Filterausdrücke. |
| Protokoll | UTC, Windows-Identität, Tabelle, Schlüssel, vorheriger und neuer Zeilenstand als JSON. Enthält auch gelöschte Werte. |

Write-Operationen verwenden parametrisierte Werte in einer Transaktion und eine globale Revisionsnummer aus dem Änderungsprotokoll. Bei veraltetem Stand wird der gesamte Schreibvorgang abgewiesen. Neu laden und Eingabe wiederholen. Keine automatische Zusammenführung. Bei Verbindungsverlust nach Absenden vor Wiederholung stets den tatsächlichen Stand kontrollieren. Die Anzeige lädt den gesamten Bestand. Nachrichtenlimit 64 MiB. Betrieb mit großen Beständen ist nicht validiert.

## Getrennter Test im Domänennetz

Nur in einem von der IT isolierten Testnetz. Ein Serverprozess verwendet eine lokale DB. Keine SQLite-Datei über SMB teilen. In einer eigenen entpackten Kopie auf dem Testserver NEOS.json durch ein an die Domäne angepasstes Beispiel ersetzen.

    {"Mode":"server","Host":"192.0.2.10","Port":48153,"Users":{"TEST\\DemoAdmin":"Admin","TEST\\DemoArzt":"Arzt","TEST\\DemoPlan":"Planung","TEST\\DemoLeser":"Lesen"}}

Server an eine eigene interne IP binden. Die IT muss für das Serverkonto einen eindeutigen Kerberos-SPN einrichten und DNS, Domänenzeit und Windows-Identitäten prüfen. TCP 48153 eingehend nur für die vorgesehenen Testclients im Domänenprofil zulassen. Keine Internetfreigabe. NEOS.exe als Server im vorgesehenen Windows-Konto starten. Kein Serverfenster. Prozessüberwachung und geordnetes Wartungsfenster über die IT. Je Client separate Kopie mit eigener NEOS.json.

    {"Mode":"client","Host":"neos.test.invalid","Port":48153,"SPN":"NEOS/neos.test.invalid"}

NegotiateStream verlangt gegenseitige Authentifizierung, Verschlüsselung und Signaturen. Fehlende Zuordnung sperrt die Verbindung. Keine automatische Rückkehr auf lokale Daten. Im aktiven Fenster wird alle 12 Sekunden auf Änderungen geprüft, sofern keine unbestätigte Zelle oder Suche aktiv ist. Nach Ausfall manuell neu laden. Server und Client müssen denselben Versionsstand verwenden.

Admin darf Stammdaten, Sicherungen und Protokoll nutzen. Arzt kann Fachdatensätze und Abfragen ändern sowie exportieren. Planung kann Patienten, Fälle, Termine, Gespräche, Pläne und Aufgaben bearbeiten. Lesen darf keine Datensätze ändern. Alle zugelassenen Rollen erhalten identifizierende Daten. Die Sperre der Exportfunktion verhindert keine Bildschirmkopien oder externe Weiterverarbeitung. Der lokale Testmodus verwendet Admin. Lokale Dateiberechtigungen sind gesondert einzurichten.

## Sicherung, Wiederherstellung und Diagnose

Lokale Sicherung einmal beim ersten Start des Tages, zentral beim Serverstart und alle 24 Stunden während der Laufzeit. Manuell in Einstellungen. SQLite Backup mit integrity_check nach Data/Sicherungen, Zeitstempel im Namen. Separat geschützte Kopien und Aufbewahrungsregeln durch die IT erforderlich. Zur Wiederherstellung alle Prozesse beenden, gesamten Data-Ordner sichern und umbenennen, neuen Data-Ordner anlegen und geprüfte Sicherung als NEOS.db hineinkopieren. In einer isolierten Kopie prüfen, bevor der Bestand wieder genutzt wird. Bei Update in neuem Programmordner nur gesicherte Daten und geprüfte Konfiguration übernehmen.

Bei Startproblemen Schreibrechte, vollständiges Entpacken, Architektur, Windows-Systembibliotheken und NEOS.log prüfen. Das Protokoll für technische Fehler erfasst Zeitpunkt, Fehlertyp, Fehlercode und Methode. Die Datenbank, Protokolle, Konfigurationen und Sicherungen gehören niemals in das öffentliche Repository. Keine integrierte Verschlüsselung ruhender Daten. Schutz durch Windows-Dateirechte und verschlüsselte Datenträger ist separat erforderlich.
