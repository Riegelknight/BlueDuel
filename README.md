# BlueDuel - Mixed Reality Yu-Gi-Oh! for Meta Quest 3 & PICO 4

**English** | [Deutsch](README.de.md)

**Mixed Reality · Bluetooth · Immersive.** Live the anime duel 1:1: summon, tribute and Synchro
Summon by gesture with almost no menus, every Spell and Trap card has its own animation, and Quest 3
and PICO 4 duel each other directly over Bluetooth - no server, no Wi-Fi.

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

## Installation

Get `Quest-Duell.apk` or `Pico-Duell.apk` from the **[latest release](https://github.com/Riegelknight/BlueDuel/releases/latest)**.
Open that link in the headset's browser - the APK lands directly in **Download** - or copy it there
from your PC. Put your artwork and model ZIPs into **Download** as well, grant file access once, and
the game does the rest.

### Meta Quest 3

*No developer mode, no online connection and no SideQuest needed.*

1. Open the `Quest-Duell.apk` release link in the Quest browser (lands in **Download**), or copy the
   APK from your PC into **Download**.
2. In **Download** tap the three dots (...) next to the APK → *Open with* → **Package installer**.
   The game appears under **Unknown Sources**.
3. Start it once and allow file access - it unpacks your ZIPs and deletes them once complete.

*Optional - CX File Explorer:* to transfer APKs and ZIPs between your PC and the Quest without
developer mode, install [CX File Explorer](https://cxfileexplorer.com/) once from the Quest browser.

### PICO 4

*Controllers only - PICO does not support hand tracking.*

1. Open the `Pico-Duell.apk` release link in the Pico browser, or copy the APK into **Download**.
2. Install via **File Manager → Download → `Pico-Duell.apk`**.
3. Start once at home with Wi-Fi (one-time system check), allow file access, and turn **Location**
   on - Android 10 needs it to find opponents over Bluetooth. After that it runs offline.
4. Unlock developer mode: **Pico Settings → General → About** → tap **Software Version** 7 times.
   Then **Pico Settings → Developer → turn off Boundary (Guardian)**. Mind your room.

### Your artwork & model ZIPs

You assemble these yourself and simply drop them into **Download** on the Quest or PICO. Grant file
access once; the game finds the ZIPs, unpacks them, updates its files and deletes each ZIP only when
everything arrived completely. New files can be added the same way later - no reinstall, no APK rebuild.

| ZIP | Inside the ZIP | Check by card ID |
|---|---|---|
| `Duell-Artworks*.zip` | `Karten/` with `.jpg` or `.png` | File name = **card ID**, e.g. `46986414.jpg` (Dark Magician). Optional `holo_<ID>.jpg`; custom frames/back per [`Quest-Duell/Kartenvorlagen.txt`](Quest-Duell/Kartenvorlagen.txt). |
| `Duell-Models-Quest*.zip` / `Duell-Models-Pico*.zip` | `Modelle/` with `.bundle` files and `lokal.txt` | Built in Unity via **Duell → Modellpaket bauen** from `Assets/Importe/Monster/<ID>_<Name>/`, e.g. `46986414_Dark Magician/` with `.fbx`, `.obj` (Quest also `.glb`/`.gltf`) and `.png`/`.jpg`. Two versions? `01J` wins; an animation containing `idle` is used for standing. |

The number before the folder name is the same **card ID** as the artwork file name - that is how the
game matches model and picture to the card. Details:
[`Quest-Duell/Assets/Importe/LIESMICH.txt`](Quest-Duell/Assets/Importe/LIESMICH.txt).

### Duel via Bluetooth

1. Both press **Multiplayer** - the headsets find each other, one becomes host.
2. Fist bump (fists together, both triggers, stay still briefly) or mark the same two floor spots.
3. Step apart (at least 1.5 m) and confirm your spot (A or "Duel!").

Full manual: [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt).

## The game

- **Immersive, gesture-driven play:** draw, summon, tribute, Synchro and Special Summon with your
  hands or controllers, minimal menus, and a unique animation for every Spell and Trap card. Quest 3
  supports hand tracking; both headsets play with controllers.
- **Official rules, no menu spam:** built on the **EDOPro rule core** with Auto-Chain always on -
  you only get asked when you can actually react, and confirm by acting (A/X or palm up; hold to
  bluff, hold B/Y to decline).
- **Three formats / card pools:** **Goat** (2005, finished), **Edison** (2010, finished),
  **5D's** (motorbike duels, in development). Multiplayer needs a tournament-legal deck;
  the **deck builder** and **AI opponent** work with any deck.

## For developers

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
