# Contrat — complément de contrat natif (FrameView 13, API C 17)

Lu par les prompts 05, 11 et 12. Ajouts purement additifs, en fin de structure ; aucun champ existant ne change de place ni de sens. `RG_API_VERSION` 16 → 17 (version prise par le prompt 11 ; le plan 76 passera à 18), `FrameView.CurrentVersion` 12 → 13, exports 32 → 33. Zéro allocation par `Tick`.

| Ajout | Disposition | Source |
|---|---|---|
| Export `int32_t rg_host_set_tire_geometry(rg_host* h, int32_t wheel, float outer_radius_m, float rim_radius_m, float half_width_m)` | `wheel` 0 à 3 (ordre de `rg_tyres_view`) ; rayons et demi-largeur finis et > 0, sinon `RG_E_ARGUMENT` ; effet à l'image suivante | `GameHost.SetTireGeometry` (`Host/GameHost.Tick.cs` 53), `TyresPublisher.SetGeometry` (~20) ; sans appel, `view.tyres.shapes[i].enabled` reste à 0 |
| `TireShapeView.RimRadiusMeters` (`rim_radius_meters`), après `GroundDepthPositiveMeters` | `rg_tire_shape_view` 188 → 192 octets, décalage 188 | `TyresPublisher.Write` (~65-91), `geometry.RimRadius` ; sert à `TireDeformation` (rho <= Rb) |
| `KeychainView.LengthMeters` (`length_meters`), après `Squash` | `rg_keychain_view` 32 → 36 octets, décalage 32 | `KeychainPendulumDynamics.LengthMeters` (~134), longueur de ficelle qui donne le mou (`Slackness`) ; 0 sans peluche |
| `rg_ffb_sample` étendu | 24 → 56 octets, mêmes six flottants en tête (décalages 0-20), puis : `float measured_torque_nm` (24, NaN sans mesure), `float age_seconds` (28), `int64_t attempt` (32), `int64_t missed_samples` (40), `uint8_t saturated` (48), `uint8_t status` (49), 6 octets réservés à 0 | `HostFfbPoint` (`Host/HostInput.cs` 59) : `MeasuredTorqueNm`, `Attempt`, `MissedSamples`, `Saturated`, `Status` ; `age_seconds` = (horodatage de l'appel - `Timestamp`) / `Stopwatch.Frequency`, l'horodatage de l'appel pris une fois pour tout l'appel |

- `rg_ffb_sample` : miroir C# `RgFfbSample` (`Host.Native/RgFfbSample.cs`), copie `Exports.Ffb.cs`, structure déclarée à la main dans `rg_host.h` (~162, `static_assert` ~240 et ~248). Ordre des échantillons : du plus ancien au plus récent, comme `HostBuffers.FfbTelemetry`. `status` : valeurs de `ForceFeedbackStatus`, libellés de `ForceFeedbackRuntime.Describe`.
- Lecture côté client, mêmes règles qu'ailleurs : Godot lit déjà `HostFfbPoint` en entier (`FfbTelemetryHud.cs` 80-140, `ForceFeedbackGraph.cs` 39-95), donc rien à rebrancher pour le FFB ; Godot lit `RimRadiusMeters` à la place de `meters.RimRadius` (`VehicleTireDeformation.cs` ~296) ; `Keychain.LengthMeters` n'a pas de lecteur Godot avant le plan 73 : exception transitoire « transitoire : plan 73 (Godot à rebrancher sur la vue commune) » dans `FrontiereClientScenarios.cs` (~368), à ne jamais ajouter seul : l'autorisation explicite de l'utilisateur se demande avant de lancer le prompt 11 ; sans elle, le prompt 11 s'arrête à `Bloqué (autorisation : exception transitoire Keychain.LengthMeters)`, tout le reste étant fait.
- Scénarios (fichier `src/RacingGame.Physics.Headless/FrontiereContratNatifScenarios.cs`, écrit avant le remplissage, intouchable ensuite) : « natif : télémétrie FFB complète », « natif : géométrie des pneus », « natif : longueur du porte-clés ».

## Complément du prompt 14 : description du véhicule

Champs ajoutés à la racine du JSON de `rg_content_describe_vehicle` (version 1 inchangée, ni `RG_API_VERSION` ni `FrameView.CurrentVersion` touchés) : `keychain` {`enabled`, `model`} et `tireDeformation` {`enabled`, `tireMeshes` {`frontLeft`, `frontRight`, `rearLeft`, `rearRight`}}, sources `visual.keychain` et `visual.tireDeformation`. Chemins de pneus relatifs au groupe de roue ; modèle relatif au dossier de la voiture. Pivot du marqueur « Keychain » : entrée de `nodes` (`Keychain` ou `Asset/Keychain`). Lu par le prompt 05 (`rg_scene.tire_meshes`, `rg_scene.keychain`).

## Complément du prompt 06 : carte des bas-côtés (hôte)

Publiée par l'hôte (`VergePublisher`, `Host/Presentation`), sans changer `RG_API_VERSION` ni `FrameView.CurrentVersion` : `rg_host_copy_road_texture` accepte les kinds 4 (R8 512², distance au bitume et aux vibreurs, 5 m sur 255, fenêtre de 128 m, 0 octet sans carte) et 5 (12 octets : float origine X, float origine Z, uint32 révision, 0 = pas de carte). Triangles : asphalte et vibreurs de la physique, mêmes filtres que Godot (pente, arête courte) ; uniquement pour `grass.style` = 2 (`GrassLayout.ReadStyle`). Fenêtre recentrée à 28 m du centre, construite hors du fil principal. Le client Godot garde son calcul local (`VergeField`) jusqu'au plan 76.

## Reste à publier (plan 76, API 18, FrameView 14)

Ces deux ajouts changent la taille de structures figées par des assertions (interdit hors version) ; ils ne sont pas faits ici.
- Billes et débris : l'hôte doit publier les instances (pavés de 8 m, positions et teintes) calculées avec `ScatterHash` et l'index des triangles de la superposition ; Unreal ne fait que les instancier. Aujourd'hui seul Godot les calcule (`RoadScatter.cs`).
- Dégâts des adversaires : `OpponentState` ne porte pas `VehiclePresentation.Damage` ; l'ajouter (poids de zone, roues cassées, aileron) puis l'étendre dans `rg_opponent_extra_view`, lu par `ARacingOpponentPawn` avec `FRacingCarDamage`.
