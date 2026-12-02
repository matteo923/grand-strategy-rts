#!/usr/bin/env python3
"""T-S0-10 : contrôle du registre de licences docs/assets-licences.csv (ADR-006).

Usage : tools/check-licences.py [racine-du-dépôt]     Test : tools/test-licences.sh

Échoue (code 1, une ligne « ÉCHEC : … » par problème) si :
  - un asset du dépôt n'a pas de ligne dans le registre ;
  - le registre est absent, mal formé (en-tête, nombre de champs, champ vide, date non ISO,
    chemin en double ou non normalisé) ou contient une ligne orpheline (chemin absent) ;
  - une ligne n'autorise pas l'usage commercial ou cite une licence refusée par l'ADR-006.

Asset = fichier suivi par Git, ou ajouté et non ignoré, qui est :
  - sous unity/Assets/, sauf le code et les métadonnées Unity (EXCLUS_UNITY) ;
  - ou, ailleurs, d'une extension de média, modèle, police, archive ou géodonnée (EXTENSIONS_ASSET).
Une ligne dont le chemin finit par « / » couvre tout le dossier (pack acheté, jeu de données).
"""
import csv
import datetime
import os
import re
import subprocess
import sys

REGISTRE = "docs/assets-licences.csv"
ENTETE = ["chemin", "source", "licence", "auteur", "date", "usage_commercial"]

EXTENSIONS_ASSET = {
    # images et textures
    ".png", ".jpg", ".jpeg", ".tga", ".tif", ".tiff", ".psd", ".exr", ".hdr", ".bmp", ".gif",
    ".svg", ".webp", ".dds", ".kra", ".xcf",
    # modèles 3D et animations
    ".fbx", ".obj", ".blend", ".gltf", ".glb", ".dae", ".3ds", ".max", ".ma", ".mb", ".usd", ".usdz",
    # audio et vidéo
    ".wav", ".mp3", ".ogg", ".flac", ".aif", ".aiff", ".mp4", ".mov", ".webm", ".bank",
    # polices
    ".ttf", ".otf", ".woff", ".woff2",
    # archives et paquets
    ".zip", ".7z", ".rar", ".unitypackage",
    # géodonnées externes (S28)
    ".shp", ".shx", ".dbf", ".prj", ".gpkg", ".geotiff", ".hgt", ".dem",
}
EXCLUS_UNITY = {".cs", ".asmdef", ".asmref", ".meta", ".unity", ".rsp"}

# ADR-006 : non commercial, usage personnel, partage à l'identique (CC BY-SA, GPL).
LICENCES_REFUSEES = re.compile(
    r"\bNC\b|non[- ]?commerci|usage personnel|personal use|\bSA\b|share[- ]?alike|GPL",
    re.IGNORECASE)


def fichiers(racine):
    sortie = subprocess.run(
        ["git", "-C", racine, "ls-files", "-z", "--cached", "--others", "--exclude-standard"],
        capture_output=True, check=True).stdout.decode("utf-8")
    return sorted({f for f in sortie.split("\0") if f and os.path.isfile(os.path.join(racine, f))})


def est_asset(chemin):
    ext = os.path.splitext(chemin)[1].lower()
    if chemin.startswith("unity/Assets/"):
        return ext not in EXCLUS_UNITY
    return ext in EXTENSIONS_ASSET


def main():
    racine = sys.argv[1] if len(sys.argv) > 1 else subprocess.run(
        ["git", "rev-parse", "--show-toplevel"], capture_output=True, text=True, check=True).stdout.strip()
    erreurs = []
    ko = erreurs.append

    chemin_registre = os.path.join(racine, REGISTRE)
    try:
        with open(chemin_registre, encoding="utf-8", newline="") as f:
            lignes = list(csv.reader(f, strict=True))
    except (OSError, UnicodeDecodeError, csv.Error) as e:
        print(f"ÉCHEC : {REGISTRE} illisible : {e}")
        return 1

    if not lignes or lignes[0] != ENTETE:
        print(f"ÉCHEC : {REGISTRE}:1 : en-tête attendu « {','.join(ENTETE)} »")
        return 1

    tous = fichiers(racine)
    entrees = []  # (chemin, numéro de ligne)
    vus = set()
    for n, ligne in enumerate(lignes[1:], start=2):
        if not ligne:
            continue
        lieu = f"{REGISTRE}:{n}"
        if len(ligne) != len(ENTETE):
            ko(f"{lieu} : {len(ligne)} champs, {len(ENTETE)} attendus")
            continue
        champs = dict(zip(ENTETE, (c.strip() for c in ligne)))
        for nom, valeur in champs.items():
            if not valeur:
                ko(f"{lieu} : champ « {nom} » vide")
        chemin = champs["chemin"]
        if chemin != os.path.normpath(chemin).replace(os.sep, "/") + ("/" if chemin.endswith("/") else "") \
                or chemin.startswith(("/", "../")) or "\\" in chemin:
            ko(f"{lieu} : chemin « {chemin} » non normalisé (relatif à la racine, séparateur « / »)")
        if chemin in vus:
            ko(f"{lieu} : chemin « {chemin} » en double")
        vus.add(chemin)
        try:
            datetime.date.fromisoformat(champs["date"])
        except ValueError:
            ko(f"{lieu} : date « {champs['date']} » invalide (format AAAA-MM-JJ)")
        if champs["usage_commercial"] != "oui":
            ko(f"{lieu} : usage_commercial « {champs['usage_commercial']} » : seul « oui » est admis (ADR-006)")
        if LICENCES_REFUSEES.search(champs["licence"]):
            ko(f"{lieu} : licence « {champs['licence']} » refusée par l'ADR-006 (non commerciale ou partage à l'identique)")
        if chemin:
            couvre = [f for f in tous if f.startswith(chemin)] if chemin.endswith("/") else \
                [f for f in tous if f == chemin]
            if not couvre:
                ko(f"{lieu} : ligne orpheline, « {chemin} » absent du dépôt")
            entrees.append(chemin)

    for f in tous:
        if est_asset(f) and not any(f == e or (e.endswith("/") and f.startswith(e)) for e in entrees):
            ko(f"{f} : asset sans ligne dans {REGISTRE}")

    for e in erreurs:
        print(f"ÉCHEC : {e}")
    if erreurs:
        print(f"check-licences : {len(erreurs)} erreur(s) ; règles : docs/adr/006-*.md")
        return 1
    print(f"check-licences : OK ({len(entrees)} ligne(s), {sum(map(est_asset, tous))} asset(s))")
    return 0


if __name__ == "__main__":
    sys.exit(main())
