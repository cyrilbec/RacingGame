# Contrat — option « physique du bord de piste »

Lu par le prompt 03.

- Identifiant : `simulation.tracksidePhysics`, groupe `simulation`, libellé « Physique du bord de piste », `OptionKind.Toggle`, application au prochain départ de session (membre de `OptionApply` qui signifie « prochain départ » ; `NextStart` s'il existe, sinon le plus proche, à noter dans le compte rendu).
- Stockage : `SimulationSettings.TracksidePhysics` (`bool`, défaut `true`) dans `src/RacingGame.Frontend/Settings/SimulationSettings.cs` ; fichier absent ou champ absent = `true`.
- Écriture : méthode `ControlsService.SetTracksidePhysics(bool)` sur le modèle de `SetSimulationRate` (`src/RacingGame.Host/ControlsService.cs:~138`).
- Effet : désactivée, le chargement de la spéciale se comporte comme si `trackside_physics.json` n'existait pas : `TireBarrierManifest.Load` n'est pas appelé (`src/RacingGame.Session/StagePackage.cs:~100`) et le résultat est la forme vide que `Load` rend déjà sans fichier (`TireBarrierManifest.cs:~19`) : obstacles d'origine, aucun mobile, aucune barrière, aucun diagnostic. Coupe aussi les barrières de pneus de Sebring.
- Transport : la valeur va du réglage au chargement de la spéciale par le même chemin que le reste de la configuration de session (pas de lecture de fichier dans `StagePackage`) ; ajouter un paramètre ou un champ de requête, jamais un état statique.
- Garantie : option désactivée sur Sebring = empreinte `BitHasher` identique, au bit, à une session Sebring sans manifeste.
- `OptionsScenarios.ExpectedIds` contient `simulation.tracksidePhysics`.
