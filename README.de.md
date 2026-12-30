# BlueDuel - Mixed Reality Yu-Gi-Oh! für Meta Quest 3 & PICO 4

[English](README.md) | **Deutsch**

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

**Mixed Reality · Bluetooth · Immersive.** Das Anime-Duell, 1:1: beschwören, tributieren und
Synchro beschwören über Gesten, fast ohne Menüs, und jede Zauber- und Fallenkarte hat ihre eigene
Animation - mit Hand-Tracking *und* mit Controllern. Quest 3 und PICO 4 spielen direkt über
Bluetooth gegeneinander: kein Server, kein WLAN, nichts einzurichten.

## Installieren

### Meta Quest 3

*Kein Entwicklermodus, keine Internetverbindung und kein SideQuest nötig.*

1. `Quest-Duell.apk` aus <https://github.com/Riegelknight/BlueDuel/tree/main/Duell-Fertig> in den
   Ordner **Download** der Brille laden (oder den Link im Quest-Browser öffnen).
2. `Duell-Artworks-Edison.zip` und `Duell-Models-Quest.zip` ebenfalls in **Download** legen.
3. In **Download** bei `Quest-Duell.apk` auf die drei Punkte (...) → *Öffnen mit* → **Paketinstaller**.
4. Spiel starten und Dateizugriff erlauben: es entpackt die ZIPs und löscht sie aus `Download`,
   sobald alles vollständig angekommen ist. Das Spiel erscheint unter **Unknown Sources**.

### PICO 4

1. `Pico-Duell.apk` aus <https://github.com/Riegelknight/BlueDuel/tree/main/Duell-Fertig> in den
   Ordner **Download** der Brille laden (oder den Link im Pico-Browser öffnen).
2. `Duell-Artworks-Edison.zip` und `Duell-Models-Pico.zip` ebenfalls in **Download** legen.
3. Installieren über **Dateimanager → Download → `Pico-Duell.apk`**.
4. Die App einmal zu Hause mit WLAN starten (einmalige Systemprüfung), Dateizugriff erlauben und
   den **Standort** einschalten - Android 10 braucht das, um über Bluetooth Gegner zu finden.
   Danach geht es ohne Netz.
5. Entwicklermodus freischalten: **Pico Einstellungen → Allgemein → Über** → **7 Mal** auf die
   **Softwareversion** tippen. Dann **Pico Einstellungen → Entwickler → Boundary (Guardian) aus**.
   Die App schaltet die Grenze während der echten Umgebung ebenfalls ab; achte auf deinen Raum.

### Zu zweit spielen (Bluetooth)

1. Beide drücken **Multiplayer** - die Brillen finden sich von selbst, einer wird Host.
2. Faustgruß (beide Fäuste zusammen, beide Trigger halten, kurz still bleiben) oder dieselben zwei
   Punkte am Boden markieren.
3. Auseinandergehen (mindestens 1,5 m) und den Platz bestätigen (A oder „Duel!").

Komplette Anleitung: [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt) und
[`Quest-Duell/README.md`](Quest-Duell/README.md).

## Repo

| Ordner | Inhalt |
|---|---|
| [`Duell-Kern`](Duell-Kern) | Gemeinsames Spiel und Regelkern (EDOPro Edison/Goat, Bluetooth, Gesten, Karteneffekte) - siehe [`README.md`](Duell-Kern/README.md). |
| [`Quest-Duell`](Quest-Duell) | Quest-3-Projekt (Unity 6000.6.5f1). |
| [`Pico-Duell`](Pico-Duell) | PICO-4-Projekt (Unity 2022.3.62f3). |
| [`Duell-Fertig`](Duell-Fertig) | Beide fertigen APKs und `LIESMICH.txt`. |

`Packages/manifest.json` zeigt auf `file:../../Duell-Kern`; die vier Ordner bleiben nebeneinander,
und Änderungen in `Duell-Kern` gelten für beide Brillen. Die Artwork-/Modell-ZIPs und
`Assets/Importe` sind nicht eingecheckt; Regeltests ohne Unity liegen in
`Duell-Kern/Tests~/RegelTest`.

## Quellen & Danksagung

- Kartenregeln: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (Edison & Goat).
- Duel Disk: *battle city duel disk* von Kiwis Cant Fly (Printables, CC BY 4.0).
- Gebaut mit der Open-Source-KI-Agentenplattform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  überwiegend mit dem freien Modell BigPickle.

## Lizenz

**GPL-3.0** - siehe [`LICENSE`](LICENSE). Frei zu nutzen, ändern und verbreiten; Ableitungen müssen
ebenfalls unter GPL-3.0 stehen.
