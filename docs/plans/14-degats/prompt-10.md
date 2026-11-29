# Prompt 10 — Calibration Mercedes-AMG GT3

Modèle : Sonnet, thinking low

Contrats à lire : [contrat-specs.md](contrat-specs.md).

- **Objectif** : section `physics.damage` de la Mercedes-AMG GT3 calibrée comme celle de la Porsche (prompt 03) : un tour propre ne cause aucun dégât, un choc franc en cause, ordres de grandeur justifiés.
- **Périmètre** : `vehicle.json` de `mercedes_amg_gt3` uniquement. Pas de modèle 3D, pas de formes `dmg_<zone>` (prompt 07 et clôture du plan). Si la Mercedes n'a pas de sphères de collision nommées par zone, les zones se déduisent par `DamageZoneRules.FromCenter` ; aucune édition de la géométrie.
- **Mesures** : outil du prompt 03 (même option ou scénario), exécuté sur la Mercedes sur chaque circuit livré en `LapDriver`. Même mesure sur les chocs du prompt 02 à 60 km/h de face.
- **Réglage** dans le `vehicle.json` de la Mercedes
  - Seuils élastiques et charges `bend*` / `slowLeak*` au moins 1,5 fois au-dessus du maximum d'un tour propre.
  - Écrasement à 60 km/h de face entre 0,2 et 0,45 m, comme pour la Porsche.
  - Masse, inerties et raideurs de zone : valeurs du véhicule, pas de copie de celles de la Porsche.
- **Scénarios** (« Dégâts ») : un tour complet en `Full` donne `EventCount == 0` sur la Mercedes ; seuils figés dans le scénario avec leur justification. Le scénario Porsche reste inchangé.
- **Scénarios d'itération** : `RG_ONLY=Dégâts`.
- **Doc** : tableau des mesures et seuils Mercedes ajouté à `docs/degats.md`, section séparée de la Porsche.
- **Sortie** : écart à une valeur de la Porsche de plus d'un facteur 2 signalé dans le compte rendu, avec la raison (géométrie ou masse différente).
