# Contrat — sol scanné et relief (Unreal)

Lu par les prompts 04 et 05.

## Classes de surface

Classe de chaque matériau de sol : la classification que l'import utilise déjà pour les surfaces (rechercher dans `rg_ground_import.py` et `rg_look_import.py` comment un matériau est rattaché à une surface physique de `content/surfaces`) ; correspondance avec les rôles Poly Haven :

| Classe | Rôle | Relief max (choix 2) | Relief au choix 1 | Échelle de la texture |
|---|---|---|---|---|
| route (asphalte) | `asphalt` | 3 mm | 0 | 4 m |
| vibreur | `kerb_paint` (couleur d'origine conservée, détail et relief du scan) | 3 mm | 0 | 2 m |
| herbe | `grass_ground` | 30 mm | 30 mm | 3 m |
| terre | `dirt` | 20 mm | 20 mm | 3 m |
| gravier | `gravel` | 15 mm | 15 mm | 2 m |
| autre (murs, bâtiments) | aucun | 0 | 0 | — |

## Matériaux scannés (prompt 04)

- Pour chaque instance de matériau de sol importée `<MI>`, un jumeau `<MI>_Scan` au même parent, paramètres en plus : textures du rôle, `ScanBlend` 1. Au réglage 0, le client garde `<MI>` ; à 1, il crée ses MID depuis `<MI>_Scan` (`RacingRoadSurface.cpp`, carte `Bound` ~83-107).
- Anti-répétition : couleur et normale échantillonnées à l'échelle du tableau et à 0.27 × cette échelle, mélange par bruit de 25 m ; teinte macro existante (`GROUND_TINT_HLSL`) conservée ; couleur moyenne du scan ramenée à celle du glTF d'origine (rapport des moyennes, borné à [0.6, 1.6]) pour garder l'identité du circuit.

## Relief (prompt 05)

- Matériaux de sol : déplacement = (hauteur du scan − 0.5) × `DisplacementScale` (paramètre scalaire, mètres convertis en cm) ; activation selon S5.
- Client : `DisplacementScale` par classe selon le choix (tableau) ; choix 0 : variable de S5 coupée ; `UnrealDisplacementDetail` → variable de densité de S5, valeurs [bas, moyen, haut] données par S5.
- Import : chaque maillage de sol Nanite reçoit le réglage de déplacement de S5 ; le rapport ajoute `stageRender.displacement` : nombre de maillages, relief max par classe (doit respecter le tableau ; dépassement = échec de l'import).
