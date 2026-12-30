# BlueDuel - Mixed Reality Yu-Gi-Oh! for Meta Quest 3 & PICO 4

**English** | [Deutsch](README.de.md)

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

## Installation

### Meta Quest 3

*No developer mode, no online connection, no SideQuest. Hand tracking and controllers.*

1. Open [`Quest-Duell.apk`](https://github.com/Riegelknight/BlueDuel/releases/latest) in the Quest
   browser - it lands directly in **Download** - or copy the APK from your PC into **Download**.
2. In **Download** tap the three dots (...) next to the APK → *Open with* → **Package installer**.
   The game appears under **Unknown Sources**.
3. Put your artwork and model ZIPs into **Download** and grant file access once on first launch:
   the game unpacks them, updates itself and deletes each ZIP only once everything arrived
   completely. New files can be added the same way later - no reinstall, no APK rebuild.
   - `Duell-Artworks*.zip` → `Karten/<ID>.jpg` or `.png` (file name = card ID, e.g. `46986414.jpg`;
     optional `holo_<ID>.jpg` and custom frames per [`Kartenvorlagen.txt`](Quest-Duell/Kartenvorlagen.txt)).
   - `Duell-Models-Quest*.zip` → `Modelle/` with `.bundle` + `lokal.txt`, built in Unity via
     **Duell → Modellpaket bauen** from `Assets/Importe/Monster/<ID>_<Name>/` (`.fbx`, `.obj`,
     `.glb`, `.gltf`; `01J` version wins, `idle` animation = standing). See
     [`Assets/Importe/LIESMICH.txt`](Quest-Duell/Assets/Importe/LIESMICH.txt).
4. *Optional:* install [CX File Explorer](https://cxfileexplorer.com/) once from the Quest browser
   to copy APKs and ZIPs between PC and Quest without developer mode.

### PICO 4

*Controllers only - PICO does not support hand tracking.*

1. Open [`Pico-Duell.apk`](https://github.com/Riegelknight/BlueDuel/releases/latest) in the Pico
   browser, or copy the APK from your PC into **Download**.
2. Install via **File Manager → Download → `Pico-Duell.apk`**.
3. Start once at home with Wi-Fi (one-time system check), grant file access, and turn **Location**
   on - Android 10 needs it to find opponents over Bluetooth. After that it runs offline.
4. Unlock developer mode: **Pico Settings → General → About** → tap **Software Version** 7 times.
   Then **Pico Settings → Developer → turn off Boundary (Guardian)**. Mind your room.
5. Put your artwork and model ZIPs into **Download**; the game unpacks them, updates itself and
   deletes each ZIP only once everything arrived completely. New files can be added the same way
   later - no reinstall, no APK rebuild.
   - `Duell-Artworks*.zip` → `Karten/<ID>.jpg` or `.png` (file name = card ID, e.g. `46986414.jpg`;
     optional `holo_<ID>.jpg` and custom frames per [`Kartenvorlagen.txt`](Quest-Duell/Kartenvorlagen.txt)).
   - `Duell-Models-Pico*.zip` → `Modelle/` with `.bundle` + `lokal.txt`, built in Unity via
     **Duell → Modellpaket bauen** from `Assets/Importe/Monster/<ID>_<Name>/` (`.fbx`, `.obj`;
     `01J` version wins, `idle` animation = standing). See
     [`Assets/Importe/LIESMICH.txt`](Pico-Duell/Assets/Importe/LIESMICH.txt).

### Duel via Bluetooth

Both press **Multiplayer** → fist bump (or mark the same two floor spots) → step apart and confirm
your spot (A or "Duel!"). Full manual: [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt).

## The game

**Mixed Reality · Bluetooth · Immersive**, built on the **EDOPro rule core** - official tournament
rules are always possible, with Auto-Chain on.

- **Minimal menus, maximum immersion:** confirmation menus are cut down to the bare minimum; you
  draw, summon, tribute, Synchro/Special Summon and react through gestures and interactions
  (A/X or palm up, hold to bluff). It really uses what VR can do.
- **Animations:** almost all Spell and Trap cards that see play have their own animation.
- **Formats / card pools:** **Goat** (2005) and **Edison** (2010), both finished with their own
  card pools and tournament-legal decks; **5D's** (motorbike duel) is an optional mode still in
  development.
- **Deck editor:** build your own decks, load YDK files, check tournament legality.
- **Opponents:** play against the **AI**, or duel a friend directly over **Bluetooth** - Quest 3
  and PICO 4 play against each other, no server and no Wi-Fi.

## For developers

Built with **Unity**. This is another game of mine, so the project setup, build flow and general
style follow my other Unity VR projects - but the duel itself is a completely new game with its own
core (see Unity versions below).

| Folder | Contents |
|---|---|
| [`Duell-Kern`](Duell-Kern) | Shared game and EDOPro rule core, Bluetooth, gestures, card effects - see [`README.md`](Duell-Kern/README.md). |
| [`Quest-Duell`](Quest-Duell) | Quest 3 project (Unity 6000.6.5f1). |
| [`Pico-Duell`](Pico-Duell) | PICO 4 project (Unity 2022.3.62f3). |
| [`Duell-Fertig`](Duell-Fertig) | Both compiled APKs and `LIESMICH.txt`. |

`Packages/manifest.json` points to `file:../../Duell-Kern`, so keep the four folders as siblings;
changes in `Duell-Kern` apply to both headsets. The artwork/model ZIPs and `Assets/Importe` are not
checked in - rule tests without Unity live in `Duell-Kern/Tests~/RegelTest`.

## Origins & Credits

- Rules and card scripts: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (AGPL).
- Duel Disk geometry: *battle city duel disk* by Kiwis Cant Fly (Printables, CC BY 4.0).
- Built with the open-source AI agent platform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  primarily using the BigPickle model (free).

## License

**GPL-3.0** - see [`LICENSE`](LICENSE). Free to use, modify and distribute; derivative works must
also be licensed under GPL-3.0.
