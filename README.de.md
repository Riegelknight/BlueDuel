# BlueDuel - Mixed Reality Yu-Gi-Oh! für Meta Quest 3 & PICO 4

[English](README.md) | **Deutsch**

## Mixed Reality · Bluetooth · Immersive

| | |
|---|---|
| **Mixed Reality** | Ein Kartenduell mitten in deinem echten Raum: der Boden wird zum Spielfeld, die Duel Disk sitzt am Arm, dein Gegner steht dir gegenüber. |
| **Bluetooth** | Quest 3 und PICO 4 verbinden sich direkt, von Brille zu Brille. Kein Server, kein WLAN, kein Konto, nichts einzurichten. |
| **Immersive** | Hand-Tracking, Karten in 3D in der Hand, animierte Monster, gemeinsam abgeglichener Raum und ein 5D's-Motorradmodus. |

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="Yu-Gi-Oh! Mixed Reality: Quest 3 vs Pico 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

*„Yu-Gi-Oh! Mixed Reality: Quest 3 vs Pico 4 (via Bluetooth)“ von wie Bremen*

**Zwei Brillen, ein Raum, kein Server und kein WLAN - nur Bluetooth.**

BlueDuel (`Quest-Duell` / `Pico-Duell`) holt ein echtes Kartenduell in dein Wohnzimmer. Die Duel Disk sitzt am Arm, die Handkarten
schweben in 3D neben dir, das Spielfeld wächst auf dem echten Boden zwischen euch, und dein Gegner
steht wirklich vor dir. `Quest-Duell` und `Pico-Duell` sind dasselbe Spiel und **spielen gegeneinander**:
das Video zeigt genau das, eine Quest 3 gegen eine PICO 4, verbunden über Bluetooth.

<img width="640" alt="5D's Spielfeld von oben" src="Duell-Fertig/5Ds-Spielfeld-von-oben.png" />

## Was es so anders macht

- **Bluetooth, direkt von Brille zu Brille:** beide finden sich von selbst. Kein Konto, kein Server,
  kein WLAN, nichts zum Ausdrucken. Einer wird automatisch Host, sein Format gilt für beide.
- **Echt im Raum:** die Räume werden mit einem Faustgruß abgeglichen (beide Fäuste an die Fäuste des
  anderen, beide Trigger halten und kurz still bleiben) oder über dieselben zwei Punkte am Boden.
  Dann auseinandergehen - das Feld wächst mit, und der Platz wird bestätigt, wenn er stimmt.
- **Hände oder Controller:** auf der Quest 3 greifst du Karten mit Daumen + Zeigefinger, drehst sie,
  hältst sie über einen Platz der Disk und lässt los. Auf der PICO 4 geht dasselbe mit den Controllern.
  Solange jemand eine Karte liest, pausiert das Duell für beide.
- **5D's: Duell auf dem Motorrad:** Format 5D's wählen, und zwei Motorräder kommen angefahren. Feld und
  Monster bewegen sich mit dir, bei Tempo wechseln Monster den Platz, Berge gehen mit, und wer verliert,
  dessen Motorrad stürzt.
- **KI-Gegner:** „VS KI" stellt jemanden knapp 5 Meter vor dich; er spielt jedes Mal zufällig eins seiner Decks.
- **Edison- und Goat-Regeln komplett offline:** der EDOPro-Regelkern (`libocgcore.so`) läuft auf der
  Brille, auf Deutsch und Englisch, ganz ohne Internet.

<img width="640" alt="Motorrad-Vorschau" src="Duell-Fertig/Motorrad-Vorschau.png" />

## Installieren

Die fertigen APKs liegen in [`Duell-Fertig/`](Duell-Fertig):

| Brille | APK | In den Ordner „Download" |
|---|---|---|
| Meta Quest 3 | `Duell-Fertig/Quest-Duell.apk` | `Duell-Artworks-Edison.zip`, `Duell-Models-Quest.zip` |
| PICO 4 | `Duell-Fertig/Pico-Duell.apk` | `Duell-Artworks-Edison.zip`, `Duell-Models-Pico.zip` |

1. APK und die beiden ZIPs für deine Brille in den **Download**-Ordner legen (oder die APK im Browser
   der Brille öffnen) und über den Dateimanager installieren. Das Spiel erscheint unter **Unknown Sources**.
2. Beim ersten Start Dateizugriff erlauben. Das Spiel entpackt die ZIPs und löscht sie danach aus
   „Download", sobald alles vollständig angekommen ist; andere Dateien rührt es nie an.
3. **PICO 4:** die App beim allerersten Mal zu Hause mit WLAN starten (einmalige Systemprüfung) und
   den **Standort** einschalten - Android 10 braucht das, um über Bluetooth gegenseitig zu finden.
   Danach geht es ohne Netz.
4. In der echten Umgebung die Spielfeldgrenze der Brille ausschalten und auf den Raum achten.
5. Zu zweit: beide „Multiplayer" drücken, Faustgruß, auseinandergehen. Die komplette Anleitung steht in
   [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt) und [`Quest-Duell/README.md`](Quest-Duell/README.md).

> Die Artwork- und 3D-Modell-ZIPs (und die importierten Kopien in `Assets/Importe`) sind **nicht** Teil
> dieses Repos - siehe [Aufbau](#aufbau).

## Bedienung (kurz)

| Aktion | Quest 3 (Hände) | Controller |
|---|---|---|
| Ziehen | Daumen + Zeigefinger am Deck, herausziehen | Trigger über dem Deck |
| Karte nehmen | Daumen + Zeigefinger | darauf zeigen, Trigger |
| Karte spielen / setzen | über einen Platz der Disk halten und loslassen, zum Setzen drehen | genauso, oder Trigger halten und über dem Platz loslassen |
| Zeigen, wählen, angreifen | Daumen + Zeigefinger | Trigger |
| Zurück, nein | Daumen + Mittelfinger an der Disk-Hand | B |
| Karte lesen | Monster oder Karte greifen, Loslassen beendet es | darauf zeigen, Griff-Taste halten |
| Phasen | „Battle Phase", „End turn" sagen oder Tasten unter dem Disk-Rand | X / Y halten |
| Menü / Pause | Hand über den Kopf | Hand über den Kopf / Menütaste |

## Aufbau

Ein Repo für beide Brillen und den gemeinsamen Kern:

| Ordner | Inhalt |
|---|---|
| [`Duell-Kern`](Duell-Kern) | **Das Spiel selbst**, gemeinsam für Quest und PICO als lokales Unity-Paket `com.duell.kern`. Siehe [`Duell-Kern/README.md`](Duell-Kern/README.md). |
| [`Quest-Duell`](Quest-Duell) | Quest-3-Projekt (Unity 6000.6.5f1): Blick in den Raum, Hand-Tracking, APK-Bau. |
| [`Pico-Duell`](Pico-Duell) | PICO-4-Projekt (Unity 2022.3.62f3): PICO-SDK 3.0.4, APK-Bau. |
| [`Duell-Fertig`](Duell-Fertig) | Beide fertigen APKs, `LIESMICH.txt`, Vorschaubilder. Die `*.zip`-Pakete sind bewusst nicht dabei. |

In beiden Projekten zeigt `Packages/manifest.json` auf `file:../../Duell-Kern`; die vier Ordner
müssen also nebeneinander bleiben. **Änderungen in `Duell-Kern/Runtime` und `Duell-Kern/Rules`
gelten für beide Brillen.**

### Für Entwickler: wo die Kernlogik steckt

| Pfad | Was dort passiert |
|---|---|
| `Duell-Kern/Rules` | EDOPro-`Core`, übersetzt in Fragen und Ereignisse des Spiels (`Duel*.cs`) und die KI (`Bot`). |
| `Duell-Kern/Runtime/Duel` | Duell auf dem Host, was jeder Spieler sehen darf, Ablauf der Anzeige. |
| `Duell-Kern/Runtime/Net` | Bluetooth und Nachrichten zwischen den Brillen. |
| `Duell-Kern/Runtime/Show` | Effekt-Auftritte je Karte (`Shows.*.cs`) und der Baukasten `Stage`. |
| `Duell-Kern/Runtime/View`, `Runtime/Xr` | Karten, Feld, Duel Disk, Hände, Kamera, gemeinsamer Punkt. |
| `Duell-Kern/Resources` | `Regeln.bytes` (Skripte, Werte und Texte), `Karten.json`, Limits, Beispieldecks, Shader. |
| `Duell-Kern/Plugins/Android` | `libocgcore.so` (ARM64) und `DuellBt.java` (Bluetooth). |
| `Duell-Kern/Tests~/RegelTest` | Regeltests ohne Unity - der schnellste Weg, an den Regeln zu experimentieren. |
| `Duell-Kern/Editor` | APK, Modellpaket, Selbsttests. |

Unity-Menü **Duell**: *APK bauen*, *Modellpaket bauen*, *Selbsttest*, *Spieltest*, *Modellschau*.

Damit das Repo klein bleibt, sind die gut 1 GB importierten Kartenbilder und 3D-Modelle
(`Assets/Importe` in beiden Projekten), die ZIPs in `Duell-Fertig` und die Blender-Werkstatt
(`Duell-Kern/Werkstatt~`) **nicht** eingecheckt. Der komplette C#-Code, Regelkern, Kartendaten,
Szenen und Projekt-Settings sind dabei - man kann also sofort an der Duell-Logik weiterarbeiten
und eigene Modelle/Artworks über den ZIP-Weg einbringen (siehe `Kartenvorlagen.txt` und
`Assets/Importe/LIESMICH.txt`).

## Quellen & Danksagung

- Kartenregeln: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (Edison & Goat).
- Duel Disk: *battle city duel disk* von Kiwis Cant Fly (Printables, CC BY 4.0).
- Kartenrahmen, Symbole und Kartenrückseite: eigener, neutraler Entwurf, durch eigene Bilder ersetzbar.
- Gebaut mit der Open-Source-KI-Agentenplattform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  überwiegend mit dem freien Modell BigPickle.

## Lizenz

**GPL-3.0** - siehe [`LICENSE`](LICENSE). Frei zu nutzen, ändern und verbreiten; Ableitungen müssen
ebenfalls unter GPL-3.0 stehen.
