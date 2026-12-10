# Prompt 01 — Détection GLB et manifeste pilote de Sebring

Modèle : Sonnet, thinking medium (décisions de modélisation et paramètres physiques)

Contrats à lire : [contrat-realisations.md](contrat-realisations.md).

- Écrire un outil réutilisable dans `tools/content/`. Lire les GLB référencés par le manifeste de Sebring, parcourir nœuds, meshes et matériaux, composer les transforms et rapprocher les candidats de `trackside.json`, `dressing.json` et `obstacles.json`. Réutiliser les lecteurs GLB existants. Préserver les GLB source.
- Classer rigides, pneus et mobiles. Grouper les pneus contigus en segments avec face, course et butée. Pour chaque candidat, produire source, pose, famille, correspondance et raison. Lister les associations ambiguës, les meshes fusionnés et les éléments présents uniquement dans les fichiers de placement.
- Générer un manifeste stable pour Sebring et prévoir un fichier de corrections qui survit à la régénération : ajout, exclusion, reclassement et liaison explicite. Indiquer quelles instances visuelles et collisions sont remplacées. Un objet ambigu garde son état existant.
- Initialiser les valeurs de chaque profil et documenter estimations, plages et manœuvres de réglage. Choisir au moins un mur témoin, un segment de pneus et un panneau pilotables. Si le GLB est fusionné, utiliser un placement vérifié et prévoir son isolat de rendu au prompt 05. Signaler un blocage seulement pour une association indispensable qui reste impossible.
- Figer le format et les points d'entrée physiques et de chargement dans le contrat. Proposer les acquis à l'orchestrateur. Produire deux inventaires identiques à partir des mêmes sources et vérifier qu'une correction explicite est conservée.
