# BlueDuel - Mixed Reality Yu-Gi-Oh! für Meta Quest 3 & PICO 4

[English](README.md) | **Deutsch**

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

## Installieren

### Meta Quest 3

*Kein Entwicklermodus, keine Internetverbindung, kein SideQuest. Hand-Tracking und Controller.*

1. [`Quest-Duell.apk`](https://github.com/Riegelknight/BlueDuel/releases/latest) im Quest-Browser
   öffnen - landet direkt in **Download** - oder die APK vom PC dorthin kopieren.
2. In **Download** bei der APK auf die drei Punkte (...) → *Öffnen mit* → **Paketinstaller**.
   Das Spiel erscheint unter **Unknown Sources**.
3. Spiel starten und Dateizugriff erlauben. Fertig - jetzt fehlen nur noch die
   [Bilder, Hologramme und 3D-Modelle](#bilder-hologramme--3d-modelle).
4. *Optional:* [CX File Explorer](https://cxfileexplorer.com/) einmal aus dem Quest-Browser
   installieren, um ohne Entwicklermodus Dateien zwischen PC und Quest zu kopieren.

### PICO 4

*Nur Controller - PICO unterstützt kein Hand-Tracking.*

1. [`Pico-Duell.apk`](https://github.com/Riegelknight/BlueDuel/releases/latest) im Pico-Browser
   öffnen oder die APK vom PC in **Download** kopieren.
2. Installieren über **Dateimanager → Download → `Pico-Duell.apk`**.
3. Einmal zu Hause mit WLAN starten (einmalige Systemprüfung), Dateizugriff erlauben und den
   **Standort** einschalten - Android 10 braucht das, um über Bluetooth Gegner zu finden.
   Danach geht es ohne Netz.
4. Entwicklermodus freischalten: **Pico Einstellungen → Allgemein → Über** → **7 Mal** auf die
   **Softwareversion** tippen. Dann **Pico Einstellungen → Entwickler → Boundary (Guardian) aus**.
   Achte auf deinen Raum.
5. Jetzt fehlen nur noch die [Bilder, Hologramme und 3D-Modelle](#bilder-hologramme--3d-modelle).

### Bilder, Hologramme & 3D-Modelle

*Aus rechtlichen Gründen liegt hier nichts davon bei. Der **BlueDuel-Packer** (Windows) macht alles
in einem Durchgang fertig - ein Mal, für Quest und PICO.*

1. Herunterladen: [`BlueDuel-Packer.zip`](https://github.com/Riegelknight/BlueDuel/releases/latest) (entpacken),
   [Python 3.11](https://www.python.org/downloads/release/python-3119/) und
   [YGO Omega](https://omega.duelistsunite.org/) (einmal starten und fertig laden lassen).
2. Die [Cross-Duel-3D-Modelle](https://www.deviantart.com/thepharaohsservant/art/Yu-Gi-Oh!%3ACross-Duel-3D-Models-965038630)
   herunterladen und die Datei, so wie sie ist, in den Ordner **`INPUT`** legen.
3. **`Start.bat`** doppelklicken → **Start**. Artworks (von [YGOPRODeck](https://ygoprodeck.com/))
   und Hologramme (aus YGO Omega) holt der Packer selbst, die Modelle wandelt er um.
4. Alles aus **`OUTPUT`** in **Download** auf der Brille kopieren, Spiel starten, fertig.

**Eigene Sachen:** Bilder als `<Kartennummer>.jpg` in `INPUT` legen, Modelle (`.fbx`, `.glb`, `.obj`)
in einen Ordner, der wie die Karte heißt, z. B. `Dark Magician`. Monster ohne Modell
erscheinen als Hologramm.

### Zu zweit spielen (Bluetooth)

Beide **Multiplayer** drücken → Faustgruß (oder dieselben zwei Punkte am Boden) → auseinandergehen
und Platz bestätigen (A oder „Duel!"). Komplette Anleitung:
[`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt).

## Das Spiel

**Mixed Reality · Bluetooth · Immersive**, auf dem **EDOPro-Regelkern** - die offiziellen
Turnierregeln sind jederzeit möglich, Auto-Chain ist immer an.

- **Minimale Menüs, maximale Immersion:** die Bestätigungsmenüs sind auf ein Minimum geschrumpft;
  ziehen, beschwören, tributieren, Synchro-/Spezialbeschwören und Reagieren läuft über Gesten und
  Interaktionen (A/X oder Handfläche hoch, halten = bluffen). Das nutzt den VR-Part wirklich aus.
- **Animationen:** fast alle Zauber- und Fallenkarten, die tatsächlich gespielt werden, haben ihre eigene Animation.
- **Formate / Kartenpools:** **Goat** (2005) und **Edison** (2010), beide fertig mit jeweils eigenem
  Kartenpool und turnierlegalen Decks; **5D's** (Duell auf dem Motorrad) ist ein optionaler Modus
  und noch in Entwicklung.
- **Deck-Editor:** eigene Decks bauen, YDK-Dateien laden, Turnierlegalität prüfen.
- **Gegner:** gegen die **KI** spielen oder per **Bluetooth** gegen einen Kumpel duellieren -
  Quest 3 und PICO 4 spielen gegeneinander, ohne Server und ohne WLAN.

## Für Entwickler

Gebaut mit **Unity**. Es ist ein weiteres Spiel von mir, daher sind Projekt-Aufbau, Build-Ablauf und
der allgemeine Stil an meine anderen Unity-VR-Spiele angelehnt - das Duell selbst ist aber ein
komplett neues Spiel mit eigenem Kern (Unity-Versionen siehe unten).

| Ordner | Inhalt |
|---|---|
| [`Duell-Kern`](Duell-Kern) | Gemeinsames Spiel und EDOPro-Regelkern, Bluetooth, Gesten, Karteneffekte - siehe [`README.md`](Duell-Kern/README.md). |
| [`Quest-Duell`](Quest-Duell) | Quest-3-Projekt (Unity 6000.6.5f1). |
| [`Pico-Duell`](Pico-Duell) | PICO-4-Projekt (Unity 2022.3.62f3). |
| [`Duell-Fertig`](Duell-Fertig) | Beide fertigen APKs, `BlueDuel-Packer.zip` und `LIESMICH.txt`. |

`Packages/manifest.json` zeigt auf `file:../../Duell-Kern`; die vier Ordner bleiben nebeneinander,
und Änderungen in `Duell-Kern` gelten für beide Brillen. Die Artwork-/Modell-ZIPs und
`Assets/Importe` sind nicht eingecheckt; Regeltests ohne Unity liegen in
`Duell-Kern/Tests~/RegelTest`, der Packer in
`Duell-Kern/Packer~`.

## Quellen & Danksagung

- Regeln und Kartenskripte: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (AGPL).
- Duel Disk: *battle city duel disk* von Kiwis Cant Fly (Printables, CC BY 4.0).
- Gebaut mit der Open-Source-KI-Agentenplattform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  überwiegend mit dem freien Modell BigPickle.

## Lizenz

**GPL-3.0** - siehe [`LICENSE`](LICENSE). Frei zu nutzen, ändern und verbreiten; Ableitungen müssen
ebenfalls unter GPL-3.0 stehen.
