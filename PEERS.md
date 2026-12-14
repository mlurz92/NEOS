# NEOS 1.1 Preview 6 · Serverloser Testbetrieb

Nur synthetische Daten auf vertrauenswürdigen PCs im isolierten Testnetz. Die Standardinstallation bleibt im Einzelplatzmodus. Kein separater NEOS-Server, keine Dateifreigabe und kein Internetdienst. Jede laufende Anwendung nimmt auf ihrer eigenen Adresse Verbindungen an. Jeder Rechner enthält den gesamten fachlichen Datenbestand einschließlich der Änderungshistorie. Zugriffs- und Sicherungsprotokolle sowie Schlüssel bleiben gerätespezifisch.

## Neue Gruppe einrichten

1. Zwei bis zwölf separate Windows-PCs mit festen internen IP-Adressen und identischer Version verwenden. Jeweils die portable ZIP in einen **neuen**, lokal beschreibbaren Ordner entpacken. Keine alten Data-Ordner verwenden. NEOS noch nicht normal starten. Keine bestehenden Datenbanken zusammenkopieren.
2. In jedem Ordner NEOS.json zunächst auf `{"Mode":"peer"}` setzen. Im betreffenden Windows-Konto über die Eingabeaufforderung im Programmordner `NEOS.exe --peer-id` starten. Peer-ID.txt enthält den öffentlichen SHA-256-Fingerabdruck und das Windows-Konto. Die Datei Data/Peer.key bleibt auf diesem Gerät. Sie wird mit Windows-DPAPI geschützt. Das selbstsignierte Gerätezertifikat gilt zwei Jahre.
3. Fingerabdrücke unabhängig am jeweiligen Gerät vergleichen. Dieselbe vollständige Liste einschließlich des eigenen Rechners auf **jedem** Gerät in NEOS.json eintragen. Platzhalter im Beispiel ersetzen. Fingerabdrücke als 64 Großbuchstaben bzw. Ziffern ohne Trennzeichen. Doppelte Backslashes für Kontonamen beibehalten.

```json
{
  "Mode": "peer",
  "Peers": [
    {"Address":"192.0.2.11","Port":48154,"Fingerprint":"FINGERABDRUCK_A","Account":"PC-A\\Test","Role":"Admin"},
    {"Address":"192.0.2.12","Port":48154,"Fingerprint":"FINGERABDRUCK_B","Account":"PC-B\\Test","Role":"Arzt"}
  ]
}
```

4. Die IT erlaubt TCP auf dem eingetragenen Port nur zwischen den Teilnehmeradressen. Keine Portweiterleitung ins Internet. Rollen Admin, Arzt, Planung und Lesen werden pro Gerät und Konto konfiguriert. Alle Teilnehmer sind technisch vertrauenswürdig zu behandeln. Die Rollen begrenzen die Oberfläche, der vollständige Datenbestand liegt auch auf Lesegeräten.
5. Je Gerät einmal `NEOS.exe --initialize` ausführen und das Ende des Prozesses abwarten. Danach alle Anwendungen normal starten. Den Status in der Titelleiste prüfen. Mit einer fiktiven Aufgabe auf A beginnen, auf B neu laden, bearbeiten und auf A kontrollieren.
6. Zum Ausfalltest B schließen. Eine neue Änderung auf A muss scheitern. B starten, den Abgleich abwarten und neu laden. Nicht bestätigte Änderungen vor erneuter Eingabe prüfen.

## Betrieb und Grenzen

- Gegenseitig authentifiziertes TLS mit fest hinterlegten Zertifikatfingerabdrücken. Der Gruppenabdruck bindet alle Adressen, Ports, Konten, Rollen und Zertifikate. Keine automatische Aufnahme fremder Geräte. Eine geänderte Liste wird bei bestehender Datenbank abgelehnt. Wechsel, Erweiterung, Zertifikatstausch und Übernahme alter Einzelplatzdaten sind noch nicht implementiert.
- Jeder Peer vergleicht seine Historie zyklisch mit allen anderen. Nach einem Durchlauf folgen 12 Sekunden Pause. Beim Start fragt NEOS erreichbare Teilnehmer bis zum Ende des verfügbaren Journals ab. Folgerunden holen bis zu 100 Einträge je Gegenstelle nach. Die aktive Ansicht aktualisiert sich separat, sofern keine Eingabe läuft. F5 lädt den lokalen Stand. Der angezeigte Status ist das Ergebnis des letzten Abgleichs.
- Für Schreibzugriffe müssen alle Geräte erreichbar sein und dieselbe Historie bestätigen. Bei Parallelzugriff können beide Eingaben abgelehnt werden. Neu laden und Eingabe prüfen. Eine Änderung wird zuerst lokal zusammen mit dem Journal in einer Datenbanktransaktion gespeichert. Erst nach den Antworten aller Rechner wird der Erfolg gemeldet. Bei Abbruch können Teilkopien bestehen. Den ursprünglichen Rechner wieder verbinden und keinesfalls dessen Daten löschen. Abweichende Historien werden nicht automatisch vereinigt.
- Keine automatische Offline-Schreibwarteschlange. Verbindungsaufbau und Speichern können die Oberfläche blockieren. Maximal 4 MiB pro Nachricht. Exporte sind im Peer-Modus gesperrt. Sicherungen beim ersten Tagesstart sowie manuell als Admin. Getrennte Sicherungsmedien und getestete Wiederherstellung bleiben erforderlich. Kein Ersatz für Backups, kein garantierter Schutz bei Geräteverlust, Schlüsselverlust oder manuellen Änderungen.
- Testumfang siehe TESTSTATUS.md und Tests-Windows.txt. Physische Geräte, Netzwerkunterbrechung während der Übertragung, Zertifikatablauf, Rollback nach Restore und Dauerlast sind nicht abschließend geprüft.

## Wechsel von Preview 4 und Bedienung in Preview 5

Nur an getrennten Testkopien erproben. Vor dem Umstieg auf allen Geräten den gleichen vollständigen Stand sicherstellen und Daten, Schlüsselmaterial und Konfiguration getrennt sichern. Alle Anwendungen beenden und gemeinsam aktualisieren. Die Transportversion sperrt den Mischbetrieb mit Preview 4. Teilnehmer, Konto und Data-Ordner unverändert beibehalten. Die Zertifikate müssen gültig sein. Nicht erneut initialisieren. Die vollständige Rückkehr auf den alten Stand erfordert die passenden Sicherungen aller PCs.

Ein vorhandener unsignierter Anfang des Journals wird lokal anhand seiner Verkettung geprüft. Er erhält keine nachträgliche Signatur. Unsignierte Altänderungen werden nicht über das neue Protokoll nachgeladen. Neue Transaktionen tragen das Ursprungszertifikat, eine UTC-Zeit und eine RSA-Signatur. Diese Prüfung ersetzt weder einen unabhängigen Zeitstempel noch eine Kontrolle aller Datenbankfelder.

Unter Einstellungen führt „Teilnehmer“ zur Kontaktübersicht. „Jetzt abgleichen“ startet einen zusätzlichen Durchlauf oder zeigt den Stand eines bereits laufenden Abgleichs. Die Liste ist eine Momentaufnahme. Änderungen an der Konfiguration erfordern weiterhin die IT.

## Preview 6

Der erste Abgleich erfolgt beim Start vor der Freigabe der Tabellen. Die Titelleiste meldet den Stand. Bei nicht erreichbaren Teilnehmern kann der sichtbare lokale Bestand veraltet sein. Gemeinsames Schreiben erfordert nach wie vor die Zustimmung aller Geräte.

Abgewiesene Eingaben können als verschlüsselte lokale Entwürfe gespeichert werden. Unter Einstellungen den Reiter Entwürfe öffnen und per Rechtsklick „Prüfen und erneut speichern“ wählen. Vor dem Bestätigen Ausgangswert, Ansicht und Entwurf vergleichen. Bei geänderter Revision sind nur Bearbeitungen unveränderter bestehender Datensätze zulässig. Änderungen am selben Datensatz erfordern manuelle Klärung. Neue Einträge bei abweichender Revision auf Duplikate prüfen und manuell anlegen. Löschungen immer separat prüfen. Entwürfe sind keine gemeinsamen Einträge und werden nicht automatisch verteilt.

Bei der lokalen Übernahme werden Eintrag und Journal gemeinsam mit dem Entfernen des Entwurfs festgeschrieben. Fehlt danach eine Bestätigung, den ursprünglichen PC verbunden lassen und den Stand vor erneuter Eingabe kontrollieren. Die übrigen Geräte können den Eintrag nachholen.
