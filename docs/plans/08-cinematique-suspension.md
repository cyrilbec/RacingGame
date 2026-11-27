# Chantier « cinématique de suspension » — plan par prompts

Orchestrateur : Sonnet, thinking medium

Objectif : remplacer la roue qui coulisse sur l'axe vertical du châssis et la géométrie de direction en pentes par une **cinématique de suspension calculée à partir des points d'ancrage** (triangles, biellette de direction, crémaillère). Le braquage induit, les variations de carrossage, de pincement, de chasse et de déport, les centres de roulis, l'anti-plongée et l'anti-cabrage en découlent. Le couple au volant devient l'effort de crémaillère obtenu par les travaux virtuels, dans la continuité du plan 07 (aucun effet synthétique).

**Prérequis** : [plan 07](07-ffb-physique-pure.md) terminé (FFB en physique pure), pour que chaque changement se ressente sans être masqué par des composantes ajoutées.

## Prompt de lancement (à coller dans une nouvelle session)

Avant de coller le prompt, régler le modèle et l'effort de réflexion de la session avec `/model`, selon le prompt en cours :

| Prompt | Modèle | Effort | Raison |
| --- | --- | --- | --- |
| 01 — Référence et spécification | Sonnet 5.5 | `medium` | Mesures en mode rapport et rédaction, sans code délicat |
| 02 — Solveur cinématique pur | Opus 5.5 | `high` | Fermeture géométrique, jacobiennes, comparaisons analytiques |
| 03 — Intégration dans le solveur | Opus 5.5 | `high` | Égalité au bit près, énergie, cohérence 400 / 4 000 Hz |
| 04 — Direction par la crémaillère | Opus 5.5 | `medium` | Travaux virtuels sur une base déjà posée aux prompts 02 et 03 |
| 05 — Porsche : points d'ancrage | Sonnet 5.5 | `high` | Estimation sourcée et recalage, peu de code |
| 06 — Validation, documentation, archivage | Sonnet 5.5 | `low` | Travail mécanique |

Si la session bute (échec non compris après deux essais), monter d'un cran l'effort, puis passer à Opus, plutôt que relancer le prompt. Sous-agents : seulement sur demande, Haiku pour le mécanique (règles de `CLAUDE.md`).

> Exécute le prompt en cours (premier prompt « À faire ») du plan `docs/plans/08-cinematique-suspension.md`, sur la branche `feature/cinematique-suspension` créée depuis `main` dans un worktree séparé. Lis seulement l'objectif, les faits établis, les choix de modèle, les règles communes, les contrats figés et le prompt en cours. Respecte `AGENTS.md`. À la fin : validation du prompt, passage du titre à `Fait`, commit avec chemins explicites, compte rendu de 5 lignes.

## Faits établis (2026-11-27)

- Avec `unsprungWheel`, chaque roue se déplace le long de l'axe vertical du châssis ; ressort, amortisseur et barre antiroulis agissent sur cet axe, des guides transmettent au châssis les efforts transversaux ([`AxleSuspensionSpecs`](../../src/RacingGame.Physics/Contracts/VehicleComponentSpecs.cs), [README physique](../../src/RacingGame.Physics/README.md#terrain-empreinte-des-pneus-et-suspension)). Raideurs données à la roue, sans rapport de levier.
- Aucun centre de roulis, anti-plongée ni anti-cabrage explicite dans le code.
- Géométrie de direction en pentes linéaires du débattement ([`VehicleSimulator.Steering.cs`](../../src/RacingGame.Physics/VehicleSimulator.Steering.cs) : `Leverage`, `ToeGainRadiansPerMeter`, `CamberGainRadiansPerMeter`) ; le couple de colonne vaut `Σ moment de pivot × WheelPerColumn`.
- Porsche : `travelMeters` 0,095, ressorts 83 000 / 93 000 N/m, barre avant 24 000 N/m, masse non suspendue avant 37 kg ; `steering.front` sans carrossage ni pente (chasse 0,165 rad, inclinaison de pivot 0,14 rad, déport 0,012 m, Ackermann 0,42).

## Choix de modèle

- **Cinématique précalculée au chargement**, pas de multicorps en temps réel. Un solveur pur résout la géométrie des bras (biellettes sans masse, rotules parfaites) et produit des tables sur la grille (débattement × course de crémaillère) : position du centre de roue, orientation de l'axe de roue et de l'axe de pivot, point de contact nominal, rapports de levier du ressort, de l'amortisseur et de la barre, et les dérivées de la pose par rapport au débattement et à la course de crémaillère. En pas de simulation : interpolation bilinéaire, sans allocation, à 4 000 Hz.
- **Efforts par les travaux virtuels** : l'effort généralisé sur le débattement (ressort + transmission au châssis, donc effets de soulèvement et anti-plongée) et sur la crémaillère (couple au volant) s'obtient par la transposée de la jacobienne de la pose, appliquée aux efforts et au moment du contact. Pour une géométrie réduite à un pivot fixe, le résultat doit égaler la projection actuelle sur le pivot.
- **Masse des roues** : elle reste portée par le degré de liberté de débattement ; l'inertie des bras est négligée (à documenter).
- **Bloc absent** = comportement actuel au bit près. Les deux voies coexistent ; la Porsche bascule au Prompt 05.

## Règles communes (à inclure dans chaque prompt)

- `AGENTS.md` et `CLAUDE.md` font foi. Branche `feature/cinematique-suspension` depuis `main`, worktree séparé, commits en fin de prompt avec chemins explicites.
- Lire seulement le prompt en cours, les choix de modèle et les contrats figés.
- Aucune composante synthétique de FFB (spécification « Principe : physique pure » de [force-feedback.md](../force-feedback.md)).
- Sans bloc `kinematics`, résultat identique au bit près : scénario d'égalité dans chaque prompt qui touche le solveur.
- Conserver les gardes de `TireTargetSheetScenarios` et des scénarios FFB ; tout changement voulu est expliqué, chiffres à l'appui.
- Itération avec `$env:RG_ONLY`, fin de prompt `./tools/verify-quick.ps1 -HeadlessOnly`, artefacts dans `artifacts/cinematique-suspension/`.
- Documentation par sections ciblées dans le même prompt ; nouveau paramètre : rôle, unité, défaut.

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

## Prompt 01 — Référence et spécification — À faire

Modèle : Sonnet, thinking medium (mesures en mode rapport et rédaction, sans code délicat).

- Mesures de référence sur la Porsche actuelle (mode rapport) : roulis et tangage en régime établi, plongée au freinage de 250 à 80 km/h, cabrage en accélération, couple au volant en virage lent et rapide, braquage induit sur vibreur. Résultats dans une section « Cinématique de suspension » du [README physique](../../src/RacingGame.Physics/README.md).
- Spécification du modèle (choix ci-dessus, conventions, limites) dans cette même section ; titre « Suspension et cinématique » dans la fiche à copier de `src/RacingGame.Client/vehicles/README.md`.
- Aucun changement de comportement.

## Prompt 02 — Solveur cinématique pur — À faire

Modèle : Opus, thinking high (fermeture géométrique, jacobiennes, comparaisons analytiques).

- `SuspensionKinematics` : résolution du double triangle et de la biellette pour un débattement et une course de crémaillère donnés, puis tables et dérivées.
- Scénario `SuspensionKinematicsScenarios` : bras parallèles et égaux = carrossage constant ; chasse, inclinaison de pivot et déport statiques retrouvés à partir des points ; Ackermann issu de la biellette ; braquage induit nul pour une biellette alignée sur l'axe instantané ; centre de roulis par la construction géométrique classique (comparaison analytique) ; continuité des tables ; zéro allocation en lecture.

## Prompt 03 — Intégration dans le solveur — À faire

Modèle : Opus, thinking high (égalité au bit près, conservation de l'énergie, cohérence 400 / 4 000 Hz).

- Avec `kinematics` : la roue suit la trajectoire des tables ; ressort, amortisseur et barre agissent par leurs rapports de levier ; les efforts du contact passent au châssis par la jacobienne (soulèvement, anti-plongée, anti-cabrage) ; l'orientation de roue (carrossage, pincement) vient des tables.
- Scénarios : égalité au bit près sans bloc ; géométrie d'essai à centre de roulis connu (transfert de charge géométrique attendu) ; anti-plongée mesurée au freinage ; conservation de l'énergie sur oscillation libre ; cohérence 400 / 4 000 Hz.

## Prompt 04 — Direction par la crémaillère — À faire

Modèle : Opus, thinking medium (travaux virtuels sur une base déjà posée aux prompts 02 et 03).

- Angle du volant → course de crémaillère → braquage de chaque roue par les tables (Ackermann et braquage induit émergents).
- Couple au volant par travaux virtuels sur la course de crémaillère ; il remplace la projection sur le pivot quand `kinematics` est présent.
- Scénarios : géométrie équivalente à un pivot fixe = couple actuel (tolérance chiffrée) ; partition du plan 07 exacte ; garde de pureté du plan 07 verte ; butée de crémaillère.

## Prompt 05 — Porsche : points d'ancrage — À faire

Modèle : Sonnet, thinking high (estimation sourcée et recalage, peu de code).

- Type de train avant et arrière de la 992 GT3 R, à sourcer ; points d'ancrage estimés à partir des cotes publiques (voies, empattement, jantes, chasse et inclinaison de pivot actuelles), marqués « estimation » dans `SPECIFICATIONS.md` (section « Suspension et cinématique »).
- Recaler les raideurs au combiné pour garder les fréquences de caisse actuelles ; comparer aux mesures du Prompt 01 et aux gardes de la fiche cible.
- Essais Moza R12 V2 : vibreurs, freinage en courbe, compressions, transitions.

## Prompt 06 — Validation, documentation, archivage — À faire

Modèle : Sonnet, thinking low (travail mécanique).

- `./tools/verify-quick.ps1` complet.
- Documentation : README physique, `src/RacingGame.Client/vehicles/README.md` (champs `kinematics`), [force-feedback.md](../force-feedback.md) (couple par travaux virtuels), README du headless (scénarios ajoutés).
- Mercedes : si elle est fusionnée, signaler au plan 04 les points d'ancrage à fournir (aucune valeur inventée ici).
- Liste des essais Moza restants ; archivage du plan avec `git mv`, liens corrigés.
