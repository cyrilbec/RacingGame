# IndyCar 2026 Road — fiche d’import visuel

## Source et droits

- Variante annoncée dans `ui/ui_car.json` : Dallara IR-18 Aeroscreen Road Course, année 2026 (description source : 2020–2026).
- Auteur déclaré : Loganmanex ; source : `https://www.patreon.com/c/LoganmanexACMods`.
- Aucun fichier LICENSE, NOTICE, README ou CREDIT n’a été trouvé à la racine du mod. L’utilisateur confirme disposer de l’autorisation de redistribution du modèle, des textures et de l’audio (10 décembre 2026).
- 79 dossiers de livrées sont présents. Le GLB livré utilise `2026 10 Alex Palou DHL`; les autres livrées, KN5, `data.acd` et banque audio restent hors du dépôt.

## Conversion et géométrie

- Source visuelle : `dallara_ir18_aeroscreen_road_course.kn5` (151 509 320 octets). Conversion avec `tools/content/assetto_corsa/import_ac_car.py`, skin `2026 10 Alex Palou DHL`, plafond texture par défaut 2048 px.
- Sortie : `indycar_2026_road.glb`, 31,7 Mo, 244 maillages, 61 matériaux et 52 images intégrées.
- Repère source AC converti par rotation 180° autour de Y : avant `-Z`, haut `+Y`, droite `+X`; déterminant positif, sans miroir.
- Emprise GLB : min `(-1,021; 0,008; -2,592)` m, max `(1,023; 1,181; 2,641)` m; dimensions `2,045 × 1,173 × 5,232` m.
- Quatre ensembles distincts et hiérarchisés : `HUB_LF/WHEEL_LF`, `HUB_LR/WHEEL_LR`, `HUB_RF/WHEEL_RF`, `HUB_RR/WHEEL_RR`. Chaque ensemble conserve sa géométrie de pneu et de jante sous le nœud de roue.
- Cockpit présent : `COCKPIT_HR`, `COCKPIT_LR`, `AEROSCREEN_IN`, `DISPLAY_mesh`, volant, palettes et nœuds LED. L’écran a des UV dans `u=0,0049..0,9865`, `v=-0,9941..-0,3895`.
- Dix animations KSAnim sont fournies par le mod (direction, suspensions, halo et passages de rapports); elles ne sont pas converties ni validées dans Godot à cette étape.

## Données absentes et contrôles restants

- Le mod ne contient pas de dossier `data/`; les données sont regroupées dans `data.acd` (660 102 octets). L’importeur omet donc le marqueur `DriverEye`. L’orientation, l’emprise, les roues et le cockpit du GLB ont été inspectés, mais la scène Godot et le rendu en jeu restent à intégrer et vérifier.
- L’archive audio `sfx/2026_indycar_road.bank` (84 526 528 octets) n’est pas livrée. `GUIDs.txt` fournit des noms d’événements, sans vérification de leur présence ni de leurs paramètres dans la banque.
- Valeurs affichées par `ui_car.json` (non converties en physique) : 767 bhp, 549 Nm, 781 kg, 300 km/h et accélération annoncée d’environ 2,8 s.
