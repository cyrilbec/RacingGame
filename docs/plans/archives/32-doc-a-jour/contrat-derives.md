# Contrat — dérives connues et leur correction

Lu par le prompt 02. Relevé sur `main` 45dd68e. Règle générale :
- si la fonction existe sous un autre nom, on renomme ;
- si elle n'existe plus, on retire la phrase ou la ligne de tableau ;
- on ne crée jamais de symbole ni d'exception pour faire passer le contrôle.

| Fichier | Dérive | Correction |
|---|---|---|
| `README.md`, `docs/PHYSICS.md` | lien `AUDIT.md` | Retirer le lien et la phrase qui le porte (le fichier n'existe plus). |
| `docs/aerodynamics.md` | `VehicleSimulator.Aerodynamics.cs` | `src/RacingGame.Physics/Simulation/AerodynamicsModel.cs`. |
| `src/RacingGame.Physics/README.md` | `VehicleSimulator.Engine.cs`, `.Drivetrain.cs`, `.Shifting.cs` | `Simulation/PowertrainModel.cs`, `Simulation/PowertrainModel.Drivetrain.cs`, `Simulation/GearboxModel.cs`. |
| `src/RacingGame.Host/README.md` | `docs/plans/22-frameview-unique/contrat-frameview.md` | Retirer le lien (les archives sont hors lecture) ; garder la phrase si elle décrit l'état actuel. |
| `src/RacingGame.Audio/README.md`, `src/RacingGame.Physics/README.md` | ancre `#essuie-glaces` du README du banc | Viser le titre « Session, commandes, présentation et rejeu » de ce README (le prompt 05 peut le redécouper : `check_docs.py` le revérifiera). |
| `src/RacingGame.Client/vehicles/README.md` | ancre `#transmission-et-accélération` | Viser le titre « Pneus, freinage et suspension » du README du banc, ou retirer le lien s'il n'apporte rien. |
| `.../2024_porsche_992_gt3_r/SPECIFICATIONS.md` | ancre `#recalage-sur-télémétrie-motec-2026-11-24` | Slug du titre actuel « Recalage sur télémétrie MoTeC (2026-11-24 et 2026-11-25) ». |
| `src/RacingGame.Physics/README.md` (ligne ~13) | nœud Godot `PhysicsRunner` | La boucle temps réel (`RealtimePhysicsLoop`) est créée et arrêtée par `GameHost` (`RacingGame.Host`) ; remplacer la phrase en ce sens. |
| `README.md`, `src/RacingGame.Client/assets/sky/README.md` | `AddWorldEnvironment` (`RacingGameRoot.cs`) | `WorldEnvironmentBuilder` (`Client/Assembly/WorldEnvironmentBuilder.cs`) ; vérifier par grep que `SkySunU` et `SkySunElevationDegrees` y sont, sinon citer le fichier qui les porte. |
| `docs/portage-moteur.md` | `WaterSettings.WetnessReferenceMeters` | `TrackWaterSettings.WetnessReferenceMeters`. |
| `docs/portage-moteur.md` | 11 renvois `RubberOverlay.cs:18x`, `VehicleTireDeformation.cs:28x` | Remplacer chaque `Fichier.cs:n` par le fichier seul et la méthode ou constante qui pose l'uniforme (grep du nom d'uniforme cité sur la ligne, par exemple `tire_center`). |
| `docs/CONTRIBUTING.md` | `PhysicsSession.DefaultStepDeltaSeconds` | `PhysicsSession.ReferenceStepDeltaSeconds` (pas de référence, 400 Hz) ; le pas effectif est `Rate.StepDeltaSeconds`. |
| `docs/integration-circuit-toolkit.md` | `DriverCommandSource` de `RacingGameRoot.cs` | Point d'injection actuel : `HostOptions.DriverOverride` (`RacingGame.Host`). |
| `src/RacingGame.Audio/README.md` | `EngineLoad`, `RoadNm` | `EngineLoad01` (`AudioContracts.cs`) ; pour `RoadNm`, garder la cause physique (`WheelTelemetry.SuspensionForceNewtons`) et retirer le renvoi au FFB. |
| `src/RacingGame.Client/vehicles/README.md` (ligne ~303, tableau `steering`) | Clés `steering.cues` (`absPulseNm`, `absPulseHertz`, `roadFlatSpotGain`, `frontSaturationPhysicalShare`, `rearSlipPhysicalShare`, `roadLongitudinalShare`) et composantes `RoadNm`, `FrontSaturationNm`, `RearSlipNm` | Le chargeur refuse `physics.steering.cues` (scénario « manifeste : la clé physics.steering.cues supprimée est refusée ») : retirer ces clés. Garder `steering.system` (`frictionNm`, `dampingNmsPerRad`, `rackStopRampRadians`, `rackStopDampingNmsPerRad`) et ajouter une phrase : « `cues` est refusé au chargement ». |
| `docs/ARCHITECTURE.md` (5 mentions), `src/RacingGame.Host/README.md` (2) | « plan 23 » inexistant | Décrire l'état actuel (cliquet `frontiere-acces.txt`) et la cible (« le client ne référence que `RacingGame.Host` »), sans numéro de plan. Ne pas toucher aux libellés des scénarios. |
| `docs/force-feedback.md`, `src/RacingGame.Physics.Headless/README.md` | `AlignmentGain`, `HighBandGain`, `LowBandGain`, `RoadGain`, `RearSlipNm` (listes « Retirés ») | Supprimer ces listes : l'historique sort de la doc (prompt 03 s'il en reste). |

Après correction, `check_docs.py` peut signaler d'autres erreurs. On les traite avec la même règle générale ; on n'ajoute une exception (avec sa raison) que pour un nom externe au dépôt.
