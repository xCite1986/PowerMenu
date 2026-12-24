# PowerMenu

Eine einfache, blitzschnelle Windows-`.exe` (~45 KB, ohne externe Abhängigkeiten) zum sofortigen **Herunterfahren**, **Neustarten**, **Abmelden** oder **Bildschirm ausschalten** — komplett per Tastatur oder Maus bedienbar.

![PowerMenu Vorschau](docs/preview.png)

## Features

- **Herunterfahren ist vorbelegt** — einmal `Enter` drücken schaltet den PC sofort aus (`shutdown.exe /s /t 0`).
- **Tastatur-first Navigation**:
  - `↓` (1×) → **Neustarten** (`shutdown.exe /r /t 0`)
  - `↓` (2×) → **Abmelden** (`shutdown.exe /l`)
  - `↓` (3×) → **Bildschirm aus** (`SC_MONITORPOWER = 2`, wacht bei Mausbewegung oder Tastendruck wieder auf — ohne die Sitzung zu sperren)
- **Direkter CLI-Befehl zum Bildschirm ausschalten** (ohne Fenster) — ideal für Verknüpfungen, `Win+R`, Hotkeys oder Stream Deck.
- **Kein versehentliches Überschreiben der Auswahl** durch einen ruhenden Mauszeiger beim Öffnen (Hover greift erst nach echter Mausbewegung).
- **Modernes Dark-Theme**, High-DPI-fähig (100 %–300 %), abgerundete Ecken unter Windows 11, zentriert auf dem Monitor des Mauszeigers.
- **Winzig & portabel** — nutzt ausschließlich das in Windows integrierte .NET Framework 4.x.

## Download

Die fertige `PowerMenu.exe` findest du unter **[Releases](../../releases/latest)**.

## Tastenkürzel im Fenster

| Taste | Aktion |
| :--- | :--- |
| `Enter` / `Leertaste` | Ausgewählte Aktion sofort ausführen |
| `↑` / `↓` (oder `Tab` / `Shift+Tab`) | Auswahl wechseln (umlaufend) |
| `Home` / `End` | Zum ersten / letzten Eintrag springen |
| `1` / `2` / `3` / `4` | Direkt auswählen |
| `H` / `N` / `A` / `B` (bzw. `S`) | Eintrag über Anfangsbuchstaben auswählen |
| `Esc` / `×` | Abbrechen und Fenster schließen |

Mausklick auf einen Eintrag führt die Aktion ebenfalls direkt aus. Das Fenster lässt sich an der Kopfzeile oder den Rändern verschieben.

## Kommandozeilen-Parameter

| Parameter | Beschreibung |
| :--- | :--- |
| *(ohne)* | Öffnet das Auswahlfenster (Herunterfahren vorbelegt) |
| `--screen-off` | Schaltet den Bildschirm sofort aus, ohne ein Fenster anzuzeigen *(Aliase: `/screen-off`, `--screen`, `-s`, `screenoff`, `--monitor-off`)* |
| `--force` | Erzwingt das Schließen offener Programme (`/f`) bei Herunterfahren/Neustart *(Aliase: `/f`, `-f`)* |
| `--dry-run` | Testmodus — zeigt nur an, welcher Befehl ausgeführt würde *(Aliase: `--test`, `/test`)* |
| `--help` | Zeigt die Kurz-Hilfe an *(Aliase: `-h`, `/?`, `/h`)* |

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
