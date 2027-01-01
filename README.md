# BlueDuel - Mixed Reality Yu-Gi-Oh! for Meta Quest 3 & PICO 4

**English** | [Deutsch](README.de.md)

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

## Installation

### Meta Quest 3

*No developer mode, no PC, no SideQuest. Hand tracking and controllers.*

1. Open [`Quest-Duell.apk`](https://github.com/Riegelknight/BlueDuel/releases/latest) in the Quest
   browser - it lands directly in **Download** - or copy the APK from your PC into **Download**.
2. In **Download** tap the three dots (...) next to the APK → *Open with* → **Package installer**.
   The game appears under **Unknown Sources**.
3. Start the game and grant file access. The card pictures now load once by themselves; the
   [3D monsters](#pictures--3d-models) are one more download.
4. *Optional:* install [CX File Explorer](https://cxfileexplorer.com/) once from the Quest browser
   to copy APKs and ZIPs between PC and Quest without developer mode.

### PICO 4

*Controllers only - PICO does not support hand tracking.*

1. Open [`Pico-Duell.apk`](https://github.com/Riegelknight/BlueDuel/releases/latest) in the Pico
   browser, or copy the APK from your PC into **Download**.
2. Install via **File Manager → Download → `Pico-Duell.apk`**.
3. Start once at home with Wi-Fi (one-time system check), grant file access, and turn **Location**
   on - Android 10 needs it to find opponents over Bluetooth. The card pictures load once by
   themselves during this first start; the [3D monsters](#pictures--3d-models) are one more
   download. After that it runs offline.
4. Unlock developer mode: **Pico Settings → General → About** → tap **Software Version** 7 times.
   Then **Pico Settings → Developer → turn off Boundary (Guardian)**. Mind your room.

### Pictures & 3D models

*For legal reasons none of this is included. There is nothing to convert and nothing to unpack: put the
file into **Download**, start the game, and it does the rest itself.*

1. **Card pictures** come by themselves. Be online when you start the game for the first time: it
   loads them once (from [YGOPRODeck](https://ygoprodeck.com/), about 10 minutes, you can already
   play). When all are there, it never goes online again, not even after an update.
2. **3D monsters:** open the [Cross Duel 3D models](https://www.deviantart.com/thepharaohsservant/art/Yu-Gi-Oh!%3ACross-Duel-3D-Models-965038630)
   in the browser of your headset and download the file. It lands in **Download**. Start the game -
   it finds the file, makes the monsters out of it and then removes it. Done.

**Add your own monster:** name the file like the card, `Dark Magician.glb`, put it into **Download**,
start the game. That's it, no folders. A `.glb` brings its movements along if they are called `idle`,
`attack`, `defense`, `hit`, `death` ...; without any, the game moves the bones itself. `.fbx` works
too, also a `.zip` or `.rar` with the model and its pictures. **Another card picture:** `<card number>.jpg`, the same way. New files replace the
old ones.

**Holograms (optional):** monsters without a model can appear as holograms. If you have
[YGO Omega](https://omega.duelistsunite.org/) on your PC, copy the folders `holograms0`, `holograms1` ...
from `YGO Omega\YGO Omega_Data\Files\Bundles` into **Download** (about 1 GB), just as they are, and
start the game.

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
| [`Duell-Fertig`](Duell-Fertig) | `LIESMICH.txt` (the APKs are only in the [Release](https://github.com/Riegelknight/BlueDuel/releases/latest)). |

`Packages/manifest.json` points to `file:../../Duell-Kern`, so keep the four folders as siblings;
changes in `Duell-Kern` apply to both headsets. Pictures and models are not
checked in - rule tests without Unity live in `Duell-Kern/Tests~/RegelTest`, those for models and
holograms in `Duell-Kern/Tests~/ModellTest`.

## Origins & Credits

- Rules and card scripts: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (AGPL).
- Duel Disk geometry: *battle city duel disk* by Kiwis Cant Fly (Printables, CC BY 4.0).
- Built with the open-source AI agent platform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  primarily using the BigPickle model (free).

## License

**GPL-3.0** - see [`LICENSE`](LICENSE). Free to use, modify and distribute; derivative works must
also be licensed under GPL-3.0.
