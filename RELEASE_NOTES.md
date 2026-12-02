## Convy 0.6.1

- PDF-Menü: kurze, lesbare Beschriftungen (PDF, Word, HTML, TXT) statt abgeschnittener Texte.

## Convy 0.6.0

- PDF-Unterstützung: PDF halten oder per Rechtsklick "Mit Convy umwandeln" und dann Bild (PNG/JPG, mehrere Seiten landen in einem Ordner), Text, HTML (bearbeitbar), Word (.docx) oder "PDF verkleinern".
- Beim ersten PDF fragt Convy, ob das kleine Werkzeug Poppler (ca. 30 MB) geladen werden soll.
- Grenzen: HTML und Word enthalten nur den Text ohne Layout und Bilder; gescannte PDFs brauchen Texterkennung (noch nicht enthalten); "PDF verkleinern" wandelt Seiten in Bilder um, der Text ist danach nicht mehr markierbar.

## Convy 0.5.1

- GIF hat jetzt eine Größenobergrenze relativ zum Video: Beste Qualität höchstens 110 %, Ausgewogen ca. 60 %, Klein ca. 30 %. Auflösung und Bildrate werden dafür automatisch gesenkt.
- Audio: nur noch Formate, die Dateien verkleinern (MP3 in kleineren Bitraten, M4A/AAC, Opus, OGG). WAV entfällt.
- Video: neu MP4 (H.265, deutlich kleiner), zusätzliche Stufe "Sehr klein" (480p).
- Die Qualitätskacheln überdecken keine Formate mehr und springen nicht mehr an den Bildschirmrand.

## Convy 0.5.0

- Bild aus Video: Vorschau mit Durchblättern (Mausrad, Schieberegler, Pfeiltasten) und Auswahl des gewünschten Einzelbilds.
- GIF: Die Qualitätsauswahl springt nicht mehr weg (Layout hing von der Größenschätzung ab).
- Flüssiger: Das Menü nutzt nur noch einen Ausschnitt statt des ganzen Bildschirms, weniger Effekte.
- Nach der Umwandlung ertönt nur noch ein kurzer Ton statt einer Benachrichtigung.
- FLAC entfernt.

## Convy 0.4.4

- Behebt: Video- und Audio-Umwandlung scheiterte mit "Option not found". Convy nutzt jetzt das selbst geladene FFmpeg statt einer evtl. veralteten Version aus dem PATH.
- Bei Fehlern schreibt das Log jetzt FFmpeg-Pfad, Argumente und volle Ausgabe.

## Convy 0.4.3

- Neu: Rechtsklick auf eine Video-, Audio- oder Bilddatei → "Mit Convy umwandeln". Unter Windows 11 unter "Weitere Optionen anzeigen" (oder Umschalt+Rechtsklick). Funktioniert ohne Halten der Maustaste.

## Convy 0.4.2

- Behebt, dass Convy nach einigen Umwandlungen nicht mehr reagierte: die Maus-Überwachung wird regelmäßig erneuert (Windows entfernt sie sonst bei Last) und die Dateisuche kann nicht mehr hängen bleiben.
- FFmpeg läuft mit niedrigerer Priorität, damit der PC und Convy flüssig bleiben.

## Convy 0.4.1

- Robusterer Start: Fehler beim Start erscheinen als Meldung statt still zu verschwinden.
- Läuft noch eine alte Instanz (z. B. nach einem Update), bietet Convy an, sie zu beenden und neu zu starten.

## Convy 0.4.0

- Eigene Farbwelt in Graphit, Petrol und Mint.
- Neu gestaltete Einstellungen mit seitlicher Navigation, Karten und passenden Schaltern.
- Einheitliches dunkles Tray-Menü und Dialoge.
- Glaskacheln erscheinen versetzt mit sanftem Aufschwingen; Untermenüs sind ebenfalls animiert.
- Verbesserte Klickweitergabe und Mausverfolgung im Dateimenü; doppelte Mausfreigabe entfernt.
- Verbesserte Erkennung von Dateizeilen im Windows-Explorer.
- Wirksames Zeitlimit für ffprobe; Medienprüfung vor der Umwandlung blockiert die Oberfläche nicht mehr.

Geprüft mit 101 automatisierten Tests und einem Windows-Selbsttest einschließlich echter PNG-zu-JPG-Umwandlung, unverändertem Original, Einstellungsnavigation und Tray-Aktion.
