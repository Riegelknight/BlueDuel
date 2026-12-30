# BlueDuel - Mixed Reality Yu-Gi-Oh! for Meta Quest 3 & PICO 4

**English** | [Deutsch](README.de.md)

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

**Mixed Reality · Bluetooth · Immersive.** The anime duel, 1:1: you draw, summon, tribute and
Synchro Summon by gesture with almost no menus, and every Spell and Trap card has its own
animation - with hand tracking *and* with controllers. Quest 3 and PICO 4 duel each other directly
over Bluetooth: no server, no Wi-Fi.

Built on the **EDOPro rule core** with Auto-Chain on: you react by doing the action instead of
clicking through prompts, while tournament-legal decks play strictly by the official rules.
Three card pools / formats, in this order: **Goat** (2005, finished), **Edison** (2010, finished),
**5D's** (on a motorbike, in development). Includes a deck builder, an AI opponent and Bluetooth
duels with a friend.

## Installation

### Meta Quest 3

*No developer mode, no online connection and no SideQuest needed.*

1. Copy `Quest-Duell.apk` from <https://github.com/Riegelknight/BlueDuel/tree/main/Duell-Fertig>
   into the headset's **Download** folder (or open the link in the Quest browser).
2. Put your artwork and model ZIPs into **Download** as well (see below).
3. In **Download** tap the three dots (...) next to `Quest-Duell.apk` → *Open with* → **Package installer**.
4. Start the game and grant file access. That is all - it unpacks the ZIPs itself and deletes each
   one only once everything arrived completely. The game appears under **Unknown Sources**.

### PICO 4

1. Copy `Pico-Duell.apk` from <https://github.com/Riegelknight/BlueDuel/tree/main/Duell-Fertig>
   into the headset's **Download** folder (or open the link in the Pico browser).
2. Put your artwork and model ZIPs into **Download** as well (see below).
3. Install via **File Manager → Download → `Pico-Duell.apk`**.
4. Start once at home with Wi-Fi (one-time system check), grant file access, and turn **Location**
   on - Android 10 needs it to find opponents over Bluetooth. After that it runs offline.
5. Unlock developer mode: **Pico Settings → General → About** → tap **Software Version** 7 times.
   Then **Pico Settings → Developer → turn off Boundary (Guardian)**. Mind your room.

### Artworks & 3D models (your own ZIPs)

The artwork and model ZIPs are not part of this repo - you assemble them yourself and simply drop
them into the **Download** folder of the Quest or PICO. Grant file access once; the game finds the
ZIPs, unpacks them, updates its files and deletes the ZIPs when done. You can drop in new or
updated files the same way later - no reinstall and no APK rebuild needed.

| ZIP | Inside the ZIP | How to check it |
|---|---|---|
| `Duell-Artworks*.zip` | folder `Karten/` with `.jpg` or `.png` | File name = **card ID**, e.g. `46986414.jpg` for Dark Magician. Optional `holo_<ID>.jpg` for a holo version; custom frames/back as described in [`Quest-Duell/Kartenvorlagen.txt`](Quest-Duell/Kartenvorlagen.txt). |
| `Duell-Models-Quest*.zip` / `Duell-Models-Pico*.zip` | folder `Modelle/` with `.bundle` files and `lokal.txt` | Built in Unity via **Duell → Modellpaket bauen** from `Assets/Importe/Monster/<ID>_<Name>/`: one folder per monster, e.g. `46986414_Dark Magician/` with `.fbx`, `.obj` (Quest also `.glb`/`.gltf`) and `.png`/`.jpg` beside it. If there are two versions, the one ending in `01J` wins; an animation containing `idle` is used for standing. |

The number in front of the folder name is the same **card ID** as the artwork file name - that is
how the game matches a model and a picture to the card. See
[`Quest-Duell/Assets/Importe/LIESMICH.txt`](Quest-Duell/Assets/Importe/LIESMICH.txt) for details.

### Playing together (Bluetooth)

1. Both press **Multiplayer** - the headsets find each other, one becomes host.
2. Fist bump (both fists together, both triggers, stay still briefly) or mark the same two points
   on the floor.
3. Step apart (at least 1.5 m) and confirm your spot (A or "Duel!").

Auto-Chain is always on: the game only asks when you can actually react. Confirm by acting
(A/X or palm up), hold it to bluff; B/Y = no, hold B/Y = never react. Multiplayer requires a
tournament-legal deck for Goat and Edison; against the AI any deck works.
Full manual: [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt).

## Repository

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
