Validé : non

# Retraits proposés (plan 125, prompt 01)

Inventaire sans modification de code. controles-avant.txt : 769 contrôles de suite, 40 du banc. Aucun doublon de libellé ; aucun libellé ne contient « Imola » ni « à réécrire ». Preuves par recherche de nom sur tout src/RacingGame.Physics.Headless (*.cs).

## mort, action supprimer

| Élément | Catégorie | Preuve | Action | Docs à corriger |
|---|---|---|---|---|
| src/RacingGame.Physics.Headless/SteeringRackScenarios.cs (SteeringRackScenarios) | mort | nom cité nulle part hors du fichier ; aucun Register ni appel | supprimer | src/RacingGame.Physics.Headless/README.md (l.117) |
| src/RacingGame.Physics.Headless/SuspensionHubScenarios.cs (SuspensionHubScenarios) | mort | idem | supprimer | src/RacingGame.Physics.Headless/README.md (l.116) |
| src/RacingGame.Physics.Headless/TireCarcassScenarios.cs (TireCarcassScenarios) | mort | idem | supprimer | docs/tire-model.md (l.137), src/RacingGame.Physics.Headless/README.md (l.111), src/RacingGame.Physics/README.md (l.167) |
| src/RacingGame.Physics.Headless/VehicleKinematicsScenarios.cs (VehicleKinematicsScenarios, LegacySettings) | mort | nom cité nulle part hors du fichier ; LegacySettings n'y est lu que par lui-même | supprimer | aucun |
| src/RacingGame.Physics.Headless/ChassisContactScenarios.cs:380 LegacyWall | mort | 1 seule occurrence du nom dans tout le projet (déclaration) | supprimer | aucun |
| src/RacingGame.Physics.Headless/AeroScenarios.cs : `AeroScenarios.Legacy` | mort | aucun appel `AeroScenarios.Legacy`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/AeroScenarios.cs : `AeroScenarios.TopSpeed` | mort | aucun appel `AeroScenarios.TopSpeed`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/BumpScenarios.cs : `BumpScenarios.KerbStrike` | mort | aucun appel `BumpScenarios.KerbStrike`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/OffTrackGripScenarios.cs : `OffTrackGripScenarios.VehicleGrip` | mort | aucun appel `OffTrackGripScenarios.VehicleGrip`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/OptionsScenarios.cs : `OptionsScenarios.Verify` | mort | aucun appel `OptionsScenarios.Verify`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/ControlsHostScenarios.cs : `ControlsHostScenarios.Verify` | mort | aucun appel `ControlsHostScenarios.Verify`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/InputFrontierScenarios.cs : `InputFrontierScenarios.Verify` | mort | aucun appel `InputFrontierScenarios.Verify`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/PauseScenarios.cs : `PauseScenarios.Verify` | mort | aucun appel `PauseScenarios.Verify`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/WetGripScenarios.cs : `WetGripScenarios.Verify` | mort | aucun appel `WetGripScenarios.Verify`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/StageReplayScenarios.cs : `StageReplayScenarios.VerifyShoulderReplay` | mort | aucun appel `StageReplayScenarios.VerifyShoulderReplay`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/SuspensionIntegrationScenarios.cs : `SuspensionIntegrationScenarios.RollAndDive` | mort | aucun appel `SuspensionIntegrationScenarios.RollAndDive`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/SuspensionIntegrationScenarios.cs : `SuspensionIntegrationScenarios.EnergyAndRate` | mort | aucun appel `SuspensionIntegrationScenarios.EnergyAndRate`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/SuspensionIntegrationScenarios.cs : `SuspensionIntegrationScenarios.Equivalence` | mort | aucun appel `SuspensionIntegrationScenarios.Equivalence`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/TireBrushScenarios.cs : `TireBrushScenarios.LoadDependentSaturation` | mort | aucun appel `TireBrushScenarios.LoadDependentSaturation`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/TourOptimalScenarios.cs : `TourOptimalScenarios.VerifyLegacyIdentical` | mort | aucun appel `TourOptimalScenarios.VerifyLegacyIdentical`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |
| src/RacingGame.Physics.Headless/WindScenarios.Physics.cs : `WindScenarios.VerifyPhysics` | mort | aucun appel `WindScenarios.VerifyPhysics`, aucune référence par nom, aucun appel interne (recherche sur tout le projet) ; le reste de la classe reste enregistré | supprimer | aucun |

## mort, action garder

| Élément | Catégorie | Preuve | Action | Docs à corriger |
|---|---|---|---|---|
| LapPeaks (DamageScenarios.cs) | mort | cité hors de son fichier : non ; mais lu 3 fois dans DamageScenarios.cs (MeasureLap) | garder | aucun |
| AxlePair, SkidpadRun (MltpIdentificationRuns.cs) | mort | utilisés par Skidpad et Traction dans le même fichier | garder | aucun |
| ParcOptIn (ParcCouvertureScenarios.cs) | mort | appelé l.120 et l.123 du même fichier (Require) | garder | aucun |
| DeepStateComparer (SnapshotScenarios.cs) | mort | appelé 8 fois dans le même fichier | garder | docs/ARCHITECTURE.md : aucun symbole absent |
| CsClientReader, CppClientReader (ClientReaders.cs) | mort | construits par la fabrique l.34-35 du même fichier | garder | aucun |
| CalibrationTargetScenarios.Invariants | mort | déjà enregistré : Registres/RubberSurfaceChecks.cs:70, libellé « cibles : fichiers valides, uniques, sourcés » présent dans controles-avant.txt (le cadrage est périmé) ; rien à rebrancher | garder | aucun |

## étude

| Élément | Catégorie | Preuve | Action | Docs à corriger |
|---|---|---|---|---|
| Registres/TracksideChecks.cs l.63-78, bloc RG_TRACKSIDE_STUDY (« étude bord de piste … » : 3 chocs frontaux, réveil, deux voitures, remise à zéro, coût du choc, banc prototype/référence) | étude | variable absente de tout .ps1, .py, doc ; contrôles absents de controles-avant.txt | supprimer | aucun |
| src/RacingGame.Physics.Headless/TracksideStudy.Scenarios.cs (TracksideStudy, StudyDriver, second usage de RG_TRACKSIDE_STUDY l.24) | étude | n'est appelé que par le bloc ci-dessus (à confirmer par le prompt 02 pour TracksideBench, aussi utilisé hors étude ?) | supprimer | aucun |

## doublon

| Élément | Catégorie | Preuve | Action | Docs à corriger |
|---|---|---|---|---|
| Program.cs:280 et :300 FfbPhysicsChecks.Register | doublon | exclusifs : le premier appel est suivi d'un 
eturn (--ffb-trace), le second ne s'exécute pas dans ce cas | garder | aucun |

## migration

| Élément | Catégorie | Preuve | Action | Docs à corriger |
|---|---|---|---|---|
| « carrossage : poussée active en mode physicsModel (quatre voitures, ΔFy avec et sans clés, anciennes clés refusées) » | migration | libellé contient ancien/anciennes/ancienne ; refus des anciennes clés : protège le chargement des manifestes livrés | garder | aucun |
| « essuie-glaces : visual.wipers du vehicle.json (Porsche, absente, 0 et 5 balais, champs inconnus, ancienne forme) » | migration | libellé contient ancien/anciennes/ancienne ; refus de l'ancienne forme des vehicle.json livrés | garder | aucun |
| « frontière : constantes de présentation (chaque constante lue par les deux clients, anciens noms absents) » | migration | libellé contient ancien/anciennes/ancienne ; garde de frontière sur les clients livrés | garder | aucun |
| « frontière : formules en double (… auto-test sur l'ancienne loi de phase de la lune) » | migration | libellé contient ancien/anciennes/ancienne ; auto-test du détecteur, pas une équivalence | garder | aucun |
| « frontière : rôles de la description (listes égales aux anciennes expressions de Godot ; …) » | migration | libellé contient ancien/anciennes/ancienne ; égalité avec des expressions Godot ; protège les circuits livrés (à trancher par l'utilisateur) | garder | aucun |
| « murs : grille (… long_beach égal à l'ancien calcul de Godot, JSON décodé) » | migration | libellé contient ancien/anciennes/ancienne ; compare au calcul Godot sur long_beach livré (à trancher) | garder | aucun |
| « thermique pneu : sans bloc identique (l'ancien chemin ignore l'hystérésis) » | migration | libellé contient ancien/anciennes/ancienne ; protège les véhicules sans bloc thermique (à trancher) | garder | aucun |
| « vocabulaire : équivalence (anciennes valeurs retrouvées dans StageLook ; …) » | migration | libellé contient ancien/anciennes/ancienne ; protège StageLook sur les circuits livrés | garder | aucun |

## doc (erreurs de `python -I tools/check_docs.py` : 6 erreurs, 51 avertissements hors périmètre)

| Élément | Catégorie | Preuve | Action | Docs à corriger |
|---|---|---|---|---|
| docs/ARCHITECTURE.md:256 IFramePublisher | doc | symbole absent du code (0 occurrence dans src/**/*.cs) | corriger | docs/ARCHITECTURE.md |
| src/RacingGame.Host/README.md:23, :35, :132 IFramePublisher | doc | idem | corriger | src/RacingGame.Host/README.md |
| docs/tire-model.md:139 TireCamberScenarios | doc | aucune classe de ce nom | corriger | docs/tire-model.md |
| src/RacingGame.Physics/README.md:166 TireCamberScenarios | doc | idem | corriger | src/RacingGame.Physics/README.md |

## jamais lancé

| Élément | Catégorie | Preuve | Action | Docs à corriger |
|---|---|---|---|---|
| tools/godot/verify_trackside_geometry.gd | jamais lancé | absent de erify.ps1 et de toute doc ou script | brancher | tools/README.md |
| tools/godot/verify_water_film.gd | jamais lancé | documenté « à lancer à la main avec affichage » (	ools/README.md:103) ; exige un rendu GPU | garder | aucun |
| tools/ai/optimal_lap/test_validate.py::test_examples_are_small | jamais lancé | échec réel : ssert len(EXAMPLES) == 2 obtient 1 (un seul exemple dans examples/) | garder | aucun |
| tools/content/assetto_corsa/test_extract_card_trees.py::test_species_foot_and_radius | jamais lancé | échec réel : 'sabal' != 'washingtonia' (test_extract_card_trees.py:211) | garder | aucun |
| 33 autres fichiers 	ools/**/test_*.py (tous sauf 	est_import_ac_track.py, déjà lancé par erify.ps1, et les deux échecs) | jamais lancé | python -I -m pytest tools -q -rfE : 225 réussis, 16 sautés (raison de saut à relever au prompt 08), 2 échecs, 4 min 02 s | brancher | tools/README.md |

## stabilité

| Élément | Catégorie | Preuve | Action | Docs à corriger |
|---|---|---|---|---|
| src/RacingGame.Physics.Headless/AcousticFieldScenarios.cs:20 dossier temporaire | stabilité | Path.GetTempPath() + coustic-field-{ProcessId}-{++_counter}, sans HeadlessEnvironment.UniqueName | corriger | aucun |

## donnée

Aucune ligne. 	estdata/vehicules/*.patch.json (lus par énumération dans FrontiereClientContenuTest.cs:26 et PowertrainPhysicsScenarios.cs), 
eplays/*.rubber.bin (nom dérivé de .rgreplay), 	argets/, ariants/ et ingerprints/ sont tous lus.
