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

## Paramètres physiques déclarés

| Catégorie | Valeur, unité et conversion | Provenance et statut |
|---|---|---|
| Masse | Châssis 781 kg + pilote 80 kg = 861 kg au défaut de charge | 781 kg source UI, interprété comme masse à vide selon la convention du projet; vérifier si la source inclut le pilote. Pilote 80 kg selon la convention du manifeste. |
| Centre de masse et inertie | Châssis `[-0,08; 0; 0,45]` m, inertie `[373; 1874; 2026]` kg·m²; pilote `[0,2; 0; 0,65]` m, `[6; 6; 3]` kg·m² | Positions du châssis et du pilote estimées sans `DriverEye`; inertie du châssis estimée par boîte englobante du GLB. Répartition non mesurée. |
| Empattement et voies | 3,029 m; avant 1,676 m; arrière 1,587 m | Mesure des centres de pneus dans le GLB, non valeurs physiques AC. |
| Rayons | Avant 0,32743 m; arrière 0,35666 m | Demi-hauteur des géométries de pneus GLB; convention chargée non vérifiée. `visual.importedWheelRadiusMeters` reprend le rayon arrière et son équivalent avant est déclaré séparément. |
| Moteur | 767 bhp × 0,7456999 = 571,95 kW; couple maximal UI 549,30 Nm; ralenti déclaré 1 200 tr/min; limite 12 000 tr/min | Puissance et courbe de couple échantillonnée aux points visibles issus de `ui_car.json`; ralenti estimé, régime maximal repris du dernier point UI. Les valeurs UI ne sont pas une mesure banc. |
| Transmission | Propulsion, 6 rapports; rapports `[2,8; 2,2; 1,8; 1,55; 1,4; 1,34]`, pont 4,0, marche arrière 2,9 | Estimations. Le rapport supérieur et le pont donnent environ 300 km/h à 12 000 tr/min avec le rayon arrière mesuré; les rapports intermédiaires ne sont pas documentés. |
| Direction | Rapport 10:1, braquage maximal 0,42 rad; chasse 0,10 rad, inclinaison de pivot 0,15 rad, déport 0,015 m, carrossage 0,035 rad, Ackermann 0,8 | Rapport et géométrie estimés; la géométrie AC manque. Le bloc explicite de direction évite un couple FFB nul sans prétendre reproduire la géométrie réelle. |
| Pneus | Largeur générique 0,377 m; adhérence longitudinale 1,55, latérale 1,65; résistance au roulement 0,015 | Largeur estimée à partir des enveloppes GLB avant/arrière; coefficients estimés, faute de données `tyres.ini` lisibles. Un seul profil générique, pas de gomme sèche/pluie. |
| Suspension | Course 0,06 m, raideur 180 000 N/m par roue, amortissement 18 000 N·s/m | Estimations de réglage; valeurs de suspension source absentes. Aucune cinématique ni masse non suspendue n’est déclarée. |
| Freins | Avant 2 500 N·m/roue, arrière 1 800 N·m/roue | Estimations; données de frein source absentes. |
| Aérodynamique | Traînée 0,8 kg/m; pas de carte d’appui | Estimation simplifiée; données d’aileron et d’appui absentes. |
| Carburant et aides | Aucun bloc carburant, ABS ou antipatinage déclaré | Capacité, consommation et aides source non disponibles. Le texte UI décrit un hybride et le Push to Pass; leur propulsion électrique n’a pas d’équivalent direct dans le manifeste actuel et reste non modélisée. |

Contrôles ciblés du prompt 02 : le validateur de schéma passe; `--check-vehicle indycar_2026_road` passe le manifeste et signale que `model.tscn` est encore absent (intégration prévue au prompt 03). `RG_ONLY="contrat des véhicules"` passe pour les quatre packages : IndyCar atteint 31,2 m/s en 5 s, s’arrête depuis 30 m/s, tourne dans le sens attendu et produit 17,4 N·m FFB maximal; le régime mesuré atteint 12 001 tr/min (1 tr/min au-dessus du seuil déclaré, dû à la discrétisation du pas). `RG_ONLY="véhicule IndyCar"` passe le chargement et la cohérence des unités : empattement 3,029 m, voies 1,676/1,587 m, rayons avant/arrière 0,327/0,357 m. Ces contrôles valident le chargement et le comportement minimal, pas l’exactitude des estimations ci-dessus. L’import Godot, l’animation des roues et les réglages visuels restent au prompt 03.
