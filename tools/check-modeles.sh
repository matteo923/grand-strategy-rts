#!/usr/bin/env bash
# Test d'acceptation T-S0-09 : gabarits de ticket, de note de session et de HANDOFF.md.
# Usage : tools/check-modeles.sh   (code de sortie 0 = vert)
# Vérifie :
#  1. docs/modeles/ contient les gabarits ; ticket, handoff, termine et claude-md sont la copie
#     conforme des annexes A, C, D et E du chapitre 18 de la roadmap ;
#  2. le gabarit de note de session a son titre et ses sections ;
#  3. HANDOFF.md suit le gabarit de l'annexe C (titre daté, sections dans l'ordre) ;
#  4. chaque note de docs/journal/ suit le gabarit de note de session (nom daté, titre, sections).
set -u
cd "$(git rev-parse --show-toplevel)" || exit 1
python3 - <<'PY'
import os, re, sys

fail = False
def ko(msg):
    global fail
    print(f"ÉCHEC : {msg}")
    fail = True

def lire(chemin):
    try:
        return open(chemin, encoding="utf-8").read()
    except OSError:
        ko(f"{chemin} absent")
        return None

def annexe(texte, lettre):
    """Corps de « ### Annexe <lettre> » jusqu'à l'annexe ou au chapitre suivant, blancs de bord retirés."""
    m = re.search(rf"^### Annexe {lettre} [^\n]*\n(.*?)(?=^### |^## \d|\Z)", texte, re.M | re.S)
    return m.group(1).strip("\n") if m else None

def bloc_text(texte):
    """Premier bloc ```text … ``` d'un texte."""
    m = re.search(r"^```text\n(.*?)^```$", texte or "", re.M | re.S)
    return m.group(1) if m else None

def sections(texte):
    return re.findall(r"^## .*$", texte or "", re.M)

def dans_l_ordre(attendues, trouvees):
    i = 0
    for t in trouvees:
        if i < len(attendues) and t == attendues[i]:
            i += 1
    return attendues[i:]

M = "docs/modeles"
roadmap = lire("docs/design/roadmap.md") or ""

# 1. Copies conformes des annexes A, C, D, E
for lettre, nom in (("A", "ticket"), ("C", "handoff"), ("D", "termine"), ("E", "claude-md")):
    chemin = f"{M}/{nom}.md"
    g = lire(chemin)
    corps = annexe(roadmap, lettre)
    if corps is None:
        ko(f"roadmap : annexe {lettre} introuvable"); continue
    if g is None:
        continue
    if not re.search(rf"[Aa]nnexe {lettre}\b", g.split("\n", 1)[0]) or "roadmap.md" not in g:
        ko(f"{chemin} : la première ligne doit citer l'annexe {lettre} et le fichier roadmap.md")
    if lettre == "D":
        if corps not in g:
            ko(f"{chemin} : n'est pas la copie conforme de l'annexe D")
    else:
        attendu, trouve = bloc_text(corps), bloc_text(g)
        if attendu is None:
            ko(f"roadmap : annexe {lettre} sans bloc ```text")
        elif trouve != attendu:
            ko(f"{chemin} : le bloc ```text n'est pas la copie conforme de l'annexe {lettre}")

# 2. Gabarit de note de session
TITRE_NOTE = re.compile(r"^# Note de session : \d{4}-\d{2}-\d{2}, T-S\d+-\d+ \S")
SECTIONS_NOTE = ["## Contexte", "## Plan (5 lignes)", "## Fait", "## Décisions à valider",
                 "## Pièges rencontrés", "## Mesures", "## Suite"]
note = lire(f"{M}/note-de-session.md")
gabarit_note = bloc_text(note)
if note is not None:
    if gabarit_note is None:
        ko(f"{M}/note-de-session.md : bloc ```text du gabarit absent")
    else:
        premiere = gabarit_note.split("\n", 1)[0]
        if not premiere.startswith("# Note de session : <AAAA-MM-JJ>, T-Sxx-nn <"):
            ko(f"{M}/note-de-session.md : titre du gabarit « {premiere} » inattendu")
        manque = dans_l_ordre(SECTIONS_NOTE, sections(gabarit_note))
        if manque:
            ko(f"{M}/note-de-session.md : sections absentes ou dans le désordre : {manque}")
    if "docs/journal/" not in note:
        ko(f"{M}/note-de-session.md : doit dire où ranger les notes (docs/journal/)")

# 3. HANDOFF.md conforme à l'annexe C
h = lire("HANDOFF.md")
gabarit_h = bloc_text(annexe(roadmap, "C") or "")
if h is not None and gabarit_h is not None:
    if not re.match(r"# HANDOFF : état au \d{4}-\d{2}-\d{2}, sprint S\d+\b", h):
        ko("HANDOFF.md : première ligne attendue « # HANDOFF : état au AAAA-MM-JJ, sprint Sxx »")
    manque = dans_l_ordre(sections(gabarit_h), sections(h))
    if manque:
        ko(f"HANDOFF.md : sections de l'annexe C absentes ou dans le désordre : {manque}")

# 4. Notes de session existantes
J = "docs/journal"
for nom in sorted(os.listdir(J)) if os.path.isdir(J) else []:
    if nom in ("README.md", ".gitkeep"):
        continue
    chemin = f"{J}/{nom}"
    if not re.fullmatch(r"\d{4}-\d{2}-\d{2}-t-s\d+-\d+(-[a-z0-9-]+)?\.md", nom):
        ko(f"{chemin} : nom attendu AAAA-MM-JJ-t-sxx-nn[-suffixe].md"); continue
    t = lire(chemin) or ""
    if not TITRE_NOTE.match(t):
        ko(f"{chemin} : première ligne attendue « # Note de session : AAAA-MM-JJ, T-Sxx-nn titre »")
    elif t[len("# Note de session : "):][:10] != nom[:10]:
        ko(f"{chemin} : la date du titre diffère de celle du nom de fichier")
    manque = dans_l_ordre(SECTIONS_NOTE, sections(t))
    if manque:
        ko(f"{chemin} : sections absentes ou dans le désordre : {manque}")

if fail:
    sys.exit(1)
print("check-modeles : OK")
PY
