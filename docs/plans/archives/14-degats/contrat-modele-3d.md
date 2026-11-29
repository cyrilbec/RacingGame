# Contrat — modèle 3D endommageable

Lu par les prompts 07 et 08. Un prompt peut ajouter un nom, pas en renommer.

## GLB de la Porsche (`2024_porsche_992_gt3_r.glb`)

- **Chemins existants** : tous les chemins de nœuds cités par `vehicle.json` (`Asset/COCKPIT_HR_185/...`, roues, essuie-glaces, feux) restent identiques. Avant l'export, la liste est comparée à celle d'origine.
- **Pièces détachables** : nœuds séparés `dmg_splitter` et `dmg_wing`, masqués par le client quand `SplitterDetached` ou `WingDetached` est vrai. Les ouvertures laissées dans la caisse sont bouchées (face intérieure sombre).
- **Formes de déformation** (morph targets glTF, blend shapes Godot) sur chaque maillage de carrosserie extérieure :
  - une forme `dmg_<zone>` par zone (`dmg_front`, `dmg_frontLeft`… `dmg_roof`, noms camelCase de `DamageZone`). Une zone sans géométrie concernée peut être omise.
  - à poids 1, le déplacement maximal vaut `maxCrushMeters` de la zone (contrat specs), vers l'intérieur, avec une décroissance sur environ 0,3 m et un froissement irrégulier (bruit déterministe).
  - poids appliqué par le client = `CrushMeters[zone] / maxCrushMeters`.
- **Repère et échelle** : inchangés (1 unité = 1 m, mêmes axes que l'original). Les sondes `chassisGroundProbes` générées depuis le GLB ne sont pas régénérées.
- **Sauvegarde** : l'original est conservé à côté (`.orig.glb`, non suivi par git) jusqu'à la validation en jeu.
