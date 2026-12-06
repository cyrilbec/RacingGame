# Prompt 21 — Intégration de la vague 1

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-parallele.md](contrat-parallele.md), [contrat-outils.md](contrat-outils.md), [contrat-budget.md](contrat-budget.md).

- Objectif : assembler la vague 1. Fusionner les `fragments/` dans leurs fichiers cibles, les supprimer.
- Dans l'ordre : `dotnet build src/clients/RacingGame.Client.Godot` ; chaîne `build-trackside.ps1 -Stage long_beach` deux fois (mêmes octets) ; préparation Godot et import du contrat ; recaler la seule ligne `stage:long_beach` du scénario `json`.
- Contrôles : `RG_ONLY=dents :|json|frontière|architecture`, `verify_trackside.gd`, `verify_ribbons.gd`, `verify_wet_track.gd`, `verify_stage_materials.gd`, `verify-vegetation.ps1`, tests Python ; écarts d'emprise p95 < 0,15 m.
- Corriger les erreurs d'intégration (deux essais par cause) ; une famille qui ne passe pas : la retirer et le dire. Commit de tout ce qui reste non commité par la vague 1.
- Critère de sortie : contrôles verts ou écarts nommés ; instances et triangles retirés dans « Acquis ».
