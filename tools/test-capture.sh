#!/usr/bin/env bash
# Test d'acceptation T-S0-11 : capture automatique. Pas d'Unity dans le conteneur : on vérifie
# (1) le validateur de PNG sur des fichiers fabriqués, (2) la méthode batch et la scène Bootstrap
# dans le code, (3) le branchement CI qui lance réellement la capture et valide le PNG produit.
# Usage : tools/test-capture.sh   (code 0 = vert ; python3 + PyYAML)
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
fail=0
ko() { echo "ÉCHEC : $*"; fail=1; }
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

# --- 1. Validateur de PNG ----------------------------------------------------------------
v=tools/check-png.py
if [ ! -x "$v" ]; then
  ko "$v absent ou non exécutable"
else
  # Fabrique des PNG RGB 8 bits : motif uni ou dégradé, filtre de ligne 0 à 4, défauts injectés.
  python3 -I - "$tmp" <<'PY'
import struct, sys, zlib, os
d = sys.argv[1]
def chunk(t, data, crc_ok=True):
    crc = zlib.crc32(t + data) & 0xffffffff
    return struct.pack(">I", len(data)) + t + data + struct.pack(">I", crc if crc_ok else crc ^ 1)
def png(name, w, h, uniform, filt=0, sig=b"\x89PNG\r\n\x1a\n", crc_ok=True, cut=0):
    rows = []
    for y in range(h):
        rows.append(b"".join(bytes((40, 90, 160) if uniform else ((x * 7) % 256, (y * 5) % 256, 128))
                             for x in range(w)))
    raw = b""
    prev = bytes(len(rows[0]))
    for r in rows:
        out = bytearray()
        for i, c in enumerate(r):
            a = r[i - 3] if i >= 3 else 0
            b = prev[i]
            cc = prev[i - 3] if i >= 3 else 0
            if filt == 0: p = 0
            elif filt == 1: p = a
            elif filt == 2: p = b
            elif filt == 3: p = (a + b) // 2
            else:
                pa, pb, pc = abs(b - cc), abs(a - cc), abs(a + b - 2 * cc)
                p = a if pa <= pb and pa <= pc else (b if pb <= pc else cc)
            out.append((c - p) % 256)
        raw += bytes([filt]) + bytes(out)
        prev = r
    data = sig + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, 8, 2, 0, 0, 0)) \
        + chunk(b"IDAT", zlib.compress(raw), crc_ok) + chunk(b"IEND", b"")
    if cut: data = data[:-cut]
    open(os.path.join(d, name), "wb").write(data)
for f in range(5):
    png(f"degrade-f{f}.png", 64, 36, False, f)
    png(f"uni-f{f}.png", 64, 36, True, f)   # uni encodé avec filtre : seul un vrai défiltrage le voit
png("petit.png", 16, 9, False)
png("signature.png", 64, 36, False, sig=b"\x89PNX\r\n\x1a\n")
png("crc.png", 64, 36, False, crc_ok=False)
png("tronque.png", 64, 36, False, cut=20)
open(os.path.join(d, "vide.png"), "wb").close()
PY
  attendu() { # attendu <0|1> <fichier> [options…]
    local code=$1 f=$2
    shift 2
    "$v" "$tmp/$f" "$@" >"$tmp/sortie" 2>&1
    local r=$?
    if [ "$code" = 0 ] && [ $r -ne 0 ]; then ko "$f devrait passer : $(cat "$tmp/sortie")"; fi
    if [ "$code" = 1 ] && [ $r -eq 0 ]; then ko "$f devrait échouer ($*)"; fi
    if [ "$code" = 1 ] && ! grep -q "$f" "$tmp/sortie"; then ko "$f : message sans le nom du fichier"; fi
  }
  for f in 0 1 2 3 4; do
    attendu 0 "degrade-f$f.png"
    attendu 1 "uni-f$f.png"
  done
  attendu 0 degrade-f0.png --min-size 64x36
  attendu 1 degrade-f0.png --min-size 65x36
  attendu 1 petit.png --min-size 32x18
  attendu 1 signature.png
  attendu 1 crc.png
  attendu 1 tronque.png
  attendu 1 vide.png
  attendu 1 absent.png
fi

# --- 2. Méthode batch, scène Bootstrap, branchement CI -----------------------------------
python3 -I - <<'PY' || fail=1
import os, re, sys
try:
    import yaml
except ImportError:
    print("ÉCHEC : PyYAML absent (pip install pyyaml)"); sys.exit(1)
errs = []
def ko(m): errs.append(m)

cs = "unity/Assets/Game.Presentation/Editor/Capture.cs"
src = open(cs, encoding="utf-8").read() if os.path.isfile(cs) else ""
if not src: ko(f"{cs} absent")
need = {
    "espace de noms": r"namespace Game\.Presentation\.EditorTools\b",
    "méthode batch Run": r"public static void Run\(\)",
    "méthode CI CaptureThenBuildLinux": r"public static void CaptureThenBuildLinux\(\)",
    "scène Bootstrap": r'"Assets/Scenes/Bootstrap\.unity"',
    "argument -captureScene": r'"-captureScene"',
    "argument -captureOut": r'"-captureOut"',
    "chargement de la scène": r"EditorSceneManager\.OpenScene\(",
    "rendu de caméra": r"\.Render\(\)",
    "export PNG": r"EncodeToPNG\(",
    "refus sans carte graphique (-nographics)": r"GraphicsDeviceType\.Null",
    "code de sortie explicite": r"EditorApplication\.Exit\(",
    "ligne témoin": r'"CAPTURE OK"',
}
for what, pat in need.items():
    if src and not re.search(pat, src): ko(f"{cs} : {what} absent ({pat})")

wf = yaml.safe_load(open(".github/workflows/ci.yml", encoding="utf-8"))
steps = ((wf.get("jobs") or {}).get("unity") or {}).get("steps") or []
b = [s for s in steps if str(s.get("uses", "")).startswith("game-ci/unity-builder@")]
w = (b[0].get("with") or {}) if b else {}
if w.get("buildMethod") != "Game.Presentation.EditorTools.Capture.CaptureThenBuildLinux":
    ko("job unity : buildMethod doit être Capture.CaptureThenBuildLinux (capture puis build)")
cp = str(w.get("customParameters", ""))
m = re.search(r"-captureOut\s+(\S+)", cp)
if "-captureScene Assets/Scenes/Bootstrap.unity" not in cp: ko("job unity : -captureScene Bootstrap absent")
if "-nographics" in cp: ko("job unity : -nographics interdit pour la capture")
if not m:
    ko("job unity : -captureOut absent")
else:
    # Unity tourne dans unity/ : ../build/… = build/… à la racine du dépôt (buildsPath).
    out = os.path.normpath(os.path.join("unity", m.group(1)))
    if not out.startswith(str(w.get("buildsPath", "build")) + os.sep):
        ko(f"job unity : -captureOut {m.group(1)} hors de buildsPath")
    runs = "\n".join(s.get("run", "") for s in steps)
    if not re.search(rf"tools/check-png\.py {re.escape(out)}\b", runs):
        ko(f"job unity : tools/check-png.py {out} absent")
    up = [s for s in steps if str(s.get("uses", "")).startswith("actions/upload-artifact@")]
    if not any(out in str((s.get("with") or {}).get("path", "")) for s in up):
        ko(f"job unity : {out} n'est pas publié (actions/upload-artifact)")
# T-S2-05 : la carte tactique rendue (scène Terrain) est capturée par le même lancement d'éditeur, vérifiée et publiée.
if src:
    for what, pat in {"scène Terrain": r'"Assets/Scenes/Terrain\.unity"', "argument -captureTerrainOut": r'"-captureTerrainOut"',
                      "construction de la carte avant le rendu": r"TerrainDemo\b"}.items():
        if not re.search(pat, src): ko(f"{cs} : {what} absent ({pat})")
t = re.search(r"-captureTerrainOut\s+(\S+)", cp)
if not t:
    ko("job unity : -captureTerrainOut absent")
else:
    tout = os.path.normpath(os.path.join("unity", t.group(1)))
    runs = "\n".join(s.get("run", "") for s in steps)
    if not re.search(rf"tools/check-png\.py {re.escape(tout)}\b", runs):
        ko(f"job unity : tools/check-png.py {tout} absent")
    up = [s for s in steps if str(s.get("uses", "")).startswith("actions/upload-artifact@")]
    if not any(tout in str((s.get("with") or {}).get("path", "")) for s in up):
        ko(f"job unity : {tout} n'est pas publié (actions/upload-artifact)")
if not os.path.isfile("unity/Assets/Game.Presentation/Terrain/TerrainDemo.cs"):
    ko("unity/Assets/Game.Presentation/Terrain/TerrainDemo.cs absent")
# T-S3-07 : la démo de S3 (40 soldats sur la carte, scène Soldiers) est capturée, vérifiée et publiée de même.
if src:
    for what, pat in {"scène Soldiers": r'"Assets/Scenes/Soldiers\.unity"', "argument -captureSoldiersOut": r'"-captureSoldiersOut"',
                      "construction de la démo avant le rendu": r"TacticalDemo\b"}.items():
        if not re.search(pat, src): ko(f"{cs} : {what} absent ({pat})")
t = re.search(r"-captureSoldiersOut\s+(\S+)", cp)
if not t:
    ko("job unity : -captureSoldiersOut absent")
else:
    sout = os.path.normpath(os.path.join("unity", t.group(1)))
    runs = "\n".join(s.get("run", "") for s in steps)
    if not re.search(rf"tools/check-png\.py {re.escape(sout)}\b", runs):
        ko(f"job unity : tools/check-png.py {sout} absent")
    up = [s for s in steps if str(s.get("uses", "")).startswith("actions/upload-artifact@")]
    if not any(sout in str((s.get("with") or {}).get("path", "")) for s in up):
        ko(f"job unity : {sout} n'est pas publié (actions/upload-artifact)")
for e in errs: print("ÉCHEC : " + e)
sys.exit(1 if errs else 0)
PY

if [ $fail -eq 0 ]; then echo "test-capture : OK"; else echo "test-capture : ÉCHEC"; fi
exit $fail
