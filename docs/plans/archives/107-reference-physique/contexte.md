# Chantier « Référence et décision de physique » — contexte

## Cadrage

Le parc doit évoluer vers une architecture suspension et pneumatique commune à partir de données publiques et d’essais séparateurs. La référence à mesurer couvre la stabilité verticale, l’arrêt, le glissement combiné et le coût en charge. La cible de conception complète est dans le prompt local `docs/todo/evolution-modele-global.md` ; sa réponse est `docs/plans/etudes/migration-physique/conception.md`. Elle recommande une option hybride : extension structurée des composants actuels, avec remplacement de l’adhérence statique et du paramétrage redondant du pneu. Le choix du modèle et les écarts chiffrés acceptables dépendent de cette étude et des mesures.

Critères de sortie du programme : ancienne configuration identique au bit, nouveau mode déterministe sans allocation par pas, cadences physiques et FFB tenues sur un banc avec 31 adversaires, conformité aux cibles sourcées, et recette en jeu. Priorité aux invariants de stabilité, de compatibilité et de temps réel, puis à la fidélité mesurable. Les changements de moteur, d’aides, de physique des collisions extérieures ou de pipeline graphique sont hors périmètre.

Ordre des chantiers : 107 → 108 (pilote GT3, aéro actuelle) → 110 (sillage, vol, calibrage aéro) → 109 (migration du parc sur l’aéro finale).

## Options à départager

| Option | Gain recherché | Risque et coût |
| --- | --- | --- |
| Étendre les composants actuels | Réutiliser les tables cinématiques, la roue non suspendue et le pneu brush, puis combler les écarts attestés | Pilote rapide, couverture des architectures liées et interactions à démontrer |
| Nouveau couple suspension–pneu activé par véhicule | Donner une responsabilité unique à chaque état, effort et transfert | Migration réversible par véhicule, davantage de calibrage et de tests de frontière |
| Référence multibody et pneus à efforts concentrés | Comparer les gabarits de trains et les modèles Fiala transitoire et TMeasy, avec un référentiel analytique ou hors ligne | Couverture large, coût et accessibilité des paramètres à vérifier pour le temps réel |

Les modèles de trains et de pneus de Chrono servent à comparer les degrés de liberté et l’identifiabilité des paramètres. [Chrono::Vehicle](https://api.projectchrono.org/development/vehicle_overview.html) · [Modèles de pneus](https://api.projectchrono.org/development/wheeled_tire.html)

La mesure historique est commune aux options. Avant toute implémentation, soumettre le choix à l’utilisateur à partir des écarts et du coût mesurés. Une option écartée pour manque de données publiques, instabilité, allocation, incompatibilité ou cadences insuffisantes est consignée. Si une comparaison verticale ou à l’arrêt départage encore deux candidats, faire une expérience déterministe sur banc isolé et consigner son verdict.

## Pré-mortem

Un modèle plausible peut échouer par double comptage des efforts au moyeu, interaction entre compliance et carcasse, données non identifiables, rejeux invalidés ou banc solo trop favorable. Le contrat de décision doit associer chacun à un essai d’acceptation. Le premier essai en jeu est prévu à Sebring en GT3 R, sur vibreur et à basse vitesse. L’IndyCar à Road Atlanta vérifie ensuite l’assiette sous fort appui.
