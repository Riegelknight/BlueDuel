"""BlueDuel Packer: everything the game does not bring itself, made ready for the headset. No Unity needed.

Window:         Start.bat, or  python packer.py
Without window: python packer.py --los [--omega FOLDER] [--blender blender.exe] [--ohne-artworks] [--ohne-hologramme] [--ohne-modelle] [--karten 46986414,89631139]

INPUT   whatever you have yourself: 3D models (.fbx .glb .gltf .obj .blend .dae, also whole .zip .rar .7z just as downloaded) and pictures <card number>.jpg
OUTPUT  Duell-Artworks-BlueDuel.zip  "Karten":  <ID>.jpg the artwork (YGOPRODeck or your own), holo_<ID>.jpg + form_<ID>.png the hologram (YGO Omega): colours, and red = figure, green = how far it stands out
        Duell-Models-BlueDuel.zip    "Modelle": <ID>.bdm the 3D model, the same for Quest and PICO
"""
import argparse, glob, hashlib, locale, multiprocessing as mp, os, queue, shutil, sys, threading, time, urllib.error, urllib.request, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
WORK, OWN, GOAL = os.path.join(HERE, "Work"), os.path.join(HERE, "INPUT"), os.path.join(HERE, "OUTPUT")
OUT, OUT3D = os.path.join(GOAL, "Duell-Artworks-BlueDuel.zip"), os.path.join(GOAL, "Duell-Models-BlueDuel.zip")
SOURCE = "https://images.ygoprodeck.com/images/cards_cropped/"
PAUSE = .12      # at most about 8 pictures a second: YGOPRODeck blocks whoever asks more than 20 times a second
GERMAN = (locale.getlocale()[0] or "").lower().startswith(("de", "german"))
def say(de, en): return de if GERMAN else en

class Stop(Exception): pass

def table():
    with open(os.path.join(HERE, "karten.txt"), encoding="utf-8") as f: return [l.rstrip("\n").split("\t") for l in f if l[:1].isdigit()]
def cards():
    """[(id, has a hologram)]"""
    return [(int(p[0]), p[1] == "H") for p in table()]

def omega_guess():
    """The folder "Bundles" of an installed YGO Omega, or ""."""
    for root in [os.environ.get("ProgramFiles(x86)"), os.environ.get("ProgramFiles"), os.environ.get("LOCALAPPDATA"), "C:/", "D:/", "E:/"]:
        if root and (b := bundles(os.path.join(root, "YGO Omega"))): return b
    return ""

def bundles(folder):
    """Whatever folder of YGO Omega was chosen: the one with the holograms in it."""
    for sub in ("", "Bundles", "Files/Bundles", "YGO Omega_Data/Files/Bundles"):
        b = os.path.join(folder, sub)
        if folder and glob.glob(os.path.join(glob.escape(b), "holograms*", "*", "__data")): return os.path.normpath(b)
    return ""

# ---------------------------------------------------------------- artworks
def artworks(ids, tell, step, halt, source=SOURCE, pause=PAUSE):
    """Loads what is not there yet. Interrupted, it goes on where it stopped. Returns the cards without a picture."""
    folder = os.path.join(WORK, "Karten"); os.makedirs(folder, exist_ok=True); none, row = [], 0
    for n, i in enumerate(ids):
        if halt(): raise Stop()
        to = os.path.join(folder, f"{i}.jpg"); step(n / len(ids))
        if os.path.exists(to): continue
        for go in range(4):
            began = time.time()
            try:
                with urllib.request.urlopen(urllib.request.Request(f"{source}{i}.jpg", headers={"User-Agent": "BlueDuel-Packer/1.0"}), timeout=30) as r: data, size = r.read(), r.headers.get("Content-Length")
                if data[:2] != b"\xff\xd8" or size and int(size) != len(data): raise OSError("incomplete")
                with open(to + ".neu", "wb") as f: f.write(data)
                os.replace(to + ".neu", to); row = 0; break
            except urllib.error.HTTPError as e:
                if e.code == 404: none.append(i); break
                if e.code in (403, 429): raise RuntimeError(say("YGOPRODeck lehnt gerade ab (zu viele Anfragen). Bitte in einer Stunde noch einmal starten, es geht dort weiter.", "YGOPRODeck refuses at the moment (too many requests). Please start again in an hour, it goes on from there."))
            except OSError: pass
            time.sleep(1 + go * 2)
        else:
            none.append(i); row += 1
            if row >= 3: raise RuntimeError(say("Keine Verbindung zu YGOPRODeck. Bitte Internet prüfen und noch einmal starten, es geht dort weiter.", "No connection to YGOPRODeck. Please check your internet and start again, it goes on from there."))
        time.sleep(max(0, pause - (time.time() - began)))
        if n % 250 == 0: tell(say(f"Artworks: {n} von {len(ids)}", f"Artworks: {n} of {len(ids)}"))
    step(1); return none

# ---------------------------------------------------------------- holograms
def shape(im):
    """Figure with transparent surroundings -> (colours, form), feet at the lower edge; None when there is nothing in it."""
    import numpy as np
    from PIL import Image
    from scipy import ndimage as nd
    im = np.asarray(im.convert("RGBA")).astype(np.float32) / 255; a = im[..., 3]; big = a > .25      # faint dust does not count for the borders
    if big.sum() < 400: return None
    ys, xs = np.where(big); y0, y1, x0, x1 = ys.min(), ys.max() + 1, xs.min(), xs.max() + 1
    s = max(y1 - y0, x1 - x0); p = int(s * .03) + 2; S = s + 2 * p; ox, oy = S // 2 - (x0 + x1) // 2, S - 1 - y1; out = np.zeros((S, S, 4), np.float32); H, W = a.shape
    X0, X1, Y0, Y1 = max(0, -ox), min(W, S - ox), max(0, -oy), min(H, S - oy); out[Y0 + oy:Y1 + oy, X0 + ox:X1 + ox] = im[Y0:Y1, X0:X1]
    al = out[..., 3]; solid = al > .5
    if not solid.any(): return None
    near = nd.distance_transform_edt(~solid, return_distances=False, return_indices=True)      # around the figure its own colours go on, otherwise it gets a dark rim
    rgb = np.where((al > .12)[..., None], out[..., :3], out[..., :3][near[0], near[1]]); N = 512
    colours = Image.fromarray((rgb * 255 + .5).astype(np.uint8)).resize((N, N), Image.LANCZOS); m = np.asarray(Image.fromarray(al).resize((N, N), Image.LANCZOS)).clip(0, 1)
    pad = np.pad(m, ((0, 64), (0, 0)), mode="edge"); g, h = nd.gaussian_filter(pad, 9)[:N], nd.gaussian_filter(pad, 34)[:N]; d = np.clip(g * .35 + h * h * .65, 0, 1)
    def coded(v): v = np.clip(v, 0, 1); return (np.where(v <= .0031308, v * 12.92, 1.055 * np.power(np.maximum(v, 1e-9), 1 / 2.4) - .055) * 255 + .5).astype(np.uint8)
    f = np.zeros((N, N, 3), np.uint8); f[..., 0], f[..., 1] = coded(m), coded(d); f = np.asarray(Image.fromarray(f).resize((320, 320), Image.BOX))
    return colours, Image.fromarray((np.round(f / 255 * 40) / 40 * 255 + .5).astype(np.uint8))

def bundle(job):
    """One bundle of YGO Omega: every wanted figure in it. Returns the finished ids and what went wrong."""
    path, wanted, folder = job; import UnityPy
    done, bad = [], []
    try:
        for o in UnityPy.load(path).objects:
            if o.type.name != "Texture2D": continue
            name = o.peek_name()
            if not name.isdigit() or int(name) not in wanted: continue
            try:
                two = shape(o.read().image)
                if two is None: bad.append(f"{name}: leer"); continue
                form, holo = os.path.join(folder, f"form_{name}.png"), os.path.join(folder, f"holo_{name}.jpg")
                two[1].save(form, optimize=True); two[0].save(holo + ".neu", "JPEG", quality=79); os.replace(holo + ".neu", holo); done.append(int(name))      # the colours come last: they are the sign that both are there
            except Exception as e: bad.append(f"{name}: {e}")
    except Exception as e: bad.append(f"{os.path.basename(os.path.dirname(os.path.dirname(path)))}: {e}")
    return done, bad

def holograms(ids, omega, tell, step, halt):
    """Returns the cards without a hologram."""
    folder = os.path.join(WORK, "Karten"); os.makedirs(folder, exist_ok=True); have = lambda i: os.path.exists(os.path.join(folder, f"holo_{i}.jpg")) and os.path.exists(os.path.join(folder, f"form_{i}.png"))
    todo = {i for i in ids if not have(i)}; files = sorted(glob.glob(os.path.join(glob.escape(omega), "holograms*", "*", "__data")))
    if not todo: step(1); return []
    if not files: raise RuntimeError(say("In diesem Ordner sind keine Hologramme von YGO Omega.", "There are no YGO Omega holograms in this folder."))
    with mp.Pool(max(1, min(4, (os.cpu_count() or 2) // 2))) as pool:
        for n, (done, bad) in enumerate(pool.imap_unordered(bundle, [(f, todo, folder) for f in files])):
            for b in bad: tell("  ! " + b)
            step((n + 1) / len(files)); tell(say(f"Hologramme: Paket {n + 1} von {len(files)}, {len(done)} Figuren", f"Holograms: bundle {n + 1} of {len(files)}, {len(done)} figures"))
            if halt(): pool.terminate(); raise Stop()
    return [i for i in ids if not have(i)]

# ---------------------------------------------------------------- 3D models
def one(job):
    """One model file -> <ID>.bdm. Returns (card, file, result or None, what went wrong)."""
    import modelle
    card, path, to, exe = job
    try: m = modelle.load(path, exe); modelle.dress(m, os.path.dirname(path)); return card, path, modelle.write(m, to, card), ""
    except Exception as e: return card, path, None, "blender" if str(e) == "blender" else f"{type(e).__name__}: {e}"[:200]
def threed(exe, tell, step, halt, only=None):
    """Everything in INPUT that is a model. What was converted once is not converted again. Returns {card: (file, line for lokal.txt or None)}."""
    import modelle
    boxes, folder = os.path.join(WORK, "Entpackt"), os.path.join(WORK, "Modelle"); os.makedirs(boxes, exist_ok=True); os.makedirs(folder, exist_ok=True); roots, keep = [OWN], set()
    for f in sorted(glob.glob(os.path.join(OWN, "**", "*"), recursive=True)):
        if not f.lower().endswith(modelle.ARCHIVES): continue
        st = os.stat(f); name = hashlib.sha1(f"{f}|{st.st_size}|{st.st_mtime_ns}".encode()).hexdigest()[:12]; to = os.path.join(boxes, name); keep.add(name); roots.append(to)
        if os.path.isdir(to): continue
        tell(say(f"Entpacke {os.path.basename(f)} ...", f"Unpacking {os.path.basename(f)} ...")); shutil.rmtree(to + ".neu", True); os.makedirs(to + ".neu")
        try: modelle.unpack(f, to + ".neu"); os.replace(to + ".neu", to)
        except Exception as e: tell(f"  ! {os.path.basename(f)}: {e}"); roots.pop()
        if halt(): raise Stop()
    for d in os.listdir(boxes):
        if d not in keep: shutil.rmtree(os.path.join(boxes, d), True)
    with open(os.path.join(HERE, "cross-duel.txt"), encoding="utf-8") as f: codes = {p[0]: int(p[1]) for p in (l.split() for l in f) if p and p[0].isdigit()}
    names = modelle.Names([(int(p[0]), p[3:5]) for p in table() if p[2] == "M"], codes); jobs, lost, done, known = {}, [], {}, {}
    for r in roots:
        for f in modelle.models(r):
            card, sure = names.of(f, r)
            if card is None: lost.append(os.path.splitext(os.path.basename(f))[0] if os.path.dirname(f) == r else os.path.basename(os.path.dirname(f))); continue
            if only and card not in only or card in jobs and r != OWN: continue
            near = "|".join(f"{os.path.basename(x)}{os.path.getsize(x)}" for x in modelle.pictures(os.path.dirname(f))) if os.path.dirname(f) != r else ""; st = os.stat(f); known[card] = sure and card != 23995346      # Blue-Eyes Ultimate was measured in a movement that only the Unity way brings along
            jobs[card] = (card, f, os.path.join(folder, f"{card}-{hashlib.sha1(f'{f}|{st.st_size}|{st.st_mtime_ns}|{near}|2'.encode()).hexdigest()[:10]}.bdm"), exe)
    if not jobs and not lost: tell(say("Keine 3D-Modelle in INPUT, ohne sie erscheinen die Monster als Hologramm.", "No 3D models in INPUT, without them the monsters appear as holograms.")); return {}
    tell(say(f"{len(jobs)} 3D-Modelle gehören zu Karten im Spiel.", f"{len(jobs)} 3D models belong to cards in the game."))
    if lost: tell(say(f"{len(lost)} Modelle ohne passende Karte: ", f"{len(lost)} models without a matching card: ") + ", ".join(lost[:12]) + (" ..." if len(lost) > 12 else "") + say("\n  Ist eine davon im Spiel? Dann nenne ihren Ordner wie die Karte oder nach der Kartennummer.", "\n  Is one of them in the game? Then name its folder like the card, or by its card number."))
    todo = [j for j in jobs.values() if not os.path.exists(j[2])]; need = 0
    for f in os.listdir(folder):
        if not only and os.path.join(folder, f) not in {j[2] for j in jobs.values()}: os.remove(os.path.join(folder, f))
    if todo:
        with mp.Pool(max(1, min(4, (os.cpu_count() or 2) // 2))) as pool:
            for n, (card, path, got, bad) in enumerate(pool.imap_unordered(one, todo)):
                step((n + 1) / len(todo)); need += bad == "blender"
                if got: tell(f"  {card} {os.path.basename(path)}" + (say(", ohne Bild", ", without a picture") if got["bare"] and not got["pictures"] else ""))
                elif bad != "blender": tell(f"  ! {card} {os.path.basename(path)}: {bad}")
                if halt(): pool.terminate(); raise Stop()
    if need: tell(say(f"! {need} Modelle kann nur Blender lesen (kostenlos, https://www.blender.org/download/). Installiere es und starte noch einmal.", f"! {need} models can only be read by Blender (free, https://www.blender.org/download/). Install it and start again."))
    import struct
    for card, (_, _, f, _) in jobs.items():
        if not os.path.exists(f): continue
        with open(f, "rb") as x: x.seek(20); wide = struct.unpack("<f", x.read(4))[0]
        done[card] = (f, None if known[card] else f"{card} 1.000 {wide:.3f}")      # height and width, as the game keeps them for models it does not know
    return done

# ---------------------------------------------------------------- the ZIPs
def zipped(to, files, step, halt, texts=()):
    """files = [(path, name inside)]; the old ZIP stays until the new one is whole."""
    os.makedirs(GOAL, exist_ok=True); size = sum(os.path.getsize(p) for p, _ in files)
    if shutil.disk_usage(GOAL).free < size + (100 << 20): raise RuntimeError(say(f"Zu wenig Platz: {(size >> 20) + 100} MB werden gebraucht.", f"Not enough space: {(size >> 20) + 100} MB are needed."))
    try:
        with zipfile.ZipFile(to + ".neu", "w", zipfile.ZIP_STORED) as z:
            for n, (p, name) in enumerate(files):
                if halt(): raise Stop()
                z.write(p, name); step((n + 1) / len(files))
            for name, text in texts: z.writestr(name, text)
        os.replace(to + ".neu", to)
    finally:
        if os.path.exists(to + ".neu"): os.remove(to + ".neu")
    return f"{os.path.basename(to)} ({len(files)} " + say("Dateien", "files") + f", {os.path.getsize(to) >> 20} MB)"
def pictures(ids):
    """Everything that is there; own pictures (INPUT) come before the loaded ones."""
    wanted = {str(i) for i in ids}; take = {}; folder = os.path.join(WORK, "Karten")
    for f in sorted(os.listdir(folder)) if os.path.isdir(folder) else []:
        stem, ext = os.path.splitext(f)
        if ext in (".jpg", ".png") and stem.split("_")[-1] in wanted: take[stem] = (os.path.join(folder, f), "Karten/" + f)
    for f in glob.glob(os.path.join(OWN, "**", "*"), recursive=True):
        stem, ext = os.path.splitext(os.path.basename(f))
        if ext.lower() not in (".jpg", ".jpeg", ".png") or stem not in wanted: continue
        if ext.lower() == ".jpg": take[stem] = (f, f"Karten/{stem}.jpg"); continue
        from PIL import Image
        to = os.path.join(WORK, "Eigene", stem + ".jpg"); os.makedirs(os.path.dirname(to), exist_ok=True); Image.open(f).convert("RGB").save(to, quality=92); take[stem] = (to, f"Karten/{stem}.jpg")
    return list(take.values())

def run(art, omega, models, tell, step, halt=lambda: False, only=None, source=SOURCE, pause=PAUSE, exe=""):
    all_ = [c for c in cards() if not only or c[0] in only]; ids = [i for i, _ in all_]; hs = [i for i, h in all_ if h]; os.makedirs(OWN, exist_ok=True); made = []
    if models:
        got = threed(exe, tell, step, halt, only); lines = [l for _, l in got.values() if l]
        if got: made.append(zipped(OUT3D, [(f, f"Modelle/{c}.bdm") for c, (f, _) in sorted(got.items())], step, halt, [("Modelle/lokal.txt", "\n".join(lines) + "\n")] if lines else []))
    if art:
        tell(say(f"Lade {len(ids)} Artworks von YGOPRODeck. Was schon da ist, wird nicht noch einmal geladen.", f"Loading {len(ids)} artworks from YGOPRODeck. What is already here is not loaded again."))
        none = artworks(ids, tell, step, halt, source, pause); tell(say(f"Artworks fertig, {len(none)} ohne Bild", f"Artworks done, {len(none)} without a picture") + (": " + ", ".join(map(str, none[:20])) if none else ""))
    if omega:
        tell(say(f"Hole {len(hs)} Hologramme aus YGO Omega.", f"Taking {len(hs)} holograms out of YGO Omega."))
        none = holograms(hs, omega, tell, step, halt); tell(say(f"Hologramme fertig, {len(none)} fehlen", f"Holograms done, {len(none)} missing") + (": " + ", ".join(map(str, none[:20])) if none else ""))
    pics = pictures(ids)
    if pics: tell(say("Packe die Bilder ...", "Packing the pictures ...")); made.append(zipped(OUT, pics, step, halt))
    if not made: raise RuntimeError(say("Es gibt noch nichts zum Packen.", "There is nothing to pack yet."))
    tell(say("Fertig, im Ordner OUTPUT:\n  ", "Done, in the folder OUTPUT:\n  ") + "\n  ".join(made) + say("\nLege alles daraus in den Ordner „Download“ deiner Brille und starte das Spiel.", "\nPut all of it into the folder “Download” of your headset and start the game."))

# ---------------------------------------------------------------- the window
def window():
    import tkinter as tk
    from tkinter import filedialog, ttk
    w = tk.Tk(); w.title("BlueDuel - " + "Packer"); w.geometry("700x540"); w.minsize(600, 460); f = ttk.Frame(w, padding=14); f.pack(fill="both", expand=True)
    os.makedirs(OWN, exist_ok=True); top = ttk.Frame(f); top.pack(fill="x", pady=(0, 10)); ttk.Label(top, text=say("Lege deine 3D-Modelle (auch ganze ZIP/RAR) und eigene Bilder in den Ordner INPUT.\nOhne eigene Sachen geht es auch: einfach „Start“ drücken.", "Put your 3D models (also whole ZIP/RAR files) and your own pictures into the folder INPUT.\nNothing of your own? Just press “Start”.")).pack(side="left"); ttk.Button(top, text=say("INPUT öffnen", "Open INPUT"), command=lambda: os.startfile(OWN)).pack(side="right")
    art = tk.BooleanVar(value=True); mod = tk.BooleanVar(value=True); holo = tk.BooleanVar(value=True); path = tk.StringVar(value=omega_guess()); q = queue.Queue(); stop = threading.Event()
    ttk.Checkbutton(f, text=say("Artworks von YGOPRODeck laden (rund 430 MB)", "Load the artworks from YGOPRODeck (about 430 MB)"), variable=art).pack(anchor="w")
    ttk.Checkbutton(f, text=say("Hologramme aus YGO Omega holen (YGO Omega muss installiert sein)", "Take the holograms out of YGO Omega (YGO Omega has to be installed)"), variable=holo).pack(anchor="w", pady=(6, 2))
    row = ttk.Frame(f); row.pack(fill="x"); ttk.Entry(row, textvariable=path).pack(side="left", fill="x", expand=True)
    ttk.Button(row, text=say("Ordner ...", "Folder ..."), command=lambda: path.set(filedialog.askdirectory(title="YGO Omega") or path.get())).pack(side="left", padx=(6, 0))
    ttk.Checkbutton(f, text=say("3D-Modelle aus INPUT umwandeln", "Convert the 3D models from INPUT"), variable=mod).pack(anchor="w", pady=(6, 0))
    bar = ttk.Progressbar(f, maximum=1000); bar.pack(fill="x", pady=10); keys = ttk.Frame(f); keys.pack(side="bottom", fill="x", pady=(10, 0)); log = tk.Text(f, height=10, wrap="word", state="disabled"); log.pack(fill="both", expand=True)
    def tell(s): log.config(state="normal"); log.insert("end", s + "\n"); log.see("end"); log.config(state="disabled")
    def work(a, o, m):
        import modelle
        try: run(a, o, m, lambda s: q.put(("tell", s)), lambda x: q.put(("step", x)), stop.is_set, exe=modelle.blender()); q.put(("end", True))
        except Stop: q.put(("tell", say("Angehalten. Beim nächsten Start geht es dort weiter.", "Stopped. The next start goes on from there."))); q.put(("end", False))
        except Exception as e: q.put(("tell", "! " + str(e))); q.put(("end", False))
    def start():
        o = bundles(path.get()) if holo.get() else ""
        if holo.get() and not o: tell(say("YGO Omega wurde nicht gefunden. Wähle seinen Ordner aus oder nimm den Haken bei den Hologrammen weg.", "YGO Omega was not found. Choose its folder, or untick the holograms.")); return
        stop.clear(); go.config(state="disabled"); halt.config(state="normal"); threading.Thread(target=work, args=(art.get(), o, mod.get()), daemon=True).start()
    def look():
        while not q.empty():
            k, v = q.get()
            if k == "tell": tell(v)
            elif k == "step": bar["value"] = v * 1000
            else: go.config(state="normal"); halt.config(state="disabled"); v and os.startfile(GOAL)
        w.after(80, look)
    go = ttk.Button(keys, text="Start", command=start); go.pack(side="right"); halt = ttk.Button(keys, text=say("Anhalten", "Stop"), command=stop.set, state="disabled"); halt.pack(side="right", padx=6); look(); return w

if __name__ == "__main__":
    mp.freeze_support(); a = argparse.ArgumentParser(); a.add_argument("--los", action="store_true"); a.add_argument("--omega", default=""); a.add_argument("--ohne-artworks", action="store_true"); a.add_argument("--ohne-hologramme", action="store_true"); a.add_argument("--ohne-modelle", action="store_true"); a.add_argument("--blender", default=""); a.add_argument("--karten", default=""); a.add_argument("--quelle", default=SOURCE, help=argparse.SUPPRESS); a.add_argument("--pause", type=float, default=PAUSE, help=argparse.SUPPRESS); o = a.parse_args()
    if not o.los: window().mainloop(); sys.exit()
    omega = "" if o.ohne_hologramme else bundles(o.omega) if o.omega else omega_guess()
    if not o.ohne_hologramme and not omega: sys.exit(say("YGO Omega wurde nicht gefunden (--omega ORDNER oder --ohne-hologramme).", "YGO Omega was not found (--omega FOLDER or --ohne-hologramme)."))
    import modelle
    try: run(not o.ohne_artworks, omega, not o.ohne_modelle, lambda s: print(s, flush=True), lambda x: None, only={int(x) for x in o.karten.split(",") if x}, source=o.quelle, pause=o.pause, exe=o.blender or modelle.blender())
    except RuntimeError as e: sys.exit("! " + str(e))
