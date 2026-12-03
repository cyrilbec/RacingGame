# Contrat — imposteurs 8 vues

Lu par les prompts 05 et 07.

## Cuisson (Blender, `tools/blender/vegetation/impostor.py`, appelé par `build.py` après l'export)

- Source : le LOD0 de la variante, centré sur son pied.
- 8 vues : caméra orthographique d'azimut `θk = k · 45°` (k = 0..7), mesuré depuis +Z Godot (−Y Blender) vers +X, avec une élévation de 8°. Cadre carré de côté `S = max(2 · crownRadiusM, heightM) · 1,05`. Le pied est au bas du cadre, à 2,5 % de marge.
- Atlas `vegetation/<id>/<id>_v<n>_imp.png` 2048×1024 : 4 colonnes × 2 lignes de cases de 512², la case k en (k mod 4, k div 4), origine en haut à gauche.
  - RGB : albédo × ao, sans éclairage (émission seule) ;
  - A : couverture binaire, seuil 0,5, puis 2 pixels de débordement de couleur sous l'alpha nul.
- Atlas `<id>_v<n>_imp_n.png`, même disposition : normale dans le repère de la caméra de la vue k, codée `n · 0,5 + 0,5`.
- `extras` du nœud `LOD0` : ajouter `impostorSizeM = S`.

## Rendu (Godot, `src/RacingGame.Client/Track/VegetationImpostor.gdshader`)

- Maillage : un quad de `S × S` mètres, pied au bord bas, dans le plan local XY. Par instance : la transformation (position, lacet `yaw`, échelle `s`) et `INSTANCE_CUSTOM.x` = fondu.
- Sommets : panneau tourné autour de Y vers la caméra (verrou vertical).
- Choix des vues : `φ = atan2(dx, dz)` de la direction pied → caméra, en repère local de l'arbre (lacet retiré), ramené dans [0, 360°[. Puis `k0 = floor(φ / 45)`, `k1 = (k0 + 1) mod 8`, `t = fract(φ / 45)`.
- Couleur : `mix(atlas(k0), atlas(k1), t)`, alpha coupé à 0,5 (haché si `RenderFeature.AlphaHash`).
- Normale : chaque normale de vue tournée de `θk + yaw` autour de Y, vers le monde, puis mélangée par `t` et normalisée.
- Fondu : rejet tramé (matrice de Bayer 4×4) si `bayer(FRAGCOORD) > fondu`.
- Pas d'ombre portée (`cast_shadow = off`) : les ombres lointaines du plan 37 couvrent ces distances.
