# Hinweise zu Drittanbietern

Convy selbst steht unter der MIT-Lizenz, Copyright (c) 2026 Willi Gering.

## Inter (Schrift)

Die Schriftart Inter (Copyright (c) 2016-2020 The Inter Project Authors) steht unter der SIL Open Font License 1.1. Der Lizenztext liegt unter `src/Convy.App/Fonts/OFL-Inter.txt`.

## SixLabors.ImageSharp 3.1.12

Die Bildumwandlung nutzt [ImageSharp](https://github.com/SixLabors/ImageSharp) in der letzten Linie unter Apache License 2.0 (Version 3.1.x). Neuere Hauptversionen (3.2 und 4) verlangen eine kostenpflichtige Lizenz von Six Labors und werden deshalb nicht verwendet.

Apache License 2.0: https://www.apache.org/licenses/LICENSE-2.0

## FFmpeg (nicht enthalten)

Convy enthält **kein** ffmpeg.exe. Für Video- und Audio-Umwandlungen können Sie eine eigene, rechtmäßig bezogene FFmpeg-Ausgabe bereitstellen (neben der EXE, unter Einstellungen oder in `%LOCALAPPDATA%\Convy\ffmpeg`). Die Lizenz von FFmpeg hängt von der jeweiligen Zusammenstellung ab (häufig LGPL, bei manchen Builds GPL). Beachten Sie die Hinweise auf https://ffmpeg.org/legal.html.
