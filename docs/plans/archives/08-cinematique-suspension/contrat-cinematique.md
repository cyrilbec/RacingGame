# Contrat — cinématique de suspension

Lu par les prompts 01 à 05.

## Choix de modèle

- **Cinématique précalculée au chargement**, pas de multicorps en temps réel. Un solveur pur résout la géométrie des bras (biellettes sans masse, rotules parfaites) et produit des tables sur la grille (débattement × course de crémaillère) : position du centre de roue, orientation de l'axe de roue et de l'axe de pivot, point de contact nominal, rapports de levier du ressort, de l'amortisseur et de la barre, et les dérivées de la pose par rapport au débattement et à la course de crémaillère. En pas de simulation : interpolation bilinéaire, sans allocation, à la fréquence par défaut du jeu (2 000 Hz ; référence 400 Hz).
- **Efforts par les travaux virtuels** : l'effort généralisé sur le débattement (ressort + transmission au châssis, donc effets de soulèvement et anti-plongée) et sur la crémaillère (couple au volant) s'obtient par la transposée de la jacobienne de la pose, appliquée aux efforts et au moment du contact. Pour une géométrie réduite à un pivot fixe, le résultat doit égaler la projection actuelle sur le pivot.
- **Masse des roues** : elle reste portée par le degré de liberté de débattement ; l'inertie des bras est négligée (à documenter).
- **Bloc absent** = comportement actuel au bit près. Les deux voies coexistent ; la Porsche et la Mercedes-AMG GT3 basculent au Prompt 05.

## Manifeste et code

### Manifeste : `physics.suspension.front|rear.kinematics` (facultatif)

| Clé | Rôle | Unité |
| --- | --- | --- |
| `type` | `doubleWishbone` (seul type au départ ; un essieu multibras est approché par un double triangle équivalent, à documenter) | — |
| `upperInner[2]`, `upperOuter`, `lowerInner[2]`, `lowerOuter` | Points d'ancrage du côté gauche, repère géométrique du véhicule (le droit par symétrie) | m |
| `tieRodInner`, `tieRodOuter` | Biellette de direction (avant) ou de pincement (arrière, crémaillère fixe) | m |
| `wheelCenter` | Centre de roue au repos | m |
| `springInner`, `springOuter`, `antiRollOuter` | Points du combiné et de la biellette de barre ; donnent les rapports de levier | m |
| `rackTravelPerSteeringRadian` | Course de crémaillère par radian de volant (avant) | m/rad |
| `rackTravelLimitMeters` | Butée de crémaillère | m |

Avec `kinematics`, les raideurs de ressort et de barre deviennent des raideurs **au combiné** (rapport de levier appliqué), et `steering.front` ne garde que les réglages sans équivalent (rapport, torsion statique, mécanique de direction du plan 07). Les pentes et réglages que les tables remplacent (`camberRadians`, `camberGainRadiansPerMeter`, `toeRadians`, `toeGainRadiansPerMeter`, `leverage`, `leverageGainPerMeter`, chasse, inclinaison de pivot, déport, `ackermannFraction`) sont refusés au chargement quand `kinematics` est présent, pour éviter un double comptage.

### Code

- `SuspensionKinematics` (pur, `src/RacingGame.Physics/Suspension/`) : résolution et tables, construit une fois par véhicule et par essieu.
- `KinematicPose` (struct) : centre de roue, axes de roue et de pivot, point de contact nominal, dérivées par rapport au débattement et à la crémaillère, rapports de levier.
- Le couple de colonne par travaux virtuels alimente la partition `LateralNm` / `VerticalNm` / `LongitudinalNm` du plan 07 sans changer son contrat.
