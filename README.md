# NEOS 1.0 · Portable Testversion

Native Windows-x64-Anwendung für die neuroradiologische Organisation. Dieser Entwicklungsstand ist ausschließlich für fiktive Testdaten bestimmt. Keine Freigabe zur Patientenversorgung. Kein realer Klinikdatenbestand, keine externen Dienste.

## Schnellstart

1. NEOS_Portable_1.0.zip vollständig in einen beschreibbaren lokalen Ordner entpacken. Keine gemeinsame Netzwerkfreigabe verwenden.
2. NEOS.exe doppelt anklicken. Die mitgelieferte .NET-Laufzeit bleibt im Programmordner. Windows muss die Systembibliothek winsqlite3.dll bereitstellen.
3. In der Übersicht „Fiktive Testdaten laden“ wählen. Es entstehen zwölf Termine am gewählten Datum. Die Testdaten sind optional. In einem leeren Bestand kann man direkt mit der Eingabe beginnen.
4. Eine Zelle ändern und mit Tab verlassen. Die Fußzeile bestätigt eine Speicherung. Bei Fehlermeldung den Datenstand über „Neu laden“ prüfen. Eine Änderung nach der anderen abschließen.
5. Über die Einstellungen eine Sicherung anlegen. Für einen neuen Testlauf einen separaten leeren Ordner verwenden.

Die EXE ist unsigniert. Bei einer Sperre durch die IT das Paket prüfen lassen. Sicherheitsvorgaben nicht umgehen. Alle Dateien zusammen belassen. Windows 10/11 x64 sind die Zielsysteme. Siehe TESTSTATUS.md für die tatsächliche Prüftiefe.

## Bedienung

- Übersicht zeigt die drei realen Arbeitsbereiche und Aufklärungen. Einstellungen → Bereich verwaltet weitere Bereiche. Beim ersten ausgefüllten Feld in der letzten Terminzeile werden bei Bedarf Patient und Fall erzeugt. Eine weitere freie Eingabezeile folgt. Begonnene Datensätze bitte vervollständigen. Es gibt keine automatische klinische Plausibilitätsprüfung.
- Tagesplanung zeigt auch Zusatzspalten rechts. Datum und Bereich ändern verschiebt einen Termin. Rechtsklick kopiert einen Termin ohne Detailzeilen und Ergebnis. Danach Zielzeit wählen. Über „Neu laden“ chronologisch sortieren und Warnungen aktualisieren. Rot hinterlegte Zeiten weisen auf Überschneidungen bei Bereich, Hauptpersonal oder Patient hin. Standarddauer bei leerem Wert 30 min. Teamrollen, abgesagte Termine und tagübergreifende Intervalle sind nicht in dieser Prüfung enthalten.
- Patientenwoche über „Woche“ aufrufen. Im Monatskalender öffnet ein Doppelklick den Tag. Enthalten sind die landesweiten sächsischen Feiertage.
- Interventionen umfasst Termine der Art Intervention, unabhängig vom Datum. Auf der DSA ist diese Art voreingestellt. Über „Details“ oder Rechtsklick beliebig viele Device-, Team- und Feldzeilen bearbeiten. Auswahlwerte in Einstellungen pflegen. Die Spalte Personal bezeichnet die primäre Zuordnung. Team ist die ergänzende strukturierte Dokumentation.
- Patienten zeigt die Historie zur ausgewählten Person. Für bekannte Personen den neuen Fall über die Historie anlegen. Rechtsklick in der Historie fügt einen Termin im selben Fall hinzu. Alternativ zuerst eine bestehende Fallnummer in eine freie Terminzeile eingeben. Patientendaten gelten für alle zugehörigen Fälle. Eine neue freie Fallnummer in einer bestehenden Zeile ändert die Nummer des gesamten Falls. Eine bereits vergebene Fallnummer ordnet den Termin nach Rückfrage um.
- Aufklärungen werden aus einem Termin per Rechtsklick oder per „Eintrag“ und Doppelklick verknüpft. Datum, Zeit, Arzt und Status anschließend anpassen. Pro Termin ist ein Gespräch vorgesehen. Die Dokumentation ist organisatorisch.
- Wochenplan enthält die organisatorische Matrix Montag bis Freitag. Einzelne Zellen werden nach Datum und Zeilenname gespeichert. Kopieren übernimmt gespeicherte Quellzellen einschließlich explizit geleerter Zellen. Nicht vorhandene Quellzellen lassen das Ziel unverändert. Einstellungen → Vorlage steuert Zeilen, Position und Farbe. Historische Inhalte bleiben unter dem bisherigen Namen sichtbar. Für neue Bezeichnungen alte Zeile deaktivieren und eine neue anlegen.
- Dienstplanung zeigt den ausgewählten Monat. Kürzel per Texteingabe setzen. Einstellungen → Dienst regelt Farben und Bezeichnungen. Die Summe zählt belegte Tage außer Frei, Urlaub und Krank. Doppelte identische Dienste am selben Tag lösen eine Rückfrage aus.
- Aufgaben über Frist, Personal und Priorität organisieren. Abgelaufene offene Fristen werden rot markiert. Erledigte Einträge verbleiben in der Tabelle. Filter Status=Erledigt zeigt das Archiv.
- Einstellungen enthalten Stammdaten, Vorlage und für Administratoren die letzten 500 Protokollzeilen. Farben als sechsstellige RGB-Hexwerte eintragen, z. B. B7DEFB. Bei neuen Stammdaten den Namen zuerst eintragen. Rückwirkendes Umbenennen gespeicherter Werte erfolgt nicht.
- Ausgabe bezieht sich auf die zuletzt aktive Tabelle. Vorher in die gewünschte Tabelle klicken. Excel schreibt Textzellen, CSV verwendet UTF-8 und Semikolon. Für PDF den Windows-Drucker „Microsoft Print to PDF“ auswählen und in der Vorschau drucken. Breite Tabellen werden spaltenweise aufgeteilt. Sehr lange Zelltexte können im Druck gekürzt werden.

## Auswertungen

Die Grundgesamtheit enthält alle Interventionen, einschließlich geplanter und abgesagter. Für abgeschlossene Fälle Status=Erledigt setzen. „Felder …“ ergänzt einen Ausdruck. Freitext durchsucht auch Geräte, Rollen und Zusatzwerte. Semikolon verknüpft Bedingungen mit UND, ein senkrechter Strich trennt ODER-Gruppen. Gleichheit mit =, Teiltext mit Doppelpunkt, numerische oder Datumsvergleiche mit >= und <=. Dezimalpunkt und Komma sind zulässig. Keine SQL-Eingabe. Abfragen über den gleichnamigen Reiter per Rechtsklick laden.

    Alter>=60; Device.Produkt:Demo; Status=Erledigt
    Datum>=01.01.2026; Team.Rolle=Assistenz
    Wert.Feld=NIHSS; Wert.Wert>=6

Mehrere Bedingungen mit demselben Präfix müssen dieselbe Detailzeile treffen. Nach der Auswahl werden sämtliche Device-Zeilen der Treffer gezeigt. Anzahl der Device-Zeilen und Stückzahl sind unterschiedliche Größen. Verteilungen zählen Zeilen, Patienten werden nach interner ID dedupliziert. Alter in vollendeten Jahren am Eingriffstag. Mittelwert, Median, Spannweite als Minimum und Maximum sowie Stichprobenstandardabweichung mit n−1 verwenden gültige Zahlen. Fehlende Werte werden separat gezählt. Pseudonymisierter Export erzeugt je Datei neue HMAC-Kennungen und lässt Namen, Freitexte, Fallnummer, Geburtstag und exaktes Datum weg. Reidentifizierung über Merkmalskombinationen ist weiterhin möglich.

## Technik

Siehe TECHNIK.md, schema.sql und TESTSTATUS.md. Der Workflow unter .github/workflows/windows.yml erzeugt bei Ausführung das portable Archiv und öffnet die elf Module in einer isolierten Testkopie.
