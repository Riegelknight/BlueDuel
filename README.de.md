# BlueDuel - Mixed Reality Yu-Gi-Oh! für Meta Quest 3 & PICO 4

[English](README.md) | **Deutsch**

**Mixed Reality · Bluetooth · Immersive.** Das Anime-Duell, 1:1: beschwören, tributieren und
Synchro beschwören über Gesten, fast ohne Menüs, und jede Zauber- und Fallenkarte hat ihre eigene
Animation - Quest 3 und PICO 4 duellieren sich direkt über Bluetooth, ohne Server und ohne WLAN.

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

## Installieren

`Quest-Duell.apk` oder `Pico-Duell.apk` aus dem **[neuesten Release](https://github.com/Riegelknight/BlueDuel/releases/latest)** laden.
Den Link direkt im Browser der Brille öffnen - die APK landet sofort in **Download** - oder sie vom
PC dorthin kopieren. Deine Artwork- und Modell-ZIPs ebenfalls in **Download** legen, einmal
Dateizugriff erlauben, und das Spiel macht den Rest.

### Meta Quest 3

*Kein Entwicklermodus, keine Internetverbindung und kein SideQuest nötig.*

1. Den `Quest-Duell.apk`-Release-Link im Quest-Browser öffnen (landet in **Download**) oder die APK
   vom PC in **Download** kopieren.
2. In **Download** bei der APK auf die drei Punkte (...) → *Öffnen mit* → **Paketinstaller**.
   Das Spiel erscheint unter **Unknown Sources**.
3. Einmal starten und Dateizugriff erlauben - es entpackt die ZIPs und löscht sie, wenn alles
   vollständig angekommen ist.

*Optional – CX File Explorer:* für Dateitransfer zwischen PC und Quest ohne Entwicklermodus
[CX File Explorer](https://cxfileexplorer.com/) einmal aus dem Quest-Browser installieren.

### PICO 4

*Nur Controller - PICO unterstützt kein Hand-Tracking.*

1. Den `Pico-Duell.apk`-Release-Link im Pico-Browser öffnen oder die APK in **Download** kopieren.
2. Installieren über **Dateimanager → Download → `Pico-Duell.apk`**.
3. Einmal zu Hause mit WLAN starten (einmalige Systemprüfung), Dateizugriff erlauben und den
   **Standort** einschalten - Android 10 braucht das, um über Bluetooth Gegner zu finden.
   Danach geht es ohne Netz.
4. Entwicklermodus freischalten: **Pico Einstellungen → Allgemein → Über** → **7 Mal** auf die
   **Softwareversion** tippen. Dann **Pico Einstellungen → Entwickler → Boundary (Guardian) aus**.
   Achte auf deinen Raum.

### Deine Artwork- & Modell-ZIPs

Du stellst sie dir selbst zusammen und legst sie einfach in den **Download**-Ordner der Quest oder
PICO. Einmal Dateizugriff erlauben; das Spiel findet die ZIPs, entpackt sie, aktualisiert seine
Dateien und löscht jede ZIP erst, wenn alles vollständig angekommen ist. Neue Dateien legst du später
genauso dazu - ohne Neuinstallation, ohne APK neu zu bauen.

| ZIP | Aufbau in der ZIP | Über die Kartennummer prüfen |
|---|---|---|
| `Duell-Artworks*.zip` | `Karten/` mit `.jpg` oder `.png` | Dateiname = **Kartennummer (ID)**, z. B. `46986414.jpg` (Dunkler Magier). Optional `holo_<ID>.jpg`; eigene Rahmen/Rückseite wie in [`Quest-Duell/Kartenvorlagen.txt`](Quest-Duell/Kartenvorlagen.txt). |
| `Duell-Models-Quest*.zip` / `Duell-Models-Pico*.zip` | `Modelle/` mit `.bundle`-Dateien und `lokal.txt` | In Unity über **Duell → Modellpaket bauen** aus `Assets/Importe/Monster/<ID>_<Name>/`, z. B. `46986414_Dark Magician/` mit `.fbx`, `.obj` (Quest auch `.glb`/`.gltf`) und `.png`/`.jpg`. Zwei Fassungen? Die mit `01J` am Ende gewinnt; `idle` im Animationsnamen = Stehen. |

Die Zahl vor dem Ordnernamen ist dieselbe **Kartennummer** wie der Dateiname des Kartenbilds -
darüber ordnet das Spiel Modell und Bild der Karte zu. Details:
[`Quest-Duell/Assets/Importe/LIESMICH.txt`](Quest-Duell/Assets/Importe/LIESMICH.txt).

### Zu zweit spielen (Bluetooth)

1. Beide drücken **Multiplayer** - die Brillen finden sich von selbst, einer wird Host.
2. Faustgruß (Fäuste zusammen, beide Trigger halten, kurz still bleiben) oder dieselben zwei
   Punkte am Boden markieren.
3. Auseinandergehen (mindestens 1,5 m) und den Platz bestätigen (A oder „Duel!").

Komplette Anleitung: [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt).

## Das Spiel

- **Immersiv, über Gesten:** ziehen, beschwören, tributieren, Synchro- und Spezialbeschwörung mit
  Händen oder Controllern, minimale Menüs, und jede Zauber- und Fallenkarte mit eigener Animation.
  Quest 3 unterstützt Hand-Tracking; auf beiden Brillen geht es mit Controllern.
- **Offizielle Regeln, ohne Menü-Spam:** baut auf dem **EDOPro-Regelkern** auf, Auto-Chain ist
  immer an - gefragt wird nur, wenn man tatsächlich reagieren kann, bestätigt wird per Aktion
  (A/X oder Handfläche hoch, halten = bluffen, B/Y halten = nie reagieren).
- **Drei Formate / Kartenpools:** **Goat** (2005, fertig), **Edison** (2010, fertig), **5D's**
  (Motorrad-Duelle, in Entwicklung). Multiplayer braucht ein turnierlegales Deck; der
  **Deckbuilder** und der **KI-Gegner** funktionieren mit jedem Deck.

## Für Entwickler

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
