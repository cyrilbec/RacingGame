# Prompt 08 — Pont bloqué témoin

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-pont-bloque.md](contrat-pont-bloque.md), [contrat-differentiel.md](contrat-differentiel.md), [contrat-extraction.md](contrat-extraction.md).

- Objectif : prouver qu'un modèle s'ajoute sans toucher `VehicleSimulator*.cs`. Aucune ligne de `src/RacingGame.Physics/VehicleSimulator*.cs` ne change : contrôle à la fin, `git diff --stat HEAD -- 'src/RacingGame.Physics/VehicleSimulator*.cs'` vide.
- Fichiers de départ : `src/RacingGame.Physics/Components/Drivetrain/DifferentialModel.cs` (`AxleLeftTorque`, `LimitTransfer`, `switch` sur `DifferentialKind`), `src/RacingGame.Physics/Contracts/` (`DifferentialKind`), `src/RacingGame.Physics/Configuration/VehicleComponentConfigurations.cs` (lecture de `kind`), `content/vehicles/vehicle.schema.json` (`differentials`), `src/RacingGame.Physics.Headless/Registres/PowertrainChecks.cs` (registre « autobloquant à rampes »), `src/RacingGame.Physics.Headless/RampLsdScenarios.cs` (modèle des scénarios). Le sous-agent ne cherche rien d'autre.
- Étape 1, scénarios d'abord (`SpoolDifferentialScenarios.cs`, trois contrôles du contrat, valeurs du contrat, aucun seuil à ajuster) : ils échouent tant que le code manque.
- Étape 2 : `Components/Drivetrain/SpoolDifferential.cs` (`internal static class`, formule du contrat) ; valeur `DifferentialKind.Spool = 1` ; une branche `case DifferentialKind.Spool:` dans `DifferentialModel.AxleLeftTorque` ; `"spool"` dans l'énumération du schéma ; lecture de `kind` sans autre changement (si elle est écrite à la main valeur par valeur, la rendre générique par nom d'énumération, comme `Drivetrain`) ; une phrase dans la section des différentiels de `src/RacingGame.Physics/README.md`. Aucun des quatre manifestes ne change.
- Ne pas modifier `SpoolDifferentialScenarios.cs` après l'étape 1 ni les valeurs du contrat : un cas faux = `Bloqué (échec : <cas>)`.
- Scénarios d'itération : `RG_ONLY="pont bloque|Empreinte du mode nouveau|caractérisation des composants|autobloquant à rampes|json : configuration|zéro allocation"`.
- Critère de sortie : trois contrôles `pont bloque` passent ; empreintes inchangées ; diff vide sur `VehicleSimulator*.cs` ; `json : configuration` inchangé (le schéma est hors de l'empreinte de configuration, sinon signaler). Acquis : fichiers touchés (liste exacte), écart mesuré avec différentiel ouvert et pont bloqué.
