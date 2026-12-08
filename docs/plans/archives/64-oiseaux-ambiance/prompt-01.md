# Prompt 01 — Socle : données, types et frontière

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-donnees.md](contrat-donnees.md), [contrat-frontiere.md](contrat-frontiere.md), [contrat-comportement.md](contrat-comportement.md), [contrat-rendu.md](contrat-rendu.md).

- D'abord `git merge main` dans le worktree du plan (arbre propre exigé).
- Objectif : tout ce dont la vague 1 a besoin pour compiler, sans comportement :
  - `content/wildlife/species.json` (table complète) ; `Frontend/Wildlife/` : types de définition et `WildlifeData.TryLoad` (AOT, `SceneJson`) ;
  - description de scène : `StageSceneDescription.Birds`, `StageSceneInfo.Birds`, `BirdSpeciesInfo`, remplissage `SessionInfoBuilder`, objet `birds` du JSON de `rg_content_describe_stage` ;
  - `Host/Wildlife/BirdWorld` coquille (API complète, `Evaluate` rend 0) ;
  - `Session/WildlifeTraffic.cs` (types et file), `PhysicsSession` partiel avec `PhysicsSession.Wildlife.cs` (`ConfigureWildlifeTraffic`, propriété, sans alimentation) ;
  - `BirdInstanceView`, `IHostBuffers.Birds` et son `[NativeExport]`, `HostBuffers`, `FrameView.BirdCount`, `Exports.Wildlife.cs`, `rg_host.h`, en-tête régénéré, versions +1 ;
  - constantes `Bird*` de `PresentationConstants` ([contrat-rendu.md](contrat-rendu.md)) ;
  - jonction `wildlife` dans `tools/content/link-content.ps1` (~13) et dossier `wildlife` dans `AdmittedNames` de `FrontiereGodotScenarios.cs` (~10).
- Exceptions transitoires : section du contrat. Les constantes `Bird*` non encore lues : même forme d'exception dans « frontière : constantes de présentation » (`FrontiereConstantesScenarios.cs`), retirée au prompt 10. Client de référence : besoins des nouvelles feuilles.
- Fichiers de départ : `Session/SkidMarks.cs` (~11), `Session/PhysicsSession.cs` (`Reset` ~259, `AdvanceCore` ~353), `Host.Contract/IGameSession.cs` (~107), `Host/HostBuffers.cs`, `Host.Contract/FrameView.cs` (~165), `Host.Contract/SceneInfo.cs` (`StageSceneInfo` ~52), `Frontend/Scene/StageSceneDescription.cs`, `Frontend/Scene/Placement.cs` (lecture de `vegetation.json` ~27), `Host/SessionInfoBuilder.cs` (~69-74), `Host.Native/SceneDescriptionJson.cs` (~121-125), `Host.Native/Exports.cs` (`rg_host_skid_points` ~392), `include/rg_host.h` (~502), `Host.Contract/SceneConstants.cs`, `Host/README.md` « Ajouter un champ à FrameView ».
- Scénarios d'itération : `RG_ONLY=frontière|natif|contrat d'hôte|garde-fous|client de référence|host : frameview|architecture` ; `tools/reference_client/run.ps1`.
- Critère de sortie : ces contrôles verts, build sans `RG*` ni `RS0030`, aucun fichier de production au-delà de 500 lignes.
