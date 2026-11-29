# Prompt 02 — Énergie et écrasement par zone

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-specs.md](contrat-specs.md), [contrat-etat.md](contrat-etat.md).

- **Objectif** : `DamageModel` mesure l'énergie dissipée par zone et cumule l'écrasement. Le résultat est publié, sans aucun effet sur le solveur.
- **Fichiers de départ** : `Physics/VehicleSimulator.Chassis.cs` (`ResolveChassisContacts` ~l.82, `SolveChassisVelocities` ~l.200, `linearWork` ~l.248, `ChassisContact` ~l.304), `Physics/Contracts/VehicleRenderSnapshot.cs` (champs `Has*`), `VehiclePresentation` dans `Physics/Contracts/IVehicleSimulation.cs`, `Physics.Headless/SolverFingerprintScenarios.cs`, `Physics.Headless/ChassisContactScenarios.cs` (essais de barrière réutilisables).
- **Capture des contacts**
  - Dans `ResolveChassisContacts` / `SolveChassisVelocities`, en mode ≠ `Off` : énergie dissipée du collecteur et impulsions par contact écrites dans le tampon préalloué.
  - Chaque `ChassisContact` porte sa zone (index de sphère → zone, sondes → `Floor`).
  - En `Off`, rien n'est écrit et l'ordre des opérations flottantes reste inchangé (empreintes au bit près).
- **Modèle** : fin de pas avec événements de zone (`eventGapSeconds`), seuil élastique, effort de plateau, borne `maxCrushMeters`, `EventCount`, `TotalAbsorbedEnergyJ`. `Reset` revient à l'état intact.
- **Publication** : `VehicleRenderSnapshot` → `VehiclePresentation.Damage`.
- **Scénarios** (« Dégâts ») sur une barrière droite de test :
  - choc frontal à 5, 30, 60 et 100 km/h : aucun écrasement à 5 km/h, puis écrasement croissant et borné ; énergie dissipée ≤ énergie cinétique initiale ;
  - glissade de 2 s le long d'un mur à 60 km/h et 5° : écrasement latéral faible devant le choc perpendiculaire équivalent ;
  - choc de coin avant gauche : zone `frontLeft` majoritaire ;
  - `VisualOnly` : trajectoire identique au bit près à `Off` ;
  - 0 octet par pas en `Full` ;
  - nouvelle manœuvre `choc-frontal-degats` (60 km/h, `Full`) dans `SolverFingerprintScenarios`, appelée « Empreinte dégâts » dans la suite du plan, ajoutée à `fingerprints/solver.json` ; les neuf manœuvres existantes inchangées.
- **Scénarios d'itération** : `RG_ONLY=Dégâts|Empreinte du solveur` ; `--chassis metrics` inchangé.
- **Doc** : section « Énergie et écrasement » de `docs/degats.md` ; README de Physics (contacts de caisse et organisation interne : nouveau composant).
