# Prompt 01 — Specs, mode et rejeu

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-specs.md](contrat-specs.md).

- **Objectif** : la chaîne de configuration existe de bout en bout, sans aucun effet sur la conduite.
- **Code**
  - `DamageMode`, `DamageZone` et `DamageSpecs` dans `Physics/Contracts`.
  - Chargement de `physics.damage` et de `damageZone` sur les sphères (`Configuration/`), y compris l'attribution automatique de zone quand le champ manque.
  - `SimulationSetup.Damage`.
- **Données** : section Porsche avec les valeurs initiales et zones explicites sur les 12 sphères ; `vehicle.schema.json` et `tools/validate_vehicle_schema.py` à jour. La Mercedes n'a pas de section.
- **Rejeu** : mode dans `ReplayHeader`, `ReplayFile.CurrentFormatVersion` passe à 2, lecture de la version 1 en `Off`. `SessionComposer` transmet le mode du rejeu au solveur.
- **Scénarios headless** (nouveau fichier `DamageScenarios.cs`, libellés « Dégâts ») :
  - chargement Porsche : valeurs et zones attendues ;
  - zone automatique d'une sphère sans champ ;
  - manifeste sans section : `Damage == null` ;
  - aller-retour du rejeu v2 et lecture d'un v1.
- **Doc** : créer `docs/degats.md` (principe, mode, zones, section du manifeste). Lien depuis le README de Physics et la doc du rejeu.
- **Sortie** : empreintes inchangées ; `./tools/verify-quick.ps1 -HeadlessOnly` vert.
