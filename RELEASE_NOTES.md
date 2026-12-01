## Convy 0.2.0

**Behoben**
- Das Menü erscheint jetzt zuverlässig. Der Maus-Hook läuft auf einem eigenen Thread, damit Windows ihn nicht mehr wegen einer blockierten Oberfläche abschaltet. Die Dateisuche läuft im Hintergrund.
- Dateierkennung im Windows-11-Explorer mit Tabs verbessert.
- Das Loslassen der Maustaste nach dem Öffnen des Menüs wird sauber behandelt.

**Neu**
- Glas-Kacheln: klar, mit minimal hellblauem Hauch.
- Die Umwandlung landet standardmäßig **neben dem Original**, mit kurzem Vermerk im Namen (z. B. `Urlaub_kleine-datei-720p.mp4`). Alles in den Einstellungen änderbar: Speicherort, Vermerk, eigener Text oder kein Vermerk.
- **Automatische Updates** über GitHub-Releases (mit Prüfsumme), auch manuell über das Tray-Menü.
- **Mit Windows starten** ist beim ersten Start standardmäßig an.
- FFmpeg lässt sich auf Wunsch direkt herunterladen.
- Benachrichtigung nach Abschluss, optionales Fortschrittsfenster.
- Die Oberfläche lebt nur im Infobereich der Taskleiste.

**Wichtig:** Ab dieser Version heißt die Datei fest `Convy.exe`, damit sich die Update-Funktion selbst ersetzen kann. Die EXE ist nicht signiert (SmartScreen kann warnen).
