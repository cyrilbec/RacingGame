# Contrat — modèle 3D (kn5 → GLB)

Lu par les prompts 05, 06, 08. Repère : `contrat-repere.md`. Noms des nœuds du mod : `contrat-inventaire.md`.

## Outil

`tools/assetto_corsa/import_ac_car.py <dossier_mod> --out <fichier.glb> [--skin <nom>] [--max-texture 2048] [--map <table.json>]`

- Réutilise `kn5.py` (`Kn5`, `Kn5Node`) et les fonctions de texture de `ac_visual.py` (`_texture` ~l.213, `_encode` ~l.64). Ne modifie pas le comportement de `import_ac_track.py`.
- Lit `<dossier_mod>/<nom>.kn5` (le plus gros kn5 hors `_lod_`, `collider`). Textures : celles du kn5, remplacées par les fichiers de même nom de `skins/<skin>/` (défaut : premier dossier de `skins/` par ordre alphabétique).
- Applique la conversion AC → GLB du repère à la racine (une rotation, pas de miroir), garde la hiérarchie et les noms, puis renomme selon la table `--map` (JSON `{ "NOM_AC": "NomJeu" }`). Une entrée dont le nœud est absent fait échouer l'outil.
- Saute : nœuds de dégâts et de saleté invisibles (`_damage`, `DAMAGE_`, `_dirt` si `isVisible = false`), ombres (`SHADOW`), LOD. Les nœuds du pilote sont absents du kn5 de la voiture.

## Matériaux (glTF PBR métal-rugosité)

| Shader AC | glTF |
|---|---|
| `txDiffuse` | `baseColorTexture` (JPEG si opaque, PNG si alpha) |
| `txNormal` | `normalTexture` |
| `txMaps` (R spéculaire, G brillance, B réflexion) | `metallicRoughnessTexture` : G_glTF = 1 − G_AC, B_glTF (métal) = 0 |
| `ksEmissive` (propriété) | `emissiveFactor` |
| shader `*Alpha*`, `*glass*` | `alphaMode: BLEND` |
| shader `*AT*` | `alphaMode: MASK`, `alphaCutoff` 0,5 |
| `txDetail`, `txDamage`, `txDust`, couches multicouche | ignorés |

Textures ramenées à `--max-texture` px au plus (côté le plus long). GLB finale ≤ 60 Mo, sinon relancer à 1 024 pour les textures hors carrosserie et le signaler.

## Nommage attendu par le jeu

Référence : sortie de `tools/blender/prepare_amg_gt3.py` (`rewrite_glb` ~l.259) et `mercedes_amg_gt3/model.tscn`.

| Rôle | Nom dans la GLB ou `model.tscn` | Source dans le mod |
|---|---|---|
| Roues (pivot) | `WheelFrontLeft`, `WheelFrontRight`, `WheelRearLeft`, `WheelRearRight` | `WHEEL_LF`, `WHEEL_RF`, `WHEEL_LR`, `WHEEL_RR` |
| Étriers | `<Roue>/<Roue>Caliper` | `SUSP_xx` ou nœud d'étrier de l'inventaire |
| Pneus déformables | `visual.tireDeformation.tireMeshes` | maillages de pneu de l'inventaire |
| Volant | pivot `SteeringWheel` + `steering_wheel_group_path` | `STEER_HR` (et `STEER_LR` masqué) |
| Essuie-glace | `visual.wipers.blades[].node`, marqueurs `WiperPivot`, `WiperMotor` | nœud cible de `car_wiper.ksanim` (inventaire), pivot = origine du nœud |
| Rétroviseurs | `visual.nodes.centerMirror`, `sideMirrors` | `REARMIRROR`, `MIRROR_L`, `MIRROR_R` (`mirrors.ini`) |
| Œil du pilote | `DriverEye` (Marker3D) | `car.ini [GRAPHICS] DRIVEREYES` converti |
| Feux stop | `BrakeLightLeft`, `BrakeLightRight` | nœuds `BRAKE` de `lights.ini` (centre de la boîte englobante) |
| Écran | `dashboardDisplay.node` | nœud d'écran de l'inventaire |

## Contrôles géométriques de la GLB (après conversion, en mètres)

Empattement (centres `WheelFront*` → `WheelRear*` sur Z) = 2,453 ± 0,03 ; voie avant (X) = 1,671 ± 0,03 ; voie arrière = 1,599 ± 0,03 ; roues avant en −Z ; `DriverEye` en x < 0 (à gauche). `tools/glb_geometry.py` sert à les mesurer.
