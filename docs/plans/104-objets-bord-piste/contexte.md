# Chantier « Objets de bord de piste » — contexte

## Faits établis

- Le chargement des obstacles fixes passe par StagePackage et StageCollisionQuery ; les contacts ont aujourd'hui une friction et une restitution fixes. Le solveur de caisse effectue aussi des recherches continues de collision.
- TracksideField charge séparément l'habillage ; les instances publiées par SceneInfo sont statiques. Il n'existe pas d'association automatique établie entre obstacles et objets visibles.
- Les clients Godot et Unreal présentent tous deux des objets de bord de piste. Tout état dynamique partagé doit traverser RacingGame.Host.Contract.
- La cadence par défaut de la physique est 1 000 Hz ; 2 000 Hz est également une configuration prise en charge. La cadence réelle se mesure au banc sur une machine au repos.

## Décisions

- L'utilisateur choisit une simulation partagée : plots et panneaux mobiles, panneaux cassables ; pneus fixes, sans mouvement visible, mais amortissant le choc.
- Priorité : ressenti et maintien des cadences. Les objets déplacés restent à leur place pendant la session et sont réinitialisés au redémarrage.
- Les autres options envisagées : limiter d'abord le périmètre aux pneus et plots, ou limiter les objets légers à une réaction visuelle. Elles n'ont pas été retenues.
- Le coût CPU, la stabilité d'un contact souple dans le solveur actuel et la correspondance des données de circuit restent à mesurer. Ces inconnues peuvent changer la conception : le présent plan s'arrête après l'expérience, avant de figer les contrats d'implémentation et de déploiement.
- Après les résultats, choisir les modèles, fixer des seuils motivés, et rédiger un plan de réalisation couvrant le pilote, les deux clients, tous les circuits et la validation finale. Ne pas généraliser un prototype non validé.