#!/usr/bin/env bash
# Test d'acceptation T-S0-06 : analyseurs Roslyn des assemblies de simulation.
# Spécification (roadmap, S0) : float, double, System.Random, DateTime.Now, Guid.NewGuid,
# string.GetHashCode et UnityEngine.* sont interdits dans sim/ ; avertissements = erreurs ;
# « un float ajouté dans Core.Sim fait échouer le build ».
# Chaque cas tourne sur une copie du dépôt (répertoire temporaire) : le dépôt n'est jamais modifié.
# Usage : tools/test-analyseurs.sh   (code de sortie 0 = vert)
set -u
root="$(git rev-parse --show-toplevel)" || exit 1
cd "$root" || exit 1
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
fail=0
ko() { echo "ÉCHEC : $*"; fail=1; }
work="$(mktemp -d)"
trap 'rm -rf "$work"' EXIT

copie() { # copie <nom> : fichiers suivis et non ignorés du dépôt, sans .git ni artifacts.
  local dst="$work/$1"
  mkdir -p "$dst"
  git ls-files -z --cached --others --exclude-standard | xargs -0 cp --parents -t "$dst" 2>/dev/null
  echo "$dst"
}
construire() { # construire <copie> <csproj> <journal> : build comme tools/check.
  (cd "$1" && dotnet build "$2" -warnaserror -nologo -v quiet) >"$3" 2>&1
}

# 1. Un float ajouté dans Core.Sim fait échouer le build (test d'acceptation du sprint).
d="$(copie float)"
cat >"$d/sim/Core.Sim/Interdit.cs" <<'EOF'
namespace Core.Sim
{
    public static class Interdit
    {
        public static int Moitie(int a) { float f = a; return (int)(f / 2); }
    }
}
EOF
if construire "$d" sim/Core.Sim/Core.Sim.csproj "$work/float.log"; then
  ko "un float dans Core.Sim n'a pas fait échouer le build"
fi

# 2. Chaque interdit (ticket + chaque ligne de sim/BannedSymbols.txt), un par ligne : le build
#    échoue et nomme chaque ligne fautive.
# Format : <ligne attendue>:<code de diagnostic>. Le stub UnityEngine simule une référence Unity.
d="$(copie interdits)"
cat >"$d/sim/Core.Sim/Interdits.cs" <<'EOF'
namespace Core.Sim.Interdits
{
    public static class Cas
    {
        public static float ChampFloat;
        public static double ChampDouble;
        public static System.Single ChampSingle;
        public static int Litteral() { var x = 1.5f; return (int)x; }
        public static int Racine(int a) { return (int)System.Math.Sqrt(a); }
        public static int Alea() { return new System.Random(1).Next(); }
        public static long Horloge() { return System.DateTime.Now.Ticks; }
        public static object Identifiant() { return System.Guid.NewGuid(); }
        public static int Hash(string s) { return s.GetHashCode(); }
        public static void Moteur() { UnityEngine.Debug.Log(0); }
        public static long Utc() { return System.DateTime.UtcNow.Ticks; }
        public static long Jour() { return System.DateTime.Today.Ticks; }
        public static long Offset() { return System.DateTimeOffset.Now.Ticks; }
        public static long OffsetUtc() { return System.DateTimeOffset.UtcNow.Ticks; }
        public static int Tic() { return System.Environment.TickCount; }
        public static object Chrono() { return System.Diagnostics.Stopwatch.StartNew(); }
        public static int HashCasse(string s) { return s.GetHashCode(System.StringComparison.Ordinal); }
        public static int Signe(int a) { return System.MathF.Sign(a); }
    }
}
namespace UnityEngine { public static class Debug { public static void Log(object o) { } } }
EOF
attendus="5:GSR0001 6:GSR0001 7:GSR0001 8:GSR0001 9:GSR0001 10:RS0030 11:RS0030 12:RS0030 13:RS0030 14:GSR0002
  15:RS0030 16:RS0030 17:RS0030 18:RS0030 19:RS0030 20:RS0030 21:RS0030 22:RS0030"
if construire "$d" sim/Core.Sim/Core.Sim.csproj "$work/interdits.log"; then
  ko "le build avec les interdits a réussi"
fi
for a in $attendus; do
  ligne=${a%%:*} code=${a#*:}
  grep -Eq "Interdits\.cs\($ligne,[0-9]+\): error $code" "$work/interdits.log" ||
    ko "ligne $ligne : erreur $code attendue"
done

# 3. Portée : les assemblies de simulation propres compilent ; les tests (hors sim/) gardent
#    le droit d'utiliser double (comparaisons de mesures, FsCheck).
d="$(copie portee)"
cat >"$d/tests/unit/DoubleAutorise.cs" <<'EOF'
namespace Tests.Unit
{
    public static class DoubleAutorise
    {
        public static double Moitie(double x) { return x / 2.0; }
    }
}
EOF
construire "$d" sim/Sim.sln "$work/portee.log" ||
  { ko "build propre (sim/ sans interdit, double dans tests/) en échec"; grep -E "error" "$work/portee.log" | head -20; }

[ $fail -eq 0 ] && echo "test-analyseurs : OK" || { echo "--- extrait du journal des interdits"; grep -E "error" "$work/interdits.log" | head -20; }
exit $fail
