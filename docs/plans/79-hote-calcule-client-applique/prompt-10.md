# Prompt 10 — Fin de IPresentationServices

Modèle : Sonnet, thinking medium (exports natifs de tous les membres restants du contrat des clients)

Contrats à lire : [contrat-decisions.md](contrat-decisions.md), [contrat-scission.md](contrat-scission.md).

- Objectif : supprimer `IPresentationServices`, ses interfaces et `PresentationServices` ; conversions de repère dans `src/clients/RacingGame.Client.Godot/CoordinateConverter.cs` ; plus aucune ligne `[plan 79-…]` dans `src/garde-fous-dettes.txt` ; chaque membre du contrat des clients porte `[NativeExport]`.
- Compris : les membres sans export hors présentation (`IGameSession`, `IHostCommands`, `IContentSource`, `IHostUserData`, `IHostServices`, tampons) et les lignes du lot 10 de la section « Dettes constatées au plan 78 ».
- Une dette qui ne peut pas disparaître : `Bloqué (contrat : …)`, jamais une nouvelle étiquette.
- Scénarios d'itération : `RG_ONLY=l'hôte calcule|garde-fous|contrat d'hôte|architecture` ; build de la solution et `tools/unreal/build.ps1`.
- Critère de sortie : tous les scénarios du prompt 02 verts.
