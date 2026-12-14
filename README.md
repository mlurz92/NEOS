# NEOS 1.1 Preview 4 · Portable Testversion

## Neu · Serverloser Modus

Für eine neue Testgruppe mit vollständigen lokalen Fachdatensätzen zuerst [PEERS.md](PEERS.md) lesen. Alle Teilnehmer müssen vor dem ersten Start eingetragen werden. Die folgende Einzelplatzanleitung gilt nur für den lokalen Modus.

Native Windows-x64-Anwendung für die neuroradiologische Organisation. Dieser Entwicklungsstand ist ausschließlich für fiktive Testdaten bestimmt. Keine Freigabe zur Patientenversorgung. Kein realer Klinikdatenbestand, keine externen Dienste.

## Einrichtung und Bedienung

Nur fiktive Testdaten verwenden. Keine klinische Freigabe. Die Dateien sind unsigniert.

- Setup installiert pro Benutzer mit Desktop- und Startmenüverknüpfung. Alternativ die portable ZIP in einen neuen Ordner entpacken.
- Der Modulwechsel bündelt das Neuzeichnen. Eine gleitende Markierung folgt der Auswahl in der Seitenleiste. Bei deaktivierter Menüanimation, hohem Kontrast oder Remotedesktop erfolgt der Wechsel direkt.
- Das NRAD-Emblem dient als Programm- und Setup-Symbol.
- Der Windows-Prüflauf kontrolliert Installation, Verknüpfung und Programmstart. Messungen auf Klinikarbeitsplätzen und fachliche Abnahme stehen aus.

Vor Installation SHA256SUMS.txt prüfen. Setup übernimmt keine portable Datenbank. Die Deinstallation belässt selbst erzeugte Daten im Benutzerprofil.


[Windows-Pre-Release und Prüfsummen](https://github.com/mlurz92/NEOS/releases/tag/v1.1.0-preview.4) · [Prüfstand](TESTSTATUS.md) · [IT-Betrieb](TECHNIK.md)

## Schnellstart

1. NEOS_Portable_1.1.0-preview.4_win-x64.zip vollständig in einen beschreibbaren lokalen Ordner entpacken. Keine gemeinsame Netzwerkfreigabe verwenden.
2. NEOS.exe doppelt anklicken. Die mitgelieferte .NET-Laufzeit bleibt im Programmordner. SQLCipher ist enthalten. Das lokale Windows-Profil schützt den Schlüssel. Vor einem Profilwechsel die Hinweise zur Wiederherstellung lesen. Ältere Klartextdatenbanken werden abgelehnt.
3. In der Übersicht „Fiktive Testdaten laden“ wählen. Es entstehen zwölf Termine am gewählten Datum. Die Testdaten sind optional. In einem leeren Bestand kann man direkt mit der Eingabe beginnen.
4. Eine Zelle ändern und mit Tab verlassen. Die Fußzeile bestätigt eine Speicherung. Bei Fehlermeldung den Datenstand über „Neu laden“ prüfen. Eine Änderung nach der anderen abschließen.
5. Über die Einstellungen eine Sicherung anlegen. Für einen neuen Testlauf einen separaten leeren Ordner verwenden.

Die EXE ist unsigniert. Bei einer Sperre durch die IT das Paket prüfen lassen. Sicherheitsvorgaben nicht umgehen. Alle Dateien zusammen belassen. Windows 10/11 x64 sind die Zielsysteme. Siehe TESTSTATUS.md für die tatsächliche Prüftiefe.

## Bedienung

- Übersicht zeigt die drei realen Arbeitsbereiche und Aufklärungen. Einstellungen → Bereich verwaltet weitere Bereiche. Zuerst den Namen oder eine vorhandene Fallnummer in die letzte Terminzeile eintragen. Das System legt bei Bedarf Person und Fall gemeinsam mit dem Termin an. Eine weitere freie Eingabezeile folgt. Begonnene Datensätze bitte vervollständigen. Es gibt keine automatische klinische Plausibilitätsprüfung.
- Tagesplanung zeigt auch Zusatzspalten rechts. Datum und Bereich ändern verschiebt einen Termin. Rechtsklick kopiert einen Termin ohne Detailzeilen und Ergebnis. Im Dialog Zielzeit und Bereich prüfen. Über „Neu laden“ chronologisch sortieren und Warnungen aktualisieren. Rot hinterlegte Zeiten weisen auf Überschneidungen bei Bereich, Hauptpersonal oder Patient hin. Standarddauer bei leerem Wert 30 min. Die Prüfung berücksichtigt auch Teammitglieder und den Tageswechsel. Abgesagte Termine werden ausgelassen.
- Patientenwoche über „Woche“ aufrufen. Im Monatskalender öffnet ein Doppelklick den Tag. Enthalten sind die landesweiten sächsischen Feiertage.
- Interventionen umfasst Termine der Art Intervention, unabhängig vom Datum. Auf der DSA ist diese Art voreingestellt. Über „Details“ oder Rechtsklick beliebig viele Device-, Team- und Feldzeilen bearbeiten. Auswahlwerte in Einstellungen pflegen. Die Spalte Personal bezeichnet die primäre Zuordnung. Team ist die ergänzende strukturierte Dokumentation.
- Patienten zeigt die Historie zur ausgewählten Person. Für bekannte Personen den neuen Fall über die Historie anlegen. Rechtsklick in der Historie fügt einen Termin im selben Fall hinzu. Alternativ zuerst eine bestehende Fallnummer in eine freie Terminzeile eingeben. Patientendaten gelten für alle zugehörigen Fälle. Vergebene Kennungen und Zuordnungen sind gesperrt. Die Anzeige allein genügt nicht zur Identitätsprüfung. Vor jeder neuen Zuordnung mehrere Identitätsmerkmale vergleichen.
- Aufklärungen werden aus einem Termin per Rechtsklick oder per „Eintrag“ und Doppelklick verknüpft. Datum, Zeit, Arzt und Status anschließend anpassen. Pro Termin ist ein Gespräch vorgesehen. Die Dokumentation ist organisatorisch.
- Wochenplan enthält die organisatorische Matrix Montag bis Freitag. Einzelne Zellen werden nach Datum und Zeilenname gespeichert. „Wochenmuster“ speichert gefüllte Zellen als benannte Vorlage und übernimmt sie auf Wunsch nur in freie Zellen. Kopieren übernimmt gespeicherte Quellzellen einschließlich explizit geleerter Zellen. Nicht vorhandene Quellzellen lassen das Ziel unverändert. Einstellungen → Vorlage steuert Zeilen, Position und Farbe. Historische Inhalte bleiben unter dem bisherigen Namen sichtbar. Für neue Bezeichnungen alte Zeile deaktivieren und eine neue anlegen.
- Dienstplanung zeigt den ausgewählten Monat. Kürzel per Texteingabe setzen. Einstellungen → Dienst regelt Farben und Bezeichnungen. Die Summe zählt belegte Tage außer Frei, Urlaub und Krank. Doppelte identische Dienste am selben Tag lösen eine Rückfrage aus.
- Aufgaben über Frist, Personal und Priorität organisieren. Abgelaufene offene Fristen werden rot markiert. Erledigte Einträge verbleiben in der Tabelle. Filter Status=Erledigt zeigt das Archiv. Rechtsklick auf eine Aufgabe erzeugt eine Serie von bis zu 52 einzelnen Aufgaben. Termine mit gleicher Bezeichnung, Person und Frist werden ausgelassen.
- Einstellungen enthalten Stammdaten, Vorlage und für Administratoren bis zu 500 Änderungs- und 500 Zugriffseinträge nach dem Neuladen. Farben als sechsstellige RGB-Hexwerte eintragen, z. B. B7DEFB. Bei neuen Stammdaten den Namen zuerst eintragen. Rückwirkendes Umbenennen gespeicherter Werte erfolgt nicht.
- Die vollständige Ausgabe ist auf den lokalen Testmodus beschränkt. Im Netz steht nur die pseudonymisierte Kohorte für Arzt und Admin zur Verfügung. Ausgabe bezieht sich auf die zuletzt aktive Tabelle. Vorher in die gewünschte Tabelle klicken. Excel schreibt Textzellen, CSV verwendet UTF-8 und Semikolon. Für PDF den Windows-Drucker „Microsoft Print to PDF“ auswählen und in der Vorschau drucken. Breite Tabellen werden spaltenweise aufgeteilt. Sehr lange Zelltexte können im Druck gekürzt werden.

## Auswertungen

Die Grundgesamtheit enthält alle Interventionen, einschließlich geplanter und abgesagter. Für abgeschlossene Fälle Status=Erledigt setzen. „Felder …“ ergänzt einen Ausdruck. Freitext durchsucht auch Geräte, Rollen und Zusatzwerte. Semikolon verknüpft Bedingungen mit UND, ein senkrechter Strich trennt ODER-Gruppen. Gleichheit mit =, Teiltext mit Doppelpunkt, numerische oder Datumsvergleiche mit >= und <=. Dezimalpunkt und Komma sind zulässig. Keine SQL-Eingabe. Abfragen über den gleichnamigen Reiter per Rechtsklick laden.

    Alter>=60; Device.Produkt:Demo; Status=Erledigt
    Datum>=01.01.2026; Team.Rolle=Assistenz
    Wert.Feld=NIHSS; Wert.Wert>=6

    Device.Produkt=A; Device2.Produkt=B
    Device.Produkt!=A; !Testwort
    Zeit>=08:00; Zeit<10:00

Mehrere positive Bedingungen mit demselben Präfix müssen dieselbe Detailzeile treffen. Nummern von 2 bis 99 hinter Device, Team oder Wert verlangen weitere, eigene Zeilen. Negative Detailkriterien schließen die gesamte Intervention aus, sobald eine passende Zeile existiert. Auch Interventionen ohne Material erfüllen Device.Produkt!=A. Für mindestens ein erfasstes Produkt zusätzlich Device.Produkt: mit einem konkreten Suchtext verwenden. Ein Ausrufezeichen vor einem Wort schließt Treffer aus. Uhrzeiten als HH:mm eingeben. Der Felderdialog ergänzt alle ODER-Zweige. Vorhandene Abfragen mit Ausschlüssen vor Wiederverwendung auf diese Bedeutung prüfen.

 Nach der Auswahl werden sämtliche Device-Zeilen der Treffer gezeigt. Anzahl der Device-Zeilen und Stückzahl sind unterschiedliche Größen. Verteilungen zählen Zeilen, Patienten werden nach interner ID dedupliziert. Alter in vollendeten Jahren am Eingriffstag. Mittelwert, Median, Spannweite als Minimum und Maximum sowie Stichprobenstandardabweichung mit n−1 verwenden gültige Zahlen. Fehlende Werte werden separat gezählt. Der pseudonymisierte Export verwendet je Projektcode stabile HMAC-Kennungen aus dem lokalen oder zentralen Bestand und lässt Namen, Freitexte, Fallnummer, Geburtstag und exaktes Datum weg. Reidentifizierung über Merkmalskombinationen ist weiterhin möglich.

## Technik

Siehe TECHNIK.md, schema.sql und TESTSTATUS.md. Der Workflow unter .github/workflows/windows.yml erzeugt bei Ausführung das portable Archiv und öffnet die elf Module in einer isolierten Testkopie.

## Tastatur und Planung

- Strg+F aktiviert die Suche, F5 aktualisiert den Bestand. Datum über den Kalender oder per Eingabetaste übernehmen. Ein Klick in die letzte Zeile beginnt einen neuen Eintrag. Neue Termine mit Patient oder bestehender Fallnummer anfangen. Bei Devices zuerst Produkt, bei Aufgaben zuerst Aufgabe, bei Team zuerst Mitarbeiter wählen.
- Über Spalten in Tagesplanung, Interventionen und Aufklärungen die sichtbaren Felder anpassen. Datum, Zeit und Patient bleiben sichtbar. Die Auswahl gilt für die Sitzung. Die lokale Excel-Ausgabe kann auch auf markierte Zellen beschränkt werden.
- Im Wochen- und Dienstplan die linke obere Zielzelle markieren und über „Bereich einfügen“ tabulatorgetrennte Tabellenwerte übertragen. Vorhandene Inhalte werden gezählt. Der gesamte Block wird als eine Transaktion gespeichert. Die letzte Übernahme lässt sich bis zur nächsten Revision rückgängig machen.
- Projektcode für Exporte ohne Personenbezug vergeben. Gleicher Code und unveränderter Datenbankschlüssel liefern dieselben Kennungen. Für einmalige Dateien den vorgegebenen Zufallscode verwenden. Projektcode und Exportzeit stehen in der Datei, die Abfrage im geschützten Änderungsprotokoll. CSV und Excel sind unverschlüsselte Ausgabedateien, die in ein geschütztes Ziel gehören.
