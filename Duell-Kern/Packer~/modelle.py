"""3D models for BlueDuel without Unity: reads .fbx, .glb/.gltf and .obj, finds the card a model belongs to and writes <ID>.bdm, the file the game loads itself (Runtime/Content/RawModel.cs).
.blend and .dae go through an installed Blender first."""
import base64, difflib, glob, io, json, os, re, shutil, struct, subprocess, tempfile, unicodedata, urllib.parse, zlib
import numpy as np

KINDS = (".fbx", ".glb", ".gltf", ".obj", ".blend", ".dae"); PICS = (".png", ".jpg", ".jpeg", ".tga", ".bmp"); ARCHIVES = (".zip", ".rar", ".7z")
SIDE = 1024      # no picture is larger on the headset

class Node:
    def __init__(s, name, up, m): s.name, s.up, s.m = name, up, m      # up = place of the parent in the list, always before the child; m = local 4 x 4
class Skin:
    """A picture (path, bytes or None) and a colour."""
    def __init__(s, name, pic=None, color=(1, 1, 1, 1)): s.name, s.pic, s.color = name, pic, color
class Part:
    """Triangles of one mesh, every corner on its own: pos, nor, uv (n x 3, 3, 2), skin per triangle, joints and weights (n x 4), joints count in bones = [(node, bind)]"""
    def __init__(s, pos, nor, uv, mat, joints, weights, bones): s.pos, s.nor, s.uv, s.mat, s.joints, s.weights, s.bones = pos, nor, uv, mat, joints, weights, bones
class Model:
    def __init__(s): s.nodes, s.parts, s.skins = [], [], []
    def world(s):
        w = []
        for n in s.nodes: w.append(n.m if n.up < 0 else w[n.up] @ n.m)
        return w

def normals(p):
    t = p.reshape(-1, 3, 3); n = np.cross(t[:, 1] - t[:, 0], t[:, 2] - t[:, 0]); u, inv = np.unique(np.round(p / (np.ptp(p, 0).max() + 1e-12), 5), axis=0, return_inverse=True); inv = inv.ravel(); s = np.zeros((len(u), 3)); np.add.at(s, inv, np.repeat(n, 3, 0)); s = s[inv]
    return s / np.maximum(1e-20, np.linalg.norm(s, axis=1, keepdims=True))
def four(count, ix, bone, w):
    """Lists of (point, bone, weight) -> the four strongest bones of every point."""
    J, W = np.zeros((count, 4), np.int32), np.zeros((count, 4)); keep = (w > 0) & (ix >= 0) & (ix < count); ix, bone, w = ix[keep], bone[keep], w[keep]; o = np.lexsort((-w, ix)); ix, bone, w = ix[o], bone[o], w[o]
    first = np.r_[True, ix[1:] != ix[:-1]] if len(ix) else np.zeros(0, bool); start = np.maximum.accumulate(np.where(first, np.arange(len(ix)), 0)); rank = np.arange(len(ix)) - start; k = rank < 4; J[ix[k], rank[k]] = bone[k]; W[ix[k], rank[k]] = w[k]; return J, W

# ---------------------------------------------------------------- FBX
class Fbx:
    def __init__(s, name, props): s.name, s.props, s.kids = name, props, []
    def get(s, name): return next((k for k in s.kids if k.name == name), None)
    def val(s, name, none=None): k = s.get(name); return k.props[0] if k and k.props else none
def fbx_tree(d):
    if d[:18] != b"Kaydara FBX Binary": raise ValueError("ascii")
    big = struct.unpack_from("<I", d, 23)[0] >= 7500; head, size = ("<QQQB", 25) if big else ("<IIIB", 13); kinds = {b"f": "<f4", b"d": "<f8", b"l": "<i8", b"i": "<i4", b"b": "<i1", b"c": "<i1"}
    def prop(o):
        t = d[o:o + 1]; o += 1
        if t in b"YCIFDL": f, n = {b"Y": ("<h", 2), b"C": ("<b", 1), b"I": ("<i", 4), b"F": ("<f", 4), b"D": ("<d", 8), b"L": ("<q", 8)}[t]; return struct.unpack_from(f, d, o)[0], o + n
        if t in b"SR": n = struct.unpack_from("<I", d, o)[0]; v = d[o + 4:o + 4 + n]; return (v.decode("utf8", "replace") if t == b"S" else v), o + 4 + n
        n, packed, size_ = struct.unpack_from("<III", d, o); o += 12; raw = d[o:o + size_]; raw = zlib.decompress(raw) if packed else raw; return np.frombuffer(raw, kinds[t], n), o + size_
    def read(o):
        end, n, _, ln = struct.unpack_from(head, d, o); o += size
        if end == 0: return None, o
        x = Fbx(d[o:o + ln].decode("ascii", "replace"), []); o += ln
        for _ in range(n): v, o = prop(o); x.props.append(v)
        while o < end:
            k, o = read(o)
            if k is None: break
            x.kids.append(k)
        return x, end
    top, o = Fbx("", []), 27
    while o < len(d) - size:
        k, o = read(o)
        if k is None: break
        top.kids.append(k)
    return top
def euler(v, order=0):
    c, s = np.cos(np.radians(v)), np.sin(np.radians(v)); X = np.array([[1, 0, 0], [0, c[0], -s[0]], [0, s[0], c[0]]]); Y = np.array([[c[1], 0, s[1]], [0, 1, 0], [-s[1], 0, c[1]]]); Z = np.array([[c[2], -s[2], 0], [s[2], c[2], 0], [0, 0, 1]])
    a, b, c_ = [(X, Y, Z), (X, Z, Y), (Y, Z, X), (Y, X, Z), (Z, X, Y), (Z, Y, X)][order if 0 <= order < 6 else 0]; m = np.eye(4); m[:3, :3] = c_ @ b @ a; return m
def move(v): m = np.eye(4); m[:3, 3] = v; return m
def size(v): return np.diag([v[0], v[1], v[2], 1.])
def props(x):
    p = x.get("Properties70") if x else None; return {k.props[0]: k.props[4:] for k in p.kids if k.name == "P"} if p else {}
def layer(geo, kind, data, index, wide, corners, points, poly):
    """Normals or uv, brought to one value per corner."""
    l = geo.get(kind)
    if not l or l.val(data) is None: return None
    v = np.asarray(l.val(data), float).reshape(-1, wide); how, ref = l.val("MappingInformationType"), l.val("ReferenceInformationType"); ix = l.val(index)
    at = np.arange(len(corners)) if how == "ByPolygonVertex" else points if how in ("ByVertice", "ByVertex") else poly if how == "ByPolygon" else np.zeros(len(corners), int)
    if ref != "Direct" and ix is not None: at = np.asarray(ix)[np.minimum(at, len(ix) - 1)]
    return v[np.clip(at, 0, len(v) - 1)]
def fbx(path):
    top = fbx_tree(open(path, "rb").read()); obj = top.get("Objects"); ids = {o.props[0]: o for o in obj.kids if o.props}; up, down = {}, {}
    for c in top.get("Connections").kids: up.setdefault(c.props[1], []).append((c.props[2], c.props[3] if len(c.props) > 3 else "")); down.setdefault(c.props[2], []).append((c.props[1], c.props[3] if len(c.props) > 3 else ""))
    kids = lambda i, name: [k for k, _ in down.get(i, []) if k in ids and ids[k].name == name]; clean = lambda s: s.split("\x00")[0].split("::")[-1]
    g = props(top.get("GlobalSettings")); axis = lambda n, a, b: (int(g.get(n, [a])[0]), int(g.get(n + "Sign", [b])[0])); C = np.zeros((4, 4)); C[3, 3] = 1
    for row, (a, sgn) in enumerate([axis("CoordAxis", 0, 1), axis("UpAxis", 1, 1), axis("FrontAxis", 2, 1)]): C[row, a] = sgn
    M, place, geoms = Model(), {}, []; M.nodes.append(Node("Wurzel", -1, C)); models = {i for i, o in ids.items() if o.name == "Model"}
    def add(i, parent):
        if i in place: return
        o = ids[i]; p = props(o); v = lambda n, d=0: np.array([float(x) for x in p[n][:3]]) if n in p else np.full(3, float(d)); on = p.get("RotationActive", [0])[0]; ro, so, sp, rp = v("RotationOffset"), v("ScalingOffset"), v("ScalingPivot"), v("RotationPivot")
        R = euler(v("Lcl Rotation"), int(p.get("RotationOrder", [0])[0]) if on or "RotationOrder" in p else 0); pre, post = euler(v("PreRotation")), euler(v("PostRotation"))
        m = move(v("Lcl Translation")) @ move(ro) @ move(rp) @ pre @ R @ np.linalg.inv(post) @ move(-rp) @ move(so) @ move(sp) @ size(v("Lcl Scaling", 1)) @ move(-sp)
        place[i] = len(M.nodes); M.nodes.append(Node(clean(o.props[1]), parent, m))
        for x in kids(i, "Geometry"): geoms.append((x, i, move(v("GeometricTranslation")) @ euler(v("GeometricRotation")) @ size(v("GeometricScaling", 1))))
        for k in kids(i, "Model"): add(k, place[i])
    for i in ids:
        if i in models and not any(q in models for q, _ in up.get(i, [])): add(i, 0)
    known = {}
    def skin(i):
        if i in known: return known[i]
        o = ids[i]; p = props(o); pic = None
        for t, how in down.get(i, []):
            if t in ids and ids[t].name == "Texture" and ("Diffuse" in how or "BaseColor" in how or "base_color" in how.lower() or pic is None and not re.search("normal|bump|spec|emis|rough|metal", how, re.I)):
                name = ids[t].val("RelativeFilename") or ids[t].val("FileName") or ""; vid = next((ids[x] for x in kids(t, "Video")), None); raw = vid.val("Content") if vid else None; pic = bytes(raw) if isinstance(raw, bytes) and len(raw) > 100 else find(path, name)
        c = [float(x) for x in p.get("DiffuseColor", p.get("Diffuse", [1, 1, 1]))[:3]]; known[i] = len(M.skins); M.skins.append(Skin(clean(o.props[1]), pic, (*c, 1))); return known[i]
    W = M.world()
    for i, owner, geo in geoms:
        x = ids[i]; P, ix = x.val("Vertices"), x.val("PolygonVertexIndex")
        if P is None or ix is None or len(ix) < 3: continue
        P = np.asarray(P, float).reshape(-1, 3); last = ix < 0; pts = np.where(last, ~ix, ix); poly = np.r_[0, np.cumsum(last)[:-1]]; start = np.r_[0, np.where(last)[0][:-1] + 1]; n = np.diff(np.r_[start, len(ix)])
        nor, uv = layer(x, "LayerElementNormal", "Normals", "NormalsIndex", 3, pts, pts, poly), layer(x, "LayerElementUV", "UV", "UVIndex", 2, pts, pts, poly); lm = x.get("LayerElementMaterial"); pm = np.zeros(len(start), int)
        if lm is not None and lm.val("Materials") is not None: m_ = np.asarray(lm.val("Materials")); pm = m_[:len(start)] if lm.val("MappingInformationType") == "ByPolygon" and len(m_) >= len(start) else np.full(len(start), m_[0] if len(m_) else 0)
        tri, tm = [], []
        for k in range(1, int(n.max()) - 1): h = n > k + 1; tri.append(np.c_[start[h], start[h] + k, start[h] + k + 1]); tm.append(pm[h])
        tri, tm = np.concatenate(tri).ravel(), np.concatenate(tm); sk = [skin(k) for k in kids(owner, "Material")] or [len(M.skins)]
        if len(sk) == 1 and sk[0] == len(M.skins): M.skins.append(Skin("leer"))
        mats = np.array(sk)[np.clip(tm, 0, len(sk) - 1)]; bones, A, B, Cc, seen = [], [], [], [], {}
        for s in kids(i, "Deformer"):
            for c in kids(s, "Deformer"):
                c_ = ids[c]; a, b, link = c_.val("Indexes"), c_.val("Weights"), next(iter(kids(c, "Model")), None)
                if a is None or len(a) == 0 or link not in place: continue
                if link not in seen: seen[link] = len(bones); bones.append((place[link], np.asarray(c_.val("Transform"), float).reshape(4, 4).T))
                A.append(np.asarray(a)); B.append(np.full(len(a), seen[link])); Cc.append(np.asarray(b, float))
        if bones:
            ind, joints, w = np.concatenate(A), np.concatenate(B), np.concatenate(Cc); key = ind.astype(np.int64) * len(bones) + joints; u, inv = np.unique(key, return_inverse=True); s_ = np.zeros(len(u)); np.add.at(s_, inv.ravel(), w); J, We = four(len(P), u // len(bones), (u % len(bones)).astype(np.int32), s_); loose = We.sum(1) <= 0
        else: J, We, loose = np.zeros((len(P), 4), np.int32), np.zeros((len(P), 4)), np.ones(len(P), bool)
        if loose.any(): J[loose, 0] = len(bones); We[loose, 0] = 1; bones.append((place[owner], np.eye(4)))
        P = P @ geo[:3, :3].T + geo[:3, 3]
        if nor is not None: nor = nor @ np.linalg.inv(geo[:3, :3])
        at = pts[tri]; M.parts.append(Part(P[at], nor[tri] if nor is not None else None, uv[tri] if uv is not None else None, mats, J[at], We[at], bones))
    return M

# ---------------------------------------------------------------- glTF
def gltf(path):
    d = open(path, "rb").read(); buf0 = None
    if d[:4] == b"glTF":
        o = 12
        while o < len(d):
            n, t = struct.unpack_from("<I4s", d, o); part = d[o + 8:o + 8 + n]; o += 8 + n
            if t == b"JSON": j = json.loads(part)
            elif buf0 is None: buf0 = part
    else: j = json.loads(d)
    if set(j.get("extensionsRequired", [])) & {"KHR_draco_mesh_compression", "EXT_meshopt_compression"}: raise ValueError("compressed")
    def uri(u): return base64.b64decode(u.split(",", 1)[1]) if u.startswith("data:") else open(inside(os.path.dirname(path), urllib.parse.unquote(u)), "rb").read()
    bufs = [uri(b["uri"]) if "uri" in b else buf0 for b in j.get("buffers", [])]
    def view(i): v = j["bufferViews"][i]; o = v.get("byteOffset", 0); return bufs[v["buffer"]][o:o + v["byteLength"]], v.get("byteStride", 0)
    def acc(i):
        a = j["accessors"][i]; t = np.dtype({5120: "<i1", 5121: "<u1", 5122: "<i2", 5123: "<u2", 5125: "<u4", 5126: "<f4"}[a["componentType"]]); w = {"SCALAR": 1, "VEC2": 2, "VEC3": 3, "VEC4": 4, "MAT4": 16}[a["type"]]; n = a["count"]
        if "bufferView" in a: raw, step = view(a["bufferView"]); step = step or t.itemsize * w; v = np.ndarray((n, w), t, raw, a.get("byteOffset", 0), (step, t.itemsize)).copy()
        else: v = np.zeros((n, w), t)
        if "sparse" in a: s = a["sparse"]; ii = np.frombuffer(view(s["indices"]["bufferView"])[0], {5121: "<u1", 5123: "<u2", 5125: "<u4"}[s["indices"]["componentType"]], s["count"], s["indices"].get("byteOffset", 0)); v[ii] = np.frombuffer(view(s["values"]["bufferView"])[0], t, s["count"] * w, s["values"].get("byteOffset", 0)).reshape(-1, w)
        return v / np.iinfo(t).max if a.get("normalized") else v
    M, place, parents = Model(), {}, {k: i for i, n in enumerate(j.get("nodes", [])) for k in n.get("children", [])}
    def add(i, up):
        n = j["nodes"][i]
        if "matrix" in n: m = np.array(n["matrix"], float).reshape(4, 4).T
        else: x, y, z, w = n.get("rotation", [0, 0, 0, 1]); r = np.eye(4); r[:3, :3] = [[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]]; m = move(n.get("translation", [0, 0, 0])) @ r @ size(n.get("scale", [1, 1, 1]))
        place[i] = len(M.nodes); M.nodes.append(Node(n.get("name", f"node{i}"), up, m))
        for k in n.get("children", []): add(k, place[i])
    M.nodes.append(Node("Wurzel", -1, np.eye(4)))
    for i in range(len(j.get("nodes", []))):
        if i not in parents: add(i, 0)
    for k, m in enumerate(j.get("materials", [])):
        p = m.get("pbrMetallicRoughness", {}); t = p.get("baseColorTexture") or m.get("extensions", {}).get("KHR_materials_pbrSpecularGlossiness", {}).get("diffuseTexture"); pic = None
        if t is not None and "source" in j["textures"][t["index"]]: im = j["images"][j["textures"][t["index"]]["source"]]; pic = view(im["bufferView"])[0] if "bufferView" in im else uri(im["uri"])
        c = np.clip(np.array(p.get("baseColorFactor", [1, 1, 1, 1]), float), 0, 1) ** (1 / 2.2); M.skins.append(Skin(m.get("name", f"mat{k}"), pic, (*c[:3], 1)))
    M.skins.append(Skin("leer"))
    for i, n in enumerate(j.get("nodes", [])):
        if "mesh" not in n or i not in place: continue
        for p in j["meshes"][n["mesh"]]["primitives"]:
            if p.get("mode", 4) != 4 or "POSITION" not in p["attributes"]: continue
            a = p["attributes"]; pos = acc(a["POSITION"]).astype(float); ix = acc(p["indices"]).ravel().astype(int) if "indices" in p else np.arange(len(pos)); ix = ix[:len(ix) // 3 * 3]
            if "skin" in n and "JOINTS_0" in a: s = j["skins"][n["skin"]]; B = acc(s["inverseBindMatrices"]).reshape(-1, 4, 4).transpose(0, 2, 1).astype(float) if "inverseBindMatrices" in s else np.tile(np.eye(4), (len(s["joints"]), 1, 1)); bones = [(place[q], B[k]) for k, q in enumerate(s["joints"])]; J, W = acc(a["JOINTS_0"]).astype(np.int32), acc(a["WEIGHTS_0"]).astype(float)
            else: bones = [(place[i], np.eye(4))]; J, W = np.zeros((len(pos), 4), np.int32), np.tile([1., 0, 0, 0], (len(pos), 1))
            uv = acc(a["TEXCOORD_0"]).astype(float) if "TEXCOORD_0" in a else None
            if uv is not None: uv = np.c_[uv[:, 0], 1 - uv[:, 1]]
            M.parts.append(Part(pos[ix], acc(a["NORMAL"]).astype(float)[ix] if "NORMAL" in a else None, uv[ix] if uv is not None else None, np.full(len(ix) // 3, p.get("material", len(M.skins) - 1)), J[ix], W[ix], bones))
    return M

# ---------------------------------------------------------------- OBJ
def obj(path):
    M = Model(); M.nodes.append(Node("Wurzel", -1, np.eye(4))); v, vt, vn, f, fm, names = [], [], [], [], [], {}; now = 0; libs = []
    def mat(n):
        if n not in names: names[n] = len(M.skins); M.skins.append(Skin(n))
        return names[n]
    for l in open(path, encoding="utf-8", errors="replace"):
        p = l.split()
        if not p: continue
        if p[0] == "v": v.append([float(x) for x in p[1:4]])
        elif p[0] == "vt": vt.append([float(x) for x in p[1:3]])
        elif p[0] == "vn": vn.append([float(x) for x in p[1:4]])
        elif p[0] == "usemtl": now = mat(" ".join(p[1:]))
        elif p[0] == "mtllib": libs.append(l.split(None, 1)[1].strip())
        elif p[0] == "f":
            c = []
            for q in p[1:]: t = (q.split("/") + ["", ""])[:3]; c.append([(int(x) - 1 if int(x) > 0 else int(x) + len(s)) if x else -1 for x, s in zip(t, (v, vt, vn))])
            if not M.skins: mat("leer")
            for k in range(1, len(c) - 1): f += [c[0], c[k], c[k + 1]]; fm.append(now)
    for lib in libs:
        lib = find(path, lib); cur = None
        for l in open(lib, encoding="utf-8", errors="replace") if lib else []:
            p = l.split()
            if p[:1] == ["newmtl"]: cur = names.get(" ".join(p[1:]))
            elif cur is not None and p[:1] == ["Kd"]: M.skins[cur].color = (*[float(x) for x in p[1:4]], 1)
            elif cur is not None and p[:1] == ["map_Kd"]: M.skins[cur].pic = find(path, l.split(None, 1)[1].strip()) or find(path, p[-1])
    f = np.array(f, int).reshape(-1, 3); v = np.array(v, float); nor = np.array(vn, float)[f[:, 2]] if vn and (f[:, 2] >= 0).all() else None; uv = np.array(vt, float)[f[:, 1]] if vt and (f[:, 1] >= 0).all() else None
    M.parts.append(Part(v[f[:, 0]], nor, uv, np.array(fm), np.zeros((len(f), 4), np.int32), np.tile([1., 0, 0, 0], (len(f), 1)), [(0, np.eye(4))])); return M

# ---------------------------------------------------------------- pictures
def inside(folder, name):
    """A path named in a model file never leads out of the model's own folder."""
    p = os.path.realpath(os.path.join(folder, name)); root = os.path.realpath(folder)
    if os.path.commonpath([p, root]) != root: raise ValueError("path")
    return p
def pictures(folder): return sorted(os.path.join(a, f) for a, _, fs in os.walk(folder) for f in fs if f.lower().endswith(PICS))
def find(path, name):
    """A file named in a model: whatever folder it once had, here it lies near the model."""
    want = re.split(r"[\\/]", name)[-1].lower()
    for a, _, fs in os.walk(os.path.dirname(path)):
        for f in fs:
            if want and f.lower() == want: return os.path.join(a, f)
def dress(M, folder):
    """The right picture for every surface: by the name of the material (Cross Duel: mat_X -> tex_X_def), else the one the file names, else the only one there is."""
    all_ = pictures(folder); stem = lambda f: os.path.splitext(os.path.basename(f))[0].lower(); open_ = []
    for s in M.skins:
        want = "tex_" + re.sub("^mat_", "", s.name).lower() + "_def"; hit = next((f for f in all_ if stem(f) == want), None) or next((f for f in all_ if stem(f).startswith(re.sub(r"_\d+_def$", "_", want)) and stem(f).endswith("_def")), None)
        if hit: s.pic = hit
        if not s.pic: open_.append(s)
    if open_:
        plain = [f for f in all_ if not re.search(r"_msk|_n(ormal)?\.|\dN\.|EFF_|metal|rough|occl|emis|screenshot|preview|thumb", os.path.basename(f), re.I)]
        if len(plain) == 1:
            for s in open_: s.pic = plain[0]
def astc(pic):
    """-> (width, height, levels, data), the way the headset keeps it"""
    import astc_encoder as a
    from PIL import Image
    im = Image.open(io.BytesIO(pic) if isinstance(pic, (bytes, bytearray)) else pic).convert("RGB")
    if max(im.size) > SIDE: k = SIDE / max(im.size); im = im.resize((max(1, round(im.width * k)), max(1, round(im.height * k))), Image.LANCZOS)
    im = im.transpose(Image.FLIP_TOP_BOTTOM); W, H = im.size; out, n = [], 0; cfg = a.ASTCConfig(a.ASTCProfile.LDR_SRGB, 6, 6, 1, 60); c = a.ASTCContext(cfg); sw = a.ASTCSwizzle.from_str("RGB1")
    while True:
        w, h = max(1, W >> n), max(1, H >> n); x = im if n == 0 else im.resize((w, h), Image.BOX); out.append(c.compress(a.ASTCImage(a.ASTCType.U8, w, h, 1, x.convert("RGBA").tobytes()), sw)); n += 1
        if w == h == 1: return W, H, n, b"".join(out)

# ---------------------------------------------------------------- the file for the game
def trs(m):
    p = m[:3, 3]; r = m[:3, :3]; k = np.linalg.norm(r, axis=0)
    if np.linalg.det(r) < 0: k = k * [-1, 1, 1]
    q = r / np.where(np.abs(k) < 1e-12, 1, k); q, _ = np.linalg.qr(q) if np.abs(q.T @ q - np.eye(3)).max() > 1e-3 else (q, 0)
    if np.linalg.det(q) < 0: q = -q
    t = np.trace(q)      # the longest part first, so nothing is divided by zero
    c = np.array([1 + q[0, 0] - q[1, 1] - q[2, 2], 1 - q[0, 0] + q[1, 1] - q[2, 2], 1 - q[0, 0] - q[1, 1] + q[2, 2], 1 + t]); i = int(c.argmax()); s = 2 * np.sqrt(max(1e-12, c[i])); a, b, d = (q[2, 1] - q[1, 2]) / s, (q[0, 2] - q[2, 0]) / s, (q[1, 0] - q[0, 1]) / s; xy, xz, yz = (q[0, 1] + q[1, 0]) / s, (q[0, 2] + q[2, 0]) / s, (q[1, 2] + q[2, 1]) / s
    return p, [np.array([s / 4, xy, xz, a]), np.array([xy, s / 4, yz, b]), np.array([xz, yz, s / 4, d]), np.array([a, b, d, s / 4])][i], k
def posed(M):
    """All corners as they stand there."""
    W = M.world(); out = []
    for p in M.parts:
        T = np.array([W[n] @ b for n, b in p.bones]); s = p.weights / np.maximum(1e-9, p.weights.sum(1, keepdims=True)); h = np.c_[p.pos, np.ones(len(p.pos))]; v = np.zeros((len(h), 3))
        for k in range(4): v += s[:, k:k + 1] * np.einsum("nij,nj->ni", T[p.joints[:, k]], h)[:, :3]
        out.append(v)
    return out
def mirror(M):
    """Unity counts x the other way round: everything is mirrored, the triangles turn."""
    X = np.diag([-1., 1, 1, 1])
    for n in M.nodes: n.m = X @ n.m @ X
    for p in M.parts:
        p.pos = p.pos * [-1, 1, 1]; p.nor = (p.nor * [-1, 1, 1]) if p.nor is not None else None; p.bones = [(n, X @ b @ X) for n, b in p.bones]; o = np.arange(len(p.pos)).reshape(-1, 3)[:, [0, 2, 1]].ravel()
        for k in ("pos", "nor", "uv", "joints", "weights"):
            if getattr(p, k) is not None: setattr(p, k, getattr(p, k)[o])
def helmet(M):
    """Gaia's helmet lies far beside him in the file: it goes to the middle, onto his head."""
    W = M.world()
    for p, v in zip(M.parts, posed(M)):
        head = np.array([M.nodes[n].name.startswith("C02_Head") for n, _ in p.bones])[p.joints[:, 0]]
        if not head.any(): continue
        far = v[head, 0][np.abs(v[head, 0]).argmax()]; at = np.where(head & (np.abs(v[:, 0]) > abs(far) * .6))[0]; mid = (v[at, 0].min() + v[at, 0].max()) / 2; T = np.array([W[n] @ b for n, b in p.bones]); p.pos = p.pos.copy(); p.pos[at] -= np.einsum("nij,j->ni", np.linalg.inv(T[p.joints[at, 0]])[:, :3, :3], [mid, 0, 0])
def crawl(M):
    """The moths come with all legs stretched straight out to the sides. Bent like those of an insect they carry the body."""
    by = {}; [by.setdefault(n.name, i) for i, n in enumerate(M.nodes)]
    if "Head01" not in by or "Tail02" not in by: return
    unit = lambda v: v / max(1e-12, np.linalg.norm(v)); at = lambda i: M.world()[i][:3, 3]; fore = at(by["Head01"]) - at(by["Tail02"]); fore[1] = 0; fore = unit(fore); up_ = np.array([0, 1., 0])
    def turn(i, a, b):
        a, b = unit(a), unit(b); v, c = np.cross(a, b), a @ b; K = np.array([[0, -v[2], v[1]], [v[2], 0, -v[0]], [-v[1], v[0], 0]]); R = np.eye(4); R[:3, :3] = np.eye(3) + K + K @ K / (1 + c); W = M.world(); w = W[i]; t = move(w[:3, 3]) @ R @ move(-w[:3, 3]) @ w; M.nodes[i].m = np.linalg.inv(W[M.nodes[i].up]) @ t
    for name in sorted(n for n in by if re.match(r"^[LR]_0\d_UpLeg01$", n)):
        q = name[:5]; up, low, foot = by[name], by.get(q + "Leg01"), by.get(q + "Foot01")
        if low is None or foot is None: continue
        side = at(foot) - at(up); side[1] = 0; side = unit(side - fore * (side @ fore)); scythe = q + "Leg02" in by; f = .9 if scythe else .55 if name[3] == "1" else -.75
        if "L_03_Leg02" not in by and name[3] != "1": f = 0 if name[3] == "2" else -.8
        turn(up, at(low) - at(up), side * .8 + up_ * .35 + fore * f); turn(low, at(foot) - at(low), side * .5 - up_ * (.35 if scythe else .8) + fore * f * .8)
def write(M, to, card=0):
    M.parts = [p for p in M.parts if len(p.pos)]
    if not M.parts: raise ValueError("no surface")
    for p in M.parts:
        if p.nor is None: p.nor = normals(p.pos)
        if p.uv is None: p.uv = np.zeros((len(p.pos), 2))
    mirror(M); {6368038: helmet, 14141448: crawl, 48579379: crawl}.get(card, lambda _: None)(M); V = posed(M); v = np.concatenate(V); lo, hi = v.min(0), v.max(0); high = hi[1] - lo[1]
    if not np.isfinite(v).all() or high < 1e-9: raise ValueError("no height")
    arms = any(re.match("[LR]_UpLeg", n.name, re.I) for n in M.nodes); arm = []      # the arms of a figure that stretches them out do not count for its width
    for n in M.nodes: arm.append(bool(re.match(r"[LR]_(\d\d_)?Arm\d*$", n.name, re.I)) or n.up >= 0 and arm[n.up])
    body = np.concatenate([x[~np.array([arm[n] for n, _ in p.bones])[p.joints[:, 0]]] for x, p in zip(V, M.parts)]) if arms else v; body = body if len(body) else v; bl, bh = body.min(0), body.max(0)
    k = 1 / high; wide = max(bh[0] - bl[0], (bh[2] - bl[2]) * .6) * k + (.15 if arms and bh[0] - bl[0] < (hi[0] - lo[0]) * .8 else 0); mid = (bl + bh) / 2
    # one mesh out of all parts: equal corners become one, only bones that hold something stay
    bones, seen, J, W = [], {}, [], []
    for p in M.parts:
        use = np.unique(p.joints[p.weights > 0]); m = np.zeros(len(p.bones), np.int32)
        for b in use:
            n, bind = p.bones[b]; key = (n, np.round(bind / (np.abs(bind).max() + 1e-12), 5).tobytes())
            if key not in seen: seen[key] = len(bones); bones.append((n, bind))
            m[b] = seen[key]
        J.append(np.where(p.weights > 0, m[p.joints], 0)); W.append(p.weights / np.maximum(1e-9, p.weights.sum(1, keepdims=True)))
    row = np.concatenate([np.c_[p.pos, p.nor, p.uv, w].astype("<f4") for p, w in zip(M.parts, W)]); J = np.concatenate(J).astype("<i4"); mat = np.concatenate([p.mat for p in M.parts]); both = np.ascontiguousarray(np.c_[row.view("<i4"), J]); _, first, inv = np.unique(both.view(np.dtype((np.void, both.shape[1] * 4))).ravel(), return_index=True, return_inverse=True); inv = inv.ravel(); row, J = row[first], J[first]; tri = inv.reshape(-1, 3)
    o = io.BytesIO(); I = lambda *x: o.write(struct.pack(f"<{len(x)}i", *map(int, x))); F = lambda *x: o.write(np.asarray(x, "<f4").tobytes()); used = np.unique(mat); pics, index = [], {}
    def word(s): b = s.encode("utf8")[:200]; o.write(struct.pack("<H", len(b)) + b)
    o.write(b"BDM1"); F(k, -mid[0] * k, -lo[1] * k, -mid[2] * k, wide); I(len(M.nodes))
    for n in M.nodes: p, q, s = trs(n.m); word(n.name); I(n.up); F(*p, *q, *s)
    I(len(bones))
    for n, b in bones: I(n); F(*b.T.ravel())
    I(len(row)); o.write(row[:, :3].tobytes()); o.write(row[:, 3:6].tobytes()); o.write(row[:, 6:8].tobytes()); o.write(J.tobytes()); o.write(row[:, 8:12].tobytes()); I(len(used)); bare = 0
    for m in used:
        s = M.skins[m]; at = -1
        if s.pic:
            key = s.pic if isinstance(s.pic, str) else hash(bytes(s.pic))
            if key not in index:
                try: pics.append(astc(s.pic)); index[key] = len(pics) - 1
                except Exception: index[key] = -1
            at = index[key]
        bare += at < 0; t = tri[mat == m]; I(at); F(*((1, 1, 1, 1) if at >= 0 else s.color)); I(t.size); o.write(t.astype("<i4").tobytes())
    I(len(pics))
    for w, h, n, d in pics: I(w, h, n, len(d)); o.write(d)
    with open(to + ".neu", "wb") as f: f.write(o.getvalue())
    os.replace(to + ".neu", to); return dict(points=len(row), bones=len(bones), pictures=len(pics), bare=int(bare), width=float(wide))

# ---------------------------------------------------------------- Blender for what only Blender can read
def blender():
    l = [shutil.which("blender")] + sum((sorted(glob.glob(p), reverse=True) for p in (r"C:\Program Files\Blender Foundation\*\blender.exe", r"C:\Program Files (x86)\Steam\steamapps\common\Blender\blender.exe")), []); return next((x for x in l if x and os.path.exists(x)), "")
SCRIPT = """import bpy,sys
a=sys.argv[sys.argv.index('--')+1:]; src,to=a; e=src.lower().rsplit('.',1)[1]
if e!='blend':
    bpy.ops.wm.read_factory_settings(use_empty=True)
    {'fbx':lambda:bpy.ops.import_scene.fbx(filepath=src),'dae':lambda:bpy.ops.wm.collada_import(filepath=src),'glb':lambda:bpy.ops.import_scene.gltf(filepath=src),'gltf':lambda:bpy.ops.import_scene.gltf(filepath=src),'obj':lambda:bpy.ops.wm.obj_import(filepath=src)}[e]()
bpy.ops.export_scene.gltf(filepath=to,export_format='GLB',export_animations=False,export_yup=True)
"""
def through_blender(path, exe):
    if not exe: raise ValueError("blender")
    with tempfile.TemporaryDirectory() as t:
        s, to = os.path.join(t, "s.py"), os.path.join(t, "m.glb"); open(s, "w").write(SCRIPT); r = subprocess.run([exe, "-b", "--factory-startup", "--disable-autoexec", *([path] if path.lower().endswith(".blend") else []), "-P", s, "--", path, to], capture_output=True, timeout=300, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
        if not os.path.exists(to): raise ValueError("Blender: " + r.stdout.decode("utf8", "replace").strip()[-200:])
        return gltf(to)
def load(path, exe=""):
    e = os.path.splitext(path)[1].lower()
    if e in (".blend", ".dae"): return through_blender(path, exe)
    try: return {".fbx": fbx, ".glb": gltf, ".gltf": gltf, ".obj": obj}[e](path)
    except ValueError as x:
        if str(x) not in ("ascii", "compressed"): raise
        return through_blender(path, exe)

# ---------------------------------------------------------------- which card is it?
def plain(s): return " ".join(re.sub(r"[^a-z0-9]+", " ", unicodedata.normalize("NFKD", s.replace("ß", "ss")).encode("ascii", "ignore").decode().lower().replace("'", "")).split())
class Names:
    def __init__(s, cards, codes): s.ids = {c for c, _ in cards}; s.codes = codes; s.by = {}; [s.by.setdefault(plain(n), i) for i, ns in cards for n in ns if n]
    def of(s, path, root):
        """(card, sure where the model comes from) by a number or a name, first in the file name, then in the folders above it."""
        parts = os.path.relpath(path, root).split(os.sep); words = [os.path.splitext(parts[-1])[0]] + parts[-2::-1]
        for w in words:
            m = re.match(r"\d{5,9}(?!\d)", w)
            if m and int(m[0]) in s.ids and not re.match(r"\d{5}_\d\d[A-Z]", w): return int(m[0]), False
        for w in words:
            m = re.match(r"(\d{5})_\d\d[A-Z]", w)
            if m and m[1] in s.codes: return s.codes[m[1]], True
        for w in words:
            p = plain(w)
            if p in s.by: return s.by[p], False
        for w in words:      # "black luster" -> Black Luster Soldier: only when exactly one card can be meant, or a small slip of the pen
            p = plain(w); hits = {i for n, i in s.by.items() if len(p) > 7 and n.startswith(p + " ")}
            if len(hits) == 1: return hits.pop(), False
            c = difflib.get_close_matches(p, s.by, 1, .9) if len(p) > 6 else []
            if c: return s.by[c[0]], False
        return None, False

def unpack(archive, to):
    """Windows' own tar reads zip, rar and 7z."""
    if archive.lower().endswith(".zip"):
        import zipfile
        with zipfile.ZipFile(archive) as z: z.extractall(to)
        return
    tar = os.path.join(os.environ.get("SystemRoot", r"C:\Windows"), "System32", "tar.exe"); r = subprocess.run([tar, "-xf", archive, "-C", to], capture_output=True, creationflags=getattr(subprocess, "CREATE_NO_WINDOW", 0))
    if r.returncode and not os.listdir(to): raise ValueError(r.stderr.decode("utf8", "replace").strip()[-200:])
def models(root):
    """One model per folder: Cross Duel brings two looks of some monsters, 01J is the original one. Several differently named models side by side count each."""
    out = []
    for a, _, fs in os.walk(root):
        l = sorted((f for f in fs if f.lower().endswith(KINDS)), key=lambda f: (not os.path.splitext(f)[0].endswith("J"), KINDS.index(os.path.splitext(f)[1].lower()), f)); codes = set()
        for f in l:
            key = re.sub(r"_\d\d[A-Z]$", "", os.path.splitext(f)[0])
            if key not in codes: codes.add(key); out.append(os.path.join(a, f))
    return out
