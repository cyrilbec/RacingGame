# Prompt 11 — Revue

Modèle : Sonnet, thinking high

- Objectif : relire `git diff main...HEAD` hors `content/` : signes et unités (ISO 8855, `n` et `curvature` + à gauche, `bank`, `slope`), cohérence des équations Python avec `contrat-modele.md`, mises à l'échelle, déterminisme C# (ordre fixe, aucune horloge dans le résultat), 0 allocation dans `GetCommand`, ancien mode inchangé, aucun appel Python depuis la suite.
- Corriger les erreurs simples ; signaler les autres. Ne modifier ni les scénarios ni leurs seuils.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1` puis ses fragments ; `pytest tools/ai/optimal_lap`.
- Critère de sortie : liste des constats (corrigés / signalés), tout vert.
