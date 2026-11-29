# Prompt 01 — Specs, mode et rejeu

Modèle : Haiku, thinking medium

Contrats à lire : [contrat-specs.md](contrat-specs.md).

- **Objectif** : la chaîne de configuration existe de bout en bout, sans aucun effet sur la conduite.
- **Fichiers de départ** : `Physics/Contracts/IVehicleSimulation.cs` (`SimulationSetup`, dernier paramètre actuel `Water`), `Physics/Configuration/`, `Session/Replay/ReplayHeader.cs`, `Session/Replay/ReplayFile.cs` (`CurrentFormatVersion = 2`), `Session/Hosting/SessionComposer.cs`, `Client/vehicles/2024_porsche_992_gt3_r/vehicle.json`, `Client/vehicles/vehicle.schema.json`.
- **Code**
  - `DamageMode`, `DamageZone` et `DamageSpecs` dans `Physics/Contracts`.
  - Chargement de `physics.damage` et de `damageZone` sur les sphères (`Configuration/`), y compris l'attribution automatique de zone quand le champ manque.
  - `SimulationSetup.Damage`.
- **Données** : section Porsche avec les valeurs initiales et zones explicites sur les 12 sphères ; `vehicle.schema.json` et `tools/validate_vehicle_schema.py` à jour. La Mercedes n'a pas de section.
- **Rejeu** : mode dans `ReplayHeader`, `ReplayFile.CurrentFormatVersion` passe de 2 à 3 ; une version 2 est refusée avec le message de régénération existant (`docs/replay.md`, une seule version lue). `SessionComposer` transmet le mode du rejeu au solveur.
- **Scénarios headless** (nouveau fichier `DamageScenarios.cs`, libellés « Dégâts ») :
  - chargement Porsche : valeurs et zones attendues ;
  - zone automatique d'une sphère sans champ ;
  - manifeste sans section : `Damage == null` ;
  - aller-retour du rejeu v3 avec le mode, refus d'un v2.
- **Doc** : créer `docs/degats.md` (principe, mode, zones, section du manifeste). Lien depuis le README de Physics et la doc du rejeu.
- **Scénarios d'itération** : `RG_ONLY=Dégâts|Replay|Empreinte du solveur`.
- **Sortie** : empreintes inchangées.
