# Contrat — Matrice d’extension et procédure de bascule

Entrée : décision 107 approuvée, pilote 108 qualifié, plan aéro 110 terminé (sillage, écoulement transversal, `SCx` et sensibilités au sillage sourcés), références, preuves de coût et contrats techniques au dossier `docs/plans/etudes/migration-physique/`. Garder les montes existantes, conserver les données sources et enregistrer par voiture et monte la pression et la température initiales, les unités, les sources et l’incertitude.

| Lot | Scénarios à définir d’après les contrats 107 |
| --- | --- |
| Trains | Producteurs MacPherson, multibras, pushrod/pullrod, K&C paramétrique ; pompage et roulis séparés, anti-plongée/cabrage, butée, amortissement basse/haute vitesse asymétrique, effort de levage, compliance, compatibilité du débattement de part et d’autre sur trains liés |
| Pneus et surfaces | Plan sec, vibreurs et air, pluie de zéro à film variable, aquaplanage et allègement du couple, gomme/billes/débris, herbe/terre/gravier/sable/neige/glace, pénétration et traînée dissipative |
| États évolutifs | Températures par couche/zone (surface, masse, carcasse, gaz) avec ambiante météo, sous-cadence, pression/raideur/adhérence, usure et plat périodique, salissure et récupération, perte/reprise de contact, sorties visuelles/audio indépendantes du solveur |
| Montes | Slicks de profils différents, pluie, semi-slicks, route, rallye et diagonaux, par manifeste livré ou montage analytique |

Pour chaque phénomène, préciser ce que couvre un scénario existant, ce qui doit être adapté et ce qui reste à implémenter. Ajouter un scénario à la fois pour chaque propriété indépendante avec entrées et valeurs de référence, puis le faire passer dans le prompt d’implémentation correspondant. Si les équations ou seuils manquent, revenir au dossier de décision.

## Ordre de calibrage par véhicule

1. Vérifier masse, distribution, dimensions et rayon chargé. Sur banc de pneu, isoler raideur radiale, charge, angle, glissement et carcasse. Réserver un point en charge et en température.
2. Sur banc de train, imposer pose/charge au moyeu indépendamment de la loi de grip. Ajuster géométrie, rapports, ressorts, amortisseurs, butées, raideurs de roulis/pompage et compliance depuis les observables correspondantes.
3. Assembler et vérifier poids par roue, hauteurs, transfert, roulis et motricité dans des configurations réservées au contrôle. Vérifier l’assiette sous appui avec l’aéro du plan 110, en air libre puis derrière un meneur, sans retoucher les valeurs aéro calibrées par l’essai A3 ; un écart se localise d’abord dans la suspension. Localiser chaque écart dans son sous-système avant tout nouvel ajustement.
4. Valider chaque monte avec les scénarios du dépôt et les cibles sourcées. Documenter les estimations. Conserver des essais qui séparent l’influence d’une modification pneu et d’une modification châssis.

## Bascule et retour arrière

Bascule d’une voiture après contrôle des cibles, de ses montes, du reset, des empreintes et de l’essai en jeu. Consigner manifeste/révision d’origine et cible, résultat des tests, identités des rejeux et des caches. Recalculer les trajectoires optimales ou données IA affectées avec l’outillage en place. Vérifier le rejet explicite d’une ancienne donnée incompatible. Une grille mixte doit utiliser le bon mode pour chaque voiture. En cas d’échec, revenir au manifeste historique à la prochaine composition et rétablir les artefacts correspondants. Conserver la voie historique à l’issue du déploiement.

Les extensions capteurs passent par l’hôte si elles sont nécessaires. Quand un champ de vue est ajouté, vérifier parité API C, en-têtes et consommation par les clients. Le son et l’affichage lisent les sorties physiques.
