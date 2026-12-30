# BlueDuel - Mixed Reality Yu-Gi-Oh! for Meta Quest 3 & PICO 4

**English** | [Deutsch](README.de.md)

## Mixed Reality · Bluetooth · Immersive

| | |
|---|---|
| **Mixed Reality** | A Yu-Gi-Oh! duel played right in your real room - the floor becomes the field, a Duel Disk sits on your arm, your opponent stands across from you. |
| **Bluetooth** | Quest 3 and PICO 4 connect directly, peer to peer. No server, no Wi-Fi, no account, nothing to set up. |
| **Immersive** | Hand tracking, cards in 3D in your hand, animated monsters, room-scale alignment and a 5D's motorbike mode. |

<a href="https://www.youtube.com/watch?v=RAWZN8_emRY" target="_blank">
  <img width="480" height="270" alt="Yu-Gi-Oh! Mixed Reality: Quest 3 vs Pico 4 (via Bluetooth)" src="https://i.ytimg.com/vi/RAWZN8_emRY/hqdefault.jpg" />
</a>

https://www.youtube.com/watch?v=RAWZN8_emRY

*„Yu-Gi-Oh! Mixed Reality: Quest 3 vs Pico 4 (via Bluetooth)“ by wie Bremen*

**Two headsets, one room, no server and no Wi-Fi - only Bluetooth.**

BlueDuel (`Quest-Duell` / `Pico-Duell`) puts a real card duel into your living room. A Duel Disk sits on your arm, your hand floats
beside you in 3D, the field grows on the real floor between the two of you, and your opponent is
actually standing across from you. Quest 3 (`Quest-Duell`) and PICO 4 (`Pico-Duell`) are the same
game and **play against each other** - the demo video shows exactly that: a Quest 3 duelling a PICO 4
via Bluetooth.

<img width="640" alt="5D's field from above" src="Duell-Fertig/5Ds-Spielfeld-von-oben.png" />

## Why it feels different

- **Bluetooth, peer to peer:** both headsets find each other by themselves. No account, no server,
  no Wi-Fi, nothing to print or set up. One player automatically becomes host; his format applies to both.
- **Room-scale immersion:** align the two rooms with a fist bump (both players hold both fists together,
  press the triggers and stay still for a moment) or by marking the same two points on the floor.
  Then step apart - the field grows along with you, and you confirm your spot once it is right.
- **Hands or controllers:** on Quest 3 you reach into your hand, grab cards with thumb + index finger,
  turn them, hold them over a slot of the Duel Disk and let go. On PICO 4 the same works with the
  controllers. Reading a card in your hand pauses the duel for both players.
- **5D's - duelling on a motorbike:** pick format 5D's and two motorbikes roll up. Your field moves
  with you as you ride, monsters shift lanes at speed, hills are followed, and the loser's bike crashes.
- **AI opponent:** `VS KI` puts an opponent about 5 m in front of you; he plays one of his decks at random.
- **Full Edison & Goat rules offline:** the EDOPro rule core (`libocgcore.so`) runs on the headset,
  in German and English, with no internet connection.

<img width="640" alt="Motorbike preview" src="Duell-Fertig/Motorrad-Vorschau.png" />

## Installation

The ready-to-install APKs are in [`Duell-Fertig/`](Duell-Fertig):

| Headset | APK | Download folder |
|---|---|---|
| Meta Quest 3 | `Duell-Fertig/Quest-Duell.apk` | `Duell-Artworks-Edison.zip`, `Duell-Models-Quest.zip` |
| PICO 4 | `Duell-Fertig/Pico-Duell.apk` | `Duell-Artworks-Edison.zip`, `Duell-Models-Pico.zip` |

1. Copy the APK and the two ZIPs for your headset into the headset's **Download** folder (or open the
   APK in the headset's browser). Install the APK from the file manager; it appears under **Unknown Sources**.
2. On first launch allow file access. The game unpacks the ZIPs and then deletes them from `Download`
   once everything arrived completely - other files are never touched.
3. **PICO 4:** launch the app at home with Wi-Fi once (a one-time system check), and turn **Location**
   on - Android 10 needs it to discover opponents over Bluetooth. After that it runs offline.
4. Turn off the headset's boundary/guardian while in mixed reality and mind your room.
5. Start a duel together: both press **Multiplayer**, then do the fist bump and step apart.
   Full instructions (also in German) are in [`Duell-Fertig/LIESMICH.txt`](Duell-Fertig/LIESMICH.txt)
   and [`Quest-Duell/README.md`](Quest-Duell/README.md).

> The artwork and 3D-model ZIPs (and the imported copies in `Assets/Importe`) are **not** part of
> this repository - see [Repository layout](#repository-layout).

## Controls (short version)

| Action | Quest 3 (hands) | Controller |
|---|---|---|
| Draw | thumb + index at the deck, pull out | trigger over the deck |
| Take a card | thumb + index | point + trigger |
| Play / set a card | carry it to a Duel Disk slot and release; turn it to set | same, or hold trigger and release over the slot |
| Pick / confirm / attack | thumb + index | trigger |
| Back / no | thumb + middle finger at the Disk hand | B |
| Read a card | grab a monster or card, release to stop | point + grip |
| Phases | voice ("Battle Phase", "End turn") or buttons under the Disk rim | X / Y (hold) |
| Menu / pause | hand over head | hand over head / menu button |

## Repository layout

One repository holds both headset projects plus the shared core:

| Folder | Contents |
|---|---|
| [`Duell-Kern`](Duell-Kern) | **The game itself**, shared by Quest and PICO as the local Unity package `com.duell.kern`. See [`Duell-Kern/README.md`](Duell-Kern/README.md). |
| [`Quest-Duell`](Quest-Duell) | Meta Quest 3 project (Unity 6000.6.5f1): passthrough, hand tracking, APK build. |
| [`Pico-Duell`](Pico-Duell) | PICO 4 project (Unity 2022.3.62f3): PICO SDK 3.0.4 passthrough, APK build. |
| [`Duell-Fertig`](Duell-Fertig) | Both compiled APKs, `LIESMICH.txt`, preview images. The `*.zip` packages are intentionally excluded. |

`Packages/manifest.json` in both projects points to `file:../../Duell-Kern`, so keep the four folders
as siblings - **changes in `Duell-Kern/Runtime` and `Duell-Kern/Rules` apply to both headsets**.

### For developers: where the core logic lives

| Path | What happens there |
|---|---|
| `Duell-Kern/Rules` | EDOPro `Core` translated into questions and events of the game (`Duel*.cs`) and the AI (`Bot`). |
| `Duell-Kern/Runtime/Duel` | Duel on the host, what each player is allowed to see, presentation flow. |
| `Duell-Kern/Runtime/Net` | Bluetooth transport and messages between the two headsets. |
| `Duell-Kern/Runtime/Show` | Per-card effect presentation (`Shows.*.cs`) and the `Stage` toolkit. |
| `Duell-Kern/Runtime/View`, `Runtime/Xr` | Cards, field, Duel Disk, hands, camera, shared room point. |
| `Duell-Kern/Resources` | `Regeln.bytes` (card scripts, values and texts), `Karten.json`, limits, sample decks, shaders. |
| `Duell-Kern/Plugins/Android` | `libocgcore.so` (ARM64) and `DuellBt.java` (Bluetooth). |
| `Duell-Kern/Tests~/RegelTest` | Rule tests without Unity - the fastest way to poke at the core. |
| `Duell-Kern/Editor` | APK build, model-package build, self tests. |

Unity menu **Duell**: *APK bauen*, *Modellpaket bauen*, *Selbsttest*, *Spieltest*, *Modellschau*.

To keep the repo small enough to clone, the ~1 GB of imported card artworks and 3D models
(`Assets/Importe` in both projects), the artwork/model ZIPs in `Duell-Fertig` and the Blender
effect workshop (`Duell-Kern/Werkstatt~`) are **not** checked in. The C# code, rule core, card data,
scenes and project settings are all here, so anyone can build and work on the duel logic right away;
drop your own models/artworks in via the ZIP workflow described in `Kartenvorlagen.txt` and
`Assets/Importe/LIESMICH.txt`.

## Origins & Credits

- Card rules: [EDOPro / Project Ignis](https://github.com/ProjectIgnis/EDOPro) (Edison & Goat).
- Duel Disk geometry: *battle city duel disk* by Kiwis Cant Fly (Printables, CC BY 4.0).
- Card frames, symbols and card back: original neutral design, replaceable with your own artworks.
- Built with the open-source AI agent platform **OpenCode ([opencode.ai](https://opencode.ai/))**,
  primarily using the BigPickle model (free).

## License

**GPL-3.0** - see [`LICENSE`](LICENSE). Free to use, modify and distribute; derivative works must
also be licensed under GPL-3.0.
