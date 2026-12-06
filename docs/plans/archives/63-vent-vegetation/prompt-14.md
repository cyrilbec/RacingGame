# Prompt 14 — Revue

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-vent.md](contrat-vent.md), [contrat-publication.md](contrat-publication.md), [contrat-shader.md](contrat-shader.md), [contrat-souffle.md](contrat-souffle.md).

- Objectif : relire `git diff main...HEAD` ; corriger ou signaler les erreurs de signe, d'unité et de repère (ISO, Godot, Unreal en cm), les allocations par pas ou par image, les écarts aux contrats.
- Points à vérifier : vent identique pour physique, nuages et végétation ; air sans `Wind` identique au bit ; effet coupé sans coût de boucle.
- Scénarios et seuils intouchables.
- Scénarios d'itération : `./tools/rg-only-from-diff.ps1` si correction.
- Critère de sortie : compte rendu des défauts corrigés et restants.
