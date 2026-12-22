# Cadrage de l’IndyCar 2026 sur circuit routier

Statut proposé pour l’exécution des sept phases demandées — décidé (amélioration physique incrémentale). Les seuils expérimentaux ci-dessous sont des propositions à figer avant les essais.

## Symptôme

Le pilote veut identifier le début de saturation avant, le retour d’adhérence et la nature du revêtement, y compris en appui. Les médianes de couple stabilisé ne renseignent ni sur la précocité ni sur la lisibilité de ces événements. Sans point zéro, on risque de préférer un volant simplement plus lourd.

## Réussi si

Sur banc, conserver la pureté à 0,001 N·m dans les conditions du test existant, le déterminisme et la cadence. En jeu, sur IndyCar à Long Beach si les deux versions sont disponibles, améliorer la détection de saturation et l’identification du relief à effort égalisé. Exiger les deux résultats indépendamment. Un gain de préférence seul reste un résultat subjectif.

## Priorité et hors périmètre

Fidélité et stabilité d’abord, discrimination tactile ensuite. IndyCar Road sur sec en priorité. Autres véhicules et pluie en non-régression. Ni refonte graphique, ni nouveau matériel obligatoire pour le banc logiciel, ni copie de contenu rF2.

## Contraintes dures

Physique à 2 000 Hz, sortie cible 1 000 Hz sur configuration compatible. Tout nouveau bloc absent conserve le chemin historique au bit près. La vérité expérimentale prime sur le rapprochement avec un autre jeu.

## État existant

- [Fiche IndyCar](../../../content/vehicles/indycar_2026_road/SPECIFICATIONS.md) et [mesures de direction](../../force-feedback.md). Le journal Long Beach a déjà servi au réglage. Réserver d’autres passages pour le contrôle.
- Dans src/RacingGame.Physics, Components/Tires/DiscreteBrushModel.cs, Step calcule forces, moment de brosse, torsion et glisse. VehicleSimulator.Tires.cs, TrySampleTireContact sonde déjà cinq points selon configuration. VehicleSimulator.Soil.cs, RoadProfileHeight évalue la rugosité au moyeu.
- Components/Steering/SteeringModel.cs, ColumnOutput et Components/Aero/AerodynamicsModel.cs, AeroLoads.Add portent le couple et l’appui. Le signal passe ensuite par ForceFeedbackProcessor.Update et DirectInputWheelService.TrySend.
- tools/rf2/rf2_journal.py, record et tools/rf2/rf2_compare.py, corner_metrics permettent un premier diagnostic. Un rejeu plat ne tranche pas le relief.

## Options

| Voie | Gain visé | Coût et risque | Retour arrière |
|---|---|---|---|
| Mesurer et recaler les seules valeurs identifiables | Effort en appui | Faible, ne traite pas la texture spatiale | Manifeste |
| Sept phases avec essais isolés | Grip et route en simultané | Dix tâches, risque de compensation entre paramètres | Une activation par sous-système |
| Anneau rigide et enveloppement complet | Obstacles courts | Données modales et coût inconnus, cadence non démontrée | Prototype hors moteur |

La [présentation technique TNO sur MF-Swift](https://publications.tno.nl/publication/34606988/ORSVMS/schmeitz-2013-mftyre-presentatie.pdf#page=22) illustre la distinction entre profil géométrique et profil ressenti par le pneu. Elle ne fournit pas de paramètres Firestone.

## Option retenue et pourquoi

Les sept phases demandées permettent de commencer par le recalage quand il suffit. Une refonte du pneu entier nécessiterait des données encore absentes. Le périmètre est décidé, chaque changement de loi reste soumis à sa preuve.

## Mesures préalables

Premier incrément, comparer rampe de braquage et passage sur une bosse avant gauche, puis combiner les deux sans modifier la voiture. Séparer défaut de modèle, géométrie de piste et transmission matérielle.

## Pré-mortem et parades

- Gain trompeur dû au poids du volant → égaliser sous la limite et verrouiller les réglages.
- Texture répétitive ou doublée → profil spatial vérifié, retrait du relief déjà maillé et passage plat témoin.
- Surapprentissage → autre session réservée, pneus et charges documentés.
- Cadence instable ou énergie injectée → banc temps réel, bilan mécanique et retour à la dernière variante valide.
- Essai reconnaissable → masquer l’identité si possible et documenter les indices restants.

## Questions ouvertes

Disponibilité de mesures physiques indépendantes, base, référence de piste commune et participants à consigner au premier relevé. Sans capteur, aucune affirmation sur le couple mécanique réellement délivré.
