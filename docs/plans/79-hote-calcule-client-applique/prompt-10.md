# Prompt 10 — Fin de IPresentationServices

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-scission.md](contrat-scission.md).

- Objectif : supprimer `IPresentationServices`, ses interfaces et `PresentationServices` ; conversions de repère dans `src/clients/RacingGame.Client.Godot/CoordinateConverter.cs` ; plus aucune ligne `[plan 79-…]` dans `src/garde-fous-dettes.txt` ; chaque membre du contrat des clients porte `[NativeExport]`.
- Une dette qui ne peut pas disparaître : `Bloqué (contrat : …)`, jamais une nouvelle étiquette.
- Scénarios d'itération : `RG_ONLY=l'hôte calcule|garde-fous|contrat d'hôte|architecture` ; build de la solution et `tools/unreal/build.ps1`.
- Critère de sortie : tous les scénarios du prompt 02 verts.
