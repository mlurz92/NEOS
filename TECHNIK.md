# NEOS · Technische Dokumentation

Für den alternativen serverlosen Testmodus gilt [PEERS.md](PEERS.md). Die nachfolgende Netzwerkbeschreibung betrifft den bisherigen Client-Server-Modus.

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

Write-Operationen verwenden parametrisierte Werte in einer Transaktion und eine globale Revisionsnummer aus dem Änderungsprotokoll. Bei veraltetem Stand wird der gesamte Schreibvorgang abgewiesen. Neu laden und Eingabe wiederholen. Keine automatische Zusammenführung. Bei Verbindungsverlust nach Absenden vor Wiederholung stets den tatsächlichen Stand kontrollieren. Eine Bestandsabfrage liefert bei geänderter Version den rollenabhängigen Bestand. Der Schreibpfad liefert ausschließlich geänderte Datensätze. Nach Serverneustart erfordert eine neue Sitzungskennung einen Neuabgleich. Anfragen bis 4 MiB, Antworten bis 64 MiB. Betrieb mit großen Beständen ist nicht validiert.

## Getrennter Test im Domänennetz

Nur in einem von der IT isolierten Testnetz. Ein Serverprozess verwendet eine lokale DB. Keine SQLite-Datei über SMB teilen. In einer eigenen entpackten Kopie auf dem Testserver NEOS.json durch ein an die Domäne angepasstes Beispiel ersetzen.

    {"Mode":"server","RecoveryFingerprint":"SHA256-DES-OEFFENTLICHEN-ZERTIFIKATS","Host":"192.0.2.10","Port":48153,"Users":{"TEST\\DemoAdmin":"Admin","TEST\\DemoArzt":"Arzt","TEST\\DemoPlan":"Planung","TEST\\DemoLeser":"Lesen"}}

Server an eine eigene interne IP binden. Die IT muss für das Serverkonto einen eindeutigen Kerberos-SPN einrichten und DNS, Domänenzeit und Windows-Identitäten prüfen. TCP 48153 eingehend nur für die vorgesehenen Testclients im Domänenprofil zulassen. Keine Internetfreigabe. Im vorgesehenen Windows-Konto einmal NEOS.exe --initialize mit Recovery.cer und geprüftem SHA-256-Fingerabdruck ausführen. Anschließend NEOS.exe ohne Parameter starten. Kein Serverfenster. Prozessüberwachung und geordnetes Wartungsfenster über die IT. Je Client separate Kopie mit eigener NEOS.json.

    {"Mode":"client","Host":"neos.test.invalid","Port":48153,"SPN":"NEOS/neos.test.invalid"}

NegotiateStream verlangt gegenseitige Authentifizierung, Verschlüsselung und Signaturen. Fehlende Zuordnung sperrt die Verbindung. Keine automatische Rückkehr auf lokale Daten. Im aktiven Fenster wird alle 12 Sekunden auf Änderungen geprüft, sofern keine unbestätigte Zelle oder Suche aktiv ist. Nach Ausfall manuell neu laden. Server und Client müssen denselben Versionsstand verwenden.

Admin darf Stammdaten, Sicherungen und Protokoll nutzen. Arzt kann Fachdatensätze und Abfragen ändern sowie exportieren. Planung kann Patienten, Fälle, Termine, Gespräche, Pläne und Aufgaben bearbeiten. Lesen darf keine Datensätze ändern. Planung und Lesen erhalten keine Device-, Team-, Zusatzwert- oder Abfragezeilen. Diagnose, Notiz, Indikation, Erfolg, Komplikationen, Ergebnis, FollowUp und Bemerkung werden serverseitig entfernt. Alle zugelassenen Rollen sehen weiterhin Namen, Geburtstag, Kennungen und Terminart. Die Sperre der Exportfunktion verhindert keine Bildschirmkopien oder externe Weiterverarbeitung. Der lokale Testmodus verwendet Admin. Lokale Dateiberechtigungen sind gesondert einzurichten.

## Sicherung, Wiederherstellung und Diagnose

Lokale Sicherung einmal beim ersten Start des Tages, zentral beim Serverstart und alle 24 Stunden während der Laufzeit. Manuell in Einstellungen. SQLite Backup mit integrity_check nach Data/Sicherungen, Zeitstempel im Namen. Separat geschützte Kopien und Aufbewahrungsregeln durch die IT erforderlich. Sicherung und Hauptdatenbank verwenden denselben Schlüssel. Eine Schlüsseldatei allein ersetzt keine Sicherung.

### Schlüssel und Wiederherstellung

Bei der Initialisierung erzeugt NEOS 32 Zufallsbytes. Windows DPAPI bindet Data/NEOS.key an das Windows-Profil. Der Zweckparameter unterscheidet Server und Einzelplatz. Datenbank, Protokoll und Sicherungen nutzen SQLCipher. Die Anwendung verweigert eine fehlende Schlüsseldatei bei vorhandenem Bestand. Ein exklusiver Ordnerzugriff begrenzt lokale Parallelstarts. Nur einen Serverprozess je Bestand verwenden.

1. Vor dem ersten Serverstart ein RSA-Zertifikat mit mindestens 3072 Bit als öffentliches Recovery.cer bereitstellen. Den SHA-256-Fingerabdruck ohne Trennzeichen in NEOS.json eintragen. Der private Schlüssel verbleibt in der gesicherten IT-Verwahrung. Die Anwendung vergleicht den hinterlegten Fingerabdruck und die Gültigkeitsdauer. Eine vollständige PKI-Prüfung obliegt der IT.
2. Data/NEOS.recovery enthält den mit RSA-OAEP-SHA256 umhüllten Schlüssel. Separat geschützt und gemeinsam mit der Zuordnung zur Sicherung archivieren. Lokal ist das Zertifikat optional. Ohne Wiederherstellungsdatei ist bei Verlust des Windows-Profils keine profilübergreifende Rücksicherung vorgesehen.
3. Prozesse beenden. Unveränderten Originalordner und Sicherungen schützen. In einer getrennten, gleich konfigurierten Kopie die Sicherung nach Data/NEOS.db kopieren. Im gleichen Profil die zugehörige NEOS.key mitkopieren. Für den Profilwechsel stattdessen NEOS.recovery mitkopieren und keine vorhandene NEOS.key ersetzen. Zugehöriges Zertifikat mit privatem Schlüssel muss im persönlichen Zertifikatsspeicher des Wiederherstellungskontos verfügbar sein. NEOS.exe --recover ausführen. Die IT muss den Vorgang mit einer isolierten Kopie erproben und die anschließende Verwahrung des privaten Schlüssels sicherstellen.
4. Neu starten. Patienten-, Termin-, Geräte- und Plananzahl sowie Stichproben und Protokollstand gegen die Sicherungsdokumentation prüfen. Vor einer produktiven Nutzung müssen Rücksicherungszeit, Datenverlustfenster und Ausfallverfahren verbindlich festgelegt und erprobt sein.

### Diagnose

NEOS.log enthält UTC, Fehlertyp, Code und Methode. Bei einem blockierten Start keine Schutzmaßnahmen umgehen. Schreibrechte, Dateivollständigkeit, Windows-Profil, Zertifikate und Netzwerkzuordnung prüfen. Für ein Update eine separate Kopie mit geprüfter Version und gesicherten Daten verwenden. Alte Klartextdateien aus 1.0 sind inkompatibel. Keine automatische Übernahme.

Die Distribution enthält keine Signatur und keinen Windows-Dienstinstaller. Dateiberechtigungen, Festplattenverschlüsselung, Schlüsselverwaltung, NTFS-Schutz der Konfiguration, zentrale Überwachung, Aufbewahrung, Exportverzeichnisse und Zugriff auf Sicherungskopien sind von der IT festzulegen. Nur das vollständig entpackte Programm aus kontrollierter Quelle starten. Keine klinischen Daten in das GitHub-Repository, Workflow-Artefakte oder Fehlermeldungen übernehmen.
