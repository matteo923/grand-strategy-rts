#!/usr/bin/env bash
# Test d'acceptation T-S0-04 : intégration continue (GitHub Actions, trois jobs, budget 10 min)
# et validateur de données. Vérification statique : l'exécution réelle se lit sur GitHub.
# Usage : tools/check-ci.sh   (code de sortie 0 = vert ; nécessite python3 + PyYAML)
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
fail=0
ko() { echo "ÉCHEC : $*"; fail=1; }

# --- 1. Workflow : structure, budget, commandes -------------------------------------------
python3 -I - <<'PY' || fail=1
import os, re, sys
try:
    import yaml
except ImportError:
    print("ÉCHEC : PyYAML absent (pip install pyyaml)"); sys.exit(1)

errs = []
def ko(m): errs.append(m)

wf_path = ".github/workflows/ci.yml"
if not os.path.isfile(wf_path):
    print(f"ÉCHEC : {wf_path} absent"); sys.exit(1)
wf = yaml.safe_load(open(wf_path, encoding="utf-8"))
on = wf.get(True, wf.get("on")) or {}   # PyYAML lit la clé `on` comme le booléen True
for ev in ("push", "pull_request"):
    if ev not in on: ko(f"déclencheur manquant : {ev}")

jobs = wf.get("jobs") or {}
if sorted(jobs) != ["donnees", "dotnet", "hash", "hash-comparaison", "unity"]:
    ko(f"jobs attendus dotnet, donnees, unity, hash, hash-comparaison (T-S1-12) ; trouvés {sorted(jobs)}")

# Budget : les jobs tournent en parallèle ; chacun est coupé à 10 min au plus.
for name, job in jobs.items():
    t = job.get("timeout-minutes")
    if not isinstance(t, int) or not 0 < t <= 10:
        ko(f"job {name} : timeout-minutes doit être un entier dans ]0, 10] (trouvé {t!r})")

def steps(name): return (jobs.get(name) or {}).get("steps") or []
def runs(name): return "\n".join(s.get("run", "") for s in steps(name))
def uses(name): return [s for s in steps(name) if "uses" in s]

for name in jobs:
    for s in uses(name):
        u = s["uses"]
        if not re.fullmatch(r"[\w.-]+/[\w./-]+@(v\d+(\.\d+)*|[0-9a-f]{40})", u):
            ko(f"job {name} : action non épinglée à une version : {u}")

# Job .NET : SDK 8, tools/check (T-S0-05 : build -warnaserror, tests, déterminisme…).
r = runs("dotnet")
if not any(s["uses"].startswith("actions/setup-dotnet@") and
           str((s.get("with") or {}).get("dotnet-version", "")).startswith("8.")
           for s in uses("dotnet")):
    ko("job dotnet : actions/setup-dotnet avec dotnet-version 8.x absent")
if not re.search(r"^tools/check$", r, re.M): ko("job dotnet : `tools/check` absent")
if not any(s["uses"].startswith("actions/checkout@") and (s.get("with") or {}).get("fetch-depth") == 0
           for s in uses("dotnet")):
    ko("job dotnet : checkout sans fetch-depth: 0 (check-tree a besoin de main et de l'historique)")
b = open("tools/check", encoding="utf-8").read() if os.path.isfile("tools/check") else ""
if not re.search(r'dotnet build "\$sln" -warnaserror', b): ko("tools/check : build -warnaserror absent")
if not re.search(r'dotnet test "\$sln"', b): ko("tools/check : dotnet test absent")

# T-S1-12 : matrice Windows + Linux du harnais de déterminisme, puis comparaison des deux sorties.
h = jobs.get("hash") or {}
oses = ((h.get("strategy") or {}).get("matrix") or {}).get("os") or []
if not ("ubuntu-latest" in oses and "windows-latest" in oses):
    ko(f"job hash : matrice os sans ubuntu-latest et windows-latest (trouvé {oses!r})")
if h.get("runs-on") != "${{ matrix.os }}": ko("job hash : runs-on doit valoir ${{ matrix.os }}")
if "tools/determinisme.sh" not in runs("hash"): ko("job hash : `tools/determinisme.sh` absent")
if not any(s["uses"].startswith("actions/upload-artifact@") for s in uses("hash")): ko("job hash : sortie non publiée")
c = jobs.get("hash-comparaison") or {}
if c.get("needs") not in ("hash", ["hash"]): ko("job hash-comparaison : needs: hash attendu")
if not any(s["uses"].startswith("actions/download-artifact@") for s in uses("hash-comparaison")):
    ko("job hash-comparaison : sorties des systèmes non téléchargées")
if not re.search(r"diff \S*Linux\S* \S*Windows", runs("hash-comparaison")): ko("job hash-comparaison : diff Linux / Windows absent")

# Job données : validateur + contrôles du dépôt.
r = runs("donnees")
for cmd in ("tools/validate-data.py data", "tools/check-ci.sh", "tools/check-claude-md.sh",
            "tools/check-licences.py", "tools/test-licences.sh"):
    if cmd not in r: ko(f"job donnees : `{cmd}` absent")

# Job Unity : GameCI, version = ProjectVersion.txt, build Linux lancé en mode fumée.
pv = "unity/ProjectSettings/ProjectVersion.txt"
version = None
if os.path.isfile(pv):
    m = re.search(r"^m_EditorVersion: (6000\.\d+\.\d+f\d+)\s*$", open(pv, encoding="utf-8").read(), re.M)
    version = m.group(1) if m else None
if not version: ko(f"{pv} absent ou sans m_EditorVersion 6000.x")
builder = [s for s in uses("unity") if s["uses"].startswith("game-ci/unity-builder@")]
if len(builder) != 1:
    ko("job unity : une étape game-ci/unity-builder attendue")
else:
    w = builder[0].get("with") or {}
    if w.get("projectPath") != "unity": ko("job unity : projectPath doit valoir unity")
    if w.get("targetPlatform") != "StandaloneLinux64": ko("job unity : targetPlatform StandaloneLinux64 attendu")
    img = str(w.get("customImage", ""))
    if version and not img.startswith(f"unityci/editor:ubuntu-{version}-"):
        ko(f"job unity : customImage {img!r} ne correspond pas à {version}")
    bm = str(w.get("buildMethod", ""))
    cls, _, meth = bm.rpartition(".")
    ns, _, cname = cls.rpartition(".")
    found = False
    for root, _, files in os.walk("unity/Assets"):
        for f in files:
            if f == cname + ".cs":
                src = open(os.path.join(root, f), encoding="utf-8").read()
                found = (f"namespace {ns}" in src and f"static void {meth}(" in src)
    if not found: ko(f"job unity : buildMethod {bm!r} introuvable dans unity/Assets")
if "-ci-smoke" not in runs("unity"): ko("job unity : le build n'est pas lancé (-ci-smoke)")

# Projet Unity : le package de simulation est monté.
mf = "unity/Packages/manifest.json"
if not os.path.isfile(mf) or '"com.grandstrategyrts.sim": "file:../../sim"' not in open(mf, encoding="utf-8").read():
    ko(f"{mf} : dépendance file:../../sim absente")
smoke = False
for root, _, files in os.walk("unity/Assets"):
    for f in files:
        if f.endswith(".cs") and "-ci-smoke" in open(os.path.join(root, f), encoding="utf-8").read():
            smoke = True
if not smoke: ko("unity/Assets : aucun script ne gère -ci-smoke")

for e in errs: print("ÉCHEC : " + e)
sys.exit(1 if errs else 0)
PY

# --- 2. Validateur de données : cas fonctionnels ------------------------------------------
v=tools/validate-data.py
if [ ! -x "$v" ]; then
  ko "$v absent ou non exécutable"
else
  tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
  mkdir -p "$tmp/ok/base" "$tmp/syntaxe" "$tmp/doublon" "$tmp/bom"
  printf '{\n  "id": "unit.ger.test",\n  "n": 1\n}\n' > "$tmp/ok/base/a.json"
  printf '{\n  "id": "x",\n  "n": 1,\n}\n' > "$tmp/syntaxe/b.json"
  printf '{\n  "id": "x",\n  "id": "y"\n}\n' > "$tmp/doublon/c.json"
  printf '\xef\xbb\xbf{}\n' > "$tmp/bom/d.json"
  "$v" "$tmp/ok" >/dev/null || ko "validate-data refuse un JSON valide"
  out=$("$v" "$tmp/syntaxe" 2>&1) && ko "validate-data accepte une virgule finale"
  [[ "$out" =~ b\.json:[34]: ]] || ko "validate-data : message sans fichier:ligne ($out)"
  out=$("$v" "$tmp/doublon" 2>&1) && ko "validate-data accepte une clé dupliquée"
  [[ "$out" == *"c.json:"*"id"* ]] || ko "validate-data : clé dupliquée mal signalée ($out)"
  "$v" "$tmp/bom" >/dev/null 2>&1 && ko "validate-data accepte un BOM UTF-8"
  "$v" data >/dev/null || ko "validate-data refuse data/ du dépôt"
fi

[ $fail -eq 0 ] && echo "check-ci : OK"
exit $fail
