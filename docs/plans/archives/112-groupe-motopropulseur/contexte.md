# Chantier « Groupe motopropulseur » — contexte

Conception du plan : faits établis, constats, décisions. Jamais lu par un prompt. La demande d’origine est `docs/todo/evolution-moteur-physique.md`.

## Faits établis (2026-12-11)

- Moteur (`Simulation/PowertrainModel.cs`, `UpdateEngineCombustion` ~101) : la table `torqueCurve` donne un couple **net**. Le frein moteur est une droite de 20 à 44 N·m (`EngineDynamicsSpecs.EngineBrakeNmAtIdle` et `EngineBrakeNmAtRedline`), sans lien avec la cylindrée. Le couple est mis à l’échelle par `clamp(boost/max, 0,45, 1)`. Limiteur, calage, ralenti, carburant et cartes moteur existent.
- Turbo (`UpdateTurbo` ~216) : pression absolue, montée et descente du premier ordre, restricteur, anti-lag ; pas de wastegate explicite ni de courbe de pression disponible selon le régime.
- Hybride, ERS et push-to-pass : absents du code et du schéma. La fiche de l’IndyCar le note.
- Transmission : embrayage à capacité et thermique, boîte à trois types et quatre phases, différentiels ouvert, à précharge et verrouillage, autobloquant à rampes, visqueux et actif ; rendement fixe de 0,88. Elle est déjà physique ; le plan ne fait que sourcer ses valeurs.
- Freins (`VehicleSimulator.DriverAids.cs` ~31–47, `VehicleSimulator.cs` `UpdateWheelRotation` ~467) : couple = pédale × couple maximal × ABS ; ni coefficient de plaquette, ni fading. La thermique utilise des constantes codées en dur (7000, 0,003, plafond 950 °C, ambiante 20 °C) et le refroidissement ne dépend pas de la vitesse.
- Direction : l’assistance a été retirée (`SteeringSpecs`). La conception des plans 107 à 109 (`docs/plans/etudes/migration-physique/conception.md`, « Couple FFB ») la réintroduit sous forme d’une courbe `A(T_bt)` en fonction du couple de la barre de torsion, implémentée au prompt 05 du plan 108.
- Données du parc : la plupart des rapports, ponts et couples de frein sont des estimations, ainsi que le turbo de l’IndyCar. La Cup est la mieux sourcée. Seule l’IndyCar a un turbo.

## Fiche de cadrage

- **Symptôme** : l’IndyCar n’a ni hybride ni push-to-pass. Les freins ne fatiguent jamais et refroidissent de la même façon à l’arrêt et à 250 km/h. Le frein moteur est un réglage sans source.
- **Réussi si** : scénarios des contrats tenus, avec les empreintes historiques identiques au bit près. En jeu :
  - IndyCar à Road Atlanta : push-to-pass et déploiement hybride perceptibles en sortie de virage, récupération ressentie au freinage ;
  - GT3 R à Sebring : freins qui fatiguent sur un relais long, puis récupèrent en ligne droite.
- **Priorité** : fidélité physique (paramètres sourcés, un essai d’identification par paramètre).
- **Périmètre** : parc actuel (GT3 R, AMG GT3, Cup, IndyCar) ; frottements et pompage du moteur, wastegate, push-to-pass, hybride de l’IndyCar, thermique et coefficient de friction des freins, sourçage de la transmission et de la courbe d’assistance.
- **Hors périmètre** : autres catégories (route, électrique, rallye), Torsen, chaîne hydraulique de freinage, modèle électrique détaillé du stockage, stratégie de l’IA pour le push-to-pass et l’hybride, outil de lecture des vidéos embarquées (refusé par l’utilisateur), implémentation de l’assistance de direction (plan 108).
- **Ordre** : après le plan 109 : 107 → 108 → 110 → 109 → 112. La résistance au roulement, `SCx` et la suspension sont figés avant le calibrage du groupe motopropulseur.

## Options retenues (choix de l’utilisateur, 2026-12-11)

| Lot | Retenue | Écartée |
| --- | --- | --- |
| Hybride | Moteur électrique sur le vilebrequin, côté moteur de l’embrayage, ce qui permet le redémarrage ; plafonds de couple, de puissance et d’énergie ; rendements constants | Modèle électrique du supercondensateur : aucune donnée publique |
| Push-to-pass | Hausse de la pression cible de la wastegate, bornée par la pression disponible du compresseur ; quota | Couple ajouté fixe : effet synthétique |
| Freins | `μ(T)/μ_nom` sur le couple maximal, disque à capacité thermique unique, convection `h0 + k·V^0,8` et rayonnement | Chaîne hydraulique complète : données rarement publiques |
| Moteur | Frottements de Chen-Flynn (Heywood, *Internal Combustion Engine Fundamentals*, chap. 13) et pompage à gaz fermés ; la courbe publiée est le couple effectif | Garder la droite de frein moteur : réglage sans source |
| Direction | Sourçage et contrôle de la courbe du plan 108 | Seconde implémentation : doublon |

## Pré-mortem

| Cause d’échec plausible | Parade |
| --- | --- |
| Empreintes historiques modifiées | Scénarios au bit près sans bloc (prompts 01, 04 à 07) |
| Frein moteur compté deux fois (droite historique et frottements) | Cas M3 et M4 du contrat moteur |
| Énergie hybride non conservée ou dérive du quota en flottant | Cas H5 ; quota en `double` (cas P1) |
| Données de l’hybride IndyCar 2026 incomplètes | Prompt 02 : valeur marquée estimation, avec son incertitude |
| Fading imperceptible ou excessif | Essai en jeu de la GT3 R (prompt 11), valeurs μ(T) sourcées |
| Rejeux anciens illisibles après l’ajout de commandes | Prompt 08 : relecture d’un ancien rejeu, champs nouveaux à faux |
| Coût du pas | Banc temps réel aux prompts 08 et 13 |
| Adversaires désavantagés sans déploiement | Question ouverte ci-dessous ; l’IA garde la récupération au freinage |

## Questions ouvertes

- Stratégie de l’IA pour le push-to-pass et le déploiement : hors périmètre. À trancher avant la recette en grille.

## Décisions

- 2026-12-11 : quatre lots retenus, essai final IndyCar et GT3 R, priorité à la fidélité, plan après 109, sans outil de lecture des vidéos embarquées.
