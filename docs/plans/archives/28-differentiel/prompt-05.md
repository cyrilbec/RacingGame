# Prompt 05 — Autobloquant des trois voitures

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-rampes.md](contrat-rampes.md).

- **Objectif et périmètre** : remplacer, dans les 3 manifestes, les champs d'essieu arrière par un bloc `rampLsd`, puis régénérer les empreintes avec justification.
- **Fichiers de départ** : différentiel arrière des manifestes de `src/RacingGame.Client/vehicles/` :
  - `2024_porsche_992_gt3_r` ~l.296-301 (55 / 44 / 28) ;
  - `porsche_992_gt3_cup` ~l.1447-1457 (98 / 52 / 35) ;
  - `mercedes_amg_gt3` ~l.1341-1351 (80 / 40 / 25).
  - Les valeurs sont la précharge en N·m, puis le blocage traction et frein en %.
- **Règle de choix :**
  - `preloadNm` du bloc = 2 × l'ancienne précharge (ΔT).
  - `frictionCoefficient` 0,1 (disques en bain d'huile), `frictionFaces` 8, `frictionRadiusMeters` 0,05 et `rampRadiusMeters` 0,04, sauf source publique citée.
  - Angles tels que `L_traction` = ancien % traction / 100 et `L_frein` = ancien % frein / 100 : `θ = atan(μ·n·r_f/(r_r·L))`, arrondi à 0,5°.
  - Noter chaque calcul dans le README de la voiture, s'il existe, sinon en commentaire du commit.
- **Avant de régénérer :**
  1. Lancer `RG_ONLY=Dynamics|Handling|virage|skidpad` avant et après la migration, et relever les écarts dans « Acquis ».
  2. Régénérer : `--update-fingerprints`. Si `SolverRevision` existe (plan 27 fusionné), incrémenter `SolverRevision.Current`.
  3. Commit dédié qui justifie le changement voulu.
- **Scénarios d'itération** : `RG_ONLY=autobloquant à rampes|VehicleContract|Empreinte du solveur` ; fin de prompt : headless complet.
- **Critère de sortie** : manifestes valides (`python -I tools/validate_vehicle_schema.py`) ; scénarios verts après régénération.
- **Essai en jeu à demander** : 992 GT3 R à Imola. Sorties de Rivazza et de la Variante Alta à l'accélérateur : motricité, rotation, aucun sous-virage de traction marqué.
