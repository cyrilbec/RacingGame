# Constats de rendu — vue capot

Statut : outil de capture prêt ; mesures et captures différées (aucune exécution de Godot ni recherche web dans ce prompt). À remplir avant les prompts 07 et 09.

Commande de capture, par voiture et par état : `./tools/capture-car-render.ps1 -Tag <tag> -Vehicle <id> -State propre|pluie` ; la vue produit `captures/rendu-voiture/<tag>/capot.png` (pose et FOV du jeu, via `ChaseCamera.ToggleView`, index 1).

Mesures en fraction de la hauteur (`capot`, `horizon`) ou de la largeur (`largeur`) de l'image.

| Voiture | Source URL | capot | horizon | largeur | capot (jeu) | horizon (jeu) | largeur (jeu) |
|---|---|---|---|---|---|---|---|
| Porsche 911 GT3 Cup (992) | référence introuvable (non recherchée) | - | - | - | à mesurer | à mesurer | à mesurer |
| Porsche 911 GT3 R (992) | référence introuvable (non recherchée) | - | - | - | à mesurer | à mesurer | à mesurer |
| Mercedes-AMG GT3 | référence introuvable (non recherchée) | - | - | - | à mesurer | à mesurer | à mesurer |

## Défauts de rendu

| Catégorie | Constat | Phrase | Capture |
|---|---|---|---|
| Reflets qui suivent la voiture | indéterminé | Capture non faite. | - |
| Vernis | indéterminé | Capture non faite. | - |
| Ombre propre | indéterminé | Capture non faite. | - |
| Scintillement ou crénelage du capot | indéterminé | Capture non faite. | - |
| Plan proche | indéterminé | Capture non faite. | - |
| Saleté | indéterminé | Capture non faite. | - |

## Calage des marqueurs (prompt 07)

Aucune référence n'existe (voir le tableau ci-dessus) : repli du prompt, caméra au milieu du capot, environ 8 cm au-dessus de la tôle, 6°, 72°, `mount` aux défauts. Positions estimées par relecture des marqueurs (pivot d'essuie-glace, roues), sans capture ; écart mesuré : non mesuré, à caler en jeu.

| Voiture | `HoodCamera` (x, y, z, repère modèle) | pitchDown | FOV | Écart |
|---|---|---|---|---|
| Porsche 911 GT3 Cup (992) | 0, 0,80, -1,65 | 6° | 72° | non mesuré |
| Porsche 911 GT3 R (992) | 0, 0,78, -1,70 | 6° | 72° | non mesuré |
| Mercedes-AMG GT3 | 0, 0,78, -1,50 | 6° | 72° | non mesuré |
