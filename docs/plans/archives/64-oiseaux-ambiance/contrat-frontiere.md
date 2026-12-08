# Contrat — session, hôte et frontière

Règles de référence : `docs/ARCHITECTURE.md`, « Règles » (G1-G7) et « Frontière client ». Aucune exception hors celles nommées ici.

## Prélèvement (`RacingGame.Session`)

- `WildlifeCar(Vector3 PositionMeters, Vector3 VelocityMps)` ; `WildlifeCars` : `InlineArray(1 + PhysicsSession.MaxOpponents)`.
- `WildlifeTrafficSample` : `long Attempt`, `long Tick`, `double TimeSeconds`, `byte CarCount`, `WildlifeCars Cars` (joueur à l'indice 0, puis adversaires).
- `WildlifeTrafficQueue` (`Session/WildlifeTraffic.cs`) : SPSC sans verrou comme `SkidMarkQueue` (`Session/SkidMarks.cs`), capacité 256, `TryEnqueue(in)`, `TryDequeue(out)`, `Dropped`.
- `PhysicsSession.ConfigureWildlifeTraffic()` ; `WildlifeTrafficQueue? WildlifeTraffic` : **null tant que non configuré** (aucune mémoire, un seul test de nullité par pas). `PhysicsSession.cs` a 482 lignes : la classe devient `partial`, tout le code des oiseaux va dans `Session/PhysicsSession.Wildlife.cs` ; `PhysicsSession.cs` ne reçoit que les deux appels (fin de `Reset`, fin d'`AdvanceCore`).
- Un échantillon au `Reset` (tick 0) puis quand `tick % (FrequencyHz / 20) == 0`, après adversaires et contacts. 0 allocation. Rien ne revient au solveur.

## Données statiques : description de scène

- Lecture des fichiers (`content/wildlife/species.json`, `content/wildlife/<id>/rig.json`, `content/stages/<id>/wildlife.json`) dans `RacingGame.Frontend/Wildlife/` seul, par `SceneJson` (`Frontend/Scene/SceneJson.cs`) : `WildlifeData.TryLoad(contentRoot, stageId)` rend `BirdWorldDefinition?` (null sans `wildlife.json`). Les types de définition (`BirdSpecies`, `BirdSite`, `BirdGroup`, `SoarArea`, `BirdWorldDefinition`, `BirdRig`) y vivent aussi ; le comportement reste dans `RacingGame.Host/Wildlife/`.
- `StageSceneDescription.Birds` (Frontend) → copie de contrat `StageSceneInfo.Birds` (`Host.Contract/SceneInfo.cs`), remplie par `SessionInfoBuilder` (~69-74) comme `Trackside` : `BirdSceneInfo(IReadOnlyList<BirdSpeciesInfo> Species)`, `BirdSpeciesInfo(string Id, string Model, float ShoulderHalfWidthMeters, float ShoulderHeightMeters, float HalfSpanMeters, float NeckForwardMeters, float NeckHeightMeters, float HeadPitchDownDeg)` ; `Model` = chemin relatif au dossier de contenu (`wildlife/<id>/<id>.glb`), écrit par le Frontend, jamais par un client. L'indice dans `Species` est `BirdInstanceView.Species`. **Liste vide = le client ne charge rien.**
- JSON de `rg_content_describe_stage` (`Host.Native/SceneDescriptionJson.cs`, `Stage()` ~125) : objet `birds` `{"species":[{"id","model","shoulderHalfWidthMeters",…}]}`, champ ajouté au JSON v1 (version inchangée, comme `keychain`). Aucun export `rg_host_bird_species*`.

## Image (`RacingGame.Host.Contract`)

- `BirdInstanceView` (`Host.Contract/BirdInstanceView.cs`, Pack 4, 48 octets, champs seuls : `RG1005`) : `Vector3 Position` (moteur), `Quaternion Orientation` (moteur), `float Scale`, `float FlapPhase01`, `float FlapAmplitude01`, `float Head01`, `byte Species`, `byte Mesh` (0 posé, 1 vol), `byte Lod` (0 ou 1, **décidé par l'hôte**), `byte Reserved`.
- `IHostBuffers.Birds` (`Host.Contract/IGameSession.cs` ~107, `ReadOnlySpan<BirdInstanceView>`, `[NativeExport("rg_host_birds")]`, modèle : `Skid` / `rg_host_skid_points`) ; implémentation `Host/HostBuffers.cs` (`BirdWriteArea`, `CommitBirds(int)`, capacité 256) ; `FrameView.BirdCount` (uint, `Host.Contract/FrameView.cs`).
- Export C : `rg_bird` (en-tête généré), `rg_host_birds(h, dst, capacity)` dans un nouveau `Host.Native/Exports.Wildlife.cs` (`Exports.cs` a 498 lignes), déclaré dans `rg_host.h` (`RG1004`). `FrameView.CurrentVersion` (15 au 2026-12-07) et `RG_API_VERSION` (20) : +1 sur la valeur trouvée (les plans 81 et 82 les incrémentent aussi). `rg_frame_view.h` régénéré (`RG0004`) : `dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`.
- Constantes de rendu partagées : `PresentationConstants` (`Host.Contract/SceneConstants.cs` ~24), liste dans [contrat-rendu.md](contrat-rendu.md) ; lues par les deux clients (« frontière : constantes de présentation », `FrontiereConstantesScenarios.cs`).

## Publication

`Host/Wildlife/BirdPublisher.cs` : `IFramePublisher` (`Host/Presentation/IFramePublisher.cs`), inscrit dans `BuildFramePublishers` (`GameHost.Tick.cs` ~21-26) **après** `CameraDirector`. Par image : vider la file, `BirdWorld.Step` par échantillon, `Evaluate` au temps simulé présenté (celui qu'utilise `OpponentPublisher`), point de vue = position caméra de l'image ramenée en repère physique par `context.Coordinates` ; si `FrameContext` ne la porte pas, lui ajouter `ViewerMeters` (repère physique). Le publieur choisit `Lod` ([contrat-rendu.md](contrat-rendu.md)), écarte les oiseaux hors portée, écrit `BirdWriteArea`, `CommitBirds`, `BirdCount`. Changement d'essai : `BirdWorld.Reset`.

Pluie au temps de l'échantillon : `100 × WeatherTimeline.Evaluate(t).Intensity` (`Physics/Weather/WeatherTimeline.cs` ~43, source de `WeatherSourcesOfFrame`, `GameHost.Tick.cs` ~33). Vent : `WindModel.Evaluate(t).VelocityMps` (`Physics/Weather/WindModel.cs` ~32, ISO 8855, m/s), le même modèle que `WeatherPublisher` (~109-125).

## Désactivation totale

Densité `None` ou circuit sans `wildlife.json` : pas de `BirdWorld` ni de `BirdPublisher` inscrit, pas de `ConfigureWildlifeTraffic`, aucun tampon d'oiseaux alloué (capacité 0), `StageSceneInfo.Birds.Species` vide, `BirdCount` 0 ; le client ne crée aucun nœud, ne charge aucun modèle, n'appelle rien par image au-delà d'un test.

## Option

`HostBirdDensity { None, Few, Normal }` et `WildlifeSettingsView(HostBirdDensity Birds)` dans `Host.Contract.Launcher/HostSettingsViews.cs` (modèle : `WeatherSettingsView` ~16) ; `HostSettings.Wildlife` (`Host/HostSettings.cs`, modèle `Weather` ~52), défaut `Normal`, persisté ; `OptionEntry` `wildlife.birds` dans `Host/Options/OptionCatalog.Wildlife.cs`, libellé « Oiseaux », choix « Aucun (performance) », « Peu », « Normal », `OptionApply.NextStart`, `InRequest = true` ; champ dans `SessionRequest` (`Host/Session/SessionRequest.cs`). Rien dans `Host.Contract` : aucun client de jeu ne lit l'option.

## Exceptions transitoires

`BirdCount` et les feuilles de `BirdInstanceView` dans `ReadElsewhere` (`FrontiereClientScenarios.cs` ~256) et `UnrealNotRead` (`FrontiereUnrealScenarios.cs` ~44), raison commençant par `[plan 64-oiseaux-ambiance]` (exigé par `ContratHoteScenarios`), posées au prompt 01, retirées au prompt 10. Client de référence : chaque nouvelle feuille rattachée à un besoin dans `tools/reference_client/rg_reference_client.py` (`--verifier-besoins`), sans exemption.

## Orientation et temps

Orientation construite en repère physique (corps X avant, Y gauche, Z haut) puis convertie par `context.Coordinates`, comme celle des adversaires (`OpponentPublisher`) ; aucune conversion écrite à la main. L'hôte évalue les poses au temps simulé présenté.
