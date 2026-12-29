# PowerMenu

Eine einfache, blitzschnelle Windows-`.exe` (~87 KB, ohne externe Abhängigkeiten) zum sofortigen **Herunterfahren**, **Neustarten**, **Abmelden** oder **Bildschirm ausschalten** — komplett per Tastatur, Maus oder globalem Hotkey bedienbar.

![PowerMenu Hauptfenster](docs/main.png)

![PowerMenu Einstellungen](docs/settings.png)

## Features

- **Herunterfahren ist vorbelegt** — einmal `Enter` drücken schaltet den PC sofort aus (`shutdown.exe /s /t 0`).
- **Tastatur-first Navigation**:
  - `↓` (1×) → **Neustarten** (`shutdown.exe /r /t 0`)
  - `↓` (2×) → **Abmelden** (`shutdown.exe /l`)
  - `↓` (3×) → **Bildschirm aus** (`SC_MONITORPOWER = 2`, wacht bei Mausbewegung oder Tastendruck wieder auf — ohne die Sitzung zu sperren)
- **Anpassbarer globaler Hotkey** *(Standard: `Pos1` / `Home`)*:
  - Unterstützt sowohl **Einzeltasten** (`Pos1`, `Ende`, `Pause`, `F12`, …) als auch **Kombinationen** (z. B. `Strg + E`, `Strg + Umschalt + H`, `Alt + X`, `Win + …`).
  - **Ersetzt die Standardfunktion** der Taste systemweit (via `RegisterHotKey` + `MOD_NOREPEAT`).
  - **Toggle mit 1-Sekunden-Schutz**: Ein Druck öffnet das Menü; nochmaliges Drücken schließt es **frühestens nach 1 Sekunde** wieder.
- **Hintergrunddienst & System-Tray**:
  - Läuft auf Wunsch lautlos im Tray weiter, sodass der Hotkey jederzeit bereitsteht.
  - Linksklick aufs Tray-Icon öffnet das Menü; Rechtsklick bietet *Öffnen*, *Bildschirm ausschalten*, *Einstellungen…*, *Autostart*, *Als Administrator neu starten* (falls nicht erhöht) und *Beenden*.
  - Single-Instance-Schutz: Ein erneuter Aufruf von `PowerMenu.exe` weckt die laufende Instanz auf, statt ein zweites Tray-Icon zu starten.
- **Autostart mit Windows**:
  - Per Schalter in den Einstellungen (oder im Tray-Menü) aktivierbar — trägt `"PowerMenu.exe" --background` unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run` ein (ohne Admin-Rechte).
- **Auch über Admin-Apps (Task Manager) nutzbar** *(optional)*:
  - Da Windows per UIPI globale Hotkeys für normale Prozesse blockiert, sobald ein erhöhtes Fenster (z. B. Task Manager, Admin-PowerShell, Regedit) im Vordergrund ist, lässt sich in den Einstellungen **`Auch über Admin-Apps (Task Manager)`** aktivieren.
  - Richtet einmalig per UAC eine offizielle **Aufgabenplanungs-Aufgabe** (`\PowerMenu`, `HighestAvailable`, `PT0S`) ein — danach startet PowerMenu beim Login ohne erneute UAC-Abfrage mit Admin-Rechten (und entfernt automatisch den doppelten `HKCU\...\Run`-Eintrag).
- **Einstellungen direkt über das Zahnrad-Symbol** (⚙) oben rechts im Hauptfenster (oder Taste `O` / `,`).
- **Zuverlässiger Fokus** auch beim Öffnen über globale Hotkeys (inkl. kurzzeitigem Startup-Fokus-Schutz).
- **Kein versehentliches Überschreiben der Auswahl** durch einen ruhenden Mauszeiger beim Öffnen (Hover greift erst nach echter Mausbewegung).
- **Direkter CLI-Befehl zum Bildschirm ausschalten** (ohne Fenster) — ideal für Verknüpfungen, `Win+R`, Hotkeys oder Stream Deck.
- **Modernes Dark-Theme**, High-DPI-fähig (100 %–300 %), abgerundete Ecken unter Windows 11, zentriert auf dem Monitor des Mauszeigers.
- **Winzig & portabel** — nutzt ausschließlich das in Windows integrierte .NET Framework 4.x.

## Download

Die fertige `PowerMenu.exe` findest du unter **[Releases](../../releases/latest)**.

## Tastenkürzel im Fenster

| Taste | Aktion |
| :--- | :--- |
| Globaler Hotkey *(Standard: `Pos1`)* | Menü öffnen / nach ≥ 1 s wieder schließen |
| `Enter` / `Leertaste` | Ausgewählte Aktion sofort ausführen |
| `↑` / `↓` (oder `Tab` / `Shift+Tab`) | Auswahl wechseln (umlaufend) |
| `Home` / `End` | Zum ersten / letzten Eintrag springen |
| `1` / `2` / `3` / `4` | Direkt auswählen |
| `H` / `N` / `A` / `B` (bzw. `S`) | Eintrag über Anfangsbuchstaben auswählen |
| `O` oder `,` | Einstellungen öffnen *(wie Zahnrad-Button)* |
| `Esc` / `×` | Fenster schließen / in den Tray ausblenden |

Mausklick auf einen Eintrag führt die Aktion ebenfalls direkt aus. Das Fenster lässt sich an der Kopfzeile oder den Rändern verschieben.

## Kommandozeilen-Parameter

| Parameter | Beschreibung |
| :--- | :--- |
| *(ohne)* | Öffnet das Auswahlfenster (und startet ggf. den Hintergrunddienst) |
| `--background` | Startet minimiert im System-Tray *(für Autostart; Aliase: `--tray`, `/tray`, `--hidden`)* |
| `--settings` | Öffnet direkt das Einstellungsfenster *(Alias: `/settings`)* |
| `--screen-off` | Schaltet den Bildschirm sofort aus, ohne ein Fenster anzuzeigen *(Aliase: `/screen-off`, `--screen`, `-s`, `screenoff`, `--monitor-off`)* |
| `--force` | Erzwingt das Schließen offener Programme (`/f`) bei Herunterfahren/Neustart *(Aliase: `/f`, `-f`)* |
| `--dry-run` | Testmodus — führt keine echte Aktion aus und verändert keine Einstellungen *(Aliase: `--test`, `/test`)* |
| `--help` | Zeigt die Kurz-Hilfe an *(Aliase: `-h`, `/?`, `/h`)* |
| `--install-admin-task` | Erstellt/aktualisiert die Aufgabenplanungs-Aufgabe `\PowerMenu` mit Admin-Rechten *(mit `--no-autostart` bleibt der Logon-Trigger deaktiviert)* |
| `--uninstall-admin-task` | Entfernt die Aufgabenplanungs-Aufgabe `\PowerMenu` |

### Konfiguration

Einstellungen werden unter `%APPDATA%\PowerMenu\settings.ini` gespeichert; der Autostart-Status liegt direkt unter `HKCU\Software\Microsoft\Windows\CurrentVersion\Run\PowerMenu`.

### Beispiel: Verknüpfung „Bildschirm aus“

```text
"C:\Pfad\zu\PowerMenu.exe" --screen-off
```

*(Hinweis: Vor dem Ausschalten des Monitors wartet `PowerMenu.exe` kurz 350–450 ms, damit das Loslassen der Taste oder des Mausklicks den Bildschirm nicht sofort wieder aufweckt.)*

## Selbst kompilieren

Voraussetzung: Windows 10 oder 11 (der benötigte C#-Compiler `csc.exe` ist standardmäßig unter `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\` vorhanden).

```bat
build.bat
```

Das Skript erzeugt `PowerMenu.exe` direkt im Projektordner (inkl. eingebettetem `PowerMenu.ico`).

## Lizenz

Veröffentlicht unter der [MIT License](LICENSE).
