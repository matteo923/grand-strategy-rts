#!/usr/bin/env python3
"""Validation minimale des données (T-S0-04), en attendant `validate-data` de Tools.Headless (T-S1-08).

Pour chaque fichier *.json sous les dossiers donnés : UTF-8 sans BOM, JSON strict (pas de virgule
finale, pas de NaN), aucune clé dupliquée dans un objet. Messages au format `fichier:ligne: erreur`.
Usage : tools/validate-data.py [dossier ...]   (défaut : data ; code de sortie 0 = vert)
"""
import json
import os
import sys


class DuplicateKey(ValueError):
    pass


def _no_duplicates(pairs):
    seen = set()
    for key, _ in pairs:
        if key in seen:
            raise DuplicateKey(key)
        seen.add(key)
    return dict(pairs)


def _reject_constant(name):
    raise ValueError(f"constante non standard : {name}")


def _key_line(text, key):
    """Ligne de la deuxième occurrence de la clé (approximation suffisante pour un message)."""
    needle = json.dumps(key, ensure_ascii=False) + ":"
    hits = [i for i, line in enumerate(text.splitlines(), 1) if needle in line.replace(" :", ":")]
    return hits[1] if len(hits) > 1 else (hits[0] if hits else 1)


def check_file(path):
    raw = open(path, "rb").read()
    if raw.startswith(b"\xef\xbb\xbf"):
        return [f"{path}:1: BOM UTF-8 interdit"]
    try:
        text = raw.decode("utf-8")
    except UnicodeDecodeError as e:
        line = raw[: e.start].count(b"\n") + 1
        return [f"{path}:{line}: encodage non UTF-8"]
    try:
        json.loads(text, object_pairs_hook=_no_duplicates, parse_constant=_reject_constant)
    except DuplicateKey as e:
        return [f"{path}:{_key_line(text, e.args[0])}: clé dupliquée \"{e.args[0]}\""]
    except json.JSONDecodeError as e:
        return [f"{path}:{e.lineno}: JSON invalide : {e.msg}"]
    except ValueError as e:
        return [f"{path}:1: {e}"]
    return []


def main(roots):
    errors, count = [], 0
    for root in roots:
        if not os.path.isdir(root):
            errors.append(f"{root}:1: dossier introuvable")
            continue
        for dirpath, dirnames, filenames in os.walk(root):
            dirnames.sort()
            for name in sorted(filenames):
                if name.endswith(".json"):
                    count += 1
                    errors += check_file(os.path.join(dirpath, name))
    for e in errors:
        print(e, file=sys.stderr)
    print(f"validate-data : {count} fichier(s), {len(errors)} erreur(s)")
    return 1 if errors else 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:] or ["data"]))
