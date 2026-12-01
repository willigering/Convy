## Convy 0.2.2

**Behoben**
- **Kleine Dateien werden jetzt wirklich kleiner.** Bei JPG, PNG und WebP in den Profilen „Kleine Datei“ und „Ausgewogen“ probiert Convy Qualität, Farbpalette und Auflösung durch, bis die Datei mindestens 10 % kleiner als das Original ist. Vorher konnte ein kleines Bild größer werden.
- Wird ein Bild trotzdem nicht kleiner (weil es schon extrem kompakt ist), sagt Convy das ehrlich im Fortschrittsfenster, statt eine größere Datei als Erfolg zu melden.
- „Kleine Datei“ begrenzt Bilder jetzt auf 1600 px Kantenlänge, gedacht zum Speichern und Versenden.
