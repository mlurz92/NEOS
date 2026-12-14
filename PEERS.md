# NEOS 1.1 Preview 11 · Serverloser Testbetrieb

Nur synthetische Daten auf vertrauenswürdigen PCs im isolierten Testnetz. Die Standardinstallation bleibt im Einzelplatzmodus. Kein separater NEOS-Server, keine Dateifreigabe und kein Internetdienst. Jede laufende Anwendung nimmt auf ihrer eigenen Adresse Verbindungen an. Jeder Rechner enthält den gesamten fachlichen Datenbestand einschließlich der Änderungshistorie. Zugriffs- und Sicherungsprotokolle sowie Schlüssel bleiben gerätespezifisch.

## Neue Gruppe einrichten

1. Zwei bis zwanzig separate Windows-PCs mit festen internen IP-Adressen und identischer Version verwenden. Jeweils die portable ZIP in einen **neuen**, lokal beschreibbaren Ordner entpacken. Keine alten Data-Ordner verwenden. NEOS noch nicht normal starten. Keine bestehenden Datenbanken zusammenkopieren.
2. In jedem Ordner NEOS.json zunächst auf `{"Mode":"peer"}` setzen. Im betreffenden Windows-Konto über die Eingabeaufforderung im Programmordner `NEOS.exe --peer-id` starten. Peer-ID.txt enthält den öffentlichen SHA-256-Fingerabdruck und das Windows-Konto. Die Datei Data/Peer.key bleibt auf diesem Gerät. Sie wird mit Windows-DPAPI geschützt. Das selbstsignierte Gerätezertifikat gilt zwei Jahre.
3. Fingerabdrücke unabhängig am jeweiligen Gerät vergleichen. Dieselbe vollständige Liste einschließlich des eigenen Rechners auf **jedem** Gerät in NEOS.json eintragen. Platzhalter im Beispiel ersetzen. Fingerabdrücke als 64 Großbuchstaben bzw. Ziffern ohne Trennzeichen. Doppelte Backslashes für Kontonamen beibehalten.

```json
{
  "Mode": "peer",
  "Peers": [
    {"Address":"192.0.2.11","Port":47650,"Fingerprint":"FINGERABDRUCK_A","Account":"PC-A\\Test","Role":"Admin"},
    {"Address":"192.0.2.12","Port":47650,"Fingerprint":"FINGERABDRUCK_B","Account":"PC-B\\Test","Role":"Arzt"}
  ]
}
```

4. Die IT erlaubt TCP auf dem eingetragenen Port nur zwischen den Teilnehmeradressen. Keine Portweiterleitung ins Internet. Rollen Admin, Arzt, Planung und Lesen werden pro Gerät und Konto konfiguriert. Alle Teilnehmer sind technisch vertrauenswürdig zu behandeln. Die Rollen begrenzen die Oberfläche, der vollständige Datenbestand liegt auch auf Lesegeräten.
6. Zum Ausfalltest B schließen und auf A eine neue Aufgabe speichern. A offen lassen. B erneut starten, Abgleich und Aufgabe auf B prüfen. Nach dem Schließen findet keine weitere Kommunikation statt. Ein dauerhaft ausgeschalteter PC kann exklusive Änderungen enthalten.

## Grenzen von Preview 11

Neue Testgruppe erforderlich. Die Version führt ein inkompatibles Protokoll ein. Alte Gruppen vollständig sichern, Originalinstallationen unberührt lassen. Keine automatische Übernahme von Vorversionen. Keine alten Ordner, Schlüssel oder Sicherungen in neue Peer-Gruppen kopieren. Der Installer ist für Neuinstallationen vorgesehen. Der Modus local bleibt ein separater Einzelplatz. Die Modi server und client werden abgelehnt.

Die Titelleiste meldet den letzten Abgleich. Unter Einstellungen zeigt Teilnehmer einen Stand je Gegenstelle. Jetzt abgleichen aktualisiert zusätzlich. Der Vergleich gilt nur für die erreichten Gegenstellen zum jeweiligen Prüfzeitpunkt. Lokal gespeichert ist keine Empfangsbestätigung. Vor dem Beenden die anderen PCs abgleichen und die Daten auf einem zweiten Gerät prüfen. Getrennte Sicherungen pro Gerät einschließlich Journal vorhalten. Bei Schlüsselverlust oder Geräteaustausch ist die Wiederherstellung der Peer-Identität nicht freigegeben.

Bei einem Versionswechsel während der Bearbeitung kann eine zurückgewiesene Eingabe als lokaler Entwurf gespeichert werden. Im Reiter Entwürfe mit Rechtsklick vergleichen und erneut speichern. Das ist von bereits bestätigten lokalen Änderungen zu unterscheiden. Neue Datensätze bei veränderter Ausgangsversion und Löschungen werden nicht automatisch wiederholt.

## Journal 7 und Netzwerkprotokoll 11

Die Geräte verwenden gegenseitige TLS-Zertifikatsprüfung und eine feste Teilnehmerliste. Port 47650 ist der Standard. Adressen und Ports dürfen nach Beenden aller Clients auf allen Geräten einheitlich aktualisiert werden. Rollen-, Konto- oder Mitgliedschaftswechsel erfordern eine neue Gruppe. Gerätelisten außerhalb der Software vergleichen. Keine selbstständige Aufnahme oder Sperrung im Betrieb. Der private Schlüssel verbleibt im jeweiligen Windows-Profil. Fehlende Sicherheitsfreigaben, ungeprüfte Offline-Fristen und der vollständige lokale Datenzugriff begrenzen diesen Modus auf isolierte Tests. Administratoren dürfen Einträge unter Station, Personal, Produkt, Hersteller, Verwendung und Kategorie hinzufügen und bearbeiten. Bestehende Namen und Gruppen bleiben fest. Deaktivieren statt löschen. Exporte bleiben im Netz gesperrt.

Neue Vorgänge enthalten Transaktions-UUID, Ereignis-UUIDs, Ursprung, Sequenz, Kontodaten, UTC-Zeit und die sortierte Menge bekannter Vorgängerhashes. Primärschlüssel für Neuanlagen werden als positive Teilwerte aus Ereignis-UUIDs abgeleitet. Sie sind keine vollständigen UUID-Entitätsschlüssel. Die Signatur umfasst NEOS/v7/ und das UTF-8-JSON des Eintrags ohne Signatur im .NET-Serialisierungsformat. Der Empfänger prüft Ursprung, Signatur, Netzwerk und Abhängigkeiten. Die lokale Datenbanktransaktion umfasst Änderungen, Audit und PeerLog. Bei jedem Abruf übermittelt das Gerät seine bekannten Hashes und erhält höchstens einen fehlenden Originalvorgang in lokaler Empfangsreihenfolge. Der Abgleich startet parallel mit maximal sechs Gegenstellen und anschließend zyklisch sowie nach lokalen Änderungen. Kein Snapshot-Transfer, keine Verdichtung, kein Einzelnachweis für jeden Vorgang. Die Nachrichtengrenze von 4 MiB begrenzt große Historien.

Unabhängige Datensätze und die beiden Aufgabenfelder Beschreibung und Bemerkung können zusammengeführt werden. Bei nicht auflösbarer Kollision verbleiben der lokale Stand und die signierte Gegenfassung getrennt. Einstellungen zeigt unter Konflikte die betroffene Tabelle und Herkunft. Die gesamte betroffene Replik sperrt weitere Schreibvorgänge. Unterschiedliche Anzeigen sind möglich. Arbeit abbrechen, alle Kopien sichern, niemals durch Überschreiben vereinigen. Das ist keine vollständige Konfliktauflösung oder garantierte Konvergenz. Für einzelne Aufgabenkonflikte gilt das nachfolgende Verfahren.

## Bestätigungsstand

Nur mit Preview 11 in einer neuen Testgruppe verwenden. Der authentifizierte Abruf meldet zusätzlich offene Konflikte. NEOS speichert pro Gegenstelle die letzte übereinstimmende Journalrevision mit SHA-256 und Zeitpunkt der ersten Bestätigung dieser Revision. Eine frühere Bestätigung belegt weder aktuelle Erreichbarkeit noch identische Fachdaten oder ein Backup. Bei lokaler Sperre oder gemeldetem Konflikt wird kein neuer Gleichstand bestätigt. Die lokale Datenbank verlangt beim Start synchronous=EXTRA und DELETE oder WAL. Die Startprüfung des Journals kontrolliert auch die fortlaufenden lokalen Eintragsnummern und gespeicherten Ursprungssequenzen.

## Archiv und Rücksicherungsprobe

Vor dem Einrichten in NEOS.json optional "ArchiveRoot" als absoluten Pfad zu einem vorhandenen, zugriffsbeschränkten und getrennten Testlaufwerk außerhalb des Programmordners angeben. Ohne diese Einstellung bleibt es bei der lokalen Sicherung. Bei gesetztem Pfad entsteht bei jedem regulären Start und bei manueller Sicherung eine neue Kopie. Ein nicht erreichbares Ziel kann den Start verhindern. Für Aufbewahrung, Speicherplatz, Zugriffsschutz und getrennte Schlüsselvorsorge ist der Betreiber zuständig. Keine privaten Geräteschlüssel in das Archiv kopieren.

Unter Einstellungen als Administrator „Rücksicherung testen“ wählen und den fertigen Paketordner auswählen. Verzeichnisse mit der Endung .partial sind unvollständig. NEOS prüft eine temporäre Kopie mit dem vorhandenen Datenbankschlüssel, vergleicht HMAC und Dateihash und prüft Datenbank und ggf. Peer-Journal. Das Ergebnis wird protokolliert. Es erfolgt kein Austausch der Arbeitsdatenbank. Kein Ersatz für einen Test mit verlorenem Gerät, separatem Wiederherstellungsschlüssel und Zusammenführung abweichender Restjournale.

## Einzelne Aufgabenkonflikte prüfen

Nur im neuen Testnetz mit Version 11 des Netzwerkprotokolls. Alle Kopien vor der Entscheidung sichern. Unter Einstellungen bei Schreibsperre „Aufgabe prüfen“ öffnen. Eine Entscheidung ist nur für zwei parallele Änderungen desselben Felds Beschreibung oder Bemerkung mit identischer Basis ohne weitere abweichende Vorgänge möglich. Beide Bearbeitungen und die begründete Auswahl bleiben im signierten Journal. Im Testnetz ist das Admin-Gerät mit dem alphabetisch ersten Zertifikatfingerabdruck zuständig. Diese technische Zuordnung ersetzt keine fachliche Autorisierung. Falls kein solches Gerät erreichbar ist, bleibt der Konflikt offen. Nach der Entscheidung auf den übrigen Geräten erneut abgleichen, gegebenenfalls mehrfach. Auf allen beteiligten Geräten die Aufgabe und den Journalstand vergleichen. Keine Übernahme über Versionsgrenzen und keine Zusammenführung anderer Konfliktarten.
