# Contrat — session, hôte et frontière

## Prélèvement (`RacingGame.Session`)

- `WildlifeCar(Vector3 PositionMeters, Vector3 VelocityMps)` ; `WildlifeCars` : `InlineArray(1 + PhysicsSession.MaxOpponents)`.
- `WildlifeTrafficSample` : `long Attempt`, `long Tick`, `double TimeSeconds`, `byte CarCount`, `WildlifeCars Cars` (joueur à l'indice 0, puis adversaires).
- `WildlifeTrafficQueue` : SPSC sans verrou comme `SkidMarkQueue`, capacité 256, `TryEnqueue(in)`, `TryDequeue(out)`, `Dropped`.
- `PhysicsSession.ConfigureWildlifeTraffic()` ; `WildlifeTrafficQueue? WildlifeTraffic` : **null tant que non configuré** (aucune mémoire, un seul test de nullité par pas).
- Un échantillon au `Reset` (tick 0) puis quand `tick % (FrequencyHz / 20) == 0`, après adversaires et contacts. 0 allocation. Rien ne revient au solveur.

## Types de l'hôte (`RacingGame.Host`, dossier `Wildlife/`)

- `HostBirdDensity { None, Few, Normal }`.
- `BirdInstanceView` (Pack 4, 48 octets) : `Vector3 Position` (moteur), `Quaternion Orientation` (moteur), `float Scale`, `float FlapPhase01`, `float FlapAmplitude01`, `float Head01`, `byte Species`, `byte Mesh` (0 posé, 1 vol), `ushort Reserved`.
- `HostBuffers.Birds` (`ReadOnlySpan<BirdInstanceView>`, capacité 256), `BirdWriteArea`, `CommitBirds(int)` ; `FrameView.BirdCount` (uint).
- `SessionInfo.BirdSpecies` : `IReadOnlyList<BirdSpeciesInfo>` (`string Id`) ; l'indice est `BirdInstanceView.Species`. **Vide = le client ne charge rien.**
- Export C : `rg_bird`, `rg_host_birds(h, dst, capacity)` (modèle : `rg_host_skid_points`), `rg_host_bird_species_count(h)`, `rg_host_bird_species(h, index, buffer, capacity)`. `FrameView.CurrentVersion` et `RG_API_VERSION` : +1 sur la valeur trouvée ; en-tête régénéré (`dotnet run --project src/RacingGame.HeaderGenerator -c Release -- --write`).

## Désactivation totale

Densité `None` ou circuit sans `wildlife.json` : pas de `BirdWorld`, pas de `ConfigureWildlifeTraffic`, aucun tampon d'oiseaux alloué (capacité 0), `BirdSpecies` vide, `BirdCount` 0 ; le client ne crée aucun nœud, ne charge aucun modèle, n'appelle rien par image au-delà d'un test.

## Option

`HostSettings.Wildlife` (`WildlifeSettingsView(HostBirdDensity Birds)`, défaut `Normal`), persisté ; `OptionEntry` `wildlife.birds`, libellé « Oiseaux », choix « Aucun (performance) », « Peu », « Normal », `OptionApply.NextStart`, `InRequest = true`.

## Orientation et temps

Orientation construite en repère physique (corps X avant, Y gauche, Z haut) puis convertie comme celle des adversaires (`OpponentPublisher`). L'hôte évalue les poses au temps simulé présenté ; point de vue : position de la caméra ramenée en repère physique.
