# Contrat — Migration du pilote

## Entrée et garde-fous

Avant toute modification du code, disposer de la référence et de la décision approuvées dans `docs/plans/etudes/migration-physique/`. Réviser les prompts avec leurs contrats mathématiques figés. Une formule, une convention ou un seuil manquant bloque la tâche concernée.

La sélection est déterminée à la composition pour chaque véhicule et conservée pendant une session. Bloc absent : historique, mêmes opérations flottantes et mêmes bits. Bloc inconnu, invalide ou incomplet : erreur explicite de chargement. Revenir au manifeste historique à la prochaine composition. Aucune conversion silencieuse à partir d’une ancienne valeur sans provenance.

Fixer les identités de configuration/solveur et leur interaction avec le contenu, le rejeu, la trajectoire optimale et les caches IA. Tester la lecture des métadonnées historiques, leur interprétation selon la politique approuvée et le rejet d’une combinaison incompatible. Couvrir les grilles mixtes et `Reset`. Conserver les cas historiques de `solver.json`, même si de nouvelles entrées sont nécessaires.

## Interfaces de calcul

ISO 8855 (+X avant, +Y gauche, +Z haut), grandeurs SI dans le cœur, conversion explicite aux interfaces existantes. Compression positive en bosse. Distinguer carrossage local et carrossage rentrant utilisé par le pneu. Garder la convention de contact `side = normal × forward` et la vitesse relative longitudinale `ωr − Vx` quand le modèle la réutilise. Valider le signe de chaque changement de repère et la symétrie gauche/droite.

Un état et un écrivain par phénomène. Fixer pour chaque entrée si elle vient du début du pas, de la résolution courante ou du pas précédent. Chaque force et moment de contact est appliqué une fois, avec son bras de levier. Chaque état de relaxation et de compliance a sa propre contribution et son essai d’identification. Le FFB est le résultat mécanique projeté à la direction. Les sorties présentation/audio n’alimentent aucun calcul d’effort.

## Acceptation

Scénarios d’abord, avec leurs tolérances figées. Ajouter des cas masse/raideur/amortissement, énergie passive, rebond et perte/reprise de contact, pompage et roulis, réaction à l’appui, freinage/braquage combiné et miroir, arrêt sous et au-dessus de la limite statique, couple par travail virtuel. Ajouter tests de chargement et preuves historiques et nouveau mode aux fréquences retenues, reset, grille mixte et série/parallèle. Les scénarios introduits doivent échouer sur le chemin opt-in incomplet avec une cause attendue.

Chaque paramètre du bloc opt-in figure dans la table paramètre → source → essai du contrat de calibrage ; les valeurs dérivées (angle de saturation, longueur de relaxation) ne sont pas saisies dans le manifeste.

Critères de sortie : seuils du dossier d’étude tenus, 0 octet alloué par pas échauffé, empreintes déterministes, cadence et FFB acceptés sous charge selon le banc, retour arrière démontré et recette en jeu consignée. Les effets hors périmètre du pilote restent couverts par les régressions et sont traités au plan 109.
