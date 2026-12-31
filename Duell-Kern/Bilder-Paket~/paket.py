"""BlueDuel picture pack: loads the card artworks, takes the holograms out of an installed YGO Omega and packs both into one ZIP for the headset.

Window:         Start.bat, or  python paket.py
Without window: python paket.py --los [--omega FOLDER] [--ohne-artworks] [--ohne-hologramme] [--karten 46986414,89631139]

The ZIP holds, all in the folder "Karten":
  <ID>.jpg        the artwork, 624 x 624 (YGOPRODeck, "cards_cropped")
  holo_<ID>.jpg   the figure of a hologram: colours, 512 x 512
  form_<ID>.png   the same figure: red = what belongs to it, green = how far it stands out, 320 x 320
A hologram only shows when both of its files are there.
"""
import argparse, glob, locale, multiprocessing as mp, os, queue, shutil, sys, threading, time, urllib.error, urllib.request, zipfile

HERE = os.path.dirname(os.path.abspath(__file__))
WORK, OWN = os.path.join(HERE, "Arbeit"), os.path.join(HERE, "Eigene-Bilder")
OUT = os.path.join(HERE, "Fertig", "Duell-Artworks-BlueDuel.zip")
SOURCE = "https://images.ygoprodeck.com/images/cards_cropped/"
PAUSE = .12      # at most about 8 pictures a second: YGOPRODeck blocks whoever asks more than 20 times a second
GERMAN = (locale.getlocale()[0] or "").lower().startswith(("de", "german"))
def say(de, en): return de if GERMAN else en

class Stop(Exception): pass

def cards():
    """[(id, has a hologram)]"""
    with open(os.path.join(HERE, "karten.txt"), encoding="utf-8") as f:
        return [(int(p[0]), p[1:] == ["H"]) for p in (l.split() for l in f) if p and p[0].isdigit()]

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
                with urllib.request.urlopen(urllib.request.Request(f"{source}{i}.jpg", headers={"User-Agent": "BlueDuel-Bilder-Paket/1.0"}), timeout=30) as r: data, size = r.read(), r.headers.get("Content-Length")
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

# ---------------------------------------------------------------- the ZIP
def pack(ids, step, halt):
    """Everything that is there; own pictures (Eigene-Bilder) come before the loaded ones."""
    wanted = {str(i) for i in ids}; take = {}
    for folder in (os.path.join(WORK, "Karten"), OWN):
        for f in sorted(os.listdir(folder)) if os.path.isdir(folder) else []:
            stem, ext = os.path.splitext(f)
            if ext.lower() not in (".jpg", ".png") or folder != OWN and stem.split("_")[-1] not in wanted: continue
            take[stem.lower()] = (os.path.join(folder, f), stem + ext.lower())
    if not take: raise RuntimeError(say("Es gibt noch keine Bilder zum Packen.", "There are no pictures to pack yet."))
    os.makedirs(os.path.dirname(OUT), exist_ok=True); size = sum(os.path.getsize(p) for p, _ in take.values())
    if shutil.disk_usage(os.path.dirname(OUT)).free < size + (100 << 20): raise RuntimeError(say(f"Zu wenig Platz: {(size >> 20) + 100} MB werden gebraucht.", f"Not enough space: {(size >> 20) + 100} MB are needed."))
    try:
        with zipfile.ZipFile(OUT + ".neu", "w", zipfile.ZIP_STORED) as z:
            for n, (p, name) in enumerate(take.values()):
                if halt(): raise Stop()
                z.write(p, "Karten/" + name); step((n + 1) / len(take))
        os.replace(OUT + ".neu", OUT)
    finally:
        if os.path.exists(OUT + ".neu"): os.remove(OUT + ".neu")
    return len(take), os.path.getsize(OUT) >> 20

def run(art, omega, tell, step, halt=lambda: False, only=None, source=SOURCE, pause=PAUSE):
    all_ = [c for c in cards() if not only or c[0] in only]; ids = [i for i, _ in all_]; hs = [i for i, h in all_ if h]
    if art:
        tell(say(f"Lade {len(ids)} Artworks von YGOPRODeck. Was schon da ist, wird nicht noch einmal geladen.", f"Loading {len(ids)} artworks from YGOPRODeck. What is already here is not loaded again."))
        none = artworks(ids, tell, step, halt, source, pause); tell(say(f"Artworks fertig, {len(none)} ohne Bild", f"Artworks done, {len(none)} without a picture") + (": " + ", ".join(map(str, none[:20])) if none else ""))
    if omega:
        tell(say(f"Hole {len(hs)} Hologramme aus YGO Omega.", f"Taking {len(hs)} holograms out of YGO Omega."))
        none = holograms(hs, omega, tell, step, halt); tell(say(f"Hologramme fertig, {len(none)} fehlen", f"Holograms done, {len(none)} missing") + (": " + ", ".join(map(str, none[:20])) if none else ""))
    tell(say("Packe das ZIP ...", "Packing the ZIP ...")); n, mb = pack(ids, step, halt)
    tell(say(f"Fertig: {OUT}\n{n} Dateien, {mb} MB. Lege das ZIP in den Ordner „Download“ deiner Brille und starte das Spiel.", f"Done: {OUT}\n{n} files, {mb} MB. Put the ZIP into the folder “Download” of your headset and start the game."))

# ---------------------------------------------------------------- the window
def window():
    import tkinter as tk
    from tkinter import filedialog, ttk
    w = tk.Tk(); w.title("BlueDuel - " + say("Bilder-Paket", "picture pack")); w.geometry("680x470"); w.minsize(560, 400); f = ttk.Frame(w, padding=14); f.pack(fill="both", expand=True)
    art = tk.BooleanVar(value=True); holo = tk.BooleanVar(value=True); path = tk.StringVar(value=omega_guess()); q = queue.Queue(); stop = threading.Event()
    ttk.Checkbutton(f, text=say("Artworks von YGOPRODeck laden (rund 430 MB)", "Load the artworks from YGOPRODeck (about 430 MB)"), variable=art).pack(anchor="w")
    ttk.Checkbutton(f, text=say("Hologramme aus YGO Omega holen (YGO Omega muss installiert sein)", "Take the holograms out of YGO Omega (YGO Omega has to be installed)"), variable=holo).pack(anchor="w", pady=(6, 2))
    row = ttk.Frame(f); row.pack(fill="x"); ttk.Entry(row, textvariable=path).pack(side="left", fill="x", expand=True)
    ttk.Button(row, text=say("Ordner ...", "Folder ..."), command=lambda: path.set(filedialog.askdirectory(title="YGO Omega") or path.get())).pack(side="left", padx=(6, 0))
    bar = ttk.Progressbar(f, maximum=1000); bar.pack(fill="x", pady=10); keys = ttk.Frame(f); keys.pack(side="bottom", fill="x", pady=(10, 0)); log = tk.Text(f, height=10, wrap="word", state="disabled"); log.pack(fill="both", expand=True)
    def tell(s): log.config(state="normal"); log.insert("end", s + "\n"); log.see("end"); log.config(state="disabled")
    def work(a, o):
        try: run(a, o, lambda s: q.put(("tell", s)), lambda x: q.put(("step", x)), stop.is_set); q.put(("end", True))
        except Stop: q.put(("tell", say("Angehalten. Beim nächsten Start geht es dort weiter.", "Stopped. The next start goes on from there."))); q.put(("end", False))
        except Exception as e: q.put(("tell", "! " + str(e))); q.put(("end", False))
    def start():
        o = bundles(path.get()) if holo.get() else ""
        if holo.get() and not o: tell(say("YGO Omega wurde nicht gefunden. Wähle seinen Ordner aus oder nimm den Haken bei den Hologrammen weg.", "YGO Omega was not found. Choose its folder, or untick the holograms.")); return
        stop.clear(); go.config(state="disabled"); halt.config(state="normal"); threading.Thread(target=work, args=(art.get(), o), daemon=True).start()
    def look():
        while not q.empty():
            k, v = q.get()
            if k == "tell": tell(v)
            elif k == "step": bar["value"] = v * 1000
            else: go.config(state="normal"); halt.config(state="disabled"); v and os.startfile(os.path.dirname(OUT))
        w.after(80, look)
    go = ttk.Button(keys, text="Start", command=start); go.pack(side="right"); halt = ttk.Button(keys, text=say("Anhalten", "Stop"), command=stop.set, state="disabled"); halt.pack(side="right", padx=6); look(); return w

if __name__ == "__main__":
    mp.freeze_support(); a = argparse.ArgumentParser(); a.add_argument("--los", action="store_true"); a.add_argument("--omega", default=""); a.add_argument("--ohne-artworks", action="store_true"); a.add_argument("--ohne-hologramme", action="store_true"); a.add_argument("--karten", default=""); a.add_argument("--quelle", default=SOURCE, help=argparse.SUPPRESS); a.add_argument("--pause", type=float, default=PAUSE, help=argparse.SUPPRESS); o = a.parse_args()
    if not o.los: window().mainloop(); sys.exit()
    omega = "" if o.ohne_hologramme else bundles(o.omega) if o.omega else omega_guess()
    if not o.ohne_hologramme and not omega: sys.exit(say("YGO Omega wurde nicht gefunden (--omega ORDNER oder --ohne-hologramme).", "YGO Omega was not found (--omega FOLDER or --ohne-hologramme)."))
    try: run(not o.ohne_artworks, omega, lambda s: print(s, flush=True), lambda x: None, only={int(x) for x in o.karten.split(",") if x}, source=o.quelle, pause=o.pause)
    except RuntimeError as e: sys.exit("! " + str(e))
