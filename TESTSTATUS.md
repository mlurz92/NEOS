# NEOS 1.1 Preview 11 · Prüfstand vom 14.12.2026

## Umfang für Preview 11

Nur frische Testgruppen. Protokoll 11 ist inkompatibel mit allen älteren Gruppen. Die Seeds 0 bis 999 variieren Zustellreihenfolge, Ursprünge und Duplikate für Aufgaben auf drei Testdatenbanken. 800 Fälle verlangen Übereinstimmung von Journal und Aufgabeninhalt. 200 Fälle prüfen Sperre, Gegenfassung, Ablehnung unberechtigter Entscheidungen, begründete Auswahl und Übereinstimmung von Aufgabe und Journal nach erneuter Zustellung. Kein Nachweis für andere Datensatztypen oder divergente Folgeänderungen. Die isolierte Archivprobe benötigt den verfügbaren Schlüssel. Ergebnisse siehe Tests-Windows.txt.

Offen bleiben insbesondere allgemeine fachliche Konfliktentscheidung, dynamische Mitgliedschaft, signierte Offline-Richtlinien und Widerrufe, weitere Kataloge und Peer-Exporte, unabhängige Notfallwiederherstellung, Signatur der Binärdateien, Tests auf getrennten PCs, Dauerlauf und formelle Abnahmen.

## Preview 9 · Freigabe gesperrt

Neue Prüfungen betreffen persistente Journalbestätigungen, abweichende Hashes und gesperrte Replikate. Keine Abnahme von Stromausfall oder Wiederherstellung. Netzwerkprotokoll 11 ist inkompatibel mit Preview 7.
Nur neue Testgruppen. Keine kompatible Migration von Preview 6. Die Tests simulieren drei und zwanzig lokale TLS-Endpunkte mit separaten Datenbanken. Einmalige Verteilung einer Aufgabe inklusive Auslesen ist kein Lasttest. Es fehlen insbesondere vollständiges Konfliktmanagement und Konvergenz, dynamische Mitgliedschaft, unabhängige Sicherheitsprüfung, Rollen- und Offline-Freigaben, Import und Wiederherstellung, vollständige Feldvalidierung, produktiver Export, Signierung, Mehrgeräteabnahme, 72-Stunden-Dauerlauf und die vollständige P-Testreihe. Die folgenden älteren Prüfabschnitte dokumentieren Entwicklungsstände. Für den aktuellen Netzwerkbetrieb gilt PEERS.md.

## Änderungen in Preview 6

Der Windows-Test prüft die Farben und Modultexte vor dem ersten Wechsel und nach jeder Auswahl. Der Dreier-Test prüft das erneute Speichern eines Entwurfs, eine unabhängige Änderung, Duplikat- und Konfliktschutz sowie den Erhalt eines Konfliktentwurfs über einen Neustart. Die Tests ersetzen keine Abnahme des Peer-Dialogs, aller DPI-Stufen oder physisch getrennter Geräte.

## Änderungen in Preview 5

Herkunftssignatur, abweichende Rollenliste, veränderte Vorgängerreferenz, lokaler Entwurf, Kontaktstatus und Wiederöffnung einer verschlüsselten Peer-Kopie werden im Dreier-Test geprüft. Dieser Test umfasst keine physisch getrennten PCs. Dialoge für Entwürfe und Teilnehmer, Updates von bestehenden Gruppen sowie reale Netzabbrüche sind nicht abschließend erprobt. Keine automatische Konfliktzusammenführung, keine dynamische Gruppenänderung, kein geprüfter Ersatzgerätebetrieb.

## Peer-Modus

Tests/Program.cs verwendet drei verschlüsselte Datenbanken mit getrennten Schlüsseln und drei TLS-Endpunkten auf demselben Rechner. Geprüft werden ein fehlender Teilnehmer, Schreiben von zwei Geräten nacheinander, veraltete Revision, Nachholen eines nur lokal gespeicherten Eintrags und Ablehnen eines Duplikats. Keine Prüfung im Kliniknetz. Einschränkungen siehe PEERS.md.

**Nur fiktive Daten. Die Freigabe zur Patientenversorgung steht aus.** Der technische Prüflauf ist kein Nachweis der Eignung für das Kliniknetz. Es existiert keine allgemeine Fehlerfreiheitsgarantie.

## Einrichtung und Bedienung

Nur fiktive Testdaten verwenden. Keine klinische Freigabe. Die Dateien sind unsigniert.

- Setup installiert pro Benutzer mit Desktop- und Startmenüverknüpfung. Alternativ die portable ZIP in einen neuen Ordner entpacken.
- Der Modulwechsel bündelt das Neuzeichnen. Eine gleitende Markierung folgt der Auswahl in der Seitenleiste. Bei deaktivierter Menüanimation, hohem Kontrast oder Remotedesktop erfolgt der Wechsel direkt.
- Das NRAD-Emblem dient als Programm- und Setup-Symbol.
- Der Windows-Prüflauf kontrolliert Installation, Verknüpfung und Programmstart. Messungen auf Klinikarbeitsplätzen und fachliche Abnahme stehen aus.

Vor Installation SHA256SUMS.txt prüfen. Setup übernimmt keine portable Datenbank. Die Deinstallation belässt selbst erzeugte Daten im Benutzerprofil.


## Bisherige Änderungen in Preview 2

Sieben zusätzliche Fälle schlugen beim ersten Gegencheck fehl. Zwei betrafen Zeit und Status eines abgeschlossenen Termins. Fünf betrafen Ausschlüsse, verschiedene Materialzeilen, Zeitbereiche und leere Teiltexte. Die neue Version prüft diese Fälle und zusätzlich die Zuordnung mehrerer Zeilen, die Reihenfolge der Zuordnung, reine Uhrzeiten und die Kombination aus UND und ODER. Die Windows-Prüfung ändert eine Station, kontrolliert die verknüpfte Aufklärung einschließlich ihrer eigenen Uhrzeit und filtert nach Fallnummer und Station.

Die Zeitmessungen vergleichen eine vollständige Leseantwort mit einem Speichervorgang inklusive Änderungsantwort im lokalen Testprozess. Sie messen weder die Beschleunigung derselben Operation noch die sichtbare Reaktionszeit im Kliniknetz. Bildschirmaufnahmen entstehen mit synthetischen Testfällen und ersetzen keine Prüfung aller Bildschirmgrößen.

## Reproduzierbare Prüfungen

- Das Projekt Tests prüft Datenbeziehungen, Pflichtfelder, Datum und Zeit, Alter, Filter, serverseitige Rollen, geschützte Verknüpfungen, Fremdschlüssel, Rückabwicklung, JSON, CSV-Formelschutz, falschen Schlüssel, Sicherung und Wiederöffnung. Es prüft getrennte und stabile Projektpseudonyme sowie Überschneidungen über Mitternacht einschließlich Team und Absagen.
- Acht parallele Schreibversuche mit derselben Revision innerhalb eines Prozesses ergeben einen erfolgreichen Commit und sieben Konflikte. Das bildet keine acht Windows-Arbeitsplätze ab.
- Die Windows-Prüfung öffnet elf Module in einer leeren lokalen Kopie, prüft die initialen Stammdaten, die Historie und Ergebniszahlen und schreibt in Wochenplan, Dienstplan und eine neue Patientenzeile. Ein separater Prozess liest den Bestand wieder ein und sichert ihn. Nur die unveränderte ZIP vor diesen Eingaben wird veröffentlicht.
- Der Release-Workflow erzeugt Tests-Windows.txt mit dem tatsächlichen Ergebnis. SHA256SUMS.txt deckt das Setup, beide ZIP-Dateien und die zwei Prüftexte ab. Vergleich nach Download. Keine Authenticode-Signatur.
- Orientierungswert unter Linux mit synthetischen Datensätzen. Bei 1.012 Terminen und 20 Wiederholungen umfasste ein vollständiger serialisierter Abruf rund 802 kB gegenüber rund 0,5 kB für eine gespeicherte Terminänderung. Datenbank- und Serialisierungszeiten schließen Darstellung, Netzwerk und Domänenanmeldung aus. Das Testprogramm misst jeden Lauf neu.

## Abgleich nach Kapiteln

„Teilweise“ schließt alle noch nicht einzeln abgenommenen Unterpunkte des jeweiligen Kapitels ein. Die Tabelle ist eine technische Arbeitsliste, keine Abnahmebescheinigung.

| Kapitel | Nachweis in dieser Version | Restarbeit und Abnahme |
|---|---|---|
| 1–2 | Native x64-ZIP mit Laufzeit und direkter EXE | Freigegebene Windows-10/11-Images, App-Control, Rechte und Signatur prüfen |
| 3–4 | Originalgrafiken, dynamische Kopfzeile, elf Module, Datum und Filter | Teilweise. DPI, kleine Fenster, Kontrast, Barrierefreiheit und echte Mehrmonitor-Arbeitsplätze prüfen |
| 5–6 | Konfigurierbare Bereiche, gemeinsame Terminbasis, Kopieren und Verschieben, Konflikterkennung | Teilweise. Namensgleichheit, Ausnahmen und Schichten über mehrere Dienste erproben. Bei Änderungen gegebenenfalls neu laden |
| 7–9 | Direkteingabe, Tabellenauswahl, Farben, Spaltenauswahl, Blockübernahme für Pläne | Teilweise. Kein vollständiges Undo, kein Drag-and-drop, keine persistente Spaltenkonfiguration. Mehrfache Zelländerungen außerhalb der Pläne sind einzeln gespeichert |
| 10 | Tag, Woche, Monat, KW und sächsische Feiertage | Teilweise. Kalender fasst lange Tageslisten zusammen. Doppelklick führt zur Tagesliste |
| 11–12 | Interventionen, Teamrollen, Devices, Zusatzwerte | Teilweise. Zusatzwerte ohne vollständige Typ- und Einheitenprüfung, keine validierte UDI-Erkennung, keine vollständigen indikationsbezogenen Formulare |
| 13–14 | Patienten, Fälle, Historie, fest verknüpfte Aufklärung | Teilweise. Kein KIS-Abgleich, keine geprüfte Zusammenführung oder Korrektur von Identitäten. Unvollständige Einträge möglich. Ein Gespräch je Termin |
| 15 | Wochenarchiv, Zeilenfarben, Kopieren, benannte Inhaltsmuster | Teilweise. Keine vollständig versionierte Strukturvorlage je Woche mit Symbolen und Standardregeln. Keine automatische Dienstübernahme |
| 16–17 | Monatsdienstmatrix, Duplikatwarnung, Zählung, Aufgaben und begrenzte Serien | Teilweise. Keine vollständige Dienstzeit- oder Qualifikationsprüfung, keine fortlaufende Serienregel oder automatische Eskalation |
| 18 | Abfragen, Kennzahlen, Diagramme, gespeicherte Filter, projektspezifische Pseudonyme | Teilweise. Keine vollständige verschachtelte Abfragesprache, kein umfassender Berichtsgenerator, keine formal validierte Forschungsdatenextraktion |
| 19–20 | Stammdaten, SQLCipher, Schema und Fremdschlüssel | Teilweise. Keine automatische Migration von Klartextbeständen. Einige Katalogwerte als Text. Keine gesicherte historische Katalogversionierung |
| 21–22 | Testserver, Windows-Identität, Rollengrenzen und Revisionsschutz | Nicht im Domänennetz abgenommen. Keine rollenreine Forschungssicht oder stationsgebundene Zugriffsprüfung. Globaler Konfliktschutz kann unabhängige Änderungen ablehnen |
| 23–24 | Änderungs- und Abrufprotokoll, SQL-Trigger, verschlüsselte Datenbank, DPAPI, RSA-Wiederherstellung | Kein extern unveränderlicher Audit-Speicher. Abrufe protokollieren einen Datenstand, keine einzelne Bildschirmansicht. Exportanfrage protokolliert, kein Beweis der Dateizustellung. Lösch- und Aufbewahrungskonzept offen |
| 25–26 | Geprüfte verschlüsselte Sicherungsdateien, CSV, XLSX, Druckvorschau und PDF über Drucker | Bewährungsprobe mit getrennten Konten und vollständigem Ausfall offen. Keine selbstständige externe Replikation. Druck und Seitenumbrüche nicht visuell abgenommen, sehr lange Texte können abgeschnitten werden |
| 27–28 | Änderungsantworten statt vollständigem Neuabruf beim Schreiben, Hintergrundprüfung, gesperrte Paketversionen | Teilweise. Schreibaufrufe und große Abfragen können blockieren. Keine Vollvirtualisierung oder Abbruchfunktion. Kein Langzeittest |
| 29–32 | Quellcode, Tests, Windows-Paket, Dokumentation und Prüfsummen | Teilweise. Klinische und organisatorische Abnahme offen |

## Vor Einsatz mit Echtdaten

1. Klinikleitung und Fachbereich legen Zweck, Ausschlüsse und die führende Datenquelle fest. Die Software liefert keine Therapieentscheidung. Rechtsstatus und regulatorische Einordnung mit den zuständigen Stellen prüfen.
2. Datenschutz und Informationssicherheit prüfen Datenflüsse, Rechtsgrundlage, Erforderlichkeit einer Datenschutz-Folgenabschätzung, Rollen, minimale Datenansicht, Exportziele, Protokollaufbewahrung und Löschung. Keine öffentlichen Testdaten mit Patientenbezug.
3. IT prüft Quellstand und native Abhängigkeiten, Signatur, Benutzerprofile, Berechtigungen, Teilnehmerliste, Zertifikate, Firewall, Endpunkte, Netzwerkabbruch, Sperren, getrennte Backups, Schlüsselverlust und eine vollständige Rücksicherung auf einem Ersatzsystem.
4. Fachanwender testen mit synthetischen Fällen Namensgleichheit, Korrekturen, Absagen, Zeitwechsel, parallele Änderungen, Materialzuordnung, Ausdruck und Wiederaufnahme nach Ausfall. Fehlzuordnung, lautloser Datenverlust und unzulässiger Zugriff sind Sperrgründe.
5. Ergebnisse einschließlich Abweichungen, Verantwortlichen, Version und Prüfsummen dokumentieren. Freigabe erst nach lokaler Bewertung und dokumentierter Entscheidung der zuständigen Stellen.
