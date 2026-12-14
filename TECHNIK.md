# NEOS · Technische Dokumentation

Netzwerkbetrieb ausschließlich über [PEERS.md](PEERS.md). Der alte Server- und Clientmodus wird abgewiesen.

## Build

C# / Windows Forms, .NET SDK 10.0.405 beim lokalen Build. Im Projektordner mit NuGet-Zugang für den Build ausführen.

    dotnet publish NEOS.csproj -c Release -r win-x64 --self-contained true -o out

Den Inhalt von out ohne Data, Logs oder lokale Konfigurationen zippen. Die EXE muss neben NEOS.json, schema.sql, Assets und den Laufzeitdateien liegen. NEOS.json wird mit Mode local ausgeliefert. Für den Programmstart ist kein Build-Werkzeug nötig. Microsoft.Data.Sqlite.Core 10.0.16 und SQLitePCLRaw.bundle_e_sqlcipher 2.1.11 werden unter Windows und Linux verwendet. Abhängigkeiten über packages.lock.json und dotnet restore --locked-mode prüfen. Die native SQLCipher-Bibliothek stammt aus einer Community-Distribution. Komponentenfreigabe und unabhängige Prüfung stehen aus. Build und Tests benötigen keine Klinikdaten.

## Datenmodell und Feldverzeichnis

schema.sql enthält die vollständigen Feldnamen und Fremdschlüssel der Version 2. Alle Tabellen haben fortlaufende interne Ganzzahl-IDs. Unbekannte neuere Schemata werden abgelehnt. Noch keine Migration aus Altprogrammen.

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
| Muster | Benannte Wochenmuster nach Tätigkeit und Wochentag. |
| Zugriff | Benutzer, Rolle, Zeit und Versionsstand bei Auslieferung eines vollständigen Datenstands. |
| Protokoll | UTC, Windows-Identität, Tabelle, Schlüssel, vorheriger und neuer Zeilenstand als JSON. Enthält auch gelöschte Werte. |

Im Peer-Modus wird die Revision aus der lokalen Journalgröße abgeleitet. Zwei gleich große Journale können unterschiedliche Einträge enthalten. Der Vergleich benutzt die sortierten SHA-256-Kennungen der signierten Transaktionen. Der Ereignisverlauf wird nicht komprimiert. Die Gruppenzuordnung und privaten Geräteschlüssel bleiben fest.


## Sicherung, Wiederherstellung und Diagnose

Lokale Sicherung einmal beim ersten Start des Tages je Gerät. Manuell in Einstellungen. SQLite Backup mit integrity_check nach Data/Sicherungen, Zeitstempel im Namen. Separat geschützte Kopien und Aufbewahrungsregeln durch die IT erforderlich. Sicherung und Hauptdatenbank verwenden denselben Schlüssel. Eine Schlüsseldatei allein ersetzt keine Sicherung.

### Schlüssel und Wiederherstellung

Bei der Initialisierung erzeugt NEOS 32 Zufallsbytes. Windows DPAPI bindet Data/NEOS.key an das Windows-Profil. Der Zweckparameter unterscheidet Peer-Gruppe und Einzelplatz. Datenbank, Protokoll und Sicherungen nutzen SQLCipher. Die Anwendung verweigert eine fehlende Schlüsseldatei bei vorhandenem Bestand. Ein exklusiver Ordnerzugriff begrenzt lokale Parallelstarts. Nur einen Prozess je Bestand verwenden.

1. Optional vor dem ersten Start ein RSA-Zertifikat mit mindestens 3072 Bit als öffentliches Recovery.cer bereitstellen. Den SHA-256-Fingerabdruck ohne Trennzeichen in NEOS.json eintragen. Der private Schlüssel verbleibt in der gesicherten IT-Verwahrung. Die Anwendung vergleicht den hinterlegten Fingerabdruck und die Gültigkeitsdauer. Eine vollständige PKI-Prüfung obliegt der IT.
2. Data/NEOS.recovery enthält den mit RSA-OAEP-SHA256 umhüllten Schlüssel. Separat geschützt und gemeinsam mit der Zuordnung zur Sicherung archivieren. Lokal ist das Zertifikat optional. Ohne Wiederherstellungsdatei ist bei Verlust des Windows-Profils keine profilübergreifende Rücksicherung vorgesehen.
3. Nur Einzelplatz. Für Peer-Kopien ist das folgende Verfahren nicht freigegeben. Prozesse beenden. Unveränderten Originalordner und Sicherungen schützen. In einer getrennten, gleich konfigurierten Kopie die Sicherung nach Data/NEOS.db kopieren. Im gleichen Profil die zugehörige NEOS.key mitkopieren. Für den Profilwechsel stattdessen NEOS.recovery mitkopieren und keine vorhandene NEOS.key ersetzen. Zugehöriges Zertifikat mit privatem Schlüssel muss im persönlichen Zertifikatsspeicher des Wiederherstellungskontos verfügbar sein. NEOS.exe --recover ausführen. Die IT muss den Vorgang mit einer isolierten Kopie erproben und die anschließende Verwahrung des privaten Schlüssels sicherstellen.
4. Neu starten. Patienten-, Termin-, Geräte- und Plananzahl sowie Stichproben und Protokollstand gegen die Sicherungsdokumentation prüfen. Vor einer produktiven Nutzung müssen Rücksicherungszeit, Datenverlustfenster und Ausfallverfahren verbindlich festgelegt und erprobt sein.

### Diagnose

NEOS.log enthält UTC, Fehlertyp, Code und Methode. Bei einem blockierten Start keine Schutzmaßnahmen umgehen. Schreibrechte, Dateivollständigkeit, Windows-Profil, Zertifikate und Netzwerkzuordnung prüfen. Für ein Update eine separate Kopie mit geprüfter Version und gesicherten Daten verwenden. Alte Klartextdateien aus 1.0 sind inkompatibel. Keine automatische Übernahme.

Die Distribution enthält keine Signatur und keinen Windows-Dienstinstaller. Dateiberechtigungen, Festplattenverschlüsselung, Schlüsselverwaltung, NTFS-Schutz der Konfiguration, zentrale Überwachung, Aufbewahrung, Exportverzeichnisse und Zugriff auf Sicherungskopien sind von der IT festzulegen. Nur das vollständig entpackte Programm aus kontrollierter Quelle starten. Keine klinischen Daten in das GitHub-Repository, Workflow-Artefakte oder Fehlermeldungen übernehmen.