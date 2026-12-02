# Prompt 02 — Shader de carrosserie multicouche

Modèle : Sonnet, thinking medium

Contrats à lire : [contrat-materiaux.md](contrat-materiaux.md), [contrat-carsurface.md](contrat-carsurface.md).

- Objectif : peinture à paillettes, vernis, effet nacré et peau d'orange sur les rôles `paint`, `carbon`, `metal` et `trim`, pour le joueur et les adversaires.
- Fichiers à créer :
  - `src/RacingGame.Client/Vehicle/CarSurface.gdshaderinc`, `CarSurface.gdshader` et `CarSurfaceDouble.gdshader` ;
  - `VehicleSurfaceMaterials.cs`, plus les types de lecture `VehicleMaterialRoles` et `VehiclePaintSettings`, à côté de la chaîne `DamageZoneNames`.
- Fichiers à modifier :
  - `VehicleView.cs` : `Register(...)` vers la ligne ~253 ;
  - `OpponentVehicleView.cs` vers la ligne ~40.
- Motif de recopie : `VehicleTireDeformation.cs` lignes ~137-206 ; `VehicleHarness.cs` lignes ~43-69.
- Implémenter **toute l'interface** du contrat, y compris les uniformes réservés à valeur neutre : les prompts 04 à 06 n'ajoutent que de la logique. Les bruits (`hash33`, `valeur_bruit3`) sont des fonctions de l'include.
- Pas d'allocation dans `Present`. Mettre en cache les `StringName` des paramètres.
- Fin : `./tools/capture-car-render.ps1 -Tag 02-peinture -Compare 00-reference`. Lire la planche (Read, une fois) et corriger ce qui saute aux yeux :
  - pièces noires ou roses ;
  - paillettes visibles comme du bruit à distance ;
  - vernis granuleux (voir le contrat) ;
  - pneus ou vitres touchés par erreur.
  Deux itérations de réglage au plus.
- Validation : exception du plan (index).
- Critère de sortie : capture sans erreur ; la planche montre les paillettes en `roue` et `34avant`, et une carrosserie au moins aussi nette qu'avant.
- Acquis à proposer :
  - les valeurs finales de `flake_normal` et `flake_density` ;
  - le chemin de la planche ;
  - le temps GPU.
