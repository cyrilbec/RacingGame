# IndyCar 2026 Road — fiche d’import visuel

## Source et droits

- Variante annoncée dans les caractéristiques UI du mod : Dallara IR-18 Aeroscreen Road Course, année 2026 (description source : 2020–2026).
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

- Le mod ne contient pas de dossier de données décompressées ; les fichiers physiques restent regroupés dans l’archive `data.acd` (660 102 octets). L’importeur omet donc le marqueur `DriverEye`, ajouté par estimation dans `model.tscn`. L’orientation, l’emprise, les roues et le cockpit du GLB ont été inspectés; la position de vue et le rendu en jeu restent à confirmer.
- La banque audio source (84 526 528 octets) est livrée après confirmation de l’autorisation de redistribution. La liste de GUID fournie avec le mod associe les événements aux rôles ; le contenu et l’instanciation ont été contrôlés avec FMOD Studio 2.04.
- Valeurs affichées dans les caractéristiques UI du mod (non converties en physique) : 767 bhp, 549 Nm, 781 kg, 300 km/h et accélération annoncée d’environ 2,8 s.

## Paramètres physiques déclarés

| Catégorie | Valeur, unité et conversion | Provenance et statut |
|---|---|---|
| Masse | Châssis 781 kg + pilote 80 kg = 861 kg au défaut de charge | 781 kg source UI, interprété comme masse à vide selon la convention du projet; vérifier si la source inclut le pilote. Pilote 80 kg selon la convention du manifeste. |
| Centre de masse et inertie | Châssis `[-0,08; 0; 0,45]` m, inertie `[373; 1874; 2026]` kg·m²; pilote `[0,2; 0; 0,65]` m, `[6; 6; 3]` kg·m² | Positions du châssis et du pilote estimées sans `DriverEye`; inertie du châssis estimée par boîte englobante du GLB. Répartition non mesurée. |
| Empattement et voies | 3,029 m; avant 1,676 m; arrière 1,587 m | Mesure des centres de pneus dans le GLB, non valeurs physiques AC. |
| Rayons | Avant 0,32743 m; arrière 0,35666 m | Demi-hauteur des géométries de pneus GLB; convention chargée non vérifiée. `visual.importedWheelRadiusMeters` reprend le rayon arrière et son équivalent avant est déclaré séparément. |
| Moteur | 767 bhp × 0,7456999 = 571,95 kW; couple maximal UI 549,30 Nm; ralenti déclaré 1 200 tr/min; limite 12 000 tr/min | Puissance et courbe de couple échantillonnée aux points visibles des caractéristiques UI; ralenti estimé, régime maximal repris du dernier point UI. Les valeurs UI ne sont pas une mesure banc. |
| Transmission | Propulsion, 6 rapports; rapports `[2,8; 2,2; 1,8; 1,55; 1,4; 1,34]`, pont 4,0, marche arrière 2,9 | Estimations. Le rapport supérieur et le pont donnent environ 300 km/h à 12 000 tr/min avec le rayon arrière mesuré; les rapports intermédiaires ne sont pas documentés. |
| Direction | Rapport 10:1, braquage maximal 0,42 rad; chasse 0,10 rad, inclinaison de pivot 0,15 rad, déport 0,015 m, carrossage 0,035 rad, Ackermann 0,8 | Rapport et géométrie estimés; la géométrie AC manque. Le bloc explicite de direction évite un couple FFB nul sans prétendre reproduire la géométrie réelle. |
| Pneus | Largeur générique 0,377 m; adhérence longitudinale 1,55, latérale 1,65; résistance au roulement 0,015 | Largeur estimée à partir des enveloppes GLB avant/arrière; coefficients estimés, faute de données `tyres.ini` lisibles. Un seul profil générique, pas de gomme sèche/pluie. |
| Suspension | Course 0,06 m, raideur 180 000 N/m par roue, amortissement 18 000 N·s/m | Estimations de réglage; valeurs de suspension source absentes. Aucune cinématique ni masse non suspendue n’est déclarée. |
| Freins | Avant 2 500 N·m/roue, arrière 1 800 N·m/roue | Estimations; données de frein source absentes. |
| Aérodynamique | Traînée 0,8 kg/m; pas de carte d’appui | Estimation simplifiée; données d’aileron et d’appui absentes. |
| Carburant et aides | Aucun bloc carburant, ABS ou antipatinage déclaré | Capacité, consommation et aides source non disponibles. Le texte UI décrit un hybride et le Push to Pass; leur propulsion électrique n’a pas d’équivalent direct dans le manifeste actuel et reste non modélisée. |

Contrôles ciblés du prompt 02 : le validateur de schéma passe; `--check-vehicle indycar_2026_road` passe le manifeste et signale que `model.tscn` est encore absent (intégration prévue au prompt 03). `RG_ONLY="contrat des véhicules"` passe pour les quatre packages : IndyCar atteint 31,2 m/s en 5 s, s’arrête depuis 30 m/s, tourne dans le sens attendu et produit 17,4 N·m FFB maximal; le régime mesuré atteint 12 001 tr/min (1 tr/min au-dessus du seuil déclaré, dû à la discrétisation du pas). `RG_ONLY="véhicule IndyCar"` passe le chargement et la cohérence des unités : empattement 3,029 m, voies 1,676/1,587 m, rayons avant/arrière 0,327/0,357 m. Ces contrôles valident le chargement et le comportement minimal, pas l’exactitude des estimations ci-dessus. L’import Godot, l’animation des roues et les réglages visuels restent au prompt 03.

## Intégration visuelle et audio

- `model.tscn` référence `assets/model.glb` (images incorporées) avec les options d’import `gltf/embedded_image_handling=3`, comme les packages GLB existants. La scène normalise l’emprise mesurée `2,044815 × 1,173363 × 5,232371 m`, attache quatre groupes de roues distincts et anime le volant par le pivot `SteeringWheel`.
- L’import Godot 4.7.2 et un contrôle headless isolé du package passent : 13/13/14/14 maillages sous les pivots de roues, chemins du volant, de l’écran, des cinq LED et des marqueurs de vue résolus. Le normaliseur n’émet pas d’avertissement de proportions dans ce contrôle.
- `DriverEye` `[0; 0,91; -0,17] m` et `HoodCamera` `[0; 0,74; -1,52] m` sont des positions estimées à confirmer en jeu. Le volant utilise une inclinaison de colonne de 10° estimée. Le groupe de cockpit basse résolution est exclu de l’import pour éviter son double rendu.
- L’écran utilise le gabarit `generic` et les pages `race`, `tyres`, `timing`; son chemin après rattachement du volant est `SteeringWheel/STEER_HR/Object1007/DISPLAY_mesh`. Les LED `LED01` à `LED05` suivent le régime à 9 000, 9 500, 10 000, 11 000 et 11 500 tr/min, puis clignotent au limiteur. Le chemin réel du volant rattache les LED à `SteeringWheel/STEER_HR/Object1007/`.
- La déformation des pneus n’est pas déclarée. Les quatre nœuds `TIRE_*_mesh` sont séparés du moyeu et portent deux surfaces `StandardMaterial3D` opaques. La mesure des sommets donne des rayons extérieurs de 0,328 m à l’avant et 0,357 m à l’arrière, mais une largeur visuelle arrière de 0,418 m, au-dessus de la plage de vérification du client (0,20–0,40 m). Le seuil reste inchangé et la fonction reste désactivée.
- Les rétroviseurs restent désactivés (un seul maillage `L_MIRROR` vérifié); essuie-glace, feux et échappement restent désactivés car aucun nœud exploitable n’a été identifié. Aucun audio de vitre n’est ajouté.
- Audio : banque IndyCar 84,5 MB plus `Master.strings.bank` et `Master.bank` partagées (copiées du package Mercedes déjà livré). Les 19 événements s’instancient sans erreur. Le test d’écoute NOSOUND charge les échantillons ; `engine_ext` pic 0,1767, `engine_int` 0,1481, `gear_ext` 0,0684, `gear_int` 0,2705, `backfire_ext` 0,0920, `transmission` 0,0217 et `wind` 0,1087. Les événements dédiés `limiter`, `skid_int`, `tractioncontrol_*` sont silencieux au test d’échantillon ; le mapper conserve le comportement de la couche audio commune.
- `--check-vehicle indycar_2026_road`, le schéma, `RG_ONLY="véhicule IndyCar"`, `RG_ONLY="contrat des véhicules"` et `RG_ONLY="audio FMOD Studio"` passent. La preview principale Godot ne démarre pas : le build client échoue sur `RacingGameRoot.cs(424)` (argument `hud` nullable) et `Gameplay/PhotoModeView.cs(69)` (API `Directory` interdite par l’analyseur). Le contrôle isolé de `model.tscn` passe malgré l’erreur de certificat système Godot.

## Revue d’intégration

- `tools/unreal/prepare.ps1` passe avec Unreal Engine 5.8 après désactivation temporaire de l’audit de vulnérabilité NuGet, dont l’accès réseau échouait. Hôte natif publié (58 exports), cible Unreal `RacingGameEditor` compilée, matériaux construits, puis 4 voitures et 4 circuits importés ; IndyCar figure dans la passe Daytona. Les imports de circuits signalent 0 erreur et respectivement 699, 1 327, 99 et 76 avertissements d’éditeur, notamment des noms d’assets renommés et deux appels Python dépréciés. La vérification finale des empreintes rapporte les 4 voitures et 4 spéciales prêtes.
- Revue du package : ID unique `indycar_2026_road`, GLB autonomisé sous `assets/`, dimensions et chemins de roues cohérents avec la fiche. Le test Godot isolé confirme 4 pivots garnis (13, 13, 14 et 14 maillages) et résout les chemins du volant, de l’écran, des LED et des marqueurs. La preview complète de l’application reste indisponible pour les deux erreurs de build client citées ci-dessus. Vérifications en jeu restantes : position de l’œil, UV écran/LED, animation des roues, son réel et éclairage.

## Clôture documentaire

- Redistribution : l’utilisateur a confirmé le 10 décembre 2026 disposer de l’autorisation pour le modèle, les textures et l’audio redistribués dans ce package.
- Résultats finaux déjà obtenus avant la mise à jour de `origin/main` : le contrôle des plans a relevé 0 erreur et un avertissement préexistant; la suite headless a exécuté 597 contrôles et terminé avec 33 échecs. Plusieurs contrôles de catalogue, de scène, d’empreintes et d’essuie-glaces ne couvrent pas encore le nouveau package. `verify-quick.ps1 -Client all` s’est arrêté au build Godot sur `RacingGameRoot.cs(425)` (nullable `hud`) et `Gameplay/PhotoModeView.cs(69)` (API `Directory` interdite). Après intégration des commits récents de `origin/main`, `verify-quick` rapporte encore ces deux erreurs; à la demande de l’utilisateur, aucune nouvelle validation n’a été exécutée et la relance headless a été interrompue.
- Essai en jeu à demander : depuis le menu, sélectionner l’IndyCar et un circuit routier; vérifier démarrage et comportement, braquage et rotation des quatre roues, cockpit et vues, écran et cinq LED, rapports et aides, puis son réel. La position de l’œil, les UV, l’éclairage et l’absence de miroir droit restent à observer; cet essai n’a pas été effectué.
