# Prompt 04 — Contrat : commandes, réglages, rejeu, contenu, création

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-regles.md](contrat-regles.md), [contrat-inventaire.md](contrat-inventaire.md), [contrat-interfaces.md](contrat-interfaces.md).

- Objectif : déplacer dans `RacingGame.Host.Contract`, par `git mv`, les types `D` restants de `contrat-inventaire.md` (prompt = 04) : commandes (`HostAction`, `FreeCameraCommand`, `ViewerCommand`, `AnchorsCommand`, `ReplayCommand`, `ReplayCommandKind`, `FreeCameraOp`, `HostPointerEvent`), réglages et options en données (`UserSettingsView`, `SimulationSettingsView`, `WeatherSettingsView`, `OptionDescriptor`, `OptionValue`, `OptionKind`, `OptionSetResult`, `OptionSetStatus`), rejeu (`HostReplayPlayback`, `HostReplayVerdict`, `ReplayStatus`), contenu (`VehicleInfo`, `StageInfo`, `StageVisualLocation`, informations de scène et de véhicule), énumérations (`HostEngine`, `HostAudio`, `HostDisplayMode`, `HostRenderQuality`, `HostRenderEffect`, `HostLogLevel`, `HostSurfaceKind`, ...).
- Créer les deux données de création du [contrat-interfaces.md](contrat-interfaces.md) : `HostLaunch` et `SessionStart`, avec les seuls champs que `RacingGameRoot.cs` (~84-110), `WetTrackVerifier.OpenHost` et `NativeHost.BuildOptions` posent aujourd'hui sur `HostOptions` ; leur traduction en `HostOptions` est une méthode de l'hôte (`HostOptionsMapping`), testée par une égalité des champs. `HostOptions` reste dans l'hôte (fabriques de pilotes, types du cœur).
- Même règles que le prompt 03 : fichier mixte coupé sans renommer, logique dans l'hôte, fuites remédiées selon l'inventaire, `Bloqué (décision : …)` sinon. Les dictionnaires, listes et statiques de catalogue restent dans l'hôte et deviendront interfaces aux prompts 07 et 08.
- Aucun changement de comportement, d'ABI ni de version ; aucun scénario ni seuil modifié.
- Fichiers de départ : `src/RacingGame.Host/HostCommands.cs`, `HostOptions.cs`, `HostSettings*.cs`, `HostReplay.cs`, `HostContent.cs`, `Options/OptionTypes.cs`, `Options/OptionEntry.cs`, `SceneInfo.cs`, `VehicleConfigurationInfo.cs`.
- Scénarios d'itération : `RG_ONLY=contrat d'hôte : assemblage|natif :|frameview|équivalence|options|architecture`.
- Critère de sortie : « assemblage » PASS (aucun type de données ne reste dans l'hôte pour un client) ; toute la suite ciblée verte ; types déplacés et champs de `HostLaunch` et `SessionStart` au compte rendu ; commit.
