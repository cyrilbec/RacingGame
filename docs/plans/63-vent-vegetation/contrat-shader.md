# Contrat — mouvement de la végétation (shaders)

Entrées globales, écrites une fois par image : `rg_wind` (vec4 : direction horizontale unitaire x2, `U` vitesse avec rafales, `Um`) et `rg_wind_scroll` (vec2, mètres). Godot : `shader_globals` ; Unreal : `MPC_RgWind`. Les fréquences sont constantes et lues sur le temps moteur : seules les amplitudes suivent le vent.

Communs : `gust = 1 + 0,35·bruit((pied - rg_wind_scroll) / 35 m)`, bruit dans [-1 ; 1] ; `r = clamp(U·gust / 18 ; 0 ; 1,4)` ; `q = clamp(U ; 0 ; 1)` (calme : immobile) ; `φ` = hash du pied (maille 6 m) ·2π.

## Tronc (A), arbre de hauteur `h`, sommet à la hauteur `y`

- `a = clamp(y / h ; 0 ; 1)²`
- `f = clamp(1,6 / sqrt(h) ; 0,2 ; 1,2)` Hz
- `d = a·q·h·(0,035·r^1,5 + 0,015·(0,15 + r)·sin(2π·f·t + φ))`, le long du vent
- abaissement : `y -= d² / (2·max(y ; 1))`

Cas : `h` = 10, sommet : `U` = 3 → inclinaison 0,024 m, oscillation ±0,048 m ; `U` = 18 → 0,35 m, ±0,17 m ; `U` = 0 → 0.

## Branches (B), poids `bw` = `UV2.x`, phase `p` = `UV2.y` (contrat-modele.md)

- le long du vent : `0,18·r·q·bw²·sin(2π·1,3·t + 2πp + φ)`
- vertical : `0,08·r·q·bw²·sin(2π·1,7·t + 4πp + φ)`
- fondu : `1 - smoothstep(120 ; 180 ; distance caméra)`

## Feuilles (matériaux de feuillage seuls)

- le long de la normale : `q·(0,004 + 0,035·r)·sin(2π·4·t + dot(position monde, (7,1 ; 5,3 ; 6,7)))`
- fondu : `1 - smoothstep(40 ; 70)`

## Imposteurs

Le haut du quad se décale comme le tronc (même `d` projeté sur l'axe droit du quad, pondéré par la hauteur au carré) : continuité au changement de niveau.

## Cartes AC et herbe

- Cartes : tronc avec `y` et `h` = hauteur au-dessus du pied et hauteur de la **composante connexe** du maillage ; feuilles : même formule.
- Herbe de hauteur `y/h` dans [0 ; 1] : `(y/h)²·q·(0,02 + 0,10·r)·(0,6 + 0,4·sin(2π·1,8·t + φ))` le long du vent.

## Interrupteurs

WindTrees coupe tronc et feuilles ; WindBranches coupe les branches ; WindGrass, WindImpostors chacun le sien. Effet coupé : géométrie d'origine.
