# Contrat — contrat des clients et contrat du launcher

Lu par les prompts 03, 04, 05, 10.

- Nouveau projet `src/RacingGame.Host.Contract.Launcher` (catégorie « contrat du launcher » dans `src/ProjectGraph.props` : référence le contrat ; référencé par le launcher, la composition et l'hôte, jamais par Godot, Probe ni `Host.Native`).
- Y passent : `ILauncherServices`, `ILauncherUserData`, `ILauncherSession`, `IOptionCatalog`, `IHostControls`, `IHostMenuOptions`, `IHostCatalog`, `IHostSettings`, `IHostReplays`, et leurs données (`EngineLaunchSettings`, `HostActionInfo`, `HostBindingSlot`, `HostDevice`, `HostFfbOutput`, `HostCaptureState`, `HostControlsResult`, `OptionDescriptor`, `OptionState`, `OptionValue`, `OptionSetResult`, `VehicleOption`, `StageOption`, `StageVisualLocation`, `HostReplayPlayback`, vues de réglages).
- `IHostFactory` se scinde : `IHostFactory` (clients : `Open`, `Descriptions`, `Startup`) et `ILauncherFactory` (launcher : `Launcher`, `Settings`, `Catalog`, `Replays`, `UserData`).
- Reste aux clients, sous `IHostStartup` : `ResolveContentRoot`, `OpenDiskContent`, `LoadSessionRequest` (équivalent natif `rg_session_resolve` et options de création).
- La parité G3 (`RG1003`) ne s'applique qu'au contrat des clients ; les dettes `RG1003` du contrat du launcher disparaissent avec le déplacement.
- G2 : le contrat du launcher n'est pas visible des clients (G1 refuse la référence).
