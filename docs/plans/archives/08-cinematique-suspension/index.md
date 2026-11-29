# Chantier « cinématique de suspension » — index

Orchestrateur : Haiku, thinking low

Objectif : remplacer la roue qui coulisse sur l'axe vertical du châssis et la géométrie de direction en pentes par une **cinématique de suspension calculée à partir des points d'ancrage** (triangles, biellette de direction, crémaillère). Le braquage induit, les variations de carrossage, de pincement, de chasse et de déport, les centres de roulis, l'anti-plongée et l'anti-cabrage en découlent. Le couple au volant devient l'effort de crémaillère obtenu par les travaux virtuels, dans la continuité du plan 07 (aucun effet synthétique).

**Prérequis** : [plan 07](../07-ffb-physique-pure.md) terminé (FFB en physique pure), pour que chaque changement se ressente sans être masqué par des composantes ajoutées.

## Prompt de lancement (à coller dans une nouvelle session)

> Orchestre le plan `docs/plans/08-cinematique-suspension/index.md` sur la branche `feature/cinematique-suspension` : lance chaque prompt « À faire » dans l'ordre de la liste `## Prompts`, chacun dans un sous-agent au modèle de sa ligne `Modèle`. Lis seulement cet index ; `AGENTS.md` fait foi.

## Règles communes

- Validation (`verify-quick`) seulement au dernier prompt du plan ; les autres lancent leurs scénarios ciblés (`RG_ONLY`).
- Branche `feature/cinematique-suspension`.
- Sans bloc `kinematics`, résultat identique au bit près : scénario d'égalité dans chaque prompt qui touche le solveur.
- Conserver les gardes de `TireTargetSheetScenarios` et des scénarios FFB ; tout changement voulu est expliqué, chiffres à l'appui.
- Artefacts dans `artifacts/cinematique-suspension/`.

## Contrats figés

- [contrat-cinematique.md](contrat-cinematique.md) : choix de modèle (tables précalculées, travaux virtuels), manifeste `physics.suspension.*.kinematics`, `SuspensionKinematics` et `KinematicPose`.
- [contrat-hub-dessin.md](contrat-hub-dessin.md) : dessin du Hub de suspension (trois vues, couleurs de charge), avec la maquette HTML de référence.

## Acquis

- Prompt 01 : référence Porsche (sol plat, 400 Hz) : roulis 1,15 deg/g à 80 km/h et 0,87 deg/g à 150 km/h, plongée ~0,85 deg au freinage 250→80 km/h (118 m, 2,61 s), cabrage ~0,4 deg, couple au volant 30,8 N·m (lent) et 44,9 N·m (rapide), vibreur 4,04 N·m ; braquage induit nul par construction.
- Prompt 01 : spécification (tables précalculées, travaux virtuels, limites) rédigée dans le README physique ; le test « Fréquence FFB temps réel » échoue avant le plan 08 (348 envois/s au lieu de 360 ± 3 %), à signaler au prompt 06.
- Prompt 02 : `SuspensionKinematics` (Newton, tables débattement × crémaillère, lecture bilinéaire sans allocation) ; côté gauche, droite par `Mirrored()` ; débattement positif en compression ; pincement positif vers l'intérieur.
- Prompt 03 : roue guidée par les tables ; efforts par travaux virtuels, identiques au bit sans bloc ; `wheelAxis` facultatif.
- Prompt 04 : direction par crémaillère, couple par travail virtuel, Ackermann émergent, butée ; pivot et Ackermann de `steering` refusés avec `kinematics`.
- Prompt 05 : Porsche et Mercedes en double triangle estimé ; empreintes solveur à régénérer et Imola à vérifier en finalisation.
- Prompt 07 : hub de suspension masqué par défaut (F10), 3 vues alimentées par la pose publiée ; choix mémorisé au profil.
- Prompt 06 : `verify-quick.ps1` complet vert (273 contrôles, Godot compris) ; cadence FFB 358 à 360 envois/s (simulé et DirectInput) et physique à 1000 Hz, mesurées hors démarrage (le déficit de 348 venait de l'ouverture des périphériques, ~30 ms) ; docs physique, véhicules, FFB (essais Moza restants), headless et README racine (F10).

## Prompts

- [Prompt 01 — Référence et spécification](prompt-01.md) — Fait
- [Prompt 02 — Solveur cinématique pur](prompt-02.md) — Fait
- [Prompt 03 — Intégration dans le solveur](prompt-03.md) — Fait
- [Prompt 04 — Direction par la crémaillère](prompt-04.md) — Fait
- [Prompt 05 — Porsche et Mercedes : points d'ancrage](prompt-05.md) — Fait
- [Prompt 07 — Hub de suspension (masqué par défaut)](prompt-07.md) — Fait — dépend de 03, 04, 05
- [Prompt 06 — Validation, documentation, archivage](prompt-06.md) — Fait
