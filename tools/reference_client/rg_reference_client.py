"""Client de reference : joue le jeu par l'API C seule (en-tetes rg_*.h et DLL), sans fichier du jeu."""
import argparse
import os
import sys

RACINE = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
INCLUDE = os.path.join(RACINE, "src", "RacingGame.Host.Native", "include")
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import rg_binding  # noqa: E402


def liaison(dll):
    b = rg_binding.Binding.open(dll, INCLUDE)
    ecarts = b.verifier_tailles()
    for e in ecarts:
        print("ECART " + e)
    n = len(b.entetes.tailles) + len(b.entetes.offsets)
    print("liaison : %d tailles et offsets verifies, %d exports, %d ecart(s)" % (n, len(b.entetes.exports), len(ecarts)))
    return 1 if ecarts else 0


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--dll", required=True)
    ap.add_argument("--sortie")
    ap.add_argument("--liaison", action="store_true")
    a = ap.parse_args()
    if a.liaison:
        return liaison(a.dll)
    return 0


if __name__ == "__main__":
    sys.exit(main())
