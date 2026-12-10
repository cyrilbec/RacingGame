# Prompt 01 — Auditer et convertir le mod
Modèle : Haiku, thinking medium

Contrats à lire : [contrat-package.md](contrat-package.md).

Inventorie en lecture seule `E:\Projets\RacingGame-ressources\ac_cars\2026_indycar_road` : variante/livrees, formats, donnees accessibles, licence, noeuds/roues/cockpit/ecran et son. Liste noms et tailles, n'ouvre pas les gros binaires. Lis seulement les points d'entree necessaires de import_ac_car.py, ac_visual.py, kn5.py, ac_car_data.py.

Reutilise l'importeur ; si une capacite manque, ajoute un chemin borne et fixture synthetique sans regression. Prepare le GLB dans `content/vehicles/indycar_2026_road/`, temporaires dans artifacts/indycar-2026-road. Documente inventaire, dimensions, orientation, noeuds et licence dans SPECIFICATIONS.md. Pas de manifeste physique. Aucun asset non autorise dans Git. Si licence ou conversion bloque, rapporte les preuves et une alternative conforme.

Controle cible : tests de l'importeur touche et inspection orientation, dimensions, roues, materiaux, cockpit. Pas de validation globale. Puis check_plans et commit explicite sans index. Compte rendu max cinq lignes.

