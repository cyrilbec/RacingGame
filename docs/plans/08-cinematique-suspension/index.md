# Chantier « cinématique de suspension » — index

Orchestrateur : aucun (une session par prompt)

Objectif : remplacer la roue qui coulisse sur l'axe vertical du châssis et la géométrie de direction en pentes par une **cinématique de suspension calculée à partir des points d'ancrage** (triangles, biellette de direction, crémaillère). Le braquage induit, les variations de carrossage, de pincement, de chasse et de déport, les centres de roulis, l'anti-plongée et l'anti-cabrage en découlent. Le couple au volant devient l'effort de crémaillère obtenu par les travaux virtuels, dans la continuité du plan 07 (aucun effet synthétique).

**Prérequis** : [plan 07](../archives/07-ffb-physique-pure.md) terminé (FFB en physique pure), pour que chaque changement se ressente sans être masqué par des composantes ajoutées.

## Prompt de lancement (à coller dans une nouvelle session)

> Exécute le premier prompt « À faire » de `docs/plans/08-cinematique-suspension/index.md`, sur la branche `feature/cinematique-suspension`. Lis seulement cet index et le fichier du prompt ; `AGENTS.md` fait foi.

## Règles communes

- Branche `feature/cinematique-suspension`, worktree séparé.
- Sans bloc `kinematics`, résultat identique au bit près : scénario d'égalité dans chaque prompt qui touche le solveur.
- Conserver les gardes de `TireTargetSheetScenarios` et des scénarios FFB ; tout changement voulu est expliqué, chiffres à l'appui.
- Artefacts dans `artifacts/cinematique-suspension/`.

## Choix de modèle

- **Cinématique précalculée au chargement**, pas de multicorps en temps réel. Un solveur pur résout la géométrie des bras (biellettes sans masse, rotules parfaites) et produit des tables sur la grille (débattement × course de crémaillère) : position du centre de roue, orientation de l'axe de roue et de l'axe de pivot, point de contact nominal, rapports de levier du ressort, de l'amortisseur et de la barre, et les dérivées de la pose par rapport au débattement et à la course de crémaillère. En pas de simulation : interpolation bilinéaire, sans allocation, à 4 000 Hz.
- **Efforts par les travaux virtuels** : l'effort généralisé sur le débattement (ressort + transmission au châssis, donc effets de soulèvement et anti-plongée) et sur la crémaillère (couple au volant) s'obtient par la transposée de la jacobienne de la pose, appliquée aux efforts et au moment du contact. Pour une géométrie réduite à un pivot fixe, le résultat doit égaler la projection actuelle sur le pivot.
- **Masse des roues** : elle reste portée par le degré de liberté de débattement ; l'inertie des bras est négligée (à documenter).
- **Bloc absent** = comportement actuel au bit près. Les deux voies coexistent ; la Porsche bascule au Prompt 05.

## Contrats figés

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

Avec `kinematics`, les raideurs de ressort et de barre deviennent des raideurs **au combiné** (rapport de levier appliqué), et `steering.front` ne garde que les réglages sans équivalent (rapport, torsion statique, mécanique de direction du plan 07).

### Code

- `SuspensionKinematics` (pur, `src/RacingGame.Physics/Suspension/`) : résolution et tables, construit une fois par véhicule et par essieu.
- `KinematicPose` (struct) : centre de roue, axes de roue et de pivot, point de contact nominal, dérivées par rapport au débattement et à la crémaillère, rapports de levier.
- Le couple de colonne par travaux virtuels alimente la partition `LateralNm` / `VerticalNm` / `LongitudinalNm` du plan 07 sans changer son contrat.

## Acquis

- Aucun prompt fait pour l'instant.

## Prompts

- [Prompt 01 — Référence et spécification](prompt-01.md) — À faire
- [Prompt 02 — Solveur cinématique pur](prompt-02.md) — À faire
- [Prompt 03 — Intégration dans le solveur](prompt-03.md) — À faire
- [Prompt 04 — Direction par la crémaillère](prompt-04.md) — À faire
- [Prompt 05 — Porsche : points d'ancrage](prompt-05.md) — À faire
- [Prompt 06 — Validation, documentation, archivage](prompt-06.md) — À faire
