# Prompt 05 — Exports de description (API C version 15)

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-natif-scene.md](contrat-natif-scene.md).

- Préalable : `git rebase <branche de campagne>` (le plan 68 y a intégré la v14). Si `RG_API_VERSION` vaut encore 13 sur cette branche, s'arrêter : `Bloqué (dépendance : plan 68 non intégré)`.
- Objectif : exports `rg_content_describe_stage`, `rg_content_describe_vehicle`, `rg_content_free` ; contexte JSON généré ; `driver_eye` et `steering_pivot` en fin de `rg_vehicle_visual_info` ; version 15 ; scénario « natif : description de scène ».
- Fichiers de départ : `src/RacingGame.Host.Native/Exports.cs` (motif d'un export et `ExportErrors.Fail`, export de session ~134-148), `VehicleVisualBlock.cs` (~76-81), `include/rg_host.h` (~15), `src/RacingGame.Physics.Headless/NativeHostScenarios.cs` et `NativeHostScenarios.Api2.cs` (~588), `Program.cs` (scénarios « natif : » ~412-430), `tools/native/publish-host.ps1` (nombre d'exports contrôlé), `tools/native/` (source de `rg_bench`, pour le repli `--describe-stage`).
- Aucune allocation ajoutée dans `rg_host_tick`.
- Scénarios d'itération : `RG_ONLY=natif :|frontière : surface|architecture` ; puis `./tools/native/publish-host.ps1` et `./tools/native/run-bench.ps1`.
- Critère de sortie : « natif : » tous verts, DLL publiée avec les nouveaux exports, empreinte AOT égale à celle du JIT.
