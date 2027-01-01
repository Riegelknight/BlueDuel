# BlueDuel - Mixed Reality Yu-Gi-Oh! für Meta Quest 3 & PICO 4

[English](README.md) | **Deutsch**

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

## Installieren

### Meta Quest 3

*Kein Entwicklermodus, kein PC, kein SideQuest. Hand-Tracking und Controller.*

1. [`Quest-Duell.apk`](https://github.com/Riegelknight/BlueDuel/releases/latest) im Quest-Browser
   öffnen - landet direkt in **Download** - oder die APK vom PC dorthin kopieren.
2. In **Download** bei der APK auf die drei Punkte (...) → *Öffnen mit* → **Paketinstaller**.
   Das Spiel erscheint unter **Unknown Sources**.
3. Spiel starten und Dateizugriff erlauben. Die Kartenbilder laden jetzt einmal von selbst, die
   [3D-Monster](#bilder--3d-modelle) sind ein weiterer Download.
4. *Optional:* [CX File Explorer](https://cxfileexplorer.com/) einmal aus dem Quest-Browser
   installieren, um ohne Entwicklermodus Dateien zwischen PC und Quest zu kopieren.

### PICO 4

*Nur Controller - PICO unterstützt kein Hand-Tracking.*

1. [`Pico-Duell.apk`](https://github.com/Riegelknight/BlueDuel/releases/latest) im Pico-Browser
   öffnen oder die APK vom PC in **Download** kopieren.
2. Installieren über **Dateimanager → Download → `Pico-Duell.apk`**.
3. Einmal zu Hause mit WLAN starten (einmalige Systemprüfung), Dateizugriff erlauben und den
   **Standort** einschalten - Android 10 braucht das, um über Bluetooth Gegner zu finden. Die
   Kartenbilder laden bei diesem ersten Start einmal von selbst, die
   [3D-Monster](#bilder--3d-modelle) sind ein weiterer Download. Danach geht es ohne Netz.
4. Entwicklermodus freischalten: **Pico Einstellungen → Allgemein → Über** → **7 Mal** auf die
   **Softwareversion** tippen. Dann **Pico Einstellungen → Entwickler → Boundary (Guardian) aus**.
   Achte auf deinen Raum.

### Bilder & 3D-Modelle

*Aus rechtlichen Gründen liegt hier nichts davon bei. Umwandeln oder entpacken musst du nichts: Datei in
**Download** legen, Spiel starten, den Rest macht es selbst.*

1. **Kartenbilder** kommen von selbst. Sei beim allerersten Start online: Das Spiel lädt sie einmal
   (von [YGOPRODeck](https://ygoprodeck.com/), etwa 10 Minuten, spielen kannst du schon). Sind alle
   da, geht es nie wieder ins Internet, auch nicht nach einem Update.
2. **3D-Monster:** die [Cross-Duel-3D-Modelle](https://www.deviantart.com/thepharaohsservant/art/Yu-Gi-Oh!%3ACross-Duel-3D-Models-965038630)
   im Browser der Brille öffnen und die Datei herunterladen. Sie landet in **Download**. Spiel
   starten - es findet die Datei, macht die Monster daraus und räumt sie danach weg. Fertig.

**Eigenes Monster dazu:** die Datei wie die Karte nennen, `Dunkler Magier.glb`, in **Download** legen,
Spiel starten. Mehr nicht, keine Ordner. Eine `.glb` bringt ihre Bewegungen mit, wenn sie `idle`,
`attack`, `defense`, `hit`, `death` ... heißen; ohne bewegt das Spiel die Knochen selbst. Es geht auch
`.fbx` und eine `.zip` oder `.rar` mit dem Modell und seinen Bildern. **Anderes Kartenbild:** `<Kartennummer>.jpg`, genauso. Neues ersetzt
das Alte.

**Hologramme (freiwillig):** Monster ohne Modell können als Hologramm erscheinen. Hast du
[YGO Omega](https://omega.duelistsunite.org/) auf dem PC, kopiere die Ordner `holograms0`, `holograms1` ...
aus `YGO Omega\YGO Omega_Data\Files\Bundles` so, wie sie sind, in **Download** (etwa 1 GB) und
starte das Spiel.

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
| [`Duell-Fertig`](Duell-Fertig) | `LIESMICH.txt` (die APKs gibt es nur im [Release](https://github.com/Riegelknight/BlueDuel/releases/latest)). |

`Packages/manifest.json` zeigt auf `file:../../Duell-Kern`; die vier Ordner bleiben nebeneinander,
und Änderungen in `Duell-Kern` gelten für beide Brillen. Bilder und Modelle
sind nicht eingecheckt; Regeltests ohne Unity liegen in
`Duell-Kern/Tests~/RegelTest`, die für Modelle und Hologramme in `Duell-Kern/Tests~/ModellTest`.

## Quellen & Danksagung

- Regeln und Kartenskripte: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (AGPL).
- Duel Disk: *battle city duel disk* von Kiwis Cant Fly (Printables, CC BY 4.0).
- Gebaut mit der Open-Source-KI-Agentenplattform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  überwiegend mit dem freien Modell BigPickle.

## Lizenz

**GPL-3.0** - siehe [`LICENSE`](LICENSE). Frei zu nutzen, ändern und verbreiten; Ableitungen müssen
ebenfalls unter GPL-3.0 stehen.
