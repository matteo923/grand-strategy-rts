#!/usr/bin/env python3
"""T-S1-13 : bancs d'essai de la simulation.

Joue chaque scénario fixe de tests/perf/scenarios.json avec `Tools.Headless bench` (N parties dans le même processus,
meilleure durée par tick retenue) et compare au fichier de référence de la machine, tests/perf/baseline.<machine>.json.
Échec (code 1) si un scénario est plus lent que la référence de plus de `tolerance_percent` (10 %), si son hash a
changé (le scénario ne mesure plus la même simulation : mettre la référence à jour) ou si la référence est incomplète.
Sans référence pour la machine courante, les mesures sont affichées et la comparaison sautée : une durée ne se compare
qu'à une durée de la même machine.

Usage : tools/perf.py [--update] [--dir tests/perf] [--machine ID]
  --update   réécrit la référence de la machine avec les mesures (après un gain voulu, ou pour une machine nouvelle).
  HEADLESS=<commande> remplace Tools.Headless (test : tools/test-perf.sh).
"""
import argparse
import datetime
import json
import os
import platform
import re
import subprocess
import sys

DLL = "artifacts/bin/Tools.Headless/debug/Tools.Headless.dll"


class PerfError(Exception):
    pass


def cpu_model():
    cpu = platform.processor()
    try:
        with open("/proc/cpuinfo", encoding="utf-8") as f:
            cpu = next((l.split(":", 1)[1].strip() for l in f if l.startswith("model name")), cpu)
    except OSError:
        pass
    return cpu


def machine_id():
    """<système>-<architecture>-<processeur>-<n>c, par exemple linux-x64-intel-r-xeon-r-processor-2-10ghz-4c."""
    arch = {"x86_64": "x64", "amd64": "x64", "aarch64": "arm64"}.get(platform.machine().lower(), platform.machine().lower())
    cpu = re.sub("[^a-z0-9]+", "-", cpu_model().lower()).strip("-")[:48].strip("-") or "inconnu"
    return f"{platform.system().lower()}-{arch}-{cpu}-{os.cpu_count()}c"


def load_json(path):
    try:
        with open(path, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError) as e:
        raise PerfError(f"{path} : {e}")


def entier(v, quoi):
    if not isinstance(v, int) or isinstance(v, bool) or v < 0:
        raise PerfError(f"{quoi} : entier positif attendu, lu {v!r}")
    return v


def load_scenarios(path):
    s = load_json(path)
    try:
        tol = entier(s["tolerance_percent"], f"{path} : tolerance_percent")
        scen = [{k: x[k] for k in ("id", "seed", "entities", "ticks", "repeat")} for x in s["scenarios"]]
    except (KeyError, TypeError) as e:
        raise PerfError(f"{path} : structure invalide ({e})")
    ids = [x["id"] for x in scen]
    if not scen or len(set(ids)) != len(ids):
        raise PerfError(f"{path} : scénarios absents ou identifiants en double")
    for x in scen:
        for k in ("seed", "entities", "ticks", "repeat"):
            entier(x[k], f"{path} : {x['id']}.{k}")
    return tol, sorted(scen, key=lambda x: x["id"])


def load_baseline(path, ids):
    b = load_json(path)
    try:
        ref = {m["id"]: (entier(m["ns_per_tick"], f"{path} : {m['id']}"), m["hash"]) for m in b["measurements"]}
    except (KeyError, TypeError) as e:
        raise PerfError(f"{path} : structure invalide ({e})")
    if len(ref) != len(b["measurements"]):
        raise PerfError(f"{path} : scénario en double")
    manquants, inconnus = sorted(set(ids) - set(ref)), sorted(set(ref) - set(ids))
    if manquants or inconnus:
        raise PerfError(f"{path} : référence périmée (absents : {manquants}, inconnus : {inconnus}) ; tools/perf.py --update")
    return ref


def bench(x):
    cmd = [os.environ["HEADLESS"]] if os.environ.get("HEADLESS") else ["dotnet", DLL]
    if not os.environ.get("HEADLESS") and not os.path.isfile(DLL):
        raise PerfError(f"{DLL} absent (dotnet build sim/Sim.sln)")
    args = ["bench", "--seed", str(x["seed"]), "--entities", str(x["entities"]), "--ticks", str(x["ticks"]),
            "--repeat", str(x["repeat"])]
    p = subprocess.run(cmd + args, capture_output=True, text=True, encoding="utf-8")
    try:
        out = json.loads(p.stdout)
        ns, h = out["ns_per_tick"], out["hash"]
    except (ValueError, KeyError, TypeError):
        ns = h = None
    if p.returncode != 0 or not isinstance(ns, int) or not isinstance(h, str):
        raise PerfError(f"{x['id']} : bench en échec (code {p.returncode}) : {p.stdout.strip()} {p.stderr.strip()}")
    return ns, h


def main():
    ap = argparse.ArgumentParser(description="Bancs d'essai (T-S1-13)")
    ap.add_argument("--dir", default="tests/perf")
    ap.add_argument("--machine", default=None)
    ap.add_argument("--update", action="store_true")
    a = ap.parse_args()
    machine = a.machine or machine_id()
    ref_path = os.path.join(a.dir, f"baseline.{machine}.json")
    try:
        tol, scen = load_scenarios(os.path.join(a.dir, "scenarios.json"))
        ref = None
        if not a.update and os.path.exists(ref_path):
            ref = load_baseline(ref_path, [x["id"] for x in scen])
        mesures, regressions = [], 0
        for x in scen:
            ns, h = bench(x)
            mesures.append({"id": x["id"], "hash": h, "ns_per_tick": ns})
            ligne = f"perf {x['id']} : {ns} ns/tick"
            if ref is not None:
                r_ns, r_h = ref[x["id"]]
                ecart = (ns - r_ns) * 100 / max(1, r_ns)
                ligne += f", référence {r_ns} ({ecart:+.1f} %, tolérance {tol} %)"
                if h != r_h:
                    ligne += f" : HASH CHANGÉ ({h}, référence {r_h}) ; tools/perf.py --update si c'est voulu"
                    regressions += 1
                elif ns * 100 > r_ns * (100 + tol):
                    ligne += " : RÉGRESSION"
                    regressions += 1
                else:
                    ligne += " : OK"
            print(ligne)
    except PerfError as e:
        print(f"perf : ÉCHEC : {e}")
        return 1
    if a.update:
        doc = {"machine": machine, "cpu": cpu_model(), "date": datetime.date.today().isoformat(),
               "measurements": mesures}
        with open(ref_path, "w", encoding="utf-8", newline="\n") as f:
            json.dump(doc, f, ensure_ascii=False, indent=2)
            f.write("\n")
        print(f"perf : référence écrite : {ref_path}")
        return 0
    if ref is None:
        print(f"perf : aucune référence pour la machine {machine} : comparaison sautée (tools/perf.py --update pour la créer)")
        return 0
    if regressions:
        print(f"perf : ÉCHEC : {regressions} scénario(s) en régression de plus de {tol} % ou au hash changé")
        return 1
    print(f"perf : OK ({len(scen)} scénarios, machine {machine})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
