# Prompt 01 — Export natif du repère de route

Modèle : Sonnet, thinking medium (hôte natif, scénarios headless, client C++).

Contrats à lire : [contrat-export.md](contrat-export.md).

- Objectif : ajouter l'export `rg_host_road_frame` à la DLL de l'hôte et le lier dans le client Unreal. Aucun comportement existant ne change ; la DLL passe de 17 à 18 exports.
- Ordre : écrire d'abord le scénario « natif : repère de route » (il échoue), puis l'export.
- Fichiers de départ :
  - `src/RacingGame.Host.Native/Exports.cs` : modèle `rg_host_render_quality` (l.~230-235), `Resolve` (l.~245-256) ; erreurs par `ExportErrors.Fail`.
  - `src/RacingGame.Host.Native/include/rg_host.h` : déclarations l.~125-138.
  - `src/RacingGame.Host/SessionInfo.cs` : `StageInfo.RoadFrameAt`, `RoadFrameInfo` (l.~27-42).
  - `src/RacingGame.Physics.Headless/NativeHostScenarios.Api2.cs` : `RequireSeventeenExports` (l.~117-131, passer à 18) ; inscription des scénarios « natif » dans `Program.cs` (l.~371-382).
  - `tools/native/publish-host.ps1` : liste des exports attendus (l.~7-12).
  - `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostApi.h` (l.~21-36) et `.cpp` (liaison l.~40-64, déchargement l.~87-90), `RacingHostSubsystem.h` et `.cpp`.
- Documentation : remplacer « 17 exports » par « 18 exports » et citer le nouvel export dans `docs/portage-moteur.md` (l.~195) et `src/RacingGame.Host/README.md` (l.~97) ; ajouter le scénario à la liste de `src/RacingGame.Physics.Headless/README.md` (l.~11).
- Scénarios d'itération : `RG_ONLY="natif"`. Puis `./tools/native/publish-host.ps1`, `./tools/unreal/build.ps1`, `./tools/unreal/test.ps1`.
- Critère de sortie : tous les scénarios « natif » passent ; `publish-host.ps1` rend 0 avec 18 exports ; build et tests Unreal rendent 0.
- Ne pas modifier les seuils des scénarios existants ; un seuil faux = `Bloqué (échec : …)`.
