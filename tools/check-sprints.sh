#!/usr/bin/env bash
# Briefs de sprint (docs/sprints/Sxx.md) : la section du sprint dans la roadmap est recopiée à
# l'identique entre deux marqueurs, les sections propres au brief sont présentes, et le tableau
# de statut liste chaque ticket T-Sxx-nn de la roadmap une fois, avec un statut admis.
# Usage : tools/check-sprints.sh [fichier…]   (défaut : docs/sprints/S*.md ; code 0 = vert)
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
python3 -I - "$@" <<'PY'
import glob, re, sys

ROADMAP = "docs/design/roadmap.md"
SECTIONS = ["## Roadmap (copie conforme)", "## Héritage des sprints précédents",
            "## À décider par l'humain", "## Statut des tickets"]
STATUTS = {"à faire", "en cours", "fait"}
DEBUT, FIN = "<!-- debut-roadmap -->", "<!-- fin-roadmap -->"

roadmap = open(ROADMAP, encoding="utf-8").read().split("\n")
errs = []

def section(num):
    """Section « ### Sxx — … » de la roadmap, jusqu'au titre suivant de niveau 2 ou 3 (exclu)."""
    for i, l in enumerate(roadmap):
        if re.match(rf"### S{num} — ", l):
            j = i + 1
            while j < len(roadmap) and not re.match(r"#{2,3} ", roadmap[j]):
                j += 1
            return "\n".join(roadmap[i:j]).strip("\n")
    return None

fichiers = sys.argv[1:] or sorted(glob.glob("docs/sprints/S*.md"))
for f in fichiers:
    def ko(m): errs.append(f"{f} : {m}")
    m = re.fullmatch(r"(?:.*/)?S(\d+)\.md", f)
    if not m:
        ko("nom attendu Sxx.md"); continue
    num = str(int(m.group(1)))
    try:
        txt = open(f, encoding="utf-8").read()
    except OSError as e:
        ko(f"illisible ({e.strerror})"); continue
    lignes = txt.split("\n")
    if not re.match(rf"# Sprint S{num} — \S", lignes[0]):
        ko(f"titre attendu « # Sprint S{num} — <nom> »")
    pos = [txt.find(s + "\n") for s in SECTIONS]
    for s, p in zip(SECTIONS, pos):
        if p < 0: ko(f"section manquante : {s}")
    if all(p >= 0 for p in pos) and pos != sorted(pos):
        ko("sections dans le désordre")
    ref = section(num)
    if ref is None:
        ko(f"section « ### S{num} — » introuvable dans {ROADMAP}"); continue
    if txt.count(DEBUT) != 1 or txt.count(FIN) != 1:
        ko(f"marqueurs {DEBUT} / {FIN} attendus une fois chacun")
    else:
        copie = txt.split(DEBUT, 1)[1].split(FIN, 1)[0].strip("\n")
        if copie != ref:
            a, b = copie.split("\n"), ref.split("\n")
            n = next((i for i in range(min(len(a), len(b))) if a[i] != b[i]), min(len(a), len(b)))
            ko(f"copie de la roadmap différente à sa ligne {n + 1}")
    attendus = sorted(set(re.findall(rf"\*\*(T-S{num}-\d\d) ", ref)))
    if "## Statut des tickets\n" in txt:
        tableau = txt.split("## Statut des tickets\n", 1)[1].split("\n## ", 1)[0]
        vus = []
        for l in tableau.split("\n"):
            c = [x.strip() for x in l.strip().strip("|").split("|")]
            if len(c) >= 2 and re.fullmatch(r"T-S\d+-\d\d", c[0]):
                vus.append(c[0])
                if c[1] not in STATUTS:
                    ko(f"{c[0]} : statut « {c[1]} » hors de {sorted(STATUTS)}")
        if sorted(vus) != attendus:
            ko(f"tickets du tableau {sorted(vus)} ≠ roadmap {attendus}")
if not fichiers: errs.append("aucun brief dans docs/sprints/")
for e in errs: print("ÉCHEC : " + e)
print("check-sprints : " + ("ÉCHEC" if errs else f"OK ({len(fichiers)} brief(s))"))
sys.exit(1 if errs else 0)
PY
