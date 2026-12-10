# Chantier IndyCar 2026 Road - contexte

Conception du plan : faits etablis, constats, decisions. Jamais lu par un prompt.

## Faits etablis (2026-12-10)

- Source demandee : `E:\Projets\RacingGame-ressources\ac_cars\2026_indycar_road`. La liste montre un KN5 Dallara IR-18 avec aeroscreen, data.acd, sons, textures, skins, cockpit et animations ; aucun binaire ouvert.
- Le depot decouvre les vehicules via content/vehicles/<id>/vehicle.json. README des vehicules decrit GLB, roues animables, manifeste, fiche et controles.
- Importeurs : import_ac_car.py, ac_visual.py, kn5.py et ac_car_data.py. Mercedes AMG GT3 est une reference de completude, pas de valeurs a copier.
- Check plans n'accepte que Haiku/Sonnet/Opus. Selon le budget, prompts Haiku medium avec agents Luna effort Medium, sans delegation.
- Worktree E:\Projets\RacingGame-plan-106, branche feature/indycar-2026-road, origine origin/main.

## Decisions

- Un package pour variante Road et livree fournie ; pas de systeme generique de livrees.
- Donnees mod = entrees a convertir, pas verite constructeur. Documenter source/unite/conversion/statut ; rien inventer ni copier.
- Integrer visuel, physique representable, cockpit, affichages, vues, sons autorises et pipelines disponibles. Pas de code client propre sans lacune demontree.
- Redistribuer seulement assets autorises ; sinon rapporter blocage et ne pas inclure.
- Reussite : package decouvert/charge, roues et cockpit utilisables, manifeste valide, fiche sourcée, scenarios passants, validation finale et essais manuels rapportes.
- Decoupage en cinq lots : audit/conversion ; physique ; scene/cockpit/audio ; verification ; finalisation. Un modele roulant approximatif seul est insuffisant.

