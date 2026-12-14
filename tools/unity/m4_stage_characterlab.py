"""Stage the M4 CharacterLab inputs into the Unity project (local only, git-ignored).

Usage (repository root):  python -I tools/unity/m4_stage_characterlab.py

Copies, never moves:
  art/m4-player/export/Hadaf_Player_Ref.fbx + art/m4-player/textures/*.png   (derived, ours)
  third_party/m4/... skin/eye textures, kit textures, Y Bot, the first clip set (originals, read-only)
into game/Assets/HadafLocal/M4Player/. Pack clips are read straight out of the original zip
(only the named entries, no paths from the archive are used). Every copy is checked against
third_party/m4/SHA256SUMS (originals) or the source file (derived). Writes a manifest.
"""
import hashlib, json, os, shutil, sys, zipfile

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
TP = os.path.join(ROOT, "third_party", "m4")
DST = os.path.join(ROOT, "game", "Assets", "HadafLocal", "M4Player")

# First clip set: locomotion, ball actions, duels, falls, keeper basics (26 of the 67 unique clips)
PACK = ["offensive idle", "jog forward", "jog backward", "jog strafe left", "jog strafe right",
        "strike foward jog", "soccer penalty kick", "soccer tackle", "soccer trip", "standing up",
        "goalkeeper idle", "goalkeeper diving save", "goalkeeper diving save (2)", "goalkeeper catch", "throw in"]
SINGLES = ["Walking", "Standard Run", "Sprint", "Run To Stop", "Standing Turn Left 90", "Standing Turn 90 Right",
           "Soccer Pass", "Chip", "Dribble", "Soccer Header", "Getting Up"]


def sha(path_or_bytes):
    h = hashlib.sha256()
    if isinstance(path_or_bytes, bytes):
        h.update(path_or_bytes)
    else:
        with open(path_or_bytes, "rb") as f:
            for b in iter(lambda: f.read(1 << 20), b""):
                h.update(b)
    return h.hexdigest()


sums = {}
with open(os.path.join(TP, "SHA256SUMS"), encoding="utf-8") as f:
    for line in f:
        h, p = line.split(None, 1)
        sums[os.path.normpath(p.strip().lstrip("*")[2:])] = h


def original(rel):
    src = os.path.join(TP, rel)
    if not os.path.exists(src):
        sys.exit(f"missing original: third_party/m4/{rel} (restore it from the backup, see third_party/m4/README.md)")
    if sha(src) != sums[os.path.normpath(rel)]:
        sys.exit(f"checksum mismatch: third_party/m4/{rel}")
    return src


manifest = []


def put(src, sub, name=None, data=None):
    d = os.path.join(DST, sub)
    os.makedirs(d, exist_ok=True)
    out = os.path.join(d, name or os.path.basename(src))
    if data is None:
        shutil.copyfile(src, out)
        ok = sha(out) == sha(src)
    else:
        with open(out, "wb") as f:
            f.write(data)
        ok = sha(out) == sha(data)
    if not ok:
        sys.exit(f"copy check failed: {out}")
    os.chmod(out, 0o644)
    manifest.append({"file": os.path.relpath(out, DST).replace("\\", "/"), "sha256": sha(out), "bytes": os.path.getsize(out)})


put(os.path.join(ROOT, "art/m4-player/export/Hadaf_Player_Ref.fbx"), "Model")
for t in ("boots_basecolor.png", "hair_basecolor.png"):
    put(os.path.join(ROOT, "art/m4-player/textures", t), "Textures")
for t in ("young_lightskinned_male_diffuse.png", "brown_eye.png"):
    put(original(f"braingapps-male-base/original/textures/{t}"), "Textures")
for tile in ("1001", "1002"):
    for m in ("bcolor", "norm", "rough", "matal"):
        put(original(f"paradoox-soccer-outfit-kit-01/original/Soccer_Outfit_Kit_01_{tile}_{m}.png"), "Textures")
put(original("mixamo/original/Characters/Y Bot.fbx"), "YBot")
for n in SINGLES:
    put(original(f"mixamo/original/Clips/Y Bot@{n}.fbx"), "Clips", f"{n}.fbx")
zpath = original("mixamo/original/Soccer Game Pack/Soccer Game Pack.zip")
with zipfile.ZipFile(zpath) as z:
    names = {os.path.basename(i.filename): i for i in z.infolist() if not i.is_dir()}
    for n in PACK:
        info = names.get(n + ".fbx")
        if info is None:
            sys.exit(f"clip not in the pack: {n}")
        put(None, "Clips", f"{n}.fbx", data=z.read(info))

with open(os.path.join(DST, "staging_manifest.json"), "w", encoding="utf-8") as f:
    json.dump({"clips": PACK + SINGLES, "files": manifest}, f, indent=1)
print(f"HADAF_STAGE files={len(manifest)} clips={len(PACK) + len(SINGLES)} dst={DST}")
