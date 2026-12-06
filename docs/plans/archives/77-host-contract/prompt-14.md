# Prompt 14 — Adaptateur natif : scission et racine NativeAOT

Modèle : Sonnet, thinking high (NativeAOT : exports d'une bibliothèque référencée, initialiseur de module)

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-preuves.md](contrat-preuves.md), [contrat-inventaire.md](contrat-inventaire.md).

- Objectif : `RacingGame.Host.Native` (exports `rg_*`, blocs `SessionInfoBlock`, `VehicleVisualBlock`, `RoadOverlayBlock`, structures `Rg*`, `ExportErrors`) ne référence que le contrat ; `NativeHost.cs` ne construit plus `GameHost` : il reçoit un `IHostFactory` par `NativeHostFactory.Install` (interne, une seule fois) et manipule `IGameSession`. Plus aucun `RacingGame.Frontend` ni type de l'hôte dans ses sources.
- Racine : nouveau `src/RacingGame.Composition.Native/` (références Contract, Host, Host.Native ; `PublishAot`, `NativeLib` Shared, `AllowUnsafeBlocks`, mêmes `WarningsAsErrors` IL que l'actuel csproj de l'adaptateur ; `TrimmerRootAssembly` sur `RacingGame.Host.Native` pour garder les 34 exports) ; un `[ModuleInitializer]` installe `HostComposer`. `BuildOptions` (dossier utilisateur, choix de partie) devient `HostLaunch` et `SessionStart` côté adaptateur, traduits par l'hôte.
- Interfaces manquantes à l'adaptateur (`HostSceneDescriptions`, `HostDiagnostics`, `HostTextureFormat`, `HostPaths` d'après l'inventaire) : les ajouter au contrat et les faire implémenter une seule fois par l'hôte, sans logique dans le contrat. Le hook d'essai `NativeHost.Injection` (retouche d'options, horloge) devient une fabrique décorée fournie par le harnais ; `InternalsVisibleTo` du harnais conservé, aucun autre.
- `tools/native/publish-host.ps1` publie la racine, copie le résultat en `artifacts/native/bin/RacingGame.Host.Native.dll` (nom et chemin inchangés), contrôle les 34 exports ; mettre à jour `build-bench.ps1`, `run-bench.ps1`, `tools/native/README.md`. Écrire `tools/native/smoke-host.py` (`python -I`, `ctypes` sur `rg_host.h` : `rg_api_version`, `rg_host_create` non nul, 10 `rg_host_tick`, `rg_host_destroy`, code 0) ; Python ou MSVC absent = échec.
- Pas d'export nouveau, pas de version, `rg_frame_view.h` régénéré identique (`--write-native-header`, diff vide). Si l'initialiseur ne s'exécute pas dans la DLL : `Bloqué (décision : initialisation de la fabrique)`, question ouverte Q2.
- Ajouter « contrat d'hôte : adaptateur natif » (références, jetons, 34 exports par réflexion sur `UnmanagedCallersOnly`). Aucun scénario `natif :` ni seuil modifié (hors `Graph`).
- Scénarios d'itération : `RG_ONLY=natif :|contrat d'hôte|frameview|architecture`. Puis publication, fumée, `./tools/unreal/build.ps1` (Unreal absent : `AVERT`).
- Critère de sortie : « références » et « jetons » PASS pour tous les projets ; DLL et fumée verts ; commit.
