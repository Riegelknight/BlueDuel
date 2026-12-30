# BlueDuel - Mixed Reality Yu-Gi-Oh! for Meta Quest 3 & PICO 4

**English** | [Deutsch](README.de.md)

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="BlueDuel - Quest 3 vs PICO 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

**Mixed Reality · Bluetooth · Immersive.** The anime duel, 1:1: you summon, tribute and Synchro
Summon by gesture with almost no menus, and every Spell and Trap card has its own animation -
with hand tracking *and* with controllers. Quest 3 and PICO 4 play against each other directly
over Bluetooth: no server, no Wi-Fi, nothing to set up.

## Installation

### Meta Quest 3

*No developer mode, no online connection and no SideQuest needed.*

1. Download `Quest-Duell.apk` from <https://github.com/Riegelknight/BlueDuel/tree/main/Duell-Fertig>
   into the headset's **Download** folder (or open the link in the Quest browser).
2. Put `Duell-Artworks-Edison.zip` and `Duell-Models-Quest.zip` into **Download** as well.
3. In **Download** tap the three dots (...) next to `Quest-Duell.apk` → *Open with* → **Package installer**.
4. Start the game and allow file access: it unpacks the ZIPs and deletes them from `Download` once
   everything arrived completely. The game appears under **Unknown Sources**.

### PICO 4

1. Download `Pico-Duell.apk` from <https://github.com/Riegelknight/BlueDuel/tree/main/Duell-Fertig>
   into the headset's **Download** folder (or open the link in the Pico browser).
2. Put `Duell-Artworks-Edison.zip` and `Duell-Models-Pico.zip` into **Download** as well.
3. Install via **File Manager → Download → `Pico-Duell.apk`**.
4. Start the app at home with Wi-Fi once (one-time system check), allow file access, and turn
   **Location** on - Android 10 needs it to find opponents over Bluetooth. After that it runs offline.
5. Unlock developer mode: **Pico Settings → General → About** → tap **Software Version** 7 times.
   Then **Pico Settings → Developer → turn off Boundary (Guardian)**. The app also switches the
   boundary off while passthrough is active; mind your room.

### Playing together (Bluetooth)

1. Both press **Multiplayer** - the headsets find each other by themselves, one becomes host.
2. Do the fist bump (both fists together, both triggers, stay still briefly) or mark the same two
   points on the floor.
3. Step apart (at least 1.5 m) and confirm your spot (A or "Duel!").

Full instructions: [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt) and
[`Quest-Duell/README.md`](Quest-Duell/README.md).

## Repository

| Folder | Contents |
|---|---|
| [`Duell-Kern`](Duell-Kern) | Shared game and rule core (EDOPro Edison/Goat, Bluetooth, gestures, card effects) - see [`README.md`](Duell-Kern/README.md). |
| [`Quest-Duell`](Quest-Duell) | Quest 3 project (Unity 6000.6.5f1). |
| [`Pico-Duell`](Pico-Duell) | PICO 4 project (Unity 2022.3.62f3). |
| [`Duell-Fertig`](Duell-Fertig) | Both compiled APKs and `LIESMICH.txt`. |

`Packages/manifest.json` points to `file:../../Duell-Kern`, so keep the four folders as siblings;
changes in `Duell-Kern` apply to both headsets. The artwork/model ZIPs and `Assets/Importe` are not
checked in - rule tests without Unity live in `Duell-Kern/Tests~/RegelTest`.

## Origins & Credits

- Card rules: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (Edison & Goat).
- Duel Disk geometry: *battle city duel disk* by Kiwis Cant Fly (Printables, CC BY 4.0).
- Built with the open-source AI agent platform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  primarily using the BigPickle model (free).

## License

**GPL-3.0** - see [`LICENSE`](LICENSE). Free to use, modify and distribute; derivative works must
also be licensed under GPL-3.0.
