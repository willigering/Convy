# Convy

**Dateien im Explorer umwandeln, ohne den Blick zu verlieren.** Ein schwebendes Kachel-Menü für Windows 10 und 11. Version **0.2.2**.

> Made by Gering Digital · © 2026 Willi Gering · MIT-Lizenz

![Menü um eine Videodatei, Audio-Zweig offen](docs/screenshots/01-audio-mp3.png)

*Die Bildschirmfotos in `docs/screenshots/` stammen von der echten Oberfläche, aufgenommen unter Linux/Wine. Unter Windows kann die Schriftglättung und die echte Milchglas-Unschärfe etwas anders aussehen.*

---

## Was Convy macht

Convy läuft unauffällig im Infobereich. Halten Sie die linke Maustaste etwa eine halbe Sekunde auf einer Datei im Explorer oder auf dem Desktop: Um das Dateisymbol erscheinen einzelne Glas-Kacheln. Die Datei bleibt in der Mitte sichtbar.

- Ein kurzer Klick wählt die Datei wie gewohnt aus.
- Wenn Sie vor Ablauf der Haltezeit zu ziehen beginnen, bleibt das normale Drag-and-drop erhalten.
- Nach dem Öffnen dürfen Sie die Maustaste loslassen und das Menü ganz normal bedienen.
- `Esc` oder ein Klick außerhalb schließt das Menü.

Auf der ersten Ebene stehen nur Symbole: Filmstreifen (Video), Wellenform (Audio), Foto (Bild). Es werden **nur Kategorien gezeigt, die für die gewählte Datei sinnvoll sind**. Bei einem Video etwa: Video umwandeln, Tonspur extrahieren und Einzelbild exportieren. Bei einer Audiodatei nur die Audio-Umwandlung, bei einem Bild nur die Bild-Umwandlung.

Fahren Sie über eine Kategorie, klappen ihre Formate nach außen auf (zum Beispiel MP3, WAV, FLAC). Am Format erscheinen Profile wie „Hohe Qualität“ oder „Kleine Datei“, mit geschätzter Ausgabegröße, sobald sie sich zuverlässig berechnen lässt – sonst erscheint die tatsächliche Größe nach der Umwandlung. Eine reduzierte Bitrate oder Auflösung steht direkt am Profil.

Ein Klick auf das Profil startet die Umwandlung. Das Ergebnis liegt **neben dem Original** mit kurzem Vermerk im Namen (z. B. `Urlaub_kleine-datei-720p.mp4`). Die Originaldatei bleibt immer erhalten. In den Einstellungen lässt sich Speicherort und Vermerk ändern. Längere Umwandlungen zeigen Fortschritt und **Abbrechen**.

## Installation

**Portable:** `Convy.exe` an einen beliebigen Ort kopieren und starten. Es wird nichts installiert, .NET ist eingebaut. Convy erscheint im Infobereich und startet ab dann mit Windows (abschaltbar). Neue Versionen holt sich Convy selbst über GitHub-Releases.

- Ohne weitere Datei liegen die Einstellungen unter `%LOCALAPPDATA%\Convy`.
- Liegt neben der EXE eine Datei `portable.txt` (im Portable-ZIP enthalten), landen die Daten im Ordner `Convy-Daten` neben der EXE.

**Windows SmartScreen:** Die EXE ist nicht digital signiert. Beim ersten Start kann „Der Computer wurde durch Windows geschützt“ erscheinen → *Weitere Informationen* → *Trotzdem ausführen*.

**Infobereich-Menü**

- *Convy testen (Datei wählen)* – öffnet das Menü in der Bildschirmmitte, auch ohne Explorer.
- *Einstellungen* – Haltezeit, Autostart, Speicherort, Namensvermerk, Updates, FFmpeg.
- *Nach Updates suchen*
- *Pausieren / Fortsetzen*
- *Beenden*

## Unterstützte Formate

| Ausgang | Kategorien | Ziel |
|---|---|---|
| Video (MP4, MKV, MOV, WebM, AVI, WMV, M4V und ähnliche) | Video, Tonspur, Einzelbild | MP4, WebM, MKV, GIF · MP3, WAV, FLAC · PNG, JPG, WebP, BMP |
| Audio (MP3, WAV, FLAC, OGG, M4A, AAC, WMA, Opus und ähnliche) | Audio | MP3, WAV, FLAC |
| Bild (PNG, JPG, WebP, BMP, GIF, TIFF, ICO) | Bild | PNG, JPG, WebP, BMP, ICO, GIF, TIFF |

**Bilder** werden unmittelbar mit der eingebauten Bildbibliothek umgewandelt – ohne Zusatzprogramm.

**Video und Audio** brauchen **FFmpeg** (und idealerweise `ffprobe.exe` daneben). Convy liefert FFmpeg nicht mit. Legen Sie `ffmpeg.exe` an einen dieser Orte:

1. Neben `Convy.exe`
2. Unter Einstellungen als gewählten Pfad
3. In `%LOCALAPPDATA%\Convy\ffmpeg\`
4. Oder in den Suchpfad (`PATH`)

Ohne FFmpeg bleiben Bildumwandlungen nutzbar. Beim Versuch, Video oder Audio umzuwandeln, weist Convy auf die Einstellungen hin.

## Einstellungen

- **Haltezeit:** 350 bis 800 Millisekunden, Standard 500.
- **Mit Windows starten:** Eintrag in der Benutzer-Autostart-Liste (ohne Administratorrechte).
- **FFmpeg:** angezeigter Status und Pfadwahl.

## Was (noch) nicht geht

- Text-, Dokument- oder Archivformate. Convy konzentriert sich in 0.1.0 auf Video, Audio und Bilder.
- Ziehen von Terminen oder Stapelumwandlung mehrerer Dateien gleichzeitig.
- Eingebettetes FFmpeg. Sie bringen Ihre eigene, rechtmäßig bezogene Ausgabe mit.

Diese Punkte brauchen einen Test auf einem echten Windows-Rechner: Maus-Hook im Explorer und auf dem Desktop, Erkennung der Datei unter dem Zeiger, Infobereich, echte Acryl-Unschärfe, hohes DPI und mehrere Monitore. Unter Wine wurden Oberfläche, Layout, Bildumwandlung und die Kernlogik geprüft.

## Entwicklung

Voraussetzungen: .NET 10 SDK, Windows (zum Starten der Oberfläche). Bauen:

```powershell
pwsh ./build.ps1
```

Das Skript führt die Tests aus und erzeugt `artifacts\publish\Convy.exe` (mit `.sha256`) sowie ein Portable-ZIP. Ein Tag `vX.Y.Z` löst über GitHub Actions den Build und das Release aus.

`Convy.exe --selbsttest` schreibt `convy-selbsttest.txt` neben die EXE. `Convy.exe --preview` zeigt das Menü mit einer Beispieldatei.

## Lizenz

MIT-Lizenz, Copyright (c) 2026 Willi Gering. Hinweise zu Schrift, ImageSharp und FFmpeg stehen in `THIRD-PARTY-NOTICES.md`.
