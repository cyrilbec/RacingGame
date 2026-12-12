# Prompt 06 — Mesure finale et banc temps réel

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-mesure-texture.md](contrat-mesure-texture.md).

- Objectif et périmètre : mesurer, sans rien modifier dans `src/` ni `content/`.
  1. `RG_ONLY="texture FFB"` : relever le rapport des quatre voitures et le comparer à « Acquis » du prompt 02 avec les critères C′ du contrat (`H` ≥ 3 pour l'IndyCar ; `HF_sous` ≤ 1,2 × sa valeur après A, pour chaque voiture ; `R98`, `MzRatio` et `Lache*` toujours dans leurs bandes).
  2. Banc obligatoire (le coût du pas a changé) : `--ffb-benchmark cpu` et `--ffb-benchmark realtime` à 1 000 et 2 000 Hz ; signaler tout `AVERT` de cadence, et le confirmer au repos (`docs/regles-agents.md`, section « Validation »).
- Fichiers de départ : `src/RacingGame.Physics.Headless/README.md` (commandes du banc).
- Un critère C′ non tenu n'est pas un échec du prompt : le consigner tel quel (la suite est l'option B de la fiche de cadrage). Un `AVERT` de cadence confirmé au repos est un `Bloqué (échec : …)`.
- Scénarios d'itération : `RG_ONLY="texture FFB"` ; pas de suite complète ici.
- Critère de sortie : tableau avant / après par voiture et résultats du banc.
- Acquis à proposer : valeurs finales par voiture, critères C′ tenus ou non, coût moyen et p99 du lot à 2 000 Hz.
