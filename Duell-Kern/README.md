# Duell-Kern

Gemeinsamer Code von `Quest-Duell` und `Pico-Duell`, eingebunden als lokales Paket.

| Ordner | Inhalt |
|---|---|
| `Rules` | der Regelkern von EDOPro (`Core`), übersetzt in Fragen und Ereignisse des Spiels (`Duel*.cs`), der KI-Gegner (`Bot`), Kartentexte lesen (nur für KI und Effektbilder) |
| `Plugins` | `libocgcore.so`, der Regelkern für die Brillen |
| `Runtime/App` | Start, Menü, Texte, Einstellungen |
| `Runtime/Content` | Kartendaten, Decks, einmaliges Laden der Kartenbilder (`ArtLoad`), Import aus Download (`ZipImport`): Modelle (`ModelMaker`, `Gltf` -> `ModelFile`, eine Datei `.bdm` je Karte für beide Brillen), Hologramme aus YGO Omega (`Omega`, `Cutout`) |
| `Runtime/Duel` | Duell auf dem Host, was jeder Spieler sehen darf, Ablauf der Anzeige |
| `Runtime/Show` | die Auftritte der Karten: `Shows.*.cs` ordnet jeder Karte ihren Effekt zu, `Stage` ist der Baukasten dafür |
| `Runtime/Net` | Bluetooth und Nachrichten |
| `Runtime/View` | Karten, Feld, Monster, Hand, Duel Disk, Effekte |
| `Runtime/Xr` | Hände, Kamera, gemeinsamer Punkt |
| `Resources` | Kartendaten, `Regeln.bytes` (Skripte, Werte und Texte der Karten für den Regelkern), Lesarten, Edison-Liste, Beispieldecks, Shader |
| `Editor` | APK, Tests |
| `Werkstatt~` | liegt nur auf meinem PC, nicht auf GitHub: baut die Effektmodelle in Blender (`machen.sh` schreibt `Resources/Teile.bytes`) |
| `Tests~/RegelTest` | Regeltests ohne Unity |
| `Tests~/ModellTest` | Modelle und Hologramme ohne Unity: umwandeln, zwei Fassungen vergleichen |

Einfach zu ändern:
- `Resources/Limits-Edison.txt`: Verbotsliste
- `Resources/Beispieldecks.txt`: Startdecks (jede Karte einmal, Extra-Deck halb leer); die früheren, starken Decks liegen nur noch als Testdecks in `Tests~/RegelTest`
- `Werkstatt~/regelkern` (nur lokal bei mir): `packen.py` holt Skripte und Karten aus einem installierten EDOPro (`C:/ProjectIgnis`) und schreibt `Regeln.bytes`; `texte-de.txt` sind die deutschen Rückfragen
- `Resources/Lesarten.txt`: eindeutige Fassung eines Kartentextes, wenn die KI oder ein Effektbild eine Karte falsch versteht
- `Resources/Groessen.txt`: wie groß jedes Monster ist, in Metern
- `Resources/Kartenvorlage.txt`: wo Name, Bild und Text stehen, wenn eigene Kartenrahmen benutzt werden
