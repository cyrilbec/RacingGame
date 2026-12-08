# Prompt 17 — Revue

Modèle : Sonnet, thinking high

- Objectif : relire `git diff main...HEAD` (hors `content/` et fichiers générés) : signes (ISO 8855, `LateralMeters` positif à gauche), unités, déterminisme (aucune horloge, aucun ordre de dictionnaire, instantané figé), allocations dans le pas, frontière client (aucune règle dans Godot ni Unreal), fichiers de plus de 500 lignes, docs de `src/RacingGame.AI/README.md` et `src/RacingGame.Host/README.md` cohérentes avec le code.
- Corriger les erreurs simples ; signaler les autres dans le compte rendu. Ne modifier ni les scénarios ni leurs seuils.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1` puis ses fragments.
- Critère de sortie : liste des constats (corrigés / signalés), scénarios ciblés verts.
