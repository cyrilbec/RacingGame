# Prompt 07 — Garde-fou du vocabulaire, dettes supprimées

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-vocabulaire.md](contrat-vocabulaire.md).

- Objectif : `tools/unreal/check-boundary.ps1` compare `HANDLERS` aux énumérations de `rg_vocab.py` (et `rg_vocab.py` au générateur) et échoue sur un écart ; l'import vérifie la même chose à son ouverture ; `NON_APPLIQUES` et `log_non_appliques` supprimés ; `src/garde-fous-dettes.txt` vide puis supprimé, avec sa lecture par l'analyseur, la cible G1 et le scénario G7 (qui exige désormais son absence) ; cas du scénario « garde-fous » ajouté : un type d'énumération sans gestionnaire fait échouer `check-boundary.ps1`.
- Scénarios d'itération : `RG_ONLY=vocabulaire|garde-fous` ; `tools/unreal/build.ps1`.
- Critère de sortie : tous les scénarios du prompt 01 et « garde-fous » verts.
