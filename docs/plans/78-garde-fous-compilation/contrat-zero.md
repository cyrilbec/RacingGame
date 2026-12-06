# Contrat — vider `ZeroAllowed`

Lu par les prompts 06 et 07. Fichiers : `src/RacingGame.Physics.Headless/FrontiereClientScenarios.cs` (`Script()` l.211-230, `Run()` l.232-288, `Play()` et son cache `_played`, `VerifyFields` l.291-316, `NonZero` l.454, `ZeroAllowed` l.353-384) ; client `src/clients/RacingGame.Client.Probe/ProbeClient.cs`.

## Règle

- Un champ est « écrit » s'il est non nul dans au moins une image d'au moins une session factice. Plusieurs sessions sont permises : `Play()` devient `Play(ProbeScript script)` avec un cache par script ; chaque script crée son `GameHost` comme `VerifyOpponents` (l.57-192) : `DriverOverride`, dossier temporaire.
- Un état se provoque par l'entrée du pilote, les commandes du client, les réglages de session ou un contenu de test (`src/RacingGame.Physics.Headless/` sous un dossier `testdata/`, jamais dans `content/`). Pas d'écriture directe dans l'état de l'hôte.
- `ZeroAllowed` et `Marginal` disparaissent ; `ExceptionTables()` ne les rend plus.

## Groupes (session à écrire → champs)

| Session | Comment provoquer (scénario existant à imiter) | Champs |
|---|---|---|
| rejeu | enregistrer la session de base puis la rejouer (`NativeHostScenarios.Replay.cs:22`) | `Replay.*` (8), `Hud.ReplayStatus/Warning/Help/Ended`, `Camera.ReplayShot` (caméras de rejeu du contenu de test) |
| tour | pilote IA sur un tour d'Imola (`AiDriverScenarios.cs:109-170`) | `Stage.DeltaSeconds`, `Stage.BestSeconds`, `Stage.CheckpointsPassed`, `DashScreen.DeltaSeconds`, `DashScreen.DeltaPresent`, `DashScreen.Wheels.FlatSpot` (blocage de roue au freinage) |
| choc | mur à haute vitesse, dégâts activés (`DamageScenarios.cs:650-710`, `FrontiereDegatsScenarios.cs:35`) ; surrégime prolongé pour la casse | `Damage.EngineDamage01`, `Damage.RackOffsetRad`, `Damage.WingDetached`, `Damage.EngineSeized` |
| sec et chaud | piste sèche, glissement prolongé, freinages répétés (`TireEmissionScenarios.cs`) ; levée de gaz à haut régime (`FrontiereCaisseScenarios.cs:64`) ; puis pluie sur disques chauds | `Tyres.Emissions.RubberSmokeKg`, `Effects.Spawns.Smoke`, `Surface.DiscGlow.*` (4), `Effects.Spawns.Steam`, `WeatherFx.HeatHaze01` (temps chaud et sec), `Dynamics.BackfireActive` |
| hors piste | roues hors bitume (`OffTrackGripScenarios.cs`) | `Effects.Spawns.Dust` |
| caméra | commandes regard arrière et réglage de siège par le client | `Camera.LookingBack`, `Camera.SeatForwardMeters`, `Camera.SeatUpMeters` |
| défaut | fautes injectées comme `SimulationFaultScenarios.cs` | `Health.Faulted`, `Health.FaultTick` |
| aéro | véhicule de test à aéro active (manifeste sous `testdata/`) | `Tyres.AeroCount`, `Tyres.AeroOpenings` |
| pluie et adversaire proche | suivre l'adversaire sous la pluie | `SprayPuffs.Car`, `WindscreenSprayKgPerM2PerS`, `Surface.WaterFilm.AccelXMps2` (lacet) |
| divers | balai soulevé à haute vitesse ; entrées du pilote et diagnostic de boîte | `Wipers.LiftRad`, `Inputs.*`, `GearDiagnostic` |

Un champ qu'aucun état atteignable ne rend non nul est un champ mort : `Bloqué (décision : champ mort <chemin>)`, jamais une entrée de table.
