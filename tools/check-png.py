#!/usr/bin/env python3
"""T-S0-11 : vérifie qu'une capture automatique est un PNG exploitable.

Contrôles : signature, chunks complets avec CRC, IHDR (8 bits, sans entrelacement), IDAT
décompressé et défiltré, taille minimale facultative, image non uniforme (une capture
toute noire ou d'une seule couleur trahit un rendu raté).
Usage : tools/check-png.py <fichier.png> [--min-size LxH]   (code 0 = valide)
Test d'acceptation : tools/test-capture.sh
"""
import argparse
import struct
import sys
import zlib

SIGNATURE = b"\x89PNG\r\n\x1a\n"
CANAUX = {0: 1, 2: 3, 4: 2, 6: 4}  # type de couleur -> canaux (palette 3 non prise en charge)


class Invalide(Exception):
    pass


def chunks(data):
    if data[:8] != SIGNATURE:
        raise Invalide("signature PNG absente")
    pos = 8
    while pos < len(data):
        if pos + 8 > len(data):
            raise Invalide("en-tête de chunk tronqué")
        n, typ = struct.unpack(">I4s", data[pos:pos + 8])
        corps = data[pos + 8:pos + 8 + n]
        if len(corps) != n or pos + 12 + n > len(data):
            raise Invalide(f"chunk {typ!r} tronqué")
        (crc,) = struct.unpack(">I", data[pos + 8 + n:pos + 12 + n])
        if zlib.crc32(typ + corps) & 0xFFFFFFFF != crc:
            raise Invalide(f"CRC invalide pour {typ!r}")
        yield typ, corps
        if typ == b"IEND":
            return
        pos += 12 + n
    raise Invalide("IEND absent")


def paeth(a, b, c):
    p = a + b - c
    pa, pb, pc = abs(p - a), abs(p - b), abs(p - c)
    return a if pa <= pb and pa <= pc else (b if pb <= pc else c)


def pixels(data):
    """Renvoie (largeur, hauteur, lignes défiltrées)."""
    ihdr, idat = None, b""
    for typ, corps in chunks(data):
        if typ == b"IHDR":
            ihdr = corps
        elif typ == b"IDAT":
            idat += corps
    if ihdr is None or len(ihdr) != 13:
        raise Invalide("IHDR absent ou invalide")
    w, h, prof, couleur, _, _, entrelace = struct.unpack(">IIBBBBB", ihdr)
    if w == 0 or h == 0:
        raise Invalide("dimensions nulles")
    if prof != 8 or couleur not in CANAUX or entrelace != 0:
        raise Invalide(f"format non pris en charge (profondeur {prof}, couleur {couleur}, entrelacement {entrelace})")
    try:
        brut = zlib.decompress(idat)
    except zlib.error as e:
        raise Invalide(f"IDAT illisible ({e})")
    bpp = CANAUX[couleur]
    pas = w * bpp
    if len(brut) != h * (pas + 1):
        raise Invalide(f"IDAT de {len(brut)} octets au lieu de {h * (pas + 1)}")
    lignes, prec = [], bytearray(pas)
    for y in range(h):
        filtre, ligne = brut[y * (pas + 1)], bytearray(brut[y * (pas + 1) + 1:(y + 1) * (pas + 1)])
        for i in range(pas):
            a = ligne[i - bpp] if i >= bpp else 0
            b = prec[i]
            c = prec[i - bpp] if i >= bpp else 0
            if filtre == 0:
                p = 0
            elif filtre == 1:
                p = a
            elif filtre == 2:
                p = b
            elif filtre == 3:
                p = (a + b) // 2
            elif filtre == 4:
                p = paeth(a, b, c)
            else:
                raise Invalide(f"filtre de ligne inconnu {filtre} (ligne {y})")
            ligne[i] = (ligne[i] + p) & 0xFF
        lignes.append(bytes(ligne))
        prec = ligne
    return w, h, bpp, lignes


def verifier(chemin, min_w, min_h):
    try:
        with open(chemin, "rb") as f:
            data = f.read()
    except OSError as e:
        raise Invalide(f"illisible ({e.strerror})")
    w, h, bpp, lignes = pixels(data)
    if w < min_w or h < min_h:
        raise Invalide(f"{w}x{h} plus petit que {min_w}x{min_h}")
    premier = lignes[0][:bpp]
    if all(ligne == premier * w for ligne in lignes):
        raise Invalide(f"image uniforme ({w}x{h}, couleur {premier.hex()}) : rendu raté ?")
    return w, h


def main():
    p = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    p.add_argument("png")
    p.add_argument("--min-size", default="1x1", help="taille minimale LxH (défaut 1x1)")
    a = p.parse_args()
    try:
        min_w, min_h = (int(x) for x in a.min_size.lower().split("x"))
    except ValueError:
        p.error("--min-size attend LxH, par exemple 1280x720")
    try:
        w, h = verifier(a.png, min_w, min_h)
    except Invalide as e:
        print(f"{a.png} : ÉCHEC : {e}")
        return 1
    print(f"{a.png} : PNG valide {w}x{h}, non uniforme")
    return 0


if __name__ == "__main__":
    sys.exit(main())
