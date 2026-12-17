# Prompt 04 — Planning de rafraîchissement et constante de petit décor

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-planning.md](contrat-planning.md), [contrat-preuves.md](contrat-preuves.md).

- Objectif : l'hôte publie `FrameView.RenderSchedule` (rétroviseurs et sonde) et la constante `SmallSceneryMeters` ; chaque client lit le bloc. Le comportement visible ne change pas.
- Fichiers de départ : `src/RacingGame.Host.Contract/FrameView.cs` (`FrameView`, `CurrentVersion`), `src/RacingGame.Host.Contract/FrameView.Season.cs` (modèle d'un bloc), `src/RacingGame.Host/Features/HostFeatures.cs` (`All`, `CreateSeasons`), `src/RacingGame.Host/LampsPublisher.cs` (modèle de module), `src/RacingGame.Host/SceneRules.cs`, `src/RacingGame.Host.Contract/SceneConstants.cs`, `src/RacingGame.Harness/ClientRegistry.cs` (`NotRead`), `src/RacingGame.Host.Native/include/rg_host.h`, `src/clients/RacingGame.Client.Godot/RacingGameRoot.cs` (`SeasonLook.Present`), `src/clients/RacingGame.Client.Godot/Vehicle/VehicleView.Cockpit.cs` (`UpdateBodyProbe`), `src/clients/RacingGame.Client.Godot/Assembly/RenderQualitySettings.cs` (`BodyProbeInterval`), `src/clients/RacingGame.Client.Godot/Track/StageMaterials.Scenery.cs` (`SmallSceneryMeters`), `src/clients/RacingGame.Client.Unreal/Source/RacingGame/RacingHostSubsystem.cpp`, `src/RacingGame.Host/README.md` (« Ajouter un champ à FrameView »), `docs/contrat-client.md`.
- Écrire d'abord les tests des preuves 4 et 5 (noms exacts du contrat ; le second dans la collection `Allocations`), les voir échouer, puis implémenter `RenderScheduleFeature` d'après les formules du contrat.
- Suivre la procédure « Ajouter un champ à FrameView » : version 26, entrée de `HostFeatures.All` (le « scénario » du registre = nom du test d'alternance), écriture non nulle dans les sessions factices, régénération de `rg_frame_view.h` par `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`, ligne de version à jour dans le README de l'hôte et `docs/contrat-client.md`.
- Godot : `Assembly/RenderScheduleState.cs` (propriétés statiques, `Present`), appel dans `RacingGameRoot` ; `UpdateBodyProbe` redessine quand `RenderScheduleState.ProbeDue` est vrai (le compteur `_bodyProbeFrame` et `BodyProbeInterval` disparaissent ; le reste de la sonde ne change pas). `GodotBodyReflectionRefresh` rejoint `AppliedByHost` (`RenderSettingTable`) ; retirer son `case` de `RenderSettingsApply`.
- Unreal : `RacingRenderSchedule.h/.cpp`, appel là où `RacingHostSubsystem.cpp` lit la vue ; entrée `NotRead` du contrat.
- Constante : `SceneRules`, `SceneConstants`, `RG_SMALL_SCENERY_METERS`, lecture par Godot (constante locale supprimée).
- `RenderScheduleFeature` vit dans le tick de présentation, pas dans le pas physique ; le contrôle de budget des modules suffit. Boucle temps réel ou pas physique touché : banc obligatoire.
- Contrôle : `./tools/test.ps1 -Palier unit,architecture`, sans compilation Unreal. Preuves 4 à 7.
