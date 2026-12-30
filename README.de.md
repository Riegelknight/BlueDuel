# BlueDuel - Mixed Reality Yu-Gi-Oh! für Meta Quest 3 & PICO 4

[English](README.md) | **Deutsch**

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

**Mixed Reality · Bluetooth · Immersive.** Das Anime-Duell, 1:1: ziehen, beschwören, tributieren
und Synchro beschwören über Gesten, fast ohne Menüs, und jede Zauber- und Fallenkarte hat ihre
eigene Animation - mit Hand-Tracking *und* mit Controllern. Quest 3 und PICO 4 spielen direkt über
Bluetooth gegeneinander: kein Server, kein WLAN.

Baut auf dem **EDOPro-Regelkern** auf, Auto-Chain ist an: du reagierst per Aktion statt über
Menüabfragen, und mit turnierlegalen Decks gilt das offizielle Regelwerk. Drei Kartenpools bzw.
Formate, in dieser Reihenfolge: **Goat** (2005, fertig), **Edison** (2010, fertig), **5D's**
(auf dem Motorrad, in Entwicklung). Mit Deckbuilder, KI-Gegner und Bluetooth-Duellen gegen
deinen Kumpel.

## Installieren

### Meta Quest 3

*Kein Entwicklermodus, keine Internetverbindung und kein SideQuest nötig.*

1. `Quest-Duell.apk` aus <https://github.com/Riegelknight/BlueDuel/tree/main/Duell-Fertig> in den
   Ordner **Download** der Brille legen (oder den Link im Quest-Browser öffnen).
2. Deine Artwork- und Modell-ZIPs ebenfalls in **Download** legen (siehe unten).
3. In **Download** bei `Quest-Duell.apk` auf die drei Punkte (...) → *Öffnen mit* → **Paketinstaller**.
4. Spiel starten und Dateizugriff erlauben. Mehr ist es nicht: es entpackt die ZIPs selbst und
   löscht jede erst, wenn alles vollständig angekommen ist. Das Spiel erscheint unter **Unknown Sources**.

### PICO 4

1. `Pico-Duell.apk` aus <https://github.com/Riegelknight/BlueDuel/tree/main/Duell-Fertig> in den
   Ordner **Download** der Brille legen (oder den Link im Pico-Browser öffnen).
2. Deine Artwork- und Modell-ZIPs ebenfalls in **Download** legen (siehe unten).
3. Installieren über **Dateimanager → Download → `Pico-Duell.apk`**.
4. Die App einmal zu Hause mit WLAN starten (einmalige Systemprüfung), Dateizugriff erlauben und
   den **Standort** einschalten - Android 10 braucht das, um über Bluetooth Gegner zu finden.
   Danach geht es ohne Netz.
5. Entwicklermodus freischalten: **Pico Einstellungen → Allgemein → Über** → **7 Mal** auf die
   **Softwareversion** tippen. Dann **Pico Einstellungen → Entwickler → Boundary (Guardian) aus**.
   Achte auf deinen Raum.

### Artworks & 3D-Modelle (deine eigenen ZIPs)

Die Artwork- und Modell-ZIPs sind nicht im Repo - du stellst sie dir selbst zusammen und legst sie
einfach in den **Download**-Ordner der Quest oder PICO. Einmal Dateizugriff erlauben; das Spiel
findet die ZIPs, entpackt sie, aktualisiert seine Dateien und löscht die ZIPs, wenn es fertig ist.
Neue oder geänderte Dateien legst du später genauso dazu - ohne Neuinstallation, ohne die APK neu
zu bauen.

| ZIP | Aufbau in der ZIP | So prüfst du es |
|---|---|---|
| `Duell-Artworks*.zip` | Ordner `Karten/` mit `.jpg` oder `.png` | Dateiname = **Kartennummer (ID)**, z. B. `46986414.jpg` für Dunkler Magier. Optional `holo_<ID>.jpg` für Holo; eigene Rahmen/Rückseite wie in [`Quest-Duell/Kartenvorlagen.txt`](Quest-Duell/Kartenvorlagen.txt). |
| `Duell-Models-Quest*.zip` / `Duell-Models-Pico*.zip` | Ordner `Modelle/` mit `.bundle`-Dateien und `lokal.txt` | In Unity über **Duell → Modellpaket bauen** aus `Assets/Importe/Monster/<ID>_<Name>/` erzeugt: ein Ordner je Monster, z. B. `46986414_Dark Magician/` mit `.fbx`, `.obj` (Quest auch `.glb`/`.gltf`) und `.png`/`.jpg` daneben. Zwei Fassungen? Die mit `01J` am Ende gewinnt; eine Animation mit `idle` im Namen wird zum Stehen benutzt. |

Die Zahl vor dem Ordnernamen ist dieselbe **Kartennummer** wie der Dateiname des Kartenbilds -
darüber ordnet das Spiel Modell und Bild der Karte zu. Details stehen in
[`Quest-Duell/Assets/Importe/LIESMICH.txt`](Quest-Duell/Assets/Importe/LIESMICH.txt).

### Zu zweit spielen (Bluetooth)

1. Beide drücken **Multiplayer** - die Brillen finden sich von selbst, einer wird Host.
2. Faustgruß (beide Fäuste zusammen, beide Trigger halten, kurz still bleiben) oder dieselben zwei
   Punkte am Boden markieren.
3. Auseinandergehen (mindestens 1,5 m) und den Platz bestätigen (A oder „Duel!").

Auto-Chain ist immer an: das Spiel fragt nur nach, wenn du tatsächlich reagieren kannst.
Bestätigen per Aktion (A/X oder Handfläche hoch), halten = bluffen; B/Y = Nein, B/Y halten = nie
reagieren. Für Multiplayer braucht man ein turnierlegales Deck für Goat und Edison; gegen die KI
geht jedes Deck. Komplette Anleitung: [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt).

## Repo

| Ordner | Inhalt |
|---|---|
| [`Duell-Kern`](Duell-Kern) | Gemeinsames Spiel und EDOPro-Regelkern, Bluetooth, Gesten, Karteneffekte - siehe [`README.md`](Duell-Kern/README.md). |
| [`Quest-Duell`](Quest-Duell) | Quest-3-Projekt (Unity 6000.6.5f1). |
| [`Pico-Duell`](Pico-Duell) | PICO-4-Projekt (Unity 2022.3.62f3). |
| [`Duell-Fertig`](Duell-Fertig) | Beide fertigen APKs und `LIESMICH.txt`. |

`Packages/manifest.json` zeigt auf `file:../../Duell-Kern`; die vier Ordner bleiben nebeneinander,
und Änderungen in `Duell-Kern` gelten für beide Brillen. Die Artwork-/Modell-ZIPs und
`Assets/Importe` sind nicht eingecheckt; Regeltests ohne Unity liegen in
`Duell-Kern/Tests~/RegelTest`.

## Quellen & Danksagung

- Regeln und Kartenskripte: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (AGPL).
- Duel Disk: *battle city duel disk* von Kiwis Cant Fly (Printables, CC BY 4.0).
- Gebaut mit der Open-Source-KI-Agentenplattform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  überwiegend mit dem freien Modell BigPickle.

## Lizenz

**GPL-3.0** - siehe [`LICENSE`](LICENSE). Frei zu nutzen, ändern und verbreiten; Ableitungen müssen
ebenfalls unter GPL-3.0 stehen.
