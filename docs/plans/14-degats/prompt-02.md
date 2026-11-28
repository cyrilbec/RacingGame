# Prompt 02 — Énergie et écrasement par zone

Modèle : Sonnet, thinking high

Contrats à lire : [contrat-specs.md](contrat-specs.md), [contrat-etat.md](contrat-etat.md).

- **Objectif** : `DamageModel` mesure l'énergie dissipée par zone et cumule l'écrasement. Le résultat est publié, sans aucun effet sur le solveur.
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
  - empreinte nouvelle « Empreinte dégâts » (choc frontal à 60 km/h) dans `fingerprints/solver.json`, empreintes existantes inchangées.
- **Doc** : section « Énergie et écrasement » de `docs/degats.md` ; README de Physics (contacts de caisse et organisation interne : nouveau composant).
